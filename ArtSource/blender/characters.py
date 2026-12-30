"""The crew and the first people of Green Valley, as jointed toys.

    python characters.py OUTPUT_FOLDER [texture size] [samples]

Every person has the same six pieces around one origin on the ground between the feet, facing -y:
Body, Head, ArmLeft, ArmRight, LegLeft, LegRight. Joints, before the person's own height scale:
neck (0, 0, 1.16), shoulders (+-0.27, 0, 1.06), hips (+-0.12, 0, 0.56). One set of motions fits all.
"""
import math
from dataclasses import dataclass

import bpy  # noqa: F401  (must load before bmesh, which kit needs)
from mathutils import Matrix

import kit
from debris import produce
from kit import matrix, surface

MAKERS = []
HEAD_Z = 1.44


@dataclass
class Person:
    skin: str
    top: str
    legs: str
    hair: str
    height: float = 1.0
    wide: float = 1.0


CREW = {
    "Marta": Person("skin2", "mustard", "denim", "grey", 0.98, 1.06),
    "Theo": Person("skin3", "cream", "khaki", "black", 1.04, 0.9),
    "Rosa": Person("skin1", "rose", "denim", "auburn", 1.0, 1.14),
    "Emil": Person("skin1", "steel", "khaki", "white", 1.06, 1.1),
    "Nadia": Person("skin2", "teal", "navy", "black", 1.0, 0.94),
}


def turned(part, profile, loc=(0, 0, 0), scale=(1, 1, 1), rot=(0, 0, 0), sides=16, base=None):
    """A lathe form that can be flattened, so bodies are not perfect cylinders."""
    verts = [(r * math.cos(2 * math.pi * i / sides), r * math.sin(2 * math.pi * i / sides), z) for r, z in profile for i in range(sides)]
    faces = [[k * sides + i, k * sides + (i + 1) % sides, (k + 1) * sides + (i + 1) % sides, (k + 1) * sides + i]
             for k in range(len(profile) - 1) for i in range(sides)]
    faces += [list(range(sides))[::-1], list(range((len(profile) - 1) * sides, len(profile) * sides))]
    part._add(verts, faces, (base or Matrix()) @ matrix(loc, rot) @ Matrix.Diagonal((*scale, 1)), 0.5)


def ball(part, radius, loc, scale=(1, 1, 1), rot=(0, 0, 0), sides=14, rings=8, base=None, frm=0.0, to=1.0):
    """A ball, or the slice of one between two heights (0 bottom, 1 top)."""
    profile = []
    for k in range(rings + 1):
        a = math.pi * (frm + (to - frm) * k / rings)
        profile.append((max(radius * math.sin(a), 0.004), -radius * math.cos(a)))
    turned(part, profile, loc, scale, rot, sides, base)


def shell(part, rows, wide, deep, thick=0.018, sides=8):
    """Cloth that follows the front of the body: rows of (height, radius, half angle in degrees)."""
    verts, n = [], sides + 1
    for grow in (thick, 0):
        for z, r, half in rows:
            for i in range(n):
                a = math.radians(-90 - half + 2 * half * i / sides)
                verts.append(((r + grow) * math.cos(a) * wide, (r + grow) * math.sin(a) * deep, z))
    m, back = len(rows), len(rows) * n
    faces = []
    for k in range(m - 1):
        for i in range(sides):
            q = [k * n + i, k * n + i + 1, (k + 1) * n + i + 1, (k + 1) * n + i]
            faces += [q, [back + v for v in q[::-1]]]
        for i, flip in ((0, 1), (sides, 0)):
            q = [k * n + i, (k + 1) * n + i, back + (k + 1) * n + i, back + k * n + i]
            faces.append(q[::-1] if not flip else q)
    for i in range(sides):
        faces.append([back + i, back + i + 1, i + 1, i])
        t = (m - 1) * n
        faces.append([t + i, t + i + 1, back + t + i + 1, back + t + i])
    part._add(verts, faces, Matrix(), 0.5)


