"""Storey pieces that stack into a tired building for the crane to bring down.

    python blocks.py OUTPUT_FOLDER [texture size] [samples]

A cell is 1.6 wide and 1.4 high. The origin is the cell's centre on the front wall's plane; the front
faces -y and the piece reaches 3 m back, so a stack reads as a house. Neighbours meet without a gap.
Bay_* are weak, Frame is strong, FrameCracked is strong after one hit, Mural is protected, Roof_* sit
on the highest piece of a column (same origin as that piece).
"""
import math

import bpy  # noqa: F401  (must load before bmesh, which kit needs)

import kit
from debris import produce
from kit import RNG, blob, matrix, surface

MAKERS = []
W, H, D = 1.6, 1.4, 3.0


def piece(function):
    MAKERS.append(function)
    return function


def shell(b, paint, hole=None):
    """Side and back walls, a floor slab with a visible edge, and a front wall with an opening."""
    b("paper").box((W - 0.24, D - 0.4, H - 0.18), (0, D / 2 + 0.1, -0.06))
    for s in (-1, 1):
        b(paint).box((0.1, D - 0.12, H - 0.14), (s * (W / 2 - 0.05), D / 2 + 0.06, -0.06))
        # A side window: seen at the end of the row and where a neighbour has gone.
        b("night").box((0.03, 0.62, 0.62), (s * (W / 2 - 0.005), D * 0.56, -0.02))
        b("trim").box((0.03, 0.06, 0.66), (s * (W / 2 + 0.002), D * 0.56, -0.02))
        b("wood").box((0.03, 0.86, 0.12), (s * (W / 2 + 0.004), D * 0.56, RNG.uniform(-0.12, 0.12)), (RNG.uniform(-14, 14), 0, 0))
    b(paint).box((W - 0.2, 0.1, H - 0.14), (0, D - 0.05, -0.06))
    b("planks").box((W - 0.02, D, 0.06), (0, D / 2, H / 2 - 0.03))
    b("slab").box((W, D + 0.12, 0.13), (0, D / 2 - 0.04, H / 2 - 0.12))
    if not hole:
        b(paint).box((W, 0.14, H - 0.14), (0, 0.05, -0.06))
        return
    x0, x1, z0, z1 = hole
    b(paint).box((x0 + W / 2, 0.14, H - 0.14), ((x0 - W / 2) / 2, 0.05, -0.06))
    b(paint).box((W / 2 - x1, 0.14, H - 0.14), ((x1 + W / 2) / 2, 0.05, -0.06))
    low, high = -H / 2 + 0.01, H / 2 - 0.13
    if z0 > low:
        b(paint).box((x1 - x0, 0.14, z0 - low), ((x0 + x1) / 2, 0.05, (z0 + low) / 2))
    if high > z1:
        b(paint).box((x1 - x0, 0.14, high - z1), ((x0 + x1) / 2, 0.05, (z1 + high) / 2))


def window(b, hole, boards=1, shutter=0):
    x0, x1, z0, z1 = hole
    cx, cz, w, h = (x0 + x1) / 2, (z0 + z1) / 2, x1 - x0, z1 - z0
    b("night").box((w, 0.03, h), (cx, 0.1, cz))
    for s in (-1, 1):
        b("trim").box((0.07, 0.1, h + 0.12), (cx + s * w / 2, -0.03, cz), bevel=0.01)
        b("trim").box((w + 0.13, 0.1, 0.07), (cx, -0.042, cz + s * h / 2), bevel=0.01)
    b("trim").box((0.04, 0.05, h), (cx, 0.05, cz))
    b("trim").box((w, 0.05, 0.04), (cx, 0.05, cz + h * 0.12))
    b("slab").box((w + 0.26, 0.2, 0.06), (cx, -0.08, z0 - 0.06), bevel=0.012)
    b("glass").prism([(cx - w / 2, z0), (cx - 0.03, z0), (cx - w * 0.2, cz - 0.05), (cx - w / 2, cz + 0.05)], 0.012, matrix((0, 0.07, 0)))
    for k in range(boards):
        b("wood").box((w + 0.3, 0.05, 0.13), (cx, -0.11 - 0.03 * k, cz + (k - 0.4) * 0.3), (0, RNG.uniform(-16, 16), 0), jitter=0.01)
    if shutter:
        b("shutter").box((0.24, 0.05, h + 0.06), (cx + shutter * (w / 2 + 0.17), -0.07, cz - 0.02), (0, shutter * 9, 0), bevel=0.01)


