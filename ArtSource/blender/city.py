"""The city of Green Valley as the player sees it from above: every place ruined and restored.

    python city.py OUTPUT_FOLDER ruined|restored|ground_ruined|ground_restored [texture size] [samples]

Each place is one mesh, standing on z 0 around its own origin with its front towards -y. LAYOUT is the
single source for where they stand; `python city.py LAYOUT.json layout` writes it for Unity.
"""
import json
import math
import sys

import debris
import kit
from debris import produce
from kit import RNG, blob, inside, matrix, surface

BAY, STOREY = 1.7, 2.5
# id: x, y (metres, y away from the camera), work, places that must be restored first
LAYOUT = {
    "bakery": (-8, -14, "Clearing", []),
    "repair_shop": (8, -14, "Clearing", ["bakery"]),
    "water_tower": (-24, 2, "Water", ["bakery"]),
    "corner_house": (-24, -14, "Clearing", ["bakery"]),
    "power_station": (24, 2, "Power", ["repair_shop"]),
    "apartments": (24, -14, "Demolition", ["repair_shop"]),
    "clinic": (-8, 2, "Water", ["water_tower"]),
    "town_hall": (8, 2, "Power", ["power_station"]),
    "market": (-24, 18, "Clearing", ["water_tower", "corner_house"]),
    "school": (-8, 18, "Water", ["clinic"]),
    "theatre": (8, 18, "Demolition", ["town_hall", "apartments"]),
    "homes": (24, 18, "Power", ["apartments", "power_station"]),
}
RUINED = False


def wall_panel(b, m, w, h, kind, paint):
    """One bay of a facade, its front face on local y 0."""
    if kind == "gone":
        return
    if kind == "broken":
        n = 6
        top = [(w / 2 - w * i / (n - 1), h * RNG.uniform(0.2, 0.7)) for i in range(n)]
        b(paint).prism([(-w / 2, 0), (w / 2, 0)] + top, 0.26, m @ matrix((0, 0.13, 0)))
        for i in range(5):
            b("brick").box((0.36, 0.3, 0.15), m=m @ matrix((RNG.uniform(-w / 2, w / 2), 0.13, h * RNG.uniform(0.4, 0.62)), (0, RNG.uniform(-14, 14), 0)))
        return
    b(paint).box((w, 0.26, h), m=m @ matrix((0, 0.13, h / 2)), bevel=0.01, var=0.5)
    if RUINED and RNG.random() < 0.3:
        b("brick").prism(blob(RNG.uniform(-0.3, 0.3), h * RNG.uniform(0.2, 0.8), 0.4, 0.3, 8, 0.25), 0.03, m @ matrix((0, -0.005, 0)))
    if kind == "blank":
        return
    door = kind == "door"
    ww, wh, z = (1.0, 1.95, 0.98) if door else (0.95, 1.3, h * 0.52)
    if kind == "shop":
        ww, wh, z = w - 0.3, 1.6, 1.1
    b("trim").box((ww + 0.2, 0.1, wh + 0.2), m=m @ matrix((0, -0.02, z)), var=0.5)
    pane = "door" if door else ("dark" if RUINED else ("lamp" if RNG.random() < 0.45 else "glass"))
    b(pane).box((ww, 0.06, wh), m=m @ matrix((0, -0.06, z)), var=0.5)
    if not door:
        b("trim").box((0.06, 0.05, wh), m=m @ matrix((0, -0.09, z)))
        b("trim").box((ww, 0.05, 0.06), m=m @ matrix((0, -0.09, z + 0.12)))
        b("stone").box((ww + 0.35, 0.2, 0.1), m=m @ matrix((0, -0.08, z - wh / 2 - 0.12)))
    if RUINED:
        for i in range(RNG.choice((0, 1, 2, 2))):
            b("wood").box((ww + 0.45, 0.05, 0.17), m=m @ matrix((0, -0.14, z + RNG.uniform(-0.5, 0.5)), (0, RNG.uniform(-24, 24), 0)))
    elif kind == "window":
        for side in (-1, 1):
            b("accent").box((0.24, 0.07, wh + 0.08), m=m @ matrix((side * (ww / 2 + 0.22), -0.04, z)))
        if RNG.random() < 0.4:
            b("wood").box((ww, 0.24, 0.16), m=m @ matrix((0, -0.18, z - wh / 2 - 0.02)))
            for i in range(5):
                b("flower" if i % 2 else "leaf").rock(0.12, tuple((m @ matrix((-0.36 + i * 0.18, -0.2, z - wh / 2 + 0.13))).translation))


