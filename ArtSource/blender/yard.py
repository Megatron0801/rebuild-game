"""Wrecks for the sliding yard, cells of the truck's load and the truck bed.

    python yard.py OUTPUT_FOLDER [texture size] [samples]

Yard pieces: a cell is 1 x 1 m; a piece lies along x, its length in its name, its origin in its middle
on the ground. The truck's nose points to +x, the gate. Load cells are 1 x 1 x 0.8 m with the origin
in the middle of the bottom; the game puts one on every cell of an item and Load_Join between two cells.
"""
import math

import bpy  # noqa: F401  (must load before bmesh, which kit needs)

import kit
from debris import produce
from kit import RNG, matrix, surface

MAKERS = []


def piece(function):
    MAKERS.append(function)
    return function


def wheels(b, xs, y, r=0.17, flat=False, base=None):
    m = base or matrix()
    for x in xs:
        for s in (-1, 1):
            b("rubber").tube(r, r, 0.14, m=m @ matrix((x, s * y + 0.07, r * (0.85 if flat else 1)), (90, 0, 0)), sides=14, chamfer=0.02)
            b("chrome").tube(r * 0.55, r * 0.55, 0.16, m=m @ matrix((x, s * y + 0.08, r * (0.85 if flat else 1)), (90, 0, 0)), sides=10, chamfer=0.012)


@piece
def Truck_2(b):
    b("green", 0.05).prism([(0.12, 0.2), (0.9, 0.2), (0.9, 0.5), (0.78, 0.56), (0.62, 0.92), (0.12, 0.92)], 0.74, matrix())
    b("glass").prism([(0.7, 0.58), (0.79, 0.58), (0.65, 0.88), (0.56, 0.88)], 0.62, matrix((0.015, 0, 0)))
    for s in (-1, 1):
        b("glass").box((0.3, 0.02, 0.24), (0.4, s * 0.375, 0.72), bevel=0.01)
        b("lamp").tube(0.06, 0.06, 0.03, (0.89, s * 0.25, 0.4), (0, 90, 0), sides=12)
    b("iron").box((0.06, 0.74, 0.1), (0.92, 0, 0.24), bevel=0.02)
    b("iron").box((1.7, 0.4, 0.08), (0, 0, 0.22), bevel=0.015)
    b("wood").box((1.02, 0.78, 0.06), (-0.41, 0, 0.36), bevel=0.01)
    for s in (-1, 1):
        for z in (0.46, 0.57):
            b("wood").box((1.02, 0.03, 0.09), (-0.41, s * 0.38, z), jitter=0.004)
    for z in (0.46, 0.57):
        b("wood").box((0.03, 0.76, 0.09), (-0.91, 0, z), jitter=0.004)
    b("orange").box((0.36, 0.3, 0.2), (-0.6, 0.12, 0.49), bevel=0.02)
    b("canvas").tube(0.1, 0.1, 0.6, (-0.2, 0.3, 0.49), (90, 0, 0), sides=10, chamfer=0.015)
    wheels(b, (-0.55, 0.55), 0.34)


def car(b, paint, flat=True):
    b(paint, 0.05).prism([(-0.9, 0.18), (0.9, 0.18), (0.92, 0.42), (0.52, 0.5), (0.24, 0.76), (-0.4, 0.76), (-0.62, 0.5), (-0.92, 0.46)], 0.76, matrix())
    for s in (-1, 1):
        b("dark").prism([(-0.5, 0.52), (-0.35, 0.7), (-0.1, 0.7), (-0.1, 0.52)], 0.02, matrix((0, s * 0.385, 0)))
        b("dark").prism([(-0.05, 0.52), (-0.05, 0.7), (0.2, 0.7), (0.4, 0.52)], 0.02, matrix((0, s * 0.385, 0)))
        b("chrome").tube(0.055, 0.055, 0.03, (0.9, s * 0.26, 0.33), (0, 90, 0), sides=10)
        b("rust").box((RNG.uniform(0.2, 0.4), 0.015, 0.1), (RNG.uniform(-0.5, 0.4), s * 0.386, 0.29), bevel=0.004)
    b("dark").box((0.27, 0.6, 0.02), (0.4, 0, 0.635), (0, 43, 0))
    b("dark").box((0.24, 0.6, 0.02), (-0.53, 0, 0.635), (0, -49, 0))
    b("chrome").box((0.05, 0.72, 0.08), (0.93, 0, 0.22), (4, 0, 0), bevel=0.015)
    b("chrome").box((0.05, 0.72, 0.08), (-0.93, 0, 0.24), bevel=0.015)
    wheels(b, (-0.56, 0.56), 0.35, flat=flat)


