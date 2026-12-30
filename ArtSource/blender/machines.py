"""Crane, truck, demolition blocks and the water and power tiles of the network puzzle.

    python machines.py OUTPUT_FOLDER [texture size] [samples]

Truck, Crane and the tiles face -y. Tiles are 1 x 1 m and lie on z 0; an unturned tile opens towards
+y (up), then +x (right), -y (down), -x (left), the order of Rebuild.Core.Sides.
"""
import math

import bpy  # noqa: F401  (must load before bmesh, which kit needs)

import kit
from debris import produce
from kit import RNG, matrix, surface

MAKERS = []
UP, RIGHT, DOWN, LEFT = (0, 1), (1, 0), (0, -1), (-1, 0)


def piece(function):
    MAKERS.append(function)
    return function


def wheel(b, x, y, r, w=0.3):
    b("rubber").tube(r, r, w, (x - w / 2, y, r), (0, 90, 0), sides=18, chamfer=0.04)
    b("cream").tube(r * 0.55, r * 0.55, w + 0.04, (x - w / 2 - 0.02, y, r), (0, 90, 0), sides=12, chamfer=0.02)
    b("iron").tube(r * 0.2, r * 0.2, w + 0.1, (x - w / 2 - 0.05, y, r), (0, 90, 0), sides=8)


@piece
def Truck_Body(b):
    # Cab at the front (-y), flat bed behind.
    b("green", 0.12).prism([(-2.25, 0.62), (-0.75, 0.62), (-0.75, 2.15), (-1.55, 2.15), (-1.8, 1.42), (-2.25, 1.32)], 1.9, matrix(rot=(0, 0, 90)))
    b("dark").box((1.55, 0.05, 0.56), (0, -1.71, 1.79), (-19, 0, 0), bevel=0.02)
    for x in (-0.96, 0.96):
        b("dark").box((0.04, 0.62, 0.5), (x, -1.15, 1.78), bevel=0.015)
        b("cream").box((0.06, 0.16, 0.06), (x * 1.005, -0.98, 1.36), bevel=0.01)
        b("iron").box((0.12, 0.06, 0.24), (x * 1.06, -1.62, 1.7), bevel=0.02)
    b("iron").box((2.0, 0.2, 0.22), (0, -2.32, 0.6), bevel=0.05)
    b("cream").box((0.9, 0.06, 0.3), (0, -2.27, 0.98), bevel=0.02)
    for k in range(4):
        b("dark").box((0.8, 0.07, 0.035), (0, -2.285, 0.88 + k * 0.066))
    for x in (-0.68, 0.68):
        b("brass").tube(0.17, 0.17, 0.07, (x, -2.22, 1.0), (90, 0, 0), sides=14, chamfer=0.015)
        b("lamp").tube(0.12, 0.12, 0.03, (x, -2.285, 1.0), (90, 0, 0), sides=14)
    b("iron").box((0.9, 4.6, 0.16), (0, 0.1, 0.58), bevel=0.03)
    b("wood").box((2.0, 2.9, 0.12), (0, 0.95, 0.86), bevel=0.02)
    for x in (-0.98, 0.98):
        for z in (1.04, 1.27):
            b("wood").box((0.06, 2.9, 0.19), (x, 0.95, z), jitter=0.006)
        for y in (-0.4, 0.95, 2.3):
            b("iron").box((0.09, 0.09, 0.62), (x * 1.02, y, 1.12), bevel=0.012)
    for z in (1.04, 1.27):
        b("wood").box((1.96, 0.06, 0.19), (0, 2.38, z), jitter=0.006)
    # The crew's load: ladder, crates, tool chest, rolled tarp.
    b("orange").box((0.8, 0.5, 0.45), (-0.45, 0.2, 1.15), bevel=0.04)
    b("wood").box((0.62, 0.62, 0.55), (0.5, 0.25, 1.2), bevel=0.03)
    b("canvas").tube(0.22, 0.22, 1.7, (-0.85, 1.35, 1.14), (0, 90, 0), sides=12, chamfer=0.03)
    for x in (-0.25, 0.15):
        b("brass").box((0.06, 3.1, 0.07), (x + 0.5, 0.95, 1.55), (4, 0, 0), bevel=0.01)
    for k in range(9):
        b("brass").box((0.4, 0.05, 0.04), (0.45, -0.4 + k * 0.34, 1.45 + k * 0.024))


@piece
def Truck_WheelsFront(b):
    for x in (-0.86, 0.86):
        wheel(b, x, -1.5, 0.42)


