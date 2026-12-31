"""Makes Images/blast.png: the fire, smoke, dust and debris squares of the large explosion. Everything is computed here: small volumes
of noise are lit and looked through. No picture of the game or of anyone else is used.

2048 x 2048, 8 x 8 cells of 256. Rows from the top:
  0-3  fire: two shapes (rows 0-1 and 2-3), 16 ages each, from white-yellow to black
  4-5  smoke: two shapes, 8 steps from thick to almost gone
  6    dust: one shape, 8 steps
  7    0-3 light of the fire under the smoke (4 steps), 4 flash, 5 dark debris, 6 burning debris, 7 empty

Run: python blast_atlas.py   (needs numpy and Pillow; writes ../src/FireDepartment/Images/blast.png; about one minute)
"""
import sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

import numpy as np
from PIL import Image

CELL, SIZE = 256, 2048
N = 128  # side of a volume; the cell is drawn from it at twice the size
OUT = Path(__file__).resolve().parent.parent / "src" / "FireDepartment" / "Images" / "blast.png"
AXIS = (np.arange(N) + 0.5) / N * 2 - 1  # -1 .. 1


POINTS = np.stack(np.meshgrid(AXIS, AXIS, AXIS, indexing="ij"), -1).astype(np.float32)  # y (down), x, z (to the front)


def turned(rng):
    """A random rotation: without it the noise shows the lines of its grid."""
    q, r = np.linalg.qr(rng.normal(size=(3, 3)))
    return (q * np.sign(np.diag(r))).astype(np.float32)


def lattice(cells, rng, drift=0.0):
    """Smooth noise in a cube, 0 to 1. drift moves slowly to other noise: the same shape a little later."""
    size = int(cells * 1.8) + 4
    grid, phase = rng.random((size, size, size)), rng.random((size, size, size))
    grid = (0.5 + 0.5 * np.sin(2 * np.pi * (grid + drift * (0.5 + phase)))).astype(np.float32).ravel()
    p = POINTS @ turned(rng) * (cells / 2) + size / 2
    i = p.astype(np.int32)
    f = p - i
    f = f * f * (3 - 2 * f)
    at = (i[..., 0] * size + i[..., 1]) * size + i[..., 2]
    total = np.zeros(at.shape, np.float32)
    for a in (0, 1):
        wa = f[..., 0] if a else 1 - f[..., 0]
        for b in (0, 1):
            wb = wa * (f[..., 1] if b else 1 - f[..., 1])
            base = at + (a * size + b) * size
            total += wb * (grid[base] * (1 - f[..., 2]) + grid[base + 1] * f[..., 2])
    return total


def billow(cells, rng, drift):
    """Round bumps with sharp folds between them, 0 (fold) to 1 (top)."""
    return np.abs(2 * lattice(cells, rng, drift) - 1) ** 0.6


def lobe(seed, drift, bumps=(0.30, 0.16, 0.085, 0.04), radius=0.62):
    """How deep each point is inside a lobe like a cauliflower (0 at the skin), and the noise that made it."""
    rng = np.random.default_rng(seed)
    y, x, z = np.meshgrid(AXIS, AXIS, AXIS, indexing="ij")
    ball = np.sqrt(x * x + y * y + z * z)
    skin = np.zeros((N, N, N))
    for cells, height in zip((4, 8, 16, 32), bumps):
        skin += height * (billow(cells, rng, drift * (1 + cells / 16)) - 0.5)
    slow = lattice(3, rng, drift * 0.5)
    fine = lattice(20, rng, drift * 2)
    return radius + skin + 0.12 * (slow - 0.5) - ball, slow, fine, ball


def look_through(density, colour):
    """Front to back along z (the front is the last index): premultiplied colour and coverage."""
    density = density[:, :, ::-1]
    through = np.exp(-np.cumsum(density, 2))
    before = np.concatenate([np.ones((N, N, 1)), through[:, :, :-1]], 2)
    weight = before - through
    alpha = weight.sum(2)
    rgb = np.stack([(weight * c[:, :, ::-1]).sum(2) for c in colour], 2)
    return rgb, alpha


def ramp(heat):
    """Colour of fire for a heat of 0 (soot) to 1 (white-yellow). Linear light, never above 1."""
    stops = [0.0, 0.18, 0.34, 0.50, 0.66, 0.82, 1.0]
    r = [0.012, 0.035, 0.22, 0.74, 1.00, 1.00, 1.00]
    g = [0.010, 0.012, 0.022, 0.13, 0.33, 0.62, 0.90]
    b = [0.009, 0.007, 0.004, 0.008, 0.025, 0.11, 0.52]
    return [np.interp(heat, stops, c) for c in (r, g, b)]