def rubble(b, x, y, spread, count):
    for i in range(count):
        a, r = RNG.uniform(0, 6.28), spread * RNG.random() ** 0.6
        z = 0.12 + 0.55 * (1 - r / spread) * RNG.random()
        kind = RNG.choice(("brick", "brick", "stone", "tile", "wood"))
        size = (RNG.uniform(1.0, 1.7), 0.14, 0.12) if kind == "wood" else (RNG.uniform(0.3, 0.6), RNG.uniform(0.2, 0.45), RNG.uniform(0.16, 0.35))
        b(kind).box(size, (x + math.cos(a) * r, y + math.sin(a) * r * 0.7, z), (RNG.uniform(-35, 35), RNG.uniform(-35, 35), RNG.uniform(0, 180)), jitter=0.04)


def tree(b, x, y, h):
    b("bark").tube(0.16, 0.09, h * 0.55, (x, y, 0), sides=6)
    if RUINED:
        for i in range(5):
            b("bark").tube(0.07, 0.02, h * RNG.uniform(0.3, 0.5), (x, y, h * RNG.uniform(0.32, 0.52)), (RNG.uniform(25, 55), 0, i * 72 + RNG.uniform(-20, 20)), sides=5)
        return
    for i in range(5):
        a = i * 1.257
        r = 0 if i == 4 else h * 0.17
        b("leaf").rock(h * (0.27 if i == 4 else 0.22), (x + math.cos(a) * r, y + math.sin(a) * r, h * (0.88 if i == 4 else 0.66)), 0.85)


def house(b, w, d, floors, roof, paint, ground="window", x=0.0, y=0.0, door=None, damage=0.35):
    """A building made of bays. Damage eats one upper corner of the ruin."""
    nx, ny = max(2, round(w / BAY)), max(2, round(d / BAY))
    door = nx // 2 if door is None else door
    top = floors * STOREY
    hole_x = w * 0.28
    for f in range(floors):
        z = f * STOREY
        for side, count, length, frame in ((0, nx, w, matrix((x, y - d / 2, z))), (1, ny, d, matrix((x + w / 2, y, z), (0, 0, 90))),
                                           (2, nx, w, matrix((x, y + d / 2, z), (0, 0, 180))), (3, ny, d, matrix((x - w / 2, y, z), (0, 0, -90)))):
            bay = length / count
            for i in range(count):
                c = -length / 2 + (i + 0.5) * bay
                kind = "blank" if side > 1 else ("door" if side == 0 and f == 0 and i == door else (ground if f == 0 and side == 0 else "window"))
                if RUINED and f == floors - 1 and floors > 1:
                    near = (side == 0 and c > hole_x - bay) or (side == 1 and c < -d * 0.05)
                    if near:
                        kind = RNG.choice(("broken", "broken", "gone")) if RNG.random() < damage * 2.4 else kind
                wall_panel(b, frame @ matrix((c, 0, 0)), bay, STOREY, kind, paint)
        # Corner pilasters cover the seam where two walls meet.
        for sx in (-1, 1):
            for sy in (-1, 1):
                tall = STOREY * (RNG.uniform(0.35, 0.7) if RUINED and f == floors - 1 and floors > 1 and (sx, sy) == (1, -1) else 1)
                b("stone").box((0.42, 0.42, tall), (x + sx * (w / 2 - 0.13), y + sy * (d / 2 - 0.13), z + tall / 2), bevel=0.03, var=0.5)
        b("stone").box((w + 0.22, d + 0.22, 0.14), (x, y, z + 0.07 if f else 0.1), bevel=0.02)
    b("dark").box((w - 0.5, d - 0.5, 0.08), (x, y, top - STOREY + 0.2), bevel=0.01)
    hole = blob(hole_x, 0.0, w * 0.27, d * 0.36, 14, 0.2) if RUINED else None
    if roof == "flat":
        b("stone").box((w + 0.3, d + 0.3, 0.16), (x, y, top + 0.02), bevel=0.02) if not RUINED else None
        if RUINED:
            step = 0.85
            for i in range(int(w / step) + 1):
                for j in range(int(d / step) + 1):
                    px, py = -w / 2 + (i + 0.5) * w / (int(w / step) + 1), -d / 2 + (j + 0.5) * d / (int(d / step) + 1)
                    if not inside(hole, px, py):
                        b("stone").box((w / (int(w / step) + 1) + 0.02, d / (int(d / step) + 1) + 0.02, 0.18), (x + px, y + py, top), jitter=0.02)
            for i in range(6):
                b("iron").tube(0.03, 0.03, 0.9, (x + hole_x - w * 0.22 + i * 0.1, y - 0.8 + i * 0.35, top), (0, 82, RNG.uniform(-20, 20)), sides=4)
        else:
            for sx, sy, lx, ly in ((0, -1, w + 0.3, 0.2), (0, 1, w + 0.3, 0.2), (-1, 0, 0.2, d + 0.3), (1, 0, 0.2, d + 0.3)):
                b("trim").box((lx, ly, 0.45), (x + sx * w / 2, y + sy * d / 2, top + 0.25), bevel=0.03)
            for i in range(3):
                b("grass").box((w * 0.24, d * 0.42, 0.16), (x - w * 0.3 + i * w * 0.3, y + d * 0.18, top + 0.17), bevel=0.03)
                b("leaf").rock(0.36, (x - w * 0.3 + i * w * 0.3, y + d * 0.2, top + 0.42))
        return top
    pitch = math.radians(36)
    rise, slope = math.tan(pitch) * d / 2, d / 2 / math.cos(pitch) + 0.35
    for side in (-1, 1):
        b(paint).prism([(-d / 2, 0), (d / 2, 0), (0, rise)], 0.24, matrix((x + side * (w / 2 - 0.12), y, top), (0, 0, 90)))
    rows, cols = math.ceil(slope / 0.52), math.ceil((w + 0.5) / 0.5)
    for side in (-1, 1):
        base = matrix((x, y, top + rise + 0.1), (0, 0, 0 if side < 0 else 180)) @ matrix(rot=(math.degrees(pitch), 0, 0))
        for r in range(rows):
            for c in range(cols):
                px, py = -(w + 0.5) / 2 + (c + 0.5) * (w + 0.5) / cols, -(r + 0.5) * slope / rows
                if RUINED and side < 0 and (inside(hole, px, py + d * 0.32) or RNG.random() < 0.07):
                    continue
                b("tile").box(((w + 0.5) / cols - 0.025, slope / rows + 0.07, 0.07), m=base @ matrix((px, py, 0.03), (-5, 0, RNG.uniform(-6, 6) if RUINED else 0)), jitter=0.008)
        if RUINED:
            for i in range(int(w / 0.9)):
                b("wood").box((0.12, slope, 0.12), m=base @ matrix((-w / 2 + 0.45 + i * 0.9, -slope / 2, -0.12)))
    b("tile").box((w + 0.55, 0.26, 0.14), (x, y, top + rise + 0.14), bevel=0.03) if not RUINED else None
    cx = x - w * 0.28
    for k in range(5 if RUINED else 8):
        b("brick").box((0.6, 0.6, 0.17), (cx, y + d * 0.18, top + rise * 0.55 + k * 0.18), (0, 0, RNG.uniform(-2, 2)), jitter=0.01)
    if not RUINED:
        b("stone").box((0.8, 0.8, 0.12), (cx, y + d * 0.18, top + rise * 0.55 + 8 * 0.18), bevel=0.02)
    return top + rise


