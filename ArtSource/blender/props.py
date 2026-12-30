"""Mission props of Green Valley: sorting containers, material cubes, wheelbarrow and the robot Bolt.

    python props.py OUTPUT_FOLDER [texture size] [samples]

Bolt is exported as one parent with separate parts, so that Unity can move the head, lid, arms and tracks.
"""
import math

from debris import produce
from kit import matrix, surface

MAKERS = []


def piece(function):
    MAKERS.append(function)
    return function


def symbol(b, kind, material, m):
    """The mark of each material: never colour alone."""
    if kind == "Wood":  # A log's end: ring in ring.
        for r0, r1 in ((0.17, 0.13), (0.08, 0.0)):
            n = 14
            for i in range(n):
                a0, a1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
                quad = [(r0 * math.cos(a0), r0 * math.sin(a0)), (r0 * math.cos(a1), r0 * math.sin(a1)), (r1 * math.cos(a1), r1 * math.sin(a1))]
                if r1:
                    quad.append((r1 * math.cos(a0), r1 * math.sin(a0)))
                b(material).prism(quad, 0.03, m, var=0.5)
    elif kind == "Metal":  # A nut.
        n = 6
        for i in range(n):
            a0, a1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
            b(material).prism([(0.18 * math.cos(a0), 0.18 * math.sin(a0)), (0.18 * math.cos(a1), 0.18 * math.sin(a1)),
                               (0.08 * math.cos(a1), 0.08 * math.sin(a1)), (0.08 * math.cos(a0), 0.08 * math.sin(a0))], 0.03, m, var=0.5)
    elif kind == "Glass":  # A diamond with a cut.
        b(material).prism([(-0.02, -0.18), (-0.02, 0.18), (-0.16, 0.0)], 0.03, m, var=0.5)
        b(material).prism([(0.02, -0.18), (0.16, 0.0), (0.02, 0.18)], 0.03, m, var=0.5)
    else:  # Three stacked blocks.
        for x, z, w in ((-0.09, -0.08, 0.15), (0.09, -0.08, 0.15), (0.0, 0.09, 0.2)):
            b(material).prism([(x - w / 2, z - 0.07), (x + w / 2, z - 0.07), (x + w / 2, z + 0.07), (x - w / 2, z + 0.07)], 0.03, m, var=0.5)


def container(b, kind, paint):
    """A sturdy skip with sloping sides, corner irons and the material's mark on the front."""
    w, d, h, z0, t = 1.35, 1.1, 0.72, 0.1, 0.06
    low, high = (w / 2 - 0.1, d / 2 - 0.08), (w / 2, d / 2)
    corners = ((-1, -1), (1, -1), (1, 1), (-1, 1))
    for (sx0, sy0), (sx1, sy1) in zip(corners, corners[1:] + corners[:1]):
        verts = [(sx * (half[0] - inset), sy * (half[1] - inset), z) for half, z in ((low, z0), (high, h)) for inset in (0, t)
                 for sx, sy in ((sx0, sy0), (sx1, sy1))]
        faces = [[0, 1, 5, 4], [2, 3, 7, 6], [0, 1, 3, 2], [4, 5, 7, 6], [0, 2, 6, 4], [1, 3, 7, 5]]
        b(paint)._add(verts, faces, matrix(), 0.5)
    tilt = math.degrees(math.atan2(high[1] - low[1], h - z0))
    lean = math.degrees(math.atan2(high[0] - low[0], h - z0))
    for sign in (-1, 1):
        b("iron").box((w + 0.14, 0.1, 0.09), (0, sign * (d / 2 + 0.01), h), bevel=0.02)
        b("iron").box((0.1, d - 0.08, 0.085), (sign * (w / 2 + 0.01), 0, h), bevel=0.02)
        b("iron").box((2 * low[0] + 0.06, 0.07, 0.08), (0, sign * low[1], z0 + 0.03), bevel=0.012)
        b("iron").box((0.07, 2 * low[1] + 0.06, 0.08), (sign * low[0], 0, z0 + 0.03), bevel=0.012)
        for x in (-0.42, 0.42):
            b("wood").box((0.14, 0.2, 0.1), (x, sign * 0.3, 0.05), jitter=0.008)
            # Ribs that follow the slope of the front and back.
            b(paint).box((0.08, 0.05, h - 0.16), (x, sign * (low[1] + high[1]) / 2 + sign * 0.015, 0.42), (-sign * tilt, 0, 0), bevel=0.01)
        b(paint).box((0.05, 0.08, h - 0.16), (sign * (low[0] + high[0]) / 2 + sign * 0.015, 0, 0.42), (0, sign * lean, 0), bevel=0.01)
    b("iron").box((2 * low[0], 2 * low[1], 0.05), (0, 0, z0 + 0.03), bevel=0.01)
    front = matrix((0, -(low[1] + high[1]) / 2 - 0.02, 0.42), (tilt, 0, 0))
    b("cream", 0.02).prism([(-0.26, -0.23), (0.26, -0.23), (0.26, 0.23), (-0.26, 0.23)], 0.04, front)
    symbol(b, kind, paint, front @ matrix((0, -0.035, 0)))