@piece
def CarRed_2(b):
    car(b, "red")


@piece
def CarBlue_2(b):
    car(b, "blue")
    b("wood").box((0.7, 0.1, 0.05), (-0.1, 0.1, 0.79), (0, 0, 24))


@piece
def Dumpster_2(b):
    b("teal", 0.03).prism([(-0.86, 0.12), (0.86, 0.12), (0.94, 0.66), (-0.94, 0.66)], 0.8, matrix())
    b("iron").box((1.94, 0.88, 0.06), (0, 0, 0.67), bevel=0.015)
    b("dark").box((1.76, 0.7, 0.04), (0, 0, 0.69))
    for k in range(5):
        b("teal").box((0.06, 0.86, 0.46), (-0.7 + k * 0.35, 0, 0.38), bevel=0.01)
    for k in range(9):
        b(("wood", "canvas", "brick")[k % 3]).box((0.34, 0.22, 0.14), (RNG.uniform(-0.65, 0.65), RNG.uniform(-0.2, 0.2), 0.74), (RNG.uniform(-25, 25), RNG.uniform(-25, 25), RNG.uniform(0, 180)), jitter=0.01)
    wheels(b, (-0.7, 0.7), 0.3, 0.08)


@piece
def Cart_2(b):
    b("wood").box((1.66, 0.74, 0.07), (0, 0, 0.4), bevel=0.012)
    for s in (-1, 1):
        b("wood").box((1.66, 0.04, 0.2), (0, s * 0.36, 0.52), jitter=0.006)
        b("wood").box((0.04, 0.72, 0.2), (s * 0.82, 0, 0.52), jitter=0.006)
        for x in (-0.76, 0.76):
            b("wood").box((0.05, 0.05, 0.62), (x, s * 0.34, 0.76), bevel=0.008)
    for k in range(4):
        b(("red", "cream")[k % 2]).box((0.43, 0.9, 0.035), (-0.645 + k * 0.43, 0, 1.08), bevel=0.008)
    for x in range(5):
        for y in range(2):
            b("melon").rock(0.14, (-0.6 + x * 0.3, -0.17 + y * 0.34, 0.55), 0.9)
    wheels(b, (-0.5, 0.5), 0.36, 0.19)


@piece
def Bus_3(b):
    b("yellow", 0.06).prism([(-1.4, 0.2), (1.4, 0.2), (1.42, 0.62), (1.14, 0.66), (1.06, 1.06), (-1.4, 1.06)], 0.82, matrix())
    for s in (-1, 1):
        for k in range(6):
            b("dark").box((0.3, 0.02, 0.24), (-1.18 + k * 0.38, s * 0.415, 0.83), bevel=0.01)
        b("iron").box((2.7, 0.02, 0.05), (-0.04, s * 0.416, 0.6))
        b("iron").box((2.5, 0.02, 0.03), (-0.14, s * 0.416, 0.38))
        b("lamp").tube(0.06, 0.06, 0.03, (1.4, s * 0.28, 0.44), (0, 90, 0), sides=10)
    b("dark").box((0.03, 0.66, 0.32), (1.115, 0, 0.84), (0, -11, 0), bevel=0.01)
    b("iron").box((0.06, 0.8, 0.09), (1.42, 0, 0.25), bevel=0.015)
    b("cream").box((0.6, 0.6, 0.05), (-0.5, 0, 1.08), bevel=0.02)
    b("rust").box((0.5, 0.45, 0.012), (0.4, 0.08, 1.066))
    wheels(b, (-0.9, 0.95), 0.37, 0.19, True)