def awning(b, x, y, z, w, depth=1.0):
    n = max(4, round(w / 0.36))
    for i in range(n):
        if RUINED and RNG.random() < 0.55:
            continue
        b("awning" if i % 2 else "trim").box((w / n, depth, 0.05), (x - w / 2 + (i + 0.5) * w / n, y - depth / 2, z - 0.22), (24, 0, 0), bevel=0.01)


def site(function):
    SITES.append(function)
    return function


SITES = []


@site
def bakery(b):
    house(b, 7, 5.6, 2, "gable", "cream", "shop")
    awning(b, -2.3, -2.85, 2.45, 2.2)
    awning(b, 2.3, -2.85, 2.45, 2.2)
    b("door").box((3.2, 0.12, 0.6), (0, -2.98, 2.75), bevel=0.03)
    b("brass").rock(0.24, (0, -3.1, 2.76), 0.7)
    if RUINED:
        rubble(b, 2.8, -4.0, 1.7, 26)
    else:
        for x in (-2.6, 2.4):
            b("wood").box((1.5, 0.7, 0.5), (x, -3.9, 0.25), bevel=0.02)
            for i in range(5):
                b("bread").rock(0.18, (x - 0.55 + i * 0.27, -3.9, 0.56), 0.7)
        tree(b, 5.2, 1.0, 4.2)


@site
def repair_shop(b):
    house(b, 9, 6.5, 1, "flat", "steel", "shop", door=4)
    b("iron").box((3.2, 0.12, 2.1), (-1.8, -3.36, 1.05), bevel=0.02)
    for k in range(5):
        b("steel").box((3.1, 0.06, 0.05), (-1.8, -3.45, 0.35 + k * 0.38))
    if RUINED:
        rubble(b, 3.4, -4.6, 1.8, 24)
        b("rust").box((3.4, 1.5, 0.6), (-2.2, -5.2, 0.55), (0, 6, 12), bevel=0.12)
        b("rust").box((1.7, 1.3, 0.55), (-2.3, -5.2, 1.05), (0, 6, 12), bevel=0.14)
    else:
        b("accent").box((3.4, 1.5, 0.6), (-2.2, -5.4, 0.65), (0, 0, 8), bevel=0.12)
        b("glass").box((1.7, 1.3, 0.55), (-2.0, -5.4, 1.18), (0, 0, 8), bevel=0.14)
        for x, y in ((-3.3, -6.1), (-1.1, -5.9), (-3.4, -4.8), (-1.2, -4.6)):
            b("dark").tube(0.32, 0.32, 0.22, (x, y, 0.32), (90, 0, 8), sides=12)
        for k in range(3):
            b("dark").tube(0.36, 0.36, 0.2, (3.6, -4.4, k * 0.21), sides=12)