def cube(b, material):
    b(material).box((0.34, 0.34, 0.34), bevel=0.05, jitter=0.004, var=0.6)
    for sign in (-1, 1):
        b("iron").box((0.36, 0.05, 0.36), (0, sign * 0.1, 0), bevel=0.008)


for _kind, _paint in (("Wood", "orange"), ("Metal", "blue"), ("Glass", "teal"), ("Concrete", "stone_paint")):
    def _container(b, kind=_kind, paint=_paint):
        container(b, kind, paint)
    _container.__name__ = "Container_" + _kind
    piece(_container)
for _kind, _material in (("Wood", "wood"), ("Metal", "steel"), ("Glass", "glass"), ("Concrete", "concrete")):
    def _cube(b, material=_material):
        cube(b, material)
    _cube.__name__ = "Cube_" + _kind
    piece(_cube)


@piece
def Wheelbarrow(b):
    b("green", 0.015).prism([(-0.62, 0.62), (-0.42, 0.34), (0.3, 0.34), (0.62, 0.68)], 0.05, matrix((0, -0.31, 0), (7, 0, 0)))
    b("green", 0.015).prism([(-0.62, 0.62), (-0.42, 0.34), (0.3, 0.34), (0.62, 0.68)], 0.05, matrix((0, 0.31, 0), (-7, 0, 0)))
    b("green").box((0.74, 0.58, 0.04), (-0.06, 0, 0.35), bevel=0.01)
    b("green").box((0.36, 0.62, 0.04), (-0.53, 0, 0.48), (0, 54, 0), bevel=0.01)
    b("green").box((0.48, 0.64, 0.04), (0.46, 0, 0.51), (0, -47, 0), bevel=0.01)
    for y in (-0.27, 0.27):
        b("wood").box((1.7, 0.06, 0.07), (-0.2, y * 0.95, 0.31), (0, 5, 0), bevel=0.015)
        b("rubber").tube(0.045, 0.045, 0.24, (-1.09, y * 0.95, 0.39), (0, 95, 0), sides=10)
        b("iron").box((0.05, 0.05, 0.36), (-0.42, y, 0.17), (0, -10, 0), bevel=0.01)
    b("rubber").tube(0.23, 0.23, 0.1, (0.72, 0.05, 0.23), (90, 0, 0), sides=20, chamfer=0.03)
    b("cream").tube(0.12, 0.12, 0.12, (0.72, 0.06, 0.23), (90, 0, 0), sides=12, chamfer=0.01)


# Bolt faces -y. Its parts keep their places, so the numbers below are positions in the robot.