@piece
def Container_3(b):
    b("rustred").box((2.84, 0.8, 0.8), (0, 0, 0.46), bevel=0.02)
    for k in range(14):
        for s in (-1, 1):
            b("rustred").box((0.09, 0.05, 0.66), (-1.3 + k * 0.2, s * 0.41, 0.46), bevel=0.01)
        b("rustred").box((0.09, 0.76, 0.03), (-1.3 + k * 0.2, 0, 0.87))
    for x in (-1.41, 1.41):
        for s in (-1, 1):
            b("iron").box((0.08, 0.09, 0.86), (x, s * 0.4, 0.46), bevel=0.012)
    for z in (0.06, 0.88):
        for s in (-1, 1):
            b("iron").box((2.84, 0.07, 0.06), (0, s * 0.4, z), bevel=0.01)
    b("cream").box((0.62, 0.02, 0.24), (0.5, -0.445, 0.55), bevel=0.006)


@piece
def Beams_3(b):
    for x in (-0.95, 0.95):
        b("wood").box((0.14, 0.8, 0.14), (x, 0, 0.07), bevel=0.012)
    for z, count in ((0.24, 4), (0.44, 3), (0.64, 2)):
        for k in range(count):
            y = (k - (count - 1) / 2) * 0.2
            b("steel").box((2.8 - RNG.uniform(0, 0.12), 0.17, 0.04), (0, y, z - 0.08), bevel=0.006)
            b("steel").box((2.78, 0.04, 0.12), (0, y, z), bevel=0.004)
            b("steel").box((2.8 - RNG.uniform(0, 0.12), 0.17, 0.04), (0, y, z + 0.08), bevel=0.006)
    for x in (-0.7, 0.7):
        b("canvas").box((0.07, 0.86, 0.03), (x, 0, 0.755), bevel=0.006)
        for s in (-1, 1):
            b("canvas").box((0.07, 0.03, 0.74), (x, s * 0.36, 0.42), (s * 13, 0, 0))


@piece
def Castle_3(b):
    # The theatre's cardboard castle on a trolley.
    b("wood").box((2.8, 0.76, 0.08), (0, 0, 0.24), bevel=0.012)
    b("cream").box((2.5, 0.1, 0.6), (0, -0.05, 0.56), bevel=0.01)
    for x in (-1.15, 0, 1.15):
        b("cream").tube(0.24, 0.24, 0.86, (x, 0, 0.27), sides=14, chamfer=0.015)
        b("red").tube(0.3, 0.02, 0.32, (x, 0, 1.12), sides=14)
        b("dark").box((0.1, 0.03, 0.18), (x, -0.235, 0.82), bevel=0.01)
    for k in range(8):
        b("cream").box((0.16, 0.1, 0.11), (-0.92 + k * 0.263, -0.05, 0.9), bevel=0.008)
    b("wood").box((0.26, 0.03, 0.36), (0.55, -0.11, 0.46), bevel=0.01)
    wheels(b, (-1.1, 1.1), 0.3, 0.1)


@piece
def Yard_Wall(b):
    for row in range(4):
        for k in range(3):
            b("brick").box((0.32, 0.92 if k == 1 else 0.86, 0.2), (-0.32 + k * 0.32, 0, 0.1 + row * 0.205), jitter=0.02)
    b("concrete").box((0.98, 0.96, 0.08), (0, 0, 0.86), jitter=0.02, bevel=0.02)


