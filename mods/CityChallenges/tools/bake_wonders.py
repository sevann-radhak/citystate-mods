"""Bakes the pictures of the monuments for the game. Needs only Pillow (11.3 or later).
Usage: python -I bake_wonders.py <source Wonders folder> <output Wonders folder> [monument folders]
Without monument folders, all of them are baked.
Writes, for each monument, block-compressed pictures with all mip levels, packed with gzip:
  albedo.dxt1.gz.txt (2048), mask.dxt5.gz.txt (1024), foot.dxt1.gz.txt (512, one tile is 4 m)
No header: only the blocks, largest level first. Rows run from the bottom to the top, as the game stores them."""
import gzip, io, random, sys
from pathlib import Path
from PIL import Image, ImageOps, ImageStat

HEADER = 128
# Brightness of the albedo in linear light. The sun of the game is stronger than the light of the previews.
GAIN = {"Obelisk": 1.0, "Stonehenge": 1.0, "Lighthouse": 0.50, "Moai": 1.0, "Pisa": 0.60,
        "Factory": 1.0, "Market": 0.85, "Offices": 1.0, "Library": 0.60, "PalmHouse": 0.45, "Arch": 0.60, "Pyramid": 0.60}
# Parts of the albedo that keep their own brightness, in pixels of the source (left, top, right, bottom).
# The gain of Pisa is for its white marble. Its lawn and its blades of grass must match the land around them.
KEEP = {"Pisa": ((0, 1792, 256, 2048), (1792, 1664, 2048, 1792))}
# Mean colour of the foot, sRGB.
FOOT = {"Obelisk": (128, 116, 98), "Stonehenge": (112, 106, 92), "Lighthouse": (151, 139, 118), "Moai": (98, 90, 76), "Pisa": (146, 137, 120),
        "Factory": (132, 118, 100), "Market": (150, 142, 130), "Offices": (142, 100, 82), "Library": (176, 150, 108), "PalmHouse": (170, 160, 138), "Arch": (176, 164, 140), "Pyramid": (190, 172, 138)}

# The gold top of the Obelisk. In the mask, only gold has more metal than this.
GOLD_MASK = 200
# Deep orange gold, sRGB: the sun of the game bleaches a light gold, and the blue night turns a yellow one green.
GOLD = (178, 116, 30)
# How much of the dark spots stays (0 to 1), and the metal value (0 to 255): full metal is black where the sky is dark.
GOLD_SPOTS, GOLD_METAL = 0.3, 165

# The highest metal value of a monument's mask. Above it, the metal becomes this value: only bells and iron of Pisa.
METAL_MAX = {"Pisa": 165, "Factory": 165, "Library": 165, "Pyramid": 165}

# The monuments with gold. The value is the part of albedo.jpg that is gold (left, top, right, bottom), or None for the whole picture.
GILDED = {"Obelisk": None, "Pyramid": (1024, 0, 1536, 512)}
# 1.8: the top of the Pyramid is large and mostly seen in full sun. There the deep gold was orange (sRGB 192, 114, 55 in a picture of the
# game). This colour comes from that picture: it brings the top to the gold of the cover (210, 170, 80). At night two warm flood lights
# of life_spots.txt light it, because the blue night alone takes the warmth away. The other value is the smoothness (0 to 255): polished.
GOLD_OF = {"Pyramid": ((214, 180, 58), 158)}


def to_linear(a):
    return a / 12.92 if a <= 0.04045 else ((a + 0.055) / 1.055) ** 2.4


def to_srgb(a):
    a = min(max(a, 0.0), 1.0)
    return a * 12.92 if a <= 0.0031308 else 1.055 * a ** (1 / 2.4) - 0.055