@piece
def Truck_WheelsBack(b):
    for x in (-0.86, 0.86):
        wheel(b, x, 1.55, 0.42)


@piece
def Crane_Base(b):
    for side in (-1, 1):
        n, straight, r = 6, 1.15, 0.38
        points = [(straight * (1 if i < n else -1) + r * math.cos(a), r + r * math.sin(a)) for i, a in
                  [(k, -math.pi / 2 + math.pi * k / (n - 1)) for k in range(n)] + [(n + k, math.pi / 2 + math.pi * k / (n - 1)) for k in range(n)]]
        b("rubber", 0.03).prism(points, 0.5, matrix((side * 1.05, 0, 0), (0, 0, 90)))
        for k in range(14):
            b("dark").box((0.54, 0.09, 0.05), (side * 1.05, -1.15 + k * 0.177, 0.77))
        for y in (-1.1, -0.37, 0.37, 1.1):
            b("iron").tube(0.24, 0.24, 0.54, (side * 1.05 - 0.27, y, 0.38), (0, 90, 0), sides=12, chamfer=0.02)
    b("iron").box((1.7, 2.0, 0.34), (0, 0, 0.62), bevel=0.05)
    b("iron").tube(0.72, 0.72, 0.2, (0, 0, 0.78), sides=18, chamfer=0.03)


@piece
def Crane_Cab(b):
    b("orange", 0.09).prism([(-1.0, 1.0), (1.5, 1.0), (1.5, 1.95), (0.3, 1.95), (0.1, 2.05), (-1.0, 2.05)], 1.9, matrix(rot=(0, 0, 90)))
    b("orange", 0.08).prism([(-1.25, 1.02), (-0.1, 1.02), (-0.1, 2.75), (-1.0, 2.75), (-1.25, 1.95)], 0.9, matrix((-0.62, 0, 0), (0, 0, 90)))
    b("dark").box((0.74, 0.04, 0.78), (-0.62, -1.14, 2.32), (-17, 0, 0), bevel=0.02)
    b("dark").box((0.04, 0.72, 0.62), (-1.08, -0.55, 2.28), bevel=0.02)
    b("iron").box((1.8, 0.5, 0.8), (0, 1.62, 1.5), bevel=0.08)
    for k in range(5):
        b("dark").box((0.05, 0.9, 0.05), (0.97, 0.55, 1.2 + k * 0.13))
    b("brass").tube(0.07, 0.07, 0.75, (0.6, 0.9, 1.9), sides=8)
    b("cream").box((1.94, 0.5, 0.12), (0, 0.7, 1.55), bevel=0.02)


def lattice(b, length, wide0, wide1, m):
    """A lattice boom along local z."""
    n = 9
    for sx in (-1, 1):
        for sy in (-1, 1):
            lean = math.degrees(math.atan2((wide0 - wide1) / 2, length))
            mid = (wide0 + wide1) / 4
            b("orange").box((0.09, 0.09, length), m=m @ matrix((sx * mid, sy * mid, length / 2), (sy * lean, -sx * lean, 0)), bevel=0.012)
    for k in range(n):
        z = (k + 0.5) * length / n
        w = wide0 + (wide1 - wide0) * z / length
        turn = 38 if k % 2 else -38
        for s in (-1, 1):
            b("orange").box((w * 1.15, 0.05, 0.05), m=m @ matrix((0, s * w / 2, z), (0, turn, 0)))
            b("orange").box((0.05, w * 1.15, 0.05), m=m @ matrix((s * w / 2, 0, z), (turn, 0, 0)))


@piece
def Crane_Boom(b):
    # Foot at the pivot (0.3, -0.7, 1.6), upright; Unity leans it.
    m = matrix((0.3, -0.7, 1.6))
    lattice(b, 8.6, 0.72, 0.4, m)
    b("iron").tube(0.3, 0.3, 0.2, m=m @ matrix((-0.1, 0, 8.65), (0, 90, 0)), sides=14, chamfer=0.03)
    b("iron").tube(0.14, 0.14, 0.9, m=m @ matrix((-0.45, 0, 0), (0, 90, 0)), sides=10)


@piece
def Crane_Ball(b):
    b("iron").lathe([(0.02, 0.0)] + [(0.52 * math.sin(math.pi * k / 8), 0.52 - 0.52 * math.cos(math.pi * k / 8)) for k in range(1, 8)] + [(0.02, 1.04)], (0, -3, 0), sides=16, var=0.5)
    b("iron").tube(0.12, 0.08, 0.26, (0, -3, 0.98), sides=10)
    b("brass").tube(0.13, 0.13, 0.05, (-0.025, -3, 1.3), (0, 90, 0), sides=12)