def body(b, p, name):
    w = p.wide
    top = b(p.top)
    turned(top, [(0.19, 0.6), (0.225, 0.64), (0.235, 0.78), (0.225, 0.95), (0.2, 1.06), (0.12, 1.13), (0.07, 1.15)], scale=(w * 1.08, w * 0.82, 1))
    turned(b(p.legs), [(0.12, 0.5), (0.2, 0.53), (0.215, 0.62), (0.21, 0.68)], scale=(w * 1.08, w * 0.84, 1))
    turned(b(p.skin), [(0.07, 1.08), (0.07, 1.22)], sides=12)
    turned(b("leather"), [(0.232, 0.655), (0.236, 0.665), (0.236, 0.7), (0.23, 0.71)], scale=(w * 1.09, w * 0.85, 1))
    front = -0.19 * w
    b("brass").box((0.07, 0.03, 0.055), (0, front - 0.012, 0.682), bevel=0.01)
    if name in ("Marta", "Emil", "Nadia"):  # jacket: collar, opening, pockets
        for s in (-1, 1):
            b(p.top).box((0.12, 0.035, 0.09), (s * 0.065, -0.115 * w, 1.11), (38, 0, s * 24), bevel=0.012)
            b(p.top).box((0.1, 0.025, 0.1), (s * 0.12 * w, front + 0.008, 0.84), (0, 0, s * 26), bevel=0.012)
        b("dark").box((0.012, 0.02, 0.36), (0, front - 0.002, 0.88))
    if name == "Marta":  # her mother's hammer on the belt
        b("wood").box((0.035, 0.035, 0.24), (0.262, -0.03, 0.6), (0, 6, 0), bevel=0.01)
        b("iron").box((0.05, 0.13, 0.055), (0.262, -0.03, 0.73), bevel=0.012)
    if name == "Theo":  # a vest too large for him, tape measure
        turned(b("orange"), [(0.262, 0.63), (0.275, 0.64), (0.27, 0.8), (0.255, 0.98), (0.215, 1.09), (0.15, 1.12)], scale=(1.02, 0.8, 1))
        turned(b("lamp"), [(0.277, 0.76), (0.28, 0.77), (0.279, 0.81), (0.273, 0.82)], scale=(1.02, 0.8, 1))
        shell(b("cream"), [(0.64, 0.268, 11), (0.8, 0.264, 11), (0.98, 0.25, 14), (1.09, 0.21, 22)], 1.02, 0.8, 0.012, 4)
        b("brass").box((0.075, 0.04, 0.075), (-0.18, -0.205, 0.66), (0, 0, -30), bevel=0.018)
        b("lamp").box((0.025, 0.008, 0.2), (-0.185, -0.225, 0.54), (0, 7, 0))
    if name == "Rosa":  # apron
        shell(b("cream"), [(0.4, 0.262, 50), (0.55, 0.25, 56), (0.7, 0.242, 58), (0.74, 0.242, 42), (0.98, 0.226, 28), (1.09, 0.17, 26)], w * 1.08, w * 0.85)
        shell(b("rose"), [(0.52, 0.27, 20), (0.62, 0.264, 20)], w * 1.08, w * 0.85, 0.012, 4)
        b("cream").box((0.2, 0.03, 0.09), (0, 0.21, 0.72), bevel=0.02)
    if name == "Emil":
        for s in (-1, 1):
            b("leather").box((0.035, 0.022, 0.42), (s * 0.11, front - 0.002, 0.9), (4, 0, 0), bevel=0.006)
    if name == "Nadia":  # coil of cable over the shoulder
        for k in range(16):
            a = 2 * math.pi * k / 16
            b("orange").box((0.035, 0.035, 0.125), (0.2 * math.cos(a) + 0.05, -0.215 + 0.05 * math.sin(a) + 0.03 * math.cos(a) ** 2, 0.88 + 0.24 * math.sin(a)), (0, -math.degrees(a), 0), bevel=0.01, jitter=0.0)