def blocks(image, kind):
    w, h = image.size
    if w < 4 or h < 4:
        image = image.resize((max(4, w), max(4, h)), Image.NEAREST)
        w, h = image.size
    out = io.BytesIO()
    image.save(out, "DDS", pixel_format=kind)
    data = out.getvalue()[HEADER:]
    size = (w // 4) * (h // 4) * (8 if kind == "DXT1" else 16)
    assert len(data) == size, (len(data), size)
    return data


def levels(image, kind):
    """Each level is the mean of 2 x 2 pixels of the one above. The channels are averaged alone, so alpha never changes colour."""
    channels = image.convert("RGBA").split()
    data = b""
    while True:
        data += blocks(Image.merge("RGBA", channels), kind)
        w, h = channels[0].size
        if w == 1 and h == 1:
            return data
        channels = [c.resize((max(1, w // 2), max(1, h // 2)), Image.BOX) for c in channels]


def read(path):
    return ImageOps.flip(Image.open(path))


def limit_metal(mask, top):
    """The metal channel above the top becomes the top. The other channels stay."""
    metal, *rest = mask.convert("RGBA").split()
    metal = metal.point(lambda a: min(a, top))
    return Image.merge("RGBA", (metal, *rest))


def gild(albedo, mask, box=None, gold=GOLD, smooth=None):
    """Gives the gold area its colour and its metal value. The spots stay, but weak. With a box, only the metal inside it is gold."""
    metal, *rest = mask.convert("RGBA").split()
    area = metal.point(lambda a: 255 if a > GOLD_MASK else 0)
    if box is not None:
        # The pictures are already turned over, and the mask has half the size of the albedo.
        left, top, right, bottom = box
        scale, high = albedo.width // mask.width, albedo.height
        inside = tuple(v // scale for v in (left, high - bottom, right, high - top))
        only = Image.new("L", area.size, 0)
        only.paste(area.crop(inside), inside)
        area = only
    metal.paste(GOLD_METAL, mask=area)
    if smooth is not None:
        polish = rest[2]
        mean = ImageStat.Stat(polish, area).mean[0]
        rest[2] = Image.composite(polish.point(lambda a: min(max(int(smooth + (a - mean) * GOLD_SPOTS + 0.5), 0), 255)), polish, area)
    large = area.resize(albedo.size, Image.NEAREST)
    grey = albedo.convert("L")
    mean = ImageStat.Stat(grey, large).mean[0]
    tones = [grey.point([min(int(c * (1 + GOLD_SPOTS * (i / mean - 1)) + 0.5), 255) for i in range(256)]) for c in gold]
    albedo.paste(Image.merge("RGB", tones), mask=large)
    return albedo, Image.merge("RGBA", (metal, *rest))


def smooth_noise(rng, size, cells):
    grid = [[rng.random() for _ in range(cells)] for _ in range(cells)]
    axis = []
    for p in range(size):
        at = p * cells / size
        i = int(at)
        f = at - i
        axis.append((i, (i + 1) % cells, f * f * (3 - 2 * f)))
    return [[(grid[i][k] * (1 - g) + grid[i][m] * g) * (1 - f) + (grid[j][k] * (1 - g) + grid[j][m] * g) * f
             for k, m, g in axis] for i, j, f in axis]


def foot(colour):
    """Rough stone courses that tile: 8 courses of 0.5 m, stones of uneven length, dark joints."""
    size, course, stones = 512, 64, 5
    rng = random.Random(13)
    noise = [(smooth_noise(rng, size, c), w) for c, w in ((8, .4), (32, .35), (128, .25))]
    shade = []
    for row in range(size // course):
        shift = rng.randrange(size)
        cuts = sorted((i * size // stones + rng.randint(-22, 22) + shift) % size for i in range(stones))
        tones = [rng.uniform(0.82, 1.12) for _ in cuts]
        for y in range(course):
            line = []
            for x in range(size):
                side = min(min((x - c) % size, (c - x) % size) for c in cuts)
                stone = sum(1 for c in cuts if c <= x) % stones
                joint = min(max((min(side, y, course - 1 - y) - 1) / 4, 0), 1)
                rough = sum(n[row * course + y][x] * w for n, w in noise)
                line.append(tones[stone] * (0.45 + 0.55 * joint) * (0.8 + 0.4 * rough))
            shade.append(line)
    mean = sum(map(sum, shade)) / size ** 2
    base = [to_linear(c / 255) for c in colour]
    image = Image.new("RGB", (size, size))
    image.putdata([tuple(int(to_srgb(b * s / mean) * 255 + 0.5) for b in base) for line in shade for s in line])
    return image


def main(source, target, names):
    unknown = [n for n in names if n not in GAIN]
    if unknown:
        raise SystemExit("Unknown monument: " + ", ".join(unknown))
    for name in (names or GAIN):
        out = Path(target) / name
        out.mkdir(parents=True, exist_ok=True)
        curve = [int(to_srgb(to_linear(i / 255) * GAIN[name]) * 255 + 0.5) for i in range(256)]
        picture = Image.open(Path(source) / name / "albedo.jpg").convert("RGB")
        albedo = picture.point(curve * 3)
        for box in KEEP.get(name, ()):
            albedo.paste(picture.crop(box), box)
        albedo = ImageOps.flip(albedo)
        mask = read(Path(source) / name / "mask.png")
        if name in GILDED:
            albedo, mask = gild(albedo, mask, GILDED[name], *GOLD_OF.get(name, (GOLD, None)))
        if name in METAL_MAX:
            mask = limit_metal(mask, METAL_MAX[name])
        jobs = {
            "albedo.dxt1": levels(albedo, "DXT1"),
            "mask.dxt5": levels(mask, "DXT5"),
            "foot.dxt1": levels(foot(FOOT[name]), "DXT1"),
        }
        for file, data in jobs.items():
            packed = gzip.compress(data, 9, mtime=0)
            (out / (file + ".gz.txt")).write_bytes(packed)
            print(name, file, len(data), "->", len(packed))


main(sys.argv[1], sys.argv[2], sys.argv[3:])