@site
def water_tower(b):
    lean = 7 if RUINED else 0
    base = matrix(rot=(0, lean, 0))
    for sx in (-1, 1):
        for sy in (-1, 1):
            b("rust" if RUINED else "iron").box((0.24, 0.24, 7.4), m=base @ matrix((sx * 1.7, sy * 1.7, 3.6), (sy * 5, -sx * 5, 0)))
    for z in (2.2, 4.6):
        for sy in (-1, 1):
            b("rust" if RUINED else "iron").box((3.6, 0.12, 0.12), m=base @ matrix((0, sy * 1.6, z), (0, 14, 0)))
            b("rust" if RUINED else "iron").box((0.12, 3.6, 0.12), m=base @ matrix((sy * 1.6, 0, z), (14, 0, 0)))
    b("wood").tube(2.5, 2.5, 0.2, m=base @ matrix((0, 0, 7.1)), sides=16)
    n = 18
    for i in range(n):
        if RUINED and i in (13, 14):
            continue
        a = 2 * math.pi * i / n
        b("steel" if not RUINED else "wood").box((0.76, 0.14, 2.9), m=base @ matrix((2.1 * math.cos(a), 2.1 * math.sin(a), 8.7), (0, 0, math.degrees(a) + 90)), jitter=0.01)
    b("accent" if not RUINED else "rust").tube(2.5, 0.15, 1.4, m=base @ matrix((0, 0, 10.15)), sides=16)
    for z in (7.7, 9.6):
        b("iron").tube(2.24, 2.24, 0.12, m=base @ matrix((0, 0, z)), sides=18)
    b("steel").tube(0.18, 0.18, 7.2, (0, 0, 0), sides=8)
    if RUINED:
        rubble(b, 2.4, -2.6, 1.6, 16)
    else:
        b("water").tube(1.5, 1.5, 0.12, (0, -4.2, 0.2), sides=18)
        for i in range(12):
            a = i * math.pi / 6
            b("stone").box((0.82, 0.3, 0.5), (1.6 * math.cos(a), -4.2 + 1.6 * math.sin(a), 0.25), (0, 0, math.degrees(a) + 90), bevel=0.04)
        tree(b, 4.4, 1.4, 4)


@site
def corner_house(b):
    house(b, 6, 6, 3, "gable", "rose", "window")
    if RUINED:
        rubble(b, 2.8, -4.2, 1.7, 26)
    else:
        for i in range(8):
            b("trim").box((0.12, 0.1, 0.8), (-3.4 + i * 0.95, -4.6, 0.4))
        b("trim").box((7, 0.06, 0.1), (0, -4.55, 0.55))
        tree(b, -4.3, 0.5, 4.4)
        for i in range(6):
            b("flower").rock(0.2, (-2.8 + i * 0.4, -4.0, 0.2))


@site
def power_station(b):
    house(b, 9.5, 6.5, 2, "flat", "brick", "window")
    for i, x in enumerate((-2.8, 0.2)):
        tall = 7 if not (RUINED and i) else 3.2
        b("brick").tube(0.8, 0.55, tall, (x, 1.6, 5), sides=12)
        if tall > 4:
            b("trim").tube(0.64, 0.62, 0.5, (x, 1.6, 10.7), sides=12)
    if RUINED:
        rubble(b, 3.4, -4.6, 2, 30)
        for i in range(3):
            b("rust").tube(0.4, 0.4, 2.8, (-4.0 + i * 0.9, -4.7, 0.42), (90, 0, 14 * i), sides=10)
    else:
        for i in range(4):
            for j in range(2):
                b("panel").box((1.7, 1.1, 0.08), (-3.3 + i * 2.1, -2.0 + j * 1.5, 5.75), (28, 0, 0), bevel=0.01)
        for i in range(3):
            b("steel").box((1.0, 0.9, 1.3), (-3.4 + i * 1.5, -4.4, 0.65), bevel=0.05)
            b("brass").tube(0.08, 0.08, 0.5, (-3.4 + i * 1.5, -4.4, 1.3), sides=8)