def finish(rgb, alpha, edge=0.93):
    """Straight colour and alpha at the size of a cell. The colour goes on under the clear part, so no dark rim appears."""
    yy, xx = np.meshgrid(AXIS, AXIS, indexing="ij")
    r = np.sqrt(xx * xx + yy * yy)
    cover = alpha
    alpha = alpha * np.clip((edge + 0.05 - r) / 0.12, 0, 1)  # nothing touches the border of the cell
    colour = rgb / np.maximum(cover, 1e-3)[..., None]
    known = (alpha > 0.05).astype(float)
    fill, w = colour * known[..., None], known.copy()
    for _ in range(40):
        fill = (np.roll(fill, 1, 0) + np.roll(fill, -1, 0) + np.roll(fill, 1, 1) + np.roll(fill, -1, 1) + fill * 4) / 8
        w = (np.roll(w, 1, 0) + np.roll(w, -1, 0) + np.roll(w, 1, 1) + np.roll(w, -1, 1) + w * 4) / 8
        k = known[..., None]
        fill = np.where(k > 0, colour, fill)
        w = np.where(known > 0, 1.0, w)
    colour = np.where(known[..., None] > 0, colour, fill / np.maximum(w, 1e-4)[..., None])
    s = np.clip(colour, 0, 1)
    s = np.where(s <= 0.0031308, 12.92 * s, 1.055 * np.power(np.maximum(s, 1e-9), 1 / 2.4) - 0.055)
    big = [Image.fromarray((c * 255).astype(np.float32)).resize((CELL, CELL), Image.BICUBIC) for c in (s[..., 0], s[..., 1], s[..., 2], alpha)]
    return np.clip(np.dstack([np.asarray(c) for c in big]) + 0.5, 0, 255).astype(np.uint8)


def fire(shape, age):
    """age 0 to 1: a hot lobe whose skin cools first. The folds stay hot longest, then all is soot that thins out."""
    deep, slow, fine, ball = lobe(100 + shape, age * 0.55, bumps=(0.34, 0.20, 0.11, 0.05), radius=0.60)
    cool = np.interp(age, [0, 0.06, 0.30, 0.65, 0.86, 1.0], [1.14, 1.04, 0.90, 0.64, 0.34, 0.04])
    # Heat inside, less at the skin, uneven over the lobe.
    crust = np.interp(age, [0, 0.1, 0.4, 1.0], [0.05, 0.40, 0.80, 0.60])
    heat = cool - crust * np.exp(-np.maximum(deep, 0) / 0.085) + 0.62 * (slow - 0.5) * min(1, age * 6) + 0.22 * (fine - 0.5) * min(1, age * 5)
    y = AXIS[:, None, None]
    heat = heat + 0.10 * y * min(1, age * 4)  # a little hotter below
    thick = np.interp(age, [0, 0.55, 0.8, 1.0], [30, 26, 12, 3.0])
    wear = np.interp(age, [0, 0.6, 1.0], [0.0, 0.02, 0.26])  # old lobes break up
    density = np.clip((deep - wear * (0.4 + 1.4 * fine)) * 14, 0, 1) * thick * 2 / N
    return finish(*look_through(density, ramp(np.clip(heat, 0, 1))))


def shade(density, dark=0.045, bright=0.20, sky=0.075):
    """Smoke in the light: the sun from above left and in front, light of the sky from above. One grey value for each point."""
    above = np.cumsum(density, 0) - density
    left = np.cumsum(density, 1) - density
    front = np.cumsum(density[:, :, ::-1], 2)[:, :, ::-1] - density
    sun = np.exp(-(0.62 * above + 0.30 * left + 0.22 * front) * 0.55)
    return dark + bright * sun + sky * np.exp(-above * 0.16)


def smoke(shape, step):
    age = step / 7
    deep, slow, fine, ball = lobe(200 + shape, age * 0.30, bumps=(0.32, 0.19, 0.10, 0.05), radius=0.62)
    wear = 0.20 * age ** 1.3
    soft = 6.5 - 5.0 * age
    density = np.clip((deep + 0.10 * age - wear * (0.25 + 1.3 * fine)) * soft, 0, 1) * np.interp(age, [0, 0.4, 1], [26, 14, 1.5]) * 2 / N
    grey = shade(density, 0.030 + 0.04 * age, 0.215 + 0.03 * age, 0.060 + 0.03 * age)
    return finish(*look_through(density, [grey * 1.03, grey * 0.97, grey * 0.92]))