@piece
def Yard_Gate(b):
    # Stands at the right end of the truck's row: posts and a chevron arrow outside the gate.
    for s in (-1, 1):
        b("concrete").box((0.22, 0.22, 1.2), (0, s * 0.62, 0.6), bevel=0.03)
        b("lamp").rock(0.13, (0, s * 0.62, 1.3), 1.0)
    for k in range(3):
        for s in (-1, 1):
            b("yellow").box((0.42, 0.12, 0.025), (0.42 + k * 0.32, s * 0.135, 0.015), (0, 0, s * -40), bevel=0.004)


# The truck's load -----------------------------------------------------------

@piece
def Load_Crate(b):
    b("wood").box((0.9, 0.9, 0.66), (0, 0, 0.37), bevel=0.012)
    for s in (-1, 1):
        for z in (0.1, 0.64):
            b("woodlight").box((0.96, 0.05, 0.13), (0, s * 0.455, z), bevel=0.01)
            b("woodlight").box((0.05, 0.96, 0.13), (s * 0.455, 0, z), bevel=0.01)
        b("woodlight").box((0.96, 0.13, 0.05), (0, s * 0.41, 0.715), bevel=0.01)
        b("woodlight").box((0.13, 0.7, 0.05), (s * 0.41, 0, 0.715), bevel=0.01)


@piece
def Load_Chest(b):
    b("red", 0.03).prism([(-0.46, 0.04), (0.46, 0.04), (0.46, 0.66), (-0.46, 0.66)], 0.92, matrix())
    b("iron").box((0.96, 0.96, 0.05), (0, 0, 0.5), bevel=0.01)
    b("chrome").box((0.3, 0.05, 0.05), (0, 0, 0.72), bevel=0.012)
    for s in (-1, 1):
        b("chrome").box((0.05, 0.05, 0.08), (s * 0.13, 0, 0.68))


@piece
def Load_Cushion(b):
    b("teal", 0.09).box((0.94, 0.94, 0.42), (0, 0, 0.25), bevel=0)
    b("cream", 0.08).box((0.8, 0.8, 0.24), (0, 0, 0.55), bevel=0)
    b("teal").rock(0.05, (0, 0, 0.68), 0.6)


@piece
def Load_Books(b):
    for k, paint in enumerate(("blue", "yellow", "red", "green")):
        for row in range(2):
            b(paint).box((0.2, 0.42, 0.56 + 0.05 * ((k + row) % 3)), (-0.33 + k * 0.22, -0.225 + row * 0.45, 0.34), bevel=0.012, jitter=0.006)
            b("cream").box((0.16, 0.4, 0.03), (-0.33 + k * 0.22, -0.225 + row * 0.45, 0.63 + 0.05 * ((k + row) % 3)))
    b("woodlight").box((0.96, 0.96, 0.06), (0, 0, 0.04), bevel=0.01)


@piece
def Load_Melons(b):
    b("wood").box((0.94, 0.94, 0.4), (0, 0, 0.22), bevel=0.012)
    b("dark").box((0.84, 0.84, 0.02), (0, 0, 0.425))
    for x in (-0.24, 0.24):
        for y in (-0.24, 0.24):
            b("melon").rock(0.24, (x, y, 0.5), 0.9)


@piece
def Load_Reel(b):
    b("iron").box((0.94, 0.94, 0.05), (0, 0, 0.03), bevel=0.01)
    for z in (0.09, 0.62):
        b("woodlight").tube(0.45, 0.45, 0.08, (0, 0, z), sides=18, chamfer=0.012)
    b("orange").tube(0.35, 0.35, 0.46, (0, 0, 0.16), sides=18)
    for k in range(5):
        b("copper").tube(0.365, 0.365, 0.05, (0, 0, 0.19 + k * 0.085), sides=18, chamfer=0.015)
    b("iron").tube(0.09, 0.09, 0.06, (0, 0, 0.69), sides=10)


@piece
def Load_Join(b):
    # Strap between two neighbouring cells of one item, centred on their shared edge, along x.
    b("canvas").box((0.34, 0.2, 0.05), (0, 0, 0.75), bevel=0.012)
    b("chrome").box((0.1, 0.24, 0.07), (0, 0, 0.76), bevel=0.012)


