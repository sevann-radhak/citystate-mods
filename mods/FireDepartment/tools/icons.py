"""Makes the images of Fire Department: the white icons fire.png and station.png, and map.png and badge.png in colour.

Each image is drawn at 4 times the size and scaled down, so the edges are smooth.
Run: python icons.py   (writes to ..\\src\\FireDepartment\\Images)
"""
import math
from pathlib import Path

from PIL import Image, ImageDraw

SIZE = 128
SUPER = 4
OUT = Path(__file__).resolve().parent.parent / "src" / "FireDepartment" / "Images"


def bezier(p0, p1, p2, p3, steps=40):
    points = []
    for i in range(steps):
        t = i / steps
        u = 1 - t
        points.append((
            u**3 * p0[0] + 3 * u * u * t * p1[0] + 3 * u * t * t * p2[0] + t**3 * p3[0],
            u**3 * p0[1] + 3 * u * u * t * p1[1] + 3 * u * t * t * p2[1] + t**3 * p3[1],
        ))
    return points


def path(*segments):
    """A closed outline from cubic segments: (start, control 1, control 2, end), the end is the next start."""
    points = []
    for segment in segments:
        points += bezier(*segment)
    return points


def flame_outline():
    return path(
        ((64, 124), (32, 124), (14, 104), (18, 80)),
        ((18, 80), (20, 62), (30, 54), (30, 30)),
        ((30, 30), (42, 40), (46, 50), (50, 60)),
        ((50, 60), (50, 34), (60, 20), (70, 4)),
        ((70, 4), (74, 30), (98, 52), (108, 80)),
        ((108, 80), (112, 106), (92, 124), (64, 124)),
    )


def flame_core():
    """The hollow in the flame: a small flame that leans to the right."""
    return path(
        ((62, 116), (46, 116), (40, 100), (46, 88)),
        ((46, 88), (52, 80), (60, 74), (64, 60)),
        ((64, 60), (72, 72), (84, 80), (84, 98)),
        ((84, 98), (84, 110), (74, 116), (62, 116)),
    )


def moved(points, scale, dx, dy):
    return [(x * scale + dx, y * scale + dy) for x, y in points]


def shield_outline():
    return path(
        ((18, 22), (34, 22), (50, 16), (64, 6)),
        ((64, 6), (78, 16), (94, 22), (110, 22)),
        ((110, 22), (110, 70), (100, 100), (64, 124)),
        ((64, 124), (28, 100), (18, 70), (18, 22)),
    )


def pin_outline():
    return path(
        ((64, 124), (40, 96), (14, 74), (14, 50)),
        ((14, 50), (14, 26), (36, 6), (64, 6)),
        ((64, 6), (92, 6), (114, 26), (114, 50)),
        ((114, 50), (114, 74), (88, 96), (64, 124)),
    )


def draw(solid, hollows):
    """White shape with transparent hollows, as an RGBA image of SIZE x SIZE."""
    big = SIZE * SUPER
    mask = Image.new("L", (big, big), 0)
    pen = ImageDraw.Draw(mask)
    pen.polygon([(x * SUPER, y * SUPER) for x, y in solid], fill=255)
    for hollow in hollows:
        pen.polygon([(x * SUPER, y * SUPER) for x, y in hollow], fill=0)
    alpha = mask.resize((SIZE, SIZE), Image.LANCZOS)
    icon = Image.new("RGBA", (SIZE, SIZE), (255, 255, 255, 0))
    icon.putalpha(alpha)
    return icon


def disc_outline():
    return [(64 + 63 * math.cos(math.radians(a)), 64 + 63 * math.sin(math.radians(a))) for a in range(0, 360, 2)]


def emblem(outline, flame):
    """A white flame on a red shape with a dark edge: clear on a light roof and on dark grass."""
    big = SIZE * SUPER
    image = Image.new("RGBA", (big, big), (24, 20, 20, 0))
    pen = ImageDraw.Draw(image)
    for points, colour in (
        (outline, (24, 20, 20, 255)),
        (moved(outline, 0.89, 7, 7), (205, 52, 32, 255)),
        (flame, (255, 255, 255, 255)),
    ):
        pen.polygon([(x * SUPER, y * SUPER) for x, y in points], fill=colour)
    return image.resize((SIZE, SIZE), Image.LANCZOS)


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    draw(flame_outline(), [flame_core()]).save(OUT / "fire.png")
    draw(shield_outline(), [moved(flame_outline(), 0.5, 32, 30)]).save(OUT / "station.png")
    emblem(pin_outline(), moved(flame_outline(), 0.52, 31, 15)).save(OUT / "map.png")
    emblem(disc_outline(), moved(flame_outline(), 0.68, 21, 17)).save(OUT / "badge.png")


if __name__ == "__main__":
    main()