def under_light(step):
    """The light of the fire on the lower side of the first smoke shape: the same outline, clear above."""
    deep, slow, fine, ball = lobe(200, 0.0, bumps=(0.32, 0.19, 0.10, 0.05), radius=0.62)
    density = np.clip(deep * 9, 0, 1) * 26 * 2 / N
    below = np.cumsum(density[::-1], 0)[::-1] - density
    front = np.cumsum(density[:, :, ::-1], 2)[:, :, ::-1] - density
    lit = np.exp(-(0.75 * below + 0.45 * front) * 0.55)
    rgb, alpha = look_through(density, [lit, lit, lit])
    yy = np.broadcast_to(AXIS[:, None], (N, N))
    amount = np.clip(rgb[..., 0] * 1.35, 0, 1) ** 1.3 * np.clip(0.35 + 1.1 * yy, 0, 1) * (0.85 - step * 0.22)
    tone = np.dstack([np.full((N, N), c) for c in (0.62, 0.135, 0.022)])
    return finish(tone * amount[..., None], amount)


def dust(step):
    """Low and wide: the upper part fades out, and the lower edge too, so it lies on the ground without a line."""
    age = step / 7
    rng = np.random.default_rng(300)
    y, x, z = np.meshgrid(AXIS, AXIS, AXIS, indexing="ij")
    n1, n2, n3 = (billow(c, rng, age * 0.4) for c in (4, 8, 16))
    skin = 0.40 * (n1 - 0.5) + 0.22 * (n2 - 0.5) + 0.12 * (n3 - 0.5)
    ball = np.sqrt((x * 0.98) ** 2 + (np.where(y < 0, y * 1.05, y * 1.15)) ** 2 + z * z)
    deep = 0.66 + skin - ball
    density = np.clip(deep * np.interp(age, [0, 1], [2.6, 1.7]), 0, 1) * np.interp(age, [0, 1], [6.5, 0.5]) * 2 / N
    grey = shade(density * 1.4, 0.27, 0.36, 0.12)
    rgb, alpha = look_through(density, [grey, grey * 0.86, grey * 0.68])
    low = np.clip((0.95 - AXIS) / 0.45, 0, 1)[:, None]
    low = low * low * (3 - 2 * low)
    return finish(rgb * low[..., None], alpha * low)


def flash():
    yy, xx = np.meshgrid(AXIS, AXIS, indexing="ij")
    r = np.sqrt(xx * xx + yy * yy)
    a = np.clip(1 - r, 0, 1) ** 1.8
    rgb = np.dstack([np.ones((N, N)), 0.55 + 0.42 * np.clip(1 - 1.6 * r, 0, 1), 0.16 + 0.70 * np.clip(1 - 2.2 * r, 0, 1)])
    return finish(rgb * a[..., None], a)


def debris(hot):
    rng = np.random.default_rng(9)
    yy, xx = np.meshgrid(AXIS, AXIS, indexing="ij")
    angle, r = np.arctan2(yy, xx), np.sqrt(xx * xx + (yy * 1.5) ** 2)
    outline = 0.5 + 0.10 * np.sin(3 * angle + 1) + 0.09 * np.sin(5 * angle + 2) + 0.05 * np.sin(8 * angle)
    a = np.clip((outline - r) * 14, 0, 1)
    if hot:
        heat = np.clip(1.0 - 0.9 * r / outline, 0, 1)
        rgb = np.dstack([np.broadcast_to(c, (N, N)) for c in ramp(0.35 + 0.6 * heat)])
    else:
        rgb = np.dstack([0.05 + 0.05 * (yy < 0.0)] * 3)
    return finish(rgb * a[..., None], a)


def cell(which):
    row, column = which
    if row < 4: return fire(row // 2, ((row % 2) * 8 + column) / 15)
    if row < 6: return smoke(row - 4, column)
    if row == 6: return dust(column)
    if column < 4: return under_light(column)
    if column == 4: return flash()
    if column < 7: return debris(column == 6)
    return np.zeros((CELL, CELL, 4), np.uint8)


def main(out):
    picture = np.zeros((SIZE, SIZE, 4), np.uint8)
    cells = [(r, c) for r in range(8) for c in range(8)]
    with ProcessPoolExecutor(4) as pool:
        for (r, c), made in zip(cells, pool.map(cell, cells)):
            picture[r * CELL:(r + 1) * CELL, c * CELL:(c + 1) * CELL] = made
    Image.fromarray(picture).save(out, optimize=True)


if __name__ == "__main__":
    main(Path(sys.argv[1]) if len(sys.argv) > 1 else OUT)