# Demolition blocks: 1.6 wide, 1.4 high, 1.2 deep, a storey piece of a tired building ------------

def block(b, paint, window):
    b(paint).box((1.58, 1.18, 1.38), bevel=0.05, jitter=0.02, var=0.5)
    b("stone").box((1.62, 1.24, 0.14), (0, 0, -0.62), bevel=0.02)
    if window:
        b("trim").box((0.82, 0.08, 0.92), (0, -0.6, 0.06), bevel=0.015)
        b("dark").box((0.66, 0.06, 0.76), (0, -0.63, 0.06), bevel=0.01)
        b("wood").box((0.98, 0.05, 0.16), (0, -0.69, RNG.uniform(-0.1, 0.2)), (0, RNG.uniform(-22, 22), 0))
    for k in range(3):
        b("brick").box((0.36, 0.05, 0.14), (0.5 - 0.1 * k, -0.6, 0.5 - k * 0.16), jitter=0.012)


@piece
def Block_WeakA(b):
    block(b, "plaster", True)


@piece
def Block_WeakB(b):
    block(b, "plaster2", False)
    b("dark").prism([(-0.5, 0.3), (-0.42, 0.34), (-0.1, 0.0), (0.05, -0.38), (-0.02, -0.4), (-0.2, -0.04)], 0.03, matrix((0, -0.59, 0)))


@piece
def Block_Strong(b):
    # Reads as strong without colour: iron frame and bolts.
    b("concrete").box((1.58, 1.18, 1.38), bevel=0.06, jitter=0.01, var=0.5)
    for x in (-0.68, 0.68):
        b("iron").box((0.18, 1.26, 1.42), (x, 0, 0), bevel=0.025)
    b("iron").box((1.6, 1.24, 0.18), (0, 0, 0.6), bevel=0.025)
    b("iron").box((1.75, 0.08, 0.15), (0, -0.62, 0), (0, 40, 0), bevel=0.02)
    for x in (-0.68, 0.68):
        for z in (-0.45, 0.6):
            b("brass").tube(0.05, 0.05, 0.05, (x, -0.62, z), (90, 0, 0), sides=6)


@piece
def Block_StrongCracked(b):
    b("concrete").box((1.52, 1.12, 1.34), (0.03, 0, -0.02), (0, 4, 0), bevel=0.06, jitter=0.05, var=0.3)
    b("iron").box((0.18, 1.26, 1.4), (-0.7, 0, 0), (0, -9, 0), bevel=0.025)
    b("iron").box((0.18, 1.26, 0.8), (0.72, 0, -0.32), (0, 12, 0), bevel=0.025)
    b("dark").prism([(-0.5, 0.62), (-0.36, 0.62), (-0.02, 0.1), (0.3, -0.1), (0.46, -0.62), (0.34, -0.62), (0.14, -0.16), (-0.14, 0.02)], 0.05, matrix((0, -0.56, 0)))
    b("dark").prism([(0.0, 0.06), (0.08, 0.1), (0.52, 0.5), (0.48, 0.54)], 0.05, matrix((0, -0.56, 0)))


@piece
def Block_Protected(b):
    # A painted wall that the town wants to keep, with a wreath of flowers.
    b("cream").box((1.58, 1.18, 1.38), bevel=0.05, var=0.5)
    b("sky").box((1.3, 0.05, 1.08), (0, -0.6, 0.02), bevel=0.01)
    b("sage").prism([(-0.65, -0.52), (0.65, -0.52), (0.65, -0.1), (0.25, 0.08), (-0.2, -0.12), (-0.65, 0.05)], 0.04, matrix((0, -0.625, 0.02)))
    b("lamp").tube(0.18, 0.18, 0.05, (0.3, -0.61, 0.33), (90, 0, 0), sides=14)
    b("orange").prism([(-0.4, -0.36), (-0.02, -0.36), (-0.02, -0.04), (-0.21, 0.14), (-0.4, -0.04)], 0.05, matrix((0, -0.65, 0.0)))
    for k in range(20):
        a = 2 * math.pi * k / 20
        x, z = 0.72 * math.cos(a), 0.62 * math.sin(a) + 0.02
        b("flower" if k % 3 == 0 else "leaf").rock(0.1, (x, -0.64, z))


# Network tiles --------------------------------------------------------------