@piece
def Bed_Cell(b):
    for k in range(4):
        b("wood").box((0.235, 0.98, 0.08), (-0.369 + k * 0.246, 0, -0.04), jitter=0.004, bevel=0.01)
    for x in (-0.37, 0.37):
        for y in (-0.42, 0.42):
            b("iron").tube(0.025, 0.025, 0.015, (x, y, 0.0), sides=6)


@piece
def Bed_Side(b):
    # One cell long, on the bed's edge, along x.
    b("green").box((1.0, 0.09, 0.3), (0, 0, 0.09), bevel=0.02)
    b("iron").box((0.08, 0.13, 0.36), (0, 0, 0.1), bevel=0.015)


@piece
def Bed_Corner(b):
    b("iron").box((0.15, 0.15, 0.42), (0, 0, 0.12), bevel=0.025)


def materials():
    def paint(name, base, second, amount=0.8, rust=0x8A5136):
        return surface(name, base, second, 0.5, scale=2.4, bump=0.1, grime=0.35, wear=rust, wear_amount=amount, variation=0.03)

    def plain(name, base, second, rough=0.7, variation=0.05):
        return surface(name, base, second, rough, scale=3, bump=0.05, grime=0.15, variation=variation)
    return {
        "green": paint("Green", 0x3F8579, 0x34716A, 0.4), "red": paint("Red", 0xC94F3D, 0xAD4234), "blue": paint("Blue", 0x4C83AE, 0x3F6F96),
        "yellow": paint("Yellow", 0xF0B73A, 0xDBA230, 0.6), "teal": paint("Teal", 0x4E9C90, 0x41877D), "orange": paint("Orange", 0xE8973A, 0xD5822C, 0.4),
        "rustred": paint("RustRed", 0xA6573D, 0x8D4833, 1.0, 0x5F3A2C), "cream": paint("Cream", 0xF3E6C8, 0xE3D3B0, 0.3),
        "steel": plain("Steel", 0x6F8CA3, 0x5C778D, 0.5), "chrome": plain("Chrome", 0xC4CCD0, 0xA9B3B8, 0.35), "iron": plain("Iron", 0x4B555C, 0x3B444A, 0.5),
        "rubber": plain("Rubber", 0x34363A, 0x2A2C30, 0.9), "glass": plain("Glass", 0x9FD0DC, 0x86BDCB, 0.2), "dark": plain("Dark", 0x2D3539, 0x23292D, 0.6),
        "lamp": plain("Lamp", 0xFFE9A8, 0xFFD36B, 0.3, 0), "rust": plain("Rust", 0x8A5136, 0x6E3F2B, 0.9, 0.1), "canvas": plain("Canvas", 0xD0BC92, 0xB8A57C, 0.95),
        "copper": plain("Copper", 0xD18A55, 0xB87443, 0.4), "melon": surface("Melon", 0x4F9A4A, 0x2F6E38, 0.6, scale=8, bump=0, grime=0, variation=0.15),
        "wood": surface("Wood", 0xA9764A, 0x875B36, 0.8, scale=3, bump=0.4, grime=0.3, wear=0xDDB98A, wear_amount=0.7, variation=0.15),
        "woodlight": surface("WoodLight", 0xD6A565, 0xBD8C4F, 0.8, scale=3, bump=0.3, grime=0.2, wear=0xF0D2A0, wear_amount=0.6, variation=0.12),
        "brick": surface("Brick", 0xA9603F, 0x8A4A31, 0.9, scale=5, bump=0.4, grime=0.3, variation=0.25),
        "concrete": surface("Concrete", 0xA9A59C, 0x8F8B83, 0.92, scale=2, bump=0.4, grime=0.4, variation=0.05),
    }


if __name__ == "__main__":
    import debris
    debris.COLUMNS, debris.SPACING = 6, 3.2
    kit.GAME = False
    produce("Yard", MAKERS, materials, standing=True, view=19)