@piece
def Bolt_Body(b):
    b("green", 0.09).prism([(-0.46, 0.34), (0.46, 0.34), (0.54, 1.0), (-0.54, 1.0)], 0.8, matrix())
    b("cream", 0.03).prism([(-0.33, 0.42), (0.33, 0.42), (0.36, 0.66), (-0.36, 0.66)], 0.06, matrix((0, -0.41, 0)))
    b("dark").box((0.44, 0.05, 0.13), (0, -0.45, 0.53), bevel=0.02)
    for x in (-0.27, 0.27):
        b("brass").tube(0.03, 0.03, 0.03, (x, -0.43, 0.6), (90, 0, 0), sides=8)
    b("iron").box((1.16, 0.88, 0.07), (0, 0, 0.98), bevel=0.025)
    b("iron").box((0.84, 0.7, 0.14), (0, 0, 0.29), bevel=0.03)
    for x in (-0.54, 0.54):
        b("brass").tube(0.13, 0.13, 0.05, (x - 0.025, 0, 0.8), (0, 90, 0), sides=14, chamfer=0.012)
    b("copper").tube(0.06, 0.06, 0.62, (-0.34, 0.42, 0.45), sides=10)
    b("copper").tube(0.06, 0.06, 0.62, (-0.18, 0.42, 0.45), sides=10)
    for k in range(4):
        b("brass").tube(0.022, 0.022, 0.02, (-0.42 + k * 0.28, -0.44, 0.93), (90, 0, 0), sides=6)


@piece
def Bolt_Head(b):
    b("green", 0.08).prism([(-0.4, 1.1), (0.4, 1.1), (0.34, 1.52), (-0.34, 1.52)], 0.56, matrix((0, -0.02, 0)))
    b("iron").tube(0.2, 0.2, 0.1, (0, 0, 1.01), sides=14, chamfer=0.015)
    b("dark", 0.03).prism([(-0.29, 1.19), (0.29, 1.19), (0.26, 1.44), (-0.26, 1.44)], 0.05, matrix((0, -0.31, 0)))
    for x in (-0.14, 0.14):
        b("brass").tube(0.115, 0.115, 0.05, (x, -0.31, 1.32), (90, 0, 0), sides=16, chamfer=0.01)
    b("cream").box((0.5, 0.06, 0.05), (0, -0.3, 1.49), (12, 0, 0), bevel=0.015)
    b("iron").tube(0.018, 0.012, 0.26, (0.24, 0.08, 1.5), (0, 8, 0), sides=6)
    b("orange").tube(0.05, 0.05, 0.09, (0.275, 0.08, 1.74), (0, 8, 0), sides=10, chamfer=0.02)


@piece
def Bolt_Eyes(b):
    for x in (-0.14, 0.14):
        b("lamp").tube(0.082, 0.082, 0.03, (x, -0.355, 1.32), (90, 0, 0), sides=16, chamfer=0.012)


@piece
def Bolt_Lid(b):
    b("orange", 0.02).prism([(-0.28, 1.53), (0.28, 1.53), (0.2, 1.6), (-0.2, 1.6)], 0.42, matrix((-0.02, 0, 0)))
    b("iron").box((0.16, 0.05, 0.04), (-0.02, -0.1, 1.62), bevel=0.01)


def arm(b, side):
    b("iron").tube(0.07, 0.07, 0.14, (side * 0.56, 0, 0.8), (0, 90 * side, 0), sides=12)
    b("green").box((0.12, 0.15, 0.36), (side * 0.7, -0.05, 0.66), (18, 0, 0), bevel=0.03)
    b("iron").tube(0.06, 0.06, 0.16, (side * 0.7 - 0.08, -0.12, 0.49), (0, 90, 0), sides=10)
    b("cream").box((0.1, 0.12, 0.26), (side * 0.7, -0.23, 0.43), (58, 0, 0), bevel=0.025)
    for x in (-0.05, 0.05):
        b("orange").box((0.04, 0.09, 0.18), (side * 0.7 + x, -0.38, 0.35), (62, 0, 0), bevel=0.012)


@piece
def Bolt_ArmLeft(b):
    arm(b, 1)


@piece
def Bolt_ArmRight(b):
    arm(b, -1)