def tile_base(b):
    b("board").box((0.98, 0.98, 0.1), (0, 0, 0.05), bevel=0.03, var=0.5)
    for x in (-0.42, 0.42):
        for y in (-0.42, 0.42):
            b("brass").tube(0.03, 0.03, 0.02, (x, y, 0.1), sides=6)


def pipe_tile(b, sides):
    tile_base(b)
    for sx, sy in sides:
        b("pipe").tube(0.13, 0.13, 0.47, (0, 0, 0.24), (0 if sx else -90 * sy, 90 * sx, 0), sides=12)
        b("iron").box((0.12 if sx else 0.34, 0.34 if sx else 0.12, 0.34), (sx * 0.43, sy * 0.43, 0.24), bevel=0.03)
    b("pipe").lathe([(0.02, 0.06), (0.17, 0.12), (0.19, 0.24), (0.17, 0.36), (0.02, 0.42)], sides=12)
    b("brass").tube(0.07, 0.07, 0.05, (0, 0, 0.41), sides=6)


def cable_tile(b, sides):
    tile_base(b)
    for sx, sy in sides:
        for off in (-0.07, 0.07):
            b("rubber").tube(0.05, 0.05, 0.47, (off * abs(sy), off * abs(sx), 0.17), (0 if sx else -90 * sy, 90 * sx, 0), sides=8)
        b("brass").box((0.09 if sx else 0.3, 0.3 if sx else 0.09, 0.2), (sx * 0.44, sy * 0.44, 0.17), bevel=0.02)
    b("cream").tube(0.2, 0.17, 0.2, (0, 0, 0.1), sides=12, chamfer=0.02)
    b("orange").prism([(0.02, 0.13), (-0.09, -0.02), (-0.01, -0.02), (-0.03, -0.13), (0.09, 0.03), (0.01, 0.03)], 0.03, matrix((0, 0, 0.31), (-90, 0, 0)))


SHAPES = {"End": (UP,), "Straight": (UP, DOWN), "Bend": (UP, RIGHT), "Tee": (UP, RIGHT, DOWN), "Cross": (UP, RIGHT, DOWN, LEFT)}
for _name, _sides in SHAPES.items():
    for _prefix, _make in (("Pipe", pipe_tile), ("Cable", cable_tile)):
        def _tile(b, make=_make, sides=_sides):
            make(b, sides)
        _tile.__name__ = f"{_prefix}_{_name}"
        piece(_tile)


@piece
def Network_Pump(b):
    b("iron").box((0.92, 0.92, 0.12), (0, 0, 0.06), bevel=0.03)
    b("blue", 0.05).prism([(-0.32, 0.1), (0.32, 0.1), (0.28, 0.62), (-0.28, 0.62)], 0.6, matrix())
    b("brass").tube(0.17, 0.17, 0.06, (0, -0.3, 0.42), (90, 0, 0), sides=14, chamfer=0.01)
    b("pipe").tube(0.13, 0.13, 0.3, (0, 0.2, 0.24), (-90, 0, 0), sides=12)
    b("orange").tube(0.2, 0.2, 0.05, (0, 0, 0.72), sides=12, chamfer=0.012)
    b("iron").tube(0.05, 0.05, 0.14, (0, 0, 0.6), sides=8)


@piece
def Network_Generator(b):
    b("iron").box((0.92, 0.92, 0.12), (0, 0, 0.06), bevel=0.03)
    b("orange", 0.05).prism([(-0.36, 0.1), (0.36, 0.1), (0.36, 0.6), (-0.36, 0.6)], 0.56, matrix())
    for k in range(4):
        b("dark").box((0.4, 0.03, 0.04), (-0.08, -0.29, 0.22 + k * 0.09))
    b("lamp").tube(0.05, 0.05, 0.04, (0.24, -0.28, 0.5), (90, 0, 0), sides=10)
    b("iron").tube(0.06, 0.06, 0.34, (0.2, 0.12, 0.58), sides=8)
    b("rubber").tube(0.06, 0.06, 0.24, (0, 0.24, 0.18), (-90, 0, 0), sides=8)


@piece
def Network_House(b):
    b("board").box((0.98, 0.98, 0.1), (0, 0, 0.05), bevel=0.03)
    b("cream").box((0.62, 0.52, 0.5), (0, 0.06, 0.35), bevel=0.02)
    for side in (-1, 1):
        b("tile").box((0.42, 0.66, 0.05), (side * 0.18, 0.06, 0.74), (0, side * 38, 0), bevel=0.01)
    b("cream").prism([(-0.31, 0.6), (0.31, 0.6), (0, 0.85)], 0.5, matrix((0, 0.06, 0)))
    b("trim").box((0.18, 0.04, 0.32), (-0.14, -0.21, 0.27), bevel=0.01)