def scars(b, x, z):
    """Plaster gone, bricks showing."""
    b("brick").prism(blob(x, z, 0.24, 0.15, 11, 0.3), 0.02, matrix((0, -0.028, 0)))
    for k in range(5):
        b("brick2").box((0.15, 0.03, 0.055), (x - 0.12 + (k % 3) * 0.12 + 0.05 * (k // 3), -0.04, z + 0.05 - 0.075 * (k // 3)), jitter=0.006)


HOLE = (-0.36, 0.36, -0.36, 0.38)


@piece
def Bay_Window(b):
    shell(b, "plaster", HOLE)
    window(b, HOLE, 1, 1)
    scars(b, -0.56, -0.38)


@piece
def Bay_Boarded(b):
    shell(b, "plaster", HOLE)
    window(b, HOLE, 3)
    scars(b, 0.55, 0.36)


@piece
def Bay_Balcony(b):
    hole = (-0.34, 0.34, -0.62, 0.38)
    shell(b, "plaster", hole)
    window(b, hole, 1, -1)
    b("slab").box((1.36, 0.6, 0.1), (0, -0.32, -0.62), bevel=0.02)
    for k in range(9):
        if k not in (3, 6):
            b("iron").box((0.03, 0.03, 0.42), (-0.62 + k * 0.155, -0.58, -0.37), (0, RNG.uniform(-5, 5), 0))
    b("iron").box((1.34, 0.045, 0.045), (0, -0.58, -0.15), (0, 2.5, 0))
    for s in (-1, 1):
        b("iron").box((0.04, 0.54, 0.04), (s * 0.65, -0.32, -0.15))
    b("pot").tube(0.09, 0.12, 0.16, (0.45, -0.42, -0.57), sides=8)


@piece
def Bay_Door(b):
    hole = (-0.36, 0.36, -0.69, 0.4)
    shell(b, "plaster", hole)
    b("night").box((0.72, 0.03, 1.1), (0, 0.1, -0.15))
    b("door").box((0.62, 0.06, 1.0), (-0.03, 0.01, -0.2), (0, 0, -7), bevel=0.01)
    b("brass").rock(0.035, (0.2, -0.05, -0.2), 1.0)
    for s in (-1, 1):
        b("trim").box((0.1, 0.12, 1.12), (s * 0.4, -0.04, -0.14), bevel=0.012)
    b("trim").box((0.96, 0.2, 0.12), (0, -0.07, 0.44), bevel=0.02)
    b("wood").box((1.0, 0.05, 0.14), (0, -0.12, 0.02), (0, 24, 0))
    b("slab").box((0.96, 0.34, 0.09), (0, -0.16, -0.655), bevel=0.015)


def frame(b, broken):
    shell(b, "concrete", HOLE if not broken else (-0.42, 0.44, -0.44, 0.42))
    b("night").box((0.86, 0.03, 0.86), (0, 0.12, 0))
    lean = 7 if broken else 0
    for s in (-1, 1):
        if broken and s > 0:
            b("steel").box((0.17, 0.2, 0.62), (0.7, -0.06, -0.36), (0, 9, 0), bevel=0.015)
            b("steel").box((0.17, 0.2, 0.46), (0.68, -0.09, 0.36), (0, -14, 0), bevel=0.015)
        else:
            b("steel").box((0.17, 0.2, H - 0.02), (s * 0.7, -0.05, 0), (0, lean * 0.4, 0), bevel=0.015)
    b("steel").box((W - 0.01, 0.2, 0.17), (0, -0.065, 0.58), (0, lean * 0.4, 0), bevel=0.015)
    b("steel").box((W - 0.01, 0.2, 0.17), (0, -0.065, -0.6), bevel=0.015)
    if not broken:
        for turn in (-41, 41):
            b("steel").box((1.62, 0.07, 0.12), (0, -0.09 - (turn > 0) * 0.03, 0), (0, turn, 0), bevel=0.012)
        b("steel").tube(0.15, 0.15, 0.06, (0, -0.12, 0), (90, 0, 0), sides=10, chamfer=0.01)
    else:
        b("steel").box((0.95, 0.07, 0.12), (-0.28, -0.12, 0.2), (0, 52, 0), bevel=0.012)
        for k in range(5):
            b("concrete").rock(RNG.uniform(0.07, 0.15), (RNG.uniform(-0.5, 0.5), RNG.uniform(-0.12, 0.0), -0.48 + RNG.uniform(0, 0.1)))
        b("night").prism([(-0.62, 0.5), (-0.55, 0.52), (-0.44, 0.1), (-0.56, -0.12), (-0.46, -0.5), (-0.52, -0.5), (-0.63, -0.12), (-0.52, 0.1)], 0.02, matrix((0, -0.03, 0)))
    for x in (-0.7, 0.7):
        for z in (-0.6, 0.58):
            for dx in (-0.045, 0.045):
                b("brass").tube(0.026, 0.026, 0.04, (x + dx, -0.165, z), (90, 0, 0), sides=6)


@piece
def Frame(b):
    frame(b, False)


@piece
def FrameCracked(b):
    frame(b, True)


@piece
def Mural(b):
    # Hills, sun and a house that the town painted; lamps above it show that someone cares.
    shell(b, "white")
    for k in range(2):
        b("trim").box((W - 0.12, 0.06, 0.05), (0, -0.045, (-0.6, 0.5)[k]))
        b("trim").box((0.05, 0.06, 1.14), ((-0.74, 0.74)[k], -0.045, -0.05))
    b("sky").box((1.44, 0.02, 1.06), (0, -0.03, -0.05))
    b("lamp").tube(0.17, 0.17, 0.02, (0.36, -0.03, 0.24), (90, 0, 0), sides=16)
    b("hill").prism([(-0.72, -0.57), (0.72, -0.57), (0.72, -0.02), (0.44, 0.1), (0.1, -0.06), (-0.3, 0.12), (-0.72, -0.04)], 0.02, matrix((0, -0.045, 0)))
    b("hill2").prism([(-0.72, -0.57), (0.72, -0.57), (0.72, -0.3), (0.2, -0.16), (-0.3, -0.32), (-0.72, -0.22)], 0.02, matrix((0, -0.055, 0)))
    b("pot").prism([(-0.36, -0.34), (0.0, -0.34), (0.0, -0.08), (-0.18, 0.1), (-0.36, -0.08)], 0.02, matrix((0, -0.068, 0)))
    b("lamp").box((0.09, 0.02, 0.12), (-0.18, -0.085, -0.18))
    for s in (-0.4, 0.4):
        b("iron").box((0.03, 0.22, 0.03), (s, -0.1, 0.55))
        b("lamp").tube(0.075, 0.03, 0.09, (s, -0.2, 0.47), sides=8)
    for k in range(9):
        b(("flower", "leaf")[k % 2]).rock(0.085, (-0.64 + k * 0.16, -0.1, -0.6), 0.9)


def roof(b, gone):
    top = H / 2
    b("slab").box((W, D + 0.34, 0.12), (0, D / 2 - 0.06, top + 0.06))
    b("roofing").box((W, D - 0.1, 0.05), (0, D / 2, top + 0.14))
    n = 6
    for k in range(n):
        if k not in gone:
            b("plaster").box((W / n + 0.002, 0.16, 0.3 if k % 6 not in (2,) else 0.24), (-W / 2 + (k + 0.5) * W / n, -0.02, top + 0.25), jitter=0.012 if gone else 0)
            b("slab").box((W / n + 0.002, 0.24, 0.06), (-W / 2 + (k + 0.5) * W / n, -0.02, top + 0.42), jitter=0.01 if gone else 0)
    b("plaster").box((W, 0.14, 0.26), (0, D - 0.07, top + 0.25))


@piece
def Roof_Plain(b):
    roof(b, ())


@piece
def Roof_Broken(b):
    roof(b, (3, 4))
    for k in range(5):
        b("brick2").box((0.2, 0.12, 0.1), (RNG.uniform(-0.1, 0.5), RNG.uniform(0.1, 0.5), H / 2 + 0.21), (0, 0, RNG.uniform(0, 90)), jitter=0.01)


@piece
def Roof_Chimney(b):
    roof(b, (0,))
    b("brick").box((0.42, 0.42, 0.75), (0.2, 1.4, H / 2 + 0.5), jitter=0.02)
    b("slab").box((0.54, 0.54, 0.09), (0.2, 1.4, H / 2 + 0.91), jitter=0.01)
    b("iron").box((0.03, 0.03, 1.1), (-0.45, 0.9, H / 2 + 0.68), (0, 9, 0))
    for k in range(3):
        b("iron").box((0.5 - k * 0.12, 0.02, 0.02), (-0.5 + k * 0.03, 0.9, H / 2 + 0.8 + k * 0.17), (0, 9, 0))


def materials():
    def wall(name, base, second):
        return surface(name, base, second, 0.9, scale=1.1, bump=0.2, grime=0.55, wear=0xE6D8BE, wear_amount=0.5, variation=0.02)
    return {
        "plaster": wall("Plaster", 0xCDB48A, 0xB39A74), "white": wall("White", 0xEDE4D0, 0xDCD0B8),
        "concrete": wall("Concrete", 0x9FA2A2, 0x868A8B),
        "paper": surface("Wallpaper", 0xA88F78, 0x8C7562, 0.95, scale=2, bump=0, grime=0.4, variation=0.1),
        "planks": surface("Planks", 0x9A744E, 0x7C5B3C, 0.9, scale=3, bump=0.4, grime=0.4, variation=0.15),
        "slab": surface("Slab", 0xB9AF9D, 0x9C9282, 0.88, scale=2, bump=0.3, grime=0.45, wear=0xE0D7C6, variation=0.06),
        "roofing": surface("Roofing", 0x7A6F68, 0x655B55, 0.95, scale=2, bump=0.3, grime=0.3, variation=0.05),
        "trim": surface("Trim", 0xE4D8BE, 0xC9BB9E, 0.6, scale=2, bump=0.05, grime=0.4, wear=0x8A6B4B, wear_amount=0.7, variation=0.05),
        "night": surface("Night", 0x2B3236, 0x20262A, 0.6, scale=1, bump=0, grime=0, variation=0.05),
        "glass": surface("Glass", 0x8FBFCB, 0x76A9B7, 0.2, scale=1, bump=0, grime=0, variation=0.1),
        "wood": surface("Wood", 0xB07E4C, 0x8D6038, 0.85, scale=3, bump=0.4, grime=0.3, variation=0.2),
        "shutter": surface("Shutter", 0x5E8278, 0x4C6C64, 0.7, scale=3, bump=0.1, grime=0.4, wear=0xB7A98C, wear_amount=0.8, variation=0.05),
        "door": surface("Door", 0x9A4A36, 0x7E3B2B, 0.6, scale=2, bump=0.1, grime=0.3, wear=0xC98F6B, variation=0.05),
        "brick": surface("Brick", 0xA9603F, 0x8A4A31, 0.9, scale=5, bump=0.4, grime=0.3, variation=0.1),
        "brick2": surface("BrickLight", 0xC0714C, 0x9F5638, 0.9, scale=5, bump=0.3, grime=0.2, variation=0.25),
        "iron": surface("Iron", 0x4A4F52, 0x383D40, 0.55, scale=4, bump=0.1, grime=0.3, variation=0.06),
        "steel": surface("SteelBeam", 0x4F6E8A, 0x3F5B75, 0.5, scale=3, bump=0.1, grime=0.25, wear=0xB4C6D4, wear_amount=0.9, variation=0.04),
        "brass": surface("Brass", 0xE0AC48, 0xC2902F, 0.4, scale=3, bump=0, grime=0.1, variation=0.05),
        "sky": surface("Sky", 0x8CCBE0, 0x79BAD3, 0.85, scale=1, bump=0, grime=0.08, variation=0),
        "hill": surface("Hill", 0x8CBF62, 0x79AC52, 0.85, scale=2, bump=0, grime=0.05, variation=0),
        "hill2": surface("HillNear", 0x5E9B4C, 0x508A41, 0.85, scale=2, bump=0, grime=0.05, variation=0),
        "pot": surface("Terracotta", 0xD8703F, 0xC05E32, 0.8, scale=2, bump=0, grime=0.1, variation=0.04),
        "lamp": surface("Lamp", 0xFFE08A, 0xFFD062, 0.4, scale=2, bump=0, grime=0, variation=0),
        "flower": surface("Flowers", 0xF05F7E, 0xFFB03B, 0.7, scale=9, bump=0, grime=0, variation=0.3),
        "leaf": surface("Leaves", 0x74B043, 0x4C8E3B, 0.7, scale=1.5, bump=0, grime=0, variation=0.3),
    }


if __name__ == "__main__":
    import debris
    debris.COLUMNS, debris.SPACING = 5, 3.6
    kit.GAME = True
    produce("Blocks", MAKERS, materials, standing=True, view=17)