@site
def apartments(b):
    if RUINED:
        house(b, 8.4, 6.8, 6, "flat", "concrete", "window", damage=0.42)
        for i in range(8):
            b("stone").box((1.5, 0.9, 0.12), (-3.0 + (i % 4) * 2.0, -3.8, 2.6 + (i // 4) * 2.5 + (i % 2) * 2.5), (RNG.uniform(-10, 25), 0, 0), jitter=0.03)
        rubble(b, 2.6, -5.2, 2.2, 40)
        return
    house(b, 8.4, 6.8, 3, "flat", "cream", "shop")
    house(b, 4.6, 4.6, 4, "flat", "sage", "window", -1.8, 1.0)
    for f in (1, 2):
        for x in (-2.8, 0, 2.8):
            b("wood").box((1.9, 1.0, 0.12), (x, -3.95, f * STOREY + 0.1), bevel=0.02)
            b("trim").box((1.9, 0.06, 0.6), (x, -4.42, f * STOREY + 0.45), bevel=0.01)
            b("leaf").rock(0.3, (x + 0.6, -4.1, f * STOREY + 0.5))
    tree(b, 5.4, -2.2, 3.8)


@site
def clinic(b):
    house(b, 8.6, 6, 2, "flat", "white", "window")
    b("teal").box((2.6, 1.6, 0.18), (0, -3.7, 2.6), bevel=0.05)
    for x in (-1.1, 1.1):
        b("trim").tube(0.09, 0.09, 2.5, (x, -4.3, 0), sides=8)
    # A heart, because the cross emblems are protected signs.
    heart = [(0, -0.55), (0.55, 0.05), (0.52, 0.36), (0.28, 0.5), (0, 0.28), (-0.28, 0.5), (-0.52, 0.36), (-0.55, 0.05)]
    for i in range(len(heart)):
        b("teal").prism([(0, 0), heart[i], heart[(i + 1) % len(heart)]], 0.14, matrix((2.9, -3.12, 4.2)), var=0.5)
    if RUINED:
        rubble(b, 3.0, -4.6, 1.7, 24)
    else:
        for x in (-3.4, 3.4):
            tree(b, x, -4.6, 2.8)


@site
def town_hall(b):
    house(b, 9.6, 6.4, 2, "gable", "stone_wall", "window")
    t = matrix((-2.6 if not RUINED else -2.6, -1.6, 0), (0, 3 if RUINED else 0, 0))
    height = 11.5 if not RUINED else 9.6
    b("stone_wall").box((2.9, 2.9, height), m=t @ matrix((0, 0, height / 2)), bevel=0.05)
    for z in (5.2, height - 0.1):
        b("stone").box((3.25, 3.25, 0.26), m=t @ matrix((0, 0, z)), bevel=0.05)
    for angle in (0, 90):
        f = t @ matrix(rot=(0, 0, angle)) @ matrix((0, -1.5, height - 1.6))
        b("trim").tube(1.05, 1.05, 0.12, m=f @ matrix(rot=(90, 0, 0)), sides=20)
        b("iron").box((0.1, 0.1, 0.75), m=f @ matrix((0, -0.16, 0.0), (0, 230, 0)) @ matrix((0, 0, 0.3)))
        b("iron").box((0.08, 0.1, 0.95), m=f @ matrix((0, -0.18, 0.0), (0, 240 if RUINED else 0, 0)) @ matrix((0, 0, 0.4)))
    if RUINED:
        for i in range(4):
            b("wood").box((0.16, 0.16, 2.2), m=t @ matrix((RNG.uniform(-1, 1), RNG.uniform(-1, 1), height + 0.8), (RNG.uniform(-25, 25), RNG.uniform(-25, 25), 0)))
        rubble(b, 3.2, -4.6, 1.9, 30)
    else:
        b("accent").tube(2.1, 0.1, 2.6, m=t @ matrix((0, 0, height)) @ matrix(rot=(0, 0, 45)), sides=4)
        b("brass").rock(0.24, (-2.6, -1.6, height + 2.7), 1.0)
        b("stone").box((2.6, 1.4, 0.3), (0.0, -3.9, 0.15), bevel=0.05)


@site
def market(b):
    for x in (-4, -1.35, 1.35, 4):
        for y in (-2.6, 2.6):
            if RUINED and x > 3 and y < 0:
                continue
            b("wood").box((0.26, 0.26, 3.1), (x, y, 1.55), (RNG.uniform(-5, 5) if RUINED else 0, 0, 0), bevel=0.03)
    for side in (-1, 1):
        n = 12
        for i in range(n):
            if RUINED and (RNG.random() < 0.3 or (side < 0 and 7 < i < 11)):
                continue
            b("awning" if i % 2 else "trim").box((9.6 / n, 3.6, 0.08), (-4.8 + (i + 0.5) * 9.6 / n, side * 1.65, 3.75), (-side * 24, 0, RNG.uniform(-4, 4) if RUINED else 0), bevel=0.01)
    b("wood").box((9.4, 0.2, 0.2), (0, 0, 4.4), bevel=0.03)
    for i, x in enumerate((-3.2, 0, 3.2)):
        if RUINED:
            b("wood").box((2.0, 1.0, 0.12), (x, -1.2, 0.5), (RNG.uniform(-20, 20), RNG.uniform(-25, 25), 0))
            continue
        b("wood").box((2.2, 1.1, 0.75), (x, -1.4, 0.38), bevel=0.03)
        for k in range(10):
            b(("flower", "bread", "leaf")[(i + k // 5) % 3]).rock(0.17, (x - 0.85 + (k % 5) * 0.42, -1.65 + (k // 5) * 0.42, 0.85))
    if RUINED:
        rubble(b, 2.8, -2.8, 2, 26)


@site
def school(b):
    house(b, 10.4, 6, 2, "gable", "ochre", "window")
    b("trim").box((1.7, 1.7, 1.5), (0, 0, 7.6), (0, 6 if RUINED else 0, 0), bevel=0.04)
    b("tile").tube(1.5, 0.1, 1.3, (0, 0, 8.35), (0, 6 if RUINED else 0, 45), sides=4)
    b("brass").tube(0.42, 0.2, 0.5, (0, -0.9, 7.4), sides=10)
    if RUINED:
        rubble(b, 3.4, -4.4, 1.9, 28)
    else:
        for x in (-4.0, -2.4):
            b("iron").tube(0.06, 0.06, 2.0, (x, -4.6, 0), sides=6)
        b("iron").box((1.8, 0.1, 0.1), (-3.2, -4.6, 2.0))
        b("wood").box((0.6, 0.3, 0.06), (-3.2, -4.6, 0.6))
        for x in (-3.42, -2.98):
            b("iron").box((0.03, 0.03, 1.4), (x, -4.6, 1.3))
        tree(b, 4.4, -4.4, 3.4)


@site
def theatre(b):
    house(b, 9, 7, 2, "flat", "plum", "blank")
    b("trim").prism([(-4.6, 5.0), (4.6, 5.0), (4.6, 5.8), (2.2, 6.6), (0, 7.3), (-2.2, 6.6), (-4.6, 5.8)], 0.4, matrix((0, -3.5, 0), (0, 5 if RUINED else 0, 0)))
    b("accent").box((5.2, 1.7, 0.55), (0, -4.2, 2.9), (0, -7 if RUINED else 0, 0), bevel=0.05)
    for i in range(13):
        if not RUINED or RNG.random() < 0.3:
            b("lamp" if not RUINED else "dark").rock(0.1, (-2.4 + i * 0.4, -5.1, 2.9), 1.0)
    for x in (-3.5, 3.5):
        b("stone").tube(0.34, 0.28, 4.4, (x, -3.75, 0.2), sides=12)
    if RUINED:
        rubble(b, 2.8, -5.0, 2, 32)
    else:
        for i in range(6):
            b("rose").box((0.62, 0.34, 0.08), (0, -4.0 - i * 0.34, 0.06), bevel=0.01)


@site
def homes(b):
    for i, (x, paint) in enumerate(((-3.4, "teal"), (0, "ochre"), (3.4, "rose"))):
        house(b, 3.3, 5.2, 2 + i % 2, "gable", paint, "window", x, 0.3 * i, door=0)
    if RUINED:
        rubble(b, 3.0, -4.0, 1.8, 26)
    else:
        for x in (-4.6, -1.4, 1.9):
            b("leaf").rock(0.42, (x, -3.6, 0.35))
        tree(b, 5.9, -1.0, 3.6)


def materials():
    r = RUINED
    grime = 0.6 if r else 0.2

    def wall(name, base, dull, **more):
        return surface(name, dull if r else base, dull if r else base, 0.88, scale=0.7, bump=0.2, grime=grime, wear=0xD8CDB8, wear_amount=0.5, variation=0.05, **more)
    return {
        "cream": wall("Cream", 0xF3DDB2, 0xA89D88), "rose": wall("Rose", 0xDE8F7C, 0x9A7F76), "steel": surface("Steel", 0x7F98A8 if not r else 0x737B80, 0x6B8494 if not r else 0x5F666A, 0.55, scale=1.5, bump=0.1, grime=grime, variation=0.06),
        "white": wall("White", 0xF4F0E4, 0xA5A49C), "stone_wall": wall("StoneWall", 0xE2D2B0, 0x9B9484), "ochre": wall("Ochre", 0xEDBE62, 0xA29070),
        "plum": wall("Plum", 0x8E5A7A, 0x776B73), "sage": wall("Sage", 0xA9C08F, 0x8C9180), "teal": wall("Teal", 0x5FA89E, 0x758A86), "concrete": wall("Concrete", 0xC2BCB0, 0x99958D),
        "brick": surface("Brick", 0xB9603F if not r else 0x96604B, 0x96492F if not r else 0x7A4C3C, 0.9, scale=3, bump=0.4, grime=grime, wear=0xD9A088, variation=0.25),
        "stone": surface("Stone", 0xD9CFBC if not r else 0x97928A, 0xC3B79F if not r else 0x7F7B74, 0.85, scale=1.6, bump=0.3, grime=grime, variation=0.12),
        "tile": surface("RoofTile", 0xD66C43 if not r else 0x94604E, 0xB24E31 if not r else 0x74483B, 0.75, scale=1.2, bump=0.2, grime=grime, variation=0.3),
        "trim": surface("Trim", 0xFFF4DF if not r else 0xA39C8D, 0xF2E2C4 if not r else 0x8A8375, 0.6, scale=2, bump=0.05, grime=grime, variation=0.06),
        "accent": surface("Accent", 0x2F7F79 if not r else 0x64716E, 0x276B66 if not r else 0x55605E, 0.55, scale=2, bump=0.05, grime=grime, variation=0.08),
        "wood": surface("Wood", 0xA8713F if not r else 0x7C6650, 0x855530 if not r else 0x5F4D3D, 0.8, scale=2.5, bump=0.3, grime=grime, variation=0.22),
        "door": surface("Door", 0xB4472F if not r else 0x6B4B3A, 0x993A27 if not r else 0x573D31, 0.5, scale=2, bump=0.1, grime=grime, variation=0.06),
        "awning": surface("Awning", 0xD24B35 if not r else 0x8B5548, 0xBC3E2B if not r else 0x74463C, 0.9, scale=2, bump=0.05, grime=grime * 0.6, variation=0.05),
        "iron": surface("Iron", 0x3D474D, 0x2E363B, 0.5, scale=4, bump=0.1, grime=0.3, variation=0.06),
        "rust": surface("Rust", 0x8A5A44, 0x6B4536, 0.85, scale=3, bump=0.3, grime=0.4, variation=0.15),
        "brass": surface("Brass", 0xE0A93B if not r else 0x8C7748, 0xC98F2C if not r else 0x75643F, 0.4, scale=3, bump=0.05, grime=0.2, variation=0.05),
        "glass": surface("Pane", 0x9CC9D6, 0x7FB4C6, 0.2, scale=0.8, bump=0, grime=0, variation=0.15),
        "lamp": surface("LitPane", 0xFFD58A, 0xFFC262, 0.4, scale=1, bump=0, grime=0, variation=0.08),
        "dark": surface("Dark", 0x2E2B29, 0x232120, 0.9, scale=1, bump=0, grime=0, variation=0.1),
        "panel": surface("Solar", 0x24507F, 0x1C3F68, 0.3, scale=3, bump=0, grime=0, wear=0x9CC4E4, variation=0.05),
        "bark": surface("Bark", 0x7A5638 if not r else 0x5F5146, 0x5F432C if not r else 0x4C4138, 0.95, scale=3, bump=0.5, grime=0.2),
        "leaf": surface("Leaves", 0x7FB84A, 0x4F923C, 0.8, scale=1.6, bump=0.2, grime=0, variation=0.35),
        "grass": surface("Grass", 0x86B850, 0x669A42, 0.95, scale=1.5, bump=0.2, grime=0, variation=0.1),
        "flower": surface("Flowers", 0xF05F7E, 0xFFB03B, 0.7, scale=6, bump=0, grime=0, variation=0.3),
        "bread": surface("Bread", 0xDB9646, 0xB86E2A, 0.65, scale=4, bump=0.1, grime=0, variation=0.2),
        "water": surface("Water", 0x4FB3C8, 0x3C9DB8, 0.1, scale=1.2, bump=0, grime=0, variation=0),
    }


# Ground --------------------------------------------------------------------

STREET_X, STREET_Y = (-32.5, -16, 0, 16, 32.5), (-22.5, -6, 10, 26)


def ground(b):
    """Streets, pavements, lots and the river, in one mesh with its origin at the city's centre."""
    b("asphalt").box((74, 60, 0.4), (0, 1, -0.32), bevel=0.02, var=0.5)
    for x in (-24, -8, 8, 24):
        for y in (-14, 2, 18):
            b("paving").box((13.6, 12.6, 0.16), (x, y, -0.06), bevel=0.05, var=0.5)
            for k in range(9):
                b("paving").box((1.38, 1.5, 0.08), (x - 6 + k * 1.5, y - 5.4, 0.05), jitter=0.01)
            b("grass").box((12.4, 7.6, 0.12), (x, y + 2.2, 0.02), bevel=0.04, var=0.5)
            for k in range(26):
                px, py = x + RNG.uniform(-6, 6), y + RNG.uniform(-1.4, 5.8)
                b("grass").tube(0.09, 0.0, RNG.uniform(0.2, 0.42), (px, py, 0.05), (RNG.uniform(-14, 14), RNG.uniform(-14, 14), 0), sides=3)
    for y in STREET_Y:
        for k in range(24):
            if not RUINED or RNG.random() < 0.45:
                b("line").box((1.2, 0.14, 0.02), (-35 + k * 3, y, -0.11), var=0.5)
    for x in STREET_X[1:-1]:
        for k in range(16):
            if not RUINED or RNG.random() < 0.45:
                b("line").box((0.14, 1.2, 0.02), (x, -22 + k * 3, -0.11), var=0.5)
    for y in STREET_Y[:3]:
        for x in STREET_X[1:-1]:
            for k in range(5):
                if not RUINED or RNG.random() < 0.4:
                    b("line").box((0.34, 1.5, 0.02), (x - 1.0 + k * 0.5, y + 2.1, -0.1), var=0.5)
    b("water").box((74, 7, 0.1), (0, 34, -0.35), var=0.5)
    for x in range(-36, 37, 2):
        b("stone").box((1.94, 0.6, 0.8), (x, 30.4, -0.02), bevel=0.05, jitter=0.03)
    if RUINED:
        for k in range(60):
            b("crack").prism(blob(0, 0, RNG.uniform(0.5, 1.4), RNG.uniform(0.2, 0.7), 9, 0.4), 0.02,
                             matrix((RNG.uniform(-35, 35), RNG.choice(STREET_Y) + RNG.uniform(-1.4, 1.4), -0.11), (90, 0, RNG.uniform(0, 180))))
        for k in range(16):
            rubble(b, RNG.uniform(-33, 33), RNG.choice(STREET_Y) + RNG.uniform(-1, 1), 0.9, 7)
    else:
        for y in STREET_Y[:3]:
            for x in (-20, -4, 4, 20):
                b("iron").tube(0.07, 0.05, 2.9, (x, y + 1.75, 0), sides=6)
                b("lamp").rock(0.24, (x, y + 1.75, 3.05), 1.0)
        for i in range(14):
            tree(b, -33 + i * 5, 28.8, RNG.uniform(2.8, 3.6))


def ground_materials():
    mats = materials()
    r = RUINED
    mats.update(
        asphalt=surface("Asphalt", 0x6C6B69 if r else 0x7C828A, 0x5A5957 if r else 0x6E747C, 0.95, scale=0.5, bump=0.4, grime=0.4 if r else 0.1, variation=0),
        paving=surface("Paving", 0x96928A if r else 0xDCCFB6, 0x7E7A73 if r else 0xC8B99C, 0.9, scale=0.8, bump=0.3, grime=0.5 if r else 0.15, variation=0.14),
        grass=surface("Lawn", 0x8C8455 if r else 0x86B850, 0x6F6A45 if r else 0x669A42, 0.95, scale=0.6, bump=0.3, grime=0.1, variation=0.2),
        line=surface("Line", 0xA8A59C if r else 0xF6EFDC, 0x96938B if r else 0xF6EFDC, 0.9, scale=2, bump=0, grime=0, variation=0),
        water=surface("River", 0x5B6350 if r else 0x4FB3C8, 0x47493B if r else 0x3C9DB8, 0.3 if r else 0.1, scale=0.5, bump=0, grime=0, variation=0),
        crack=surface("Crack", 0x47423B, 0x5A5238, 0.95, scale=1, bump=0, grime=0, variation=0.2))
    return mats


def main():
    global RUINED
    kit.GAME = True
    if sys.argv[2] == "layout":
        places = [dict(id=k, x=v[0], z=v[1], work=v[2], opensAfter=v[3]) for k, v in LAYOUT.items()]
        with open(sys.argv[1], "w", encoding="utf-8") as out:
            json.dump({"places": places}, out, indent=2)
        return
    mode = sys.argv.pop(2)
    RUINED = mode.endswith("ruined")
    state = "Ruined" if RUINED else "Restored"
    debris.COLUMNS, debris.SPACING = 4, 22
    if mode.startswith("ground"):
        ground.__name__ = "Ground_" + state
        produce("CityGround_" + state, [ground], ground_materials, standing=True, view=74)
        return
    assert {s.__name__ for s in SITES} == set(LAYOUT), "every place needs a model and a spot"
    for s in SITES:
        s.__name__ = f"{s.__name__}_{state}"
    produce("City_" + state, SITES, materials, standing=True, view=70)


if __name__ == "__main__":
    main()