def head(b, p, name):
    h = HEAD_Z
    ball(b(p.skin), 0.25, (0, 0, h), (0.98, 0.94, 1.04), sides=18, rings=11)
    ball(b(p.skin), 0.036, (0, -0.241, h - 0.035), (0.9, 0.9, 0.85), sides=10, rings=6)
    for s in (-1, 1):
        ball(b(p.skin), 0.055, (s * 0.243, 0.0, h - 0.02), (0.5, 0.9, 1.1), sides=10, rings=6)
        ball(b("white"), 0.043, (s * 0.09, -0.214, h + 0.028), (0.9, 0.42, 1.08), sides=12, rings=7)
        ball(b("black"), 0.034, (s * 0.088, -0.226, h + 0.026), (0.9, 0.36, 1.08), sides=10, rings=6)
        ball(b("white"), 0.01, (s * 0.088 + 0.012, -0.239, h + 0.043), sides=6, rings=4)
        b(p.hair).box((0.085, 0.025, 0.022), (s * 0.095, -0.218, h + 0.112), (18, s * (7 if name != "Emil" else 14), s * 20), bevel=0.008)
        ball(b("blush"), 0.036, (s * 0.142, -0.186, h - 0.062), (1, 0.32, 0.72), (0, 0, s * 38), sides=10, rings=5)
    for k in range(5):  # a smile
        t = (k - 2) / 2
        b("mouth").box((0.026, 0.014, 0.013), (t * 0.047, -0.2275 + 0.006 * t * t, h - 0.112 + 0.016 * t * t), (0, -t * 24, 0), bevel=0.003)
    hair = b(p.hair)
    cap = dict(scale=(1.05, 1.03, 1.06), sides=18)
    tilt = (-24, 0, 0)
    if name == "Marta":
        ball(hair, 0.256, (0, 0.022, h + 0.02), rot=tilt, frm=0.44, to=1.0, **cap)
        for x, y, z, r in ((-0.13, -0.13, 0.19, 0.1), (0.02, -0.16, 0.215, 0.11), (0.14, -0.11, 0.18, 0.09), (0, 0.17, 0.06, 0.15)):
            ball(hair, r, (x, y, h + z), (1.15, 0.8, 0.6), sides=10, rings=6)
    elif name == "Theo":
        ball(hair, 0.256, (0, 0.02, h + 0.02), rot=tilt, frm=0.47, to=1.0, **cap)
        for k in range(17):
            a = k * 2.4
            r = 0.05 + 0.011 * k
            ball(hair, 0.075, (r * math.cos(a), 0.03 + r * math.sin(a), h + 0.27 - r * r * 1.7), sides=8, rings=5)
        b("brass").box((0.012, 0.13, 0.03), (0.252, -0.02, h + 0.05), (12, 0, 0), bevel=0.006)
    elif name == "Rosa":
        ball(hair, 0.258, (0, 0.022, h + 0.015), rot=(-30, 0, 0), frm=0.42, to=1.0, **cap)
        ball(hair, 0.12, (0, 0.25, h - 0.04), (1.1, 0.85, 1), sides=12, rings=8)
        for x, y, z, q in ((-0.15, -0.15, 0.15, 0.085), (-0.03, -0.195, 0.165, 0.085), (0.1, -0.175, 0.155, 0.08), (0.2, -0.08, 0.1, 0.07), (-0.215, -0.06, 0.07, 0.065)):
            ball(hair, q, (x, y, h + z), (1.15, 0.6, 0.62), (0, 14, 0), sides=10, rings=6)
        ball(b("cream"), 0.27, (0, 0.03, h + 0.035), (1.04, 1.02, 1.05), (-14, 0, 0), 18, 9, frm=0.66)
        for t in (-32, 32):
            ball(b("cream"), 0.07, (0.06 if t > 0 else -0.06, 0.25, h + 0.135), (1.35, 0.5, 0.62), (0, t, 0), sides=10, rings=6)
        for s in (-1, 1):
            ball(b("brass"), 0.018, (s * 0.262, -0.01, h - 0.09), sides=8, rings=5)
    elif name == "Emil":
        turned(b("steel"), [(0.262, 0.0), (0.27, 0.03), (0.275, 0.1), (0.235, 0.16), (0.02, 0.185)], (0, 0.015, h + 0.12), (1, 1, 1), (-10, 0, 0), 18)
        turned(b("dark"), [(0.17, 0), (0.185, 0.008), (0.17, 0.022)], (0, -0.195, h + 0.165), (1.05, 0.8, 1), (6, 0, 0), 16)
        for s in (-1, 1):
            ball(hair, 0.075, (s * 0.212, 0.05, h - 0.0), (0.5, 1.1, 1.1), sides=10, rings=6)
            ball(hair, 0.056, (s * 0.044, -0.238, h - 0.082), (1.15, 0.6, 0.58), (0, s * 16, 0), sides=10, rings=6)
        ball(hair, 0.19, (0, 0.085, h - 0.03), (1.05, 0.9, 0.8), sides=12, rings=7)
    elif name == "Nadia":
        ball(hair, 0.258, (0, 0.022, h + 0.015), rot=(-28, 0, 0), frm=0.42, to=1.0, **cap)
        for k in range(4):
            ball(hair, 0.085 - k * 0.012, (0.0, 0.265 + k * 0.03, h + 0.09 - k * 0.095), sides=10, rings=6)
        ball(b("orange"), 0.05, (0, 0.24, h + 0.12), (1.1, 0.7, 1), sides=10, rings=6)
        turned(b("dark"), [(0.262, -0.015), (0.268, -0.01), (0.268, 0.025), (0.262, 0.03)], (0, 0.01, h + 0.14), (1, 1, 1), (-10, 0, 0), 18)
        for s in (-1, 1):
            b("iron").tube(0.056, 0.05, 0.03, (s * 0.068, -0.225, h + 0.187), (72, 0, 0), sides=12, chamfer=0.008)
            b("lamp").tube(0.04, 0.04, 0.01, (s * 0.068, -0.252, h + 0.196), (72, 0, 0), sides=12)