def track(b, side):
    n, straight, r = 6, 0.34, 0.17
    points = [(straight * (1 if i < n else -1) + 0 + r * math.cos(a), r + r * math.sin(a)) for i, a in
              [(k, -math.pi / 2 + math.pi * k / (n - 1)) for k in range(n)] + [(n + k, math.pi / 2 + math.pi * k / (n - 1)) for k in range(n)]]
    b("rubber", 0.015).prism(points, 0.2, matrix((side * 0.47, 0, 0.0), (0, 0, 90)))
    for y in (-0.34, 0.0, 0.34):
        b("cream").tube(0.1, 0.1, 0.22, (side * 0.47 - 0.11, y, 0.17), (0, 90, 0), sides=12, chamfer=0.01)
        b("iron").tube(0.04, 0.04, 0.25, (side * 0.47 - 0.125, y, 0.17), (0, 90, 0), sides=8)
    for k in range(7):
        b("rubber").box((0.21, 0.05, 0.03), (side * 0.47, -0.36 + k * 0.12, 0.345), bevel=0.006)


@piece
def Bolt_TrackLeft(b):
    track(b, 1)


@piece
def Bolt_TrackRight(b):
    track(b, -1)


def materials():
    def paint(name, base, second, amount=0.8):
        return surface(name, base, second, 0.55, scale=2.4, bump=0.15, grime=0.3, wear=0x9A6A48, wear_amount=amount, variation=0.05)
    return {
        "orange": paint("PaintOrange", 0xE08A3C, 0xCB7430),
        "blue": paint("PaintBlue", 0x3F7FB5, 0x346C9E),
        "teal": paint("PaintTeal", 0x3FB0A6, 0x31968E),
        "stone_paint": paint("PaintStone", 0xA79C8C, 0x90867A),
        "green": paint("PaintGreen", 0x4F9A6C, 0x3F8259),
        "cream": paint("PaintCream", 0xF4E6C6, 0xE6D3AC, 0.5),
        "iron": surface("Iron", 0x4B555C, 0x384147, 0.5, scale=6, bump=0.2, grime=0.25, wear=0xA3ADB3, wear_amount=0.8, variation=0.08),
        "steel": surface("Steel", 0x8FA7BC, 0x7790A8, 0.45, scale=4, bump=0.15, grime=0.2, wear=0xD6E2EC, wear_amount=0.8, variation=0.05),
        "brass": surface("Brass", 0xD9A441, 0xB98432, 0.4, scale=4, bump=0.1, grime=0.25, wear=0xFFE0A0, wear_amount=0.8, variation=0.05),
        "copper": surface("Copper", 0xB9734A, 0x5E9484, 0.5, scale=3.5, bump=0.2, grime=0.3, wear=0xE8AE84, wear_amount=0.8, variation=0.08),
        "wood": surface("Wood", 0xB07C48, 0x8A5E38, 0.8, scale=3, bump=0.5, grime=0.3, wear=0xDDB98A, wear_amount=0.8, variation=0.2),
        "glass": surface("GlassPaint", 0x9FD8DD, 0x6FB7C4, 0.15, scale=1.6, bump=0, grime=0, wear=0xF2FFFF, wear_amount=1.0, variation=0.1),
        "concrete": surface("Concrete", 0xC2BCB0, 0xA39D92, 0.92, scale=3, bump=0.6, grime=0.3, wear=0xE2DDD1, wear_amount=0.7, variation=0.1),
        "rubber": surface("Rubber", 0x34363A, 0x26282B, 0.9, scale=5, bump=0.3, grime=0.3, wear=0x6B6F75, wear_amount=0.6, variation=0.1),
        "dark": surface("Dark", 0x23302E, 0x1B2624, 0.5, scale=3, bump=0.05, grime=0.1, variation=0.05),
        "lamp": surface("Lamp", 0xFFE9A8, 0xFFD36B, 0.3, scale=3, bump=0, grime=0, variation=0),
    }


if __name__ == "__main__":
    produce("Props", MAKERS, materials, assemblies=("Bolt",))