@piece
def Network_HouseWindow(b):
    b("lamp").box((0.17, 0.03, 0.17), (0.14, -0.21, 0.38), bevel=0.008)


def materials():
    def paint(name, base, second, amount=0.7):
        return surface(name, base, second, 0.5, scale=1.8, bump=0.1, grime=0.3, wear=0x9A6A48, wear_amount=amount, variation=0.04)
    return {
        "green": paint("TruckGreen", 0x3F8579, 0x34716A), "orange": paint("MachineOrange", 0xE8973A, 0xD5822C), "blue": paint("PumpBlue", 0x3F7FB5, 0x346C9E),
        "cream": paint("Cream", 0xF6E8C8, 0xE8D6B0, 0.4), "sage": paint("Sage", 0x8FB573, 0x7AA160, 0.1), "sky": paint("Sky", 0x8CC4DC, 0x79B4CF, 0.1),
        "iron": surface("Iron", 0x4B555C, 0x384147, 0.5, scale=4, bump=0.2, grime=0.25, wear=0xA3ADB3, wear_amount=0.8, variation=0.06),
        "brass": surface("Brass", 0xD9A441, 0xB98432, 0.4, scale=4, bump=0.1, grime=0.2, wear=0xFFE0A0, wear_amount=0.8, variation=0.05),
        "rubber": surface("Rubber", 0x34363A, 0x26282B, 0.9, scale=5, bump=0.3, grime=0.3, wear=0x6B6F75, wear_amount=0.5, variation=0.08),
        "dark": surface("Dark", 0x27343A, 0x1E282D, 0.35, scale=2, bump=0, grime=0.1, variation=0.05),
        "lamp": surface("Lamp", 0xFFE9A8, 0xFFD36B, 0.3, scale=3, bump=0, grime=0, variation=0),
        "wood": surface("Wood", 0xB07C48, 0x8A5E38, 0.8, scale=3, bump=0.5, grime=0.3, wear=0xDDB98A, wear_amount=0.8, variation=0.2),
        "canvas": surface("Canvas", 0xC9B58C, 0xB09B72, 0.95, scale=3, bump=0.3, grime=0.3, variation=0.05),
        "plaster": surface("Plaster", 0xC4B79C, 0xA99C82, 0.9, scale=1.6, bump=0.3, grime=0.5, wear=0xE2D8C2, variation=0.1),
        "plaster2": surface("PlasterRose", 0xBF9384, 0xA37B6E, 0.9, scale=1.6, bump=0.3, grime=0.5, wear=0xE0C6BA, variation=0.1),
        "concrete": surface("Concrete", 0x9D9A94, 0x84817B, 0.92, scale=2, bump=0.5, grime=0.4, wear=0xC9C5BC, variation=0.08),
        "stone": surface("Stone", 0xB8AE9B, 0x9A907E, 0.85, scale=2.4, bump=0.4, grime=0.4, variation=0.08),
        "brick": surface("Brick", 0xA85A3E, 0x8A4631, 0.9, scale=5, bump=0.5, grime=0.3, variation=0.26),
        "trim": surface("Trim", 0xD9CDB4, 0xBFB296, 0.6, scale=2, bump=0.1, grime=0.3, wear=0x8A6B4B, wear_amount=0.8, variation=0.06),
        "tile": surface("RoofTile", 0xD0673F, 0xB24E31, 0.75, scale=2.4, bump=0.3, grime=0.2, variation=0.2),
        "leaf": surface("Leaves", 0x74B043, 0x4C8E3B, 0.7, scale=1.5, bump=0, grime=0, variation=0.4),
        "flower": surface("Flowers", 0xF05F7E, 0xFFB03B, 0.7, scale=9, bump=0, grime=0, variation=0.3),
        "board": surface("Board", 0x5E6B62, 0x505C54, 0.85, scale=2, bump=0.2, grime=0.3, wear=0x8C988E, variation=0.06),
        "pipe": surface("PipeCopper", 0xC98350, 0xB06C3E, 0.4, scale=3, bump=0.1, grime=0.25, wear=0xF2BE95, wear_amount=0.8, variation=0.05),
    }


if __name__ == "__main__":
    import debris
    debris.COLUMNS, debris.SPACING = 7, 3.6
    kit.GAME = False
    produce("Machines", MAKERS, materials, assemblies=("Truck", "Crane"), view=19)