def arm(b, p, name, side):
    base = matrix((side * 0.27 * p.wide, 0, 1.06), (-5, side * -11, 0))
    sleeve = b("cream" if name == "Theo" else p.top)
    turned(sleeve, [(0.055, -0.3), (0.068, -0.29), (0.074, -0.12), (0.078, -0.02), (0.05, 0.05), (0.01, 0.065)], sides=12, base=base)
    turned(b(p.skin), [(0.046, -0.41), (0.05, -0.28)], sides=10, base=base)
    glove = name in ("Marta", "Nadia", "Emil")
    ball(b("leather" if glove else p.skin), 0.066, (0, -0.005, -0.44), (0.85, 0.95, 1.1), sides=12, rings=7, base=base)
    ball(b("leather" if glove else p.skin), 0.027, (0, -0.062, -0.42), (0.9, 0.9, 1.4), (24, 0, 0), sides=8, rings=5, base=base)
    if glove:
        turned(b("leather"), [(0.056, -0.4), (0.066, -0.395), (0.064, -0.355), (0.056, -0.35)], sides=12, base=base)


def leg(b, p, name, side):
    x = side * 0.115 * p.wide
    turned(b(p.legs), [(0.078, 0.12), (0.086, 0.13), (0.09, 0.3), (0.102, 0.5), (0.09, 0.58), (0.03, 0.61)], (x, 0, 0), sides=12)
    turned(b("leather"), [(0.082, 0.0), (0.088, 0.02), (0.08, 0.16), (0.072, 0.17)], (x, 0.0, 0), sides=12)
    ball(b("leather"), 0.092, (x, -0.075, 0.055), (0.92, 1.35, 0.72), sides=12, rings=7)
    turned(b("dark"), [(0.092, 0.0), (0.098, 0.006), (0.098, 0.028), (0.09, 0.034)], (x, -0.058, 0), (0.95, 1.48, 1), sides=14)
    if name == "Theo" and side > 0:
        b("orange").box((0.1, 0.03, 0.1), (x, -0.088, 0.33), (0, 8, 0), bevel=0.01)


def add(name, person):
    def register(piece, make):
        def maker(b):
            make(b)
        maker.__name__ = f"{name}_{piece}"
        MAKERS.append(maker)
    register("Body", lambda b: body(b, person, name))
    register("Head", lambda b: head(b, person, name))
    for side, word in ((1, "Left"), (-1, "Right")):
        register(f"Arm{word}", lambda b, s=side: arm(b, person, name, s))
        register(f"Leg{word}", lambda b, s=side: leg(b, person, name, s))


for _name, _person in CREW.items():
    add(_name, _person)


def materials():
    def cloth(name, base, second, amount=0.15):
        return surface(name, base, second, 0.95, scale=3, bump=0.12, grime=0.18, wear=0xF0E2C4, wear_amount=amount, variation=0.02)

    def plain(name, base, second, rough=0.7):
        return surface(name, base, second, rough, scale=2, bump=0, grime=0, variation=0)
    return {
        "skin1": plain("SkinA", 0xF0BE98, 0xE8B08A), "skin2": plain("SkinB", 0xD09A6E, 0xC58D61), "skin3": plain("SkinC", 0x8E5C3E, 0x835238),
        "blush": plain("Blush", 0xDD7F68, 0xDA7862), "mouth": plain("Mouth", 0x6E2F2A, 0x642822), "white": plain("White", 0xFBF8F0, 0xF2EEE4),
        "black": plain("Black", 0x2A2326, 0x231D20), "grey": plain("HairGrey", 0xA9A9A6, 0x92928F), "auburn": plain("HairAuburn", 0x8E3F24, 0x7A331D),
        "mustard": cloth("Mustard", 0xE0A32E, 0xD19427), "denim": cloth("Denim", 0x4A6A8C, 0x3F5C7C), "khaki": cloth("Khaki", 0x9A8258, 0x8A744D),
        "navy": cloth("Navy", 0x2F4460, 0x283A53), "rose": cloth("RoseCloth", 0xC8553F, 0xB84A36), "cream": cloth("Cream", 0xF6EAD0, 0xECDDBE),
        "steel": cloth("SteelCloth", 0x5F7F93, 0x537184), "teal": cloth("TealCloth", 0x2F9086, 0x298077), "orange": cloth("Orange", 0xF08A2C, 0xE27C22),
        "leather": surface("Leather", 0x7A4E30, 0x673F26, 0.75, scale=4, bump=0.15, grime=0.2, wear=0xB98A5E, wear_amount=0.5, variation=0.03),
        "wood": plain("Wood", 0xB8834E, 0xA27040), "iron": plain("Iron", 0x525C63, 0x434C52, 0.45), "brass": plain("Brass", 0xE0AC48, 0xCB9838, 0.4),
        "dark": plain("Dark", 0x33302F, 0x2A2827), "lamp": plain("Lamp", 0xFFE08A, 0xFFD36B),
    }


if __name__ == "__main__":
    import debris
    debris.COLUMNS, debris.SPACING = 5, 1.35
    kit.GAME = False
    produce("Characters", MAKERS, materials, assemblies=tuple(CREW), view=6.2)
