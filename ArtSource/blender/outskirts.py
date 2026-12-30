"""The land around Green Valley: river, far bank, hills, woods, fields, farms and the roads out.

    python outskirts.py OUTPUT_FOLDER ruined|restored [texture size] [samples]

One mesh with its origin at the city's centre; the city ground of city.py lies in its flat middle.
The game's camera looks from +x and -y, so those sides stay low and the hills stand behind the city.
"""
import math
import sys

import bpy  # noqa: F401  (must load before bmesh, which kit needs)
from mathutils import Matrix, noise

import city
import debris
import kit
from debris import produce
from kit import RNG, matrix, surface

STEP, WEST, EAST, SOUTH, NORTH = 4, -152, 132, -132, 156
SOUTH_ROAD = city.STREET_Y[0]
NORTH_ROAD = city.STREET_X[2]


def smooth(a, b, v):
    t = max(0.0, min(1.0, (v - a) / (b - a)))
    return t * t * (3 - 2 * t)


def river(x):
    """The middle of the river; straight beside the city."""
    out = smooth(38, 130, abs(x))
    return 34 + out * (22 if x < 0 else -4) + 7 * out * math.sin(x * 0.045)


def road(x, y):
    """Distance to the nearest road out of the city."""
    near = abs(y - SOUTH_ROAD)
    if y < 0:
        near = min(near, abs(x - NORTH_ROAD))
    if y > 28:
        near = min(near, abs(x - NORTH_ROAD - 10 * smooth(50, 140, y)))
    return near


def height(x, y):
    bumps = noise.noise((x * 0.021, y * 0.021, 3.1)) * 0.6 + noise.noise((x * 0.05, y * 0.05, 7.7)) * 0.25 + 0.35
    hills = smooth(46, 130, y) * 24 + smooth(48, 140, -x) * 15 * smooth(-90, 0, y) + smooth(60, 130, x) * 3 * smooth(-40, 60, y)
    town = max(smooth(37, 52, abs(x)), smooth(30, 44, -y), smooth(38, 50, y))
    h = (bumps * (1.6 + hills * 0.75) + hills * 0.45) * town
    h *= 0.25 + 0.75 * smooth(3, 16, road(x, y)) if y < 60 else 0.55 + 0.45 * smooth(3, 16, road(x, y))
    bank = abs(y - river(x))
    if abs(x) > 37 or y > 34:
        h = h * smooth(4.5, 15, bank) - 1.6 * (1 - smooth(2.6, 6.2, bank))
    return h - 0.24


def kind(x, y):
    if road(x, y) < 2.6 and abs(y - river(x)) > 5:
        return "track"
    if wood(x, y) > 0.1:
        return "moss"
    if -118 < y < -34 and abs(x - NORTH_ROAD) > 6 and noise.noise((round(x / 26) * 1.7, round(y / 20) * 2.3, 0.5)) > 0.02:
        return "crop" if int((x + 400) // 4) % 2 else "soil"
    return "meadow"


def wood(x, y):
    behind = max(smooth(50, 74, y), smooth(56, 84, -x) * smooth(-70, -20, y))
    return behind * (noise.noise((x * 0.03, y * 0.03, 11.0)) + 0.34) if road(x, y) > 7 and abs(y - river(x)) > 11 else 0


def land(b):
    nx, ny = (EAST - WEST) // STEP, (NORTH - SOUTH) // STEP

    def at(i, j):
        x, y = WEST + i * STEP, SOUTH + j * STEP
        if 0 < i < nx and 0 < j < ny and (abs(x) > 40 or not -34 < y < 42) and road(x, y) > 5:
            x, y = x + noise.noise((i * 0.9, j * 0.9, 1.0)) * 1.8, y + noise.noise((i * 0.9, j * 0.9, 5.0)) * 1.8
        return x, y, height(x, y)
    groups = {}
    for i in range(nx):
        for j in range(ny):
            quad = [at(i, j), at(i + 1, j), at(i + 1, j + 1), at(i, j + 1)]
            cx, cy = sum(q[0] for q in quad) / 4, sum(q[1] for q in quad) / 4
            if abs(cx) < 34 and -26 < cy < 34:
                continue  # under the city's own ground
            groups.setdefault(kind(cx, cy), []).append(quad)
    for name, quads in groups.items():
        index, verts, faces = {}, [], []
        for quad in quads:
            face = []
            for v in quad:
                if v not in index:
                    index[v] = len(verts)
                    verts.append(v)
                face.append(index[v])
            faces.append(face)
        b(name)._add(verts, faces, Matrix(), 0.5, sheet=True)
    # Water as a ribbon, so that its edge is round. The city's ground has its own piece in the middle.
    xs = list(range(WEST, EAST + 1, 6))
    for left, right in zip(xs, xs[1:]):
        if left >= -37 and right <= 37:
            continue
        a, c = river(left), river(right)
        b("water")._add([(left, a - 7, -0.62), (right, c - 7, -0.62), (right, c + 7, -0.62), (left, a + 7, -0.62)], [[0, 1, 2, 3]], Matrix(), 0.5, sheet=True)


def bridge(b):
    x = NORTH_ROAD
    b("stone").box((5.4, 13, 0.5), (x, 34.5, 0.02), bevel=0.05)
    b("track").box((4.2, 13.4, 0.1), (x, 34.5, 0.3))
    for s in (-1, 1):
        for k in range(7):
            if not city.RUINED or RNG.random() < 0.6:
                b("stone").box((0.45, 1.6, 0.85), (x + s * 2.45, 28.9 + k * 1.86, 0.62), jitter=0.05)
        for y in (31.6, 37.4):
            b("stone").box((0.9, 1.3, 2.2), (x + s * 2.0, y, -1.0), jitter=0.05)


def pine(b, x, y, tall):
    z = height(x, y) - 0.2
    b("bark").tube(0.22, 0.16, tall * 0.3, (x, y, z), sides=4)
    if city.RUINED and RNG.random() < 0.35:
        b("bark").tube(0.16, 0.02, tall * 0.7, (x, y, z + tall * 0.28), (RNG.uniform(-6, 6), RNG.uniform(-6, 6), 0), sides=4)
        return
    for k, (r, at) in enumerate(((0.3, 0.2), (0.23, 0.46), (0.15, 0.7))):
        b("pine").tube(tall * r, 0.02, tall * 0.36, (x, y, z + tall * at), (0, 0, RNG.uniform(0, 60)), sides=4)


def round_tree(b, x, y, tall):
    z = height(x, y) - 0.2
    b("bark").tube(0.2, 0.12, tall * 0.5, (x, y, z), sides=4)
    if city.RUINED:
        for k in range(3):
            b("bark").tube(0.09, 0.02, tall * 0.45, (x, y, z + tall * 0.42), (RNG.uniform(-45, 45), RNG.uniform(-45, 45), 0), sides=3)
        return
    b("leaf").rock(tall * 0.27, (x, y, z + tall * 0.68), 1.0)
    b("leaf").rock(tall * 0.19, (x + tall * 0.17, y - 0.2, z + tall * 0.56), 1.0)


def farm(b, x, y, turn, paint):
    m = matrix((x, y, height(x, y) - 0.1), (0, 0, turn))
    b(paint).box((7, 5, 3), m=m @ matrix((0, 0, 1.5)), bevel=0.04)
    b(paint).prism([(-2.5, 3), (2.5, 3), (0, 5)], 7, m @ matrix(rot=(0, 0, 90)))
    for s in (-1, 1):
        for k in range(4):
            if city.RUINED and RNG.random() < 0.4:
                continue
            b("tile").box((1.9, 3.5, 0.14), m=m @ matrix((-2.85 + k * 1.9, s * 1.42, 3.98), (-s * 38.7, 0, 0)), jitter=0.03)
    b("door").box((1.2, 0.12, 2), m=m @ matrix((-1.6, -2.55, 1)))
    for k in (0.4, 2.2):
        b("dark" if city.RUINED else "lamp").box((1, 0.12, 1), m=m @ matrix((k, -2.55, 1.7)))


def posts(b):
    """A fence and power poles along the road into the city."""
    for k in range(9):
        for s in (-1, 1):
            x, y = s * (48 + k * 11), SOUTH_ROAD + 4.6
            lean = RNG.uniform(-16, 16) if city.RUINED else 0
            m = matrix((x, y, height(x, y)), (lean, lean * 0.6, 0))
            b("bark").tube(0.13, 0.1, 5.6, m=m, sides=4)
            b("bark").box((0.12, 1.9, 0.14), m=m @ matrix((0, 0, 5)))


def outskirts(b):
    land(b)
    bridge(b)
    posts(b)
    count = 0
    for i in range(-37, 33):
        for j in range(-32, 39):
            x, y = i * 4 + RNG.uniform(-1.6, 1.6), j * 4 + RNG.uniform(-1.6, 1.6)
            w = wood(x, y)
            if w > 0.1 and RNG.random() < 0.06 + w * 0.62:
                (pine if noise.noise((x * 0.05, y * 0.05, 2.0)) > -0.12 else round_tree)(b, x, y, RNG.uniform(5.2, 8.6))
                count += 1
    for _ in range(170):
        x, y = RNG.uniform(WEST + 6, EAST - 6), RNG.uniform(SOUTH + 6, 28)
        if (abs(x) < 42 and y > -34) or road(x, y) < 6 or kind(x, y) != "meadow" or abs(y - river(x)) < 9:
            continue
        if RNG.random() < 0.45:
            round_tree(b, x, y, RNG.uniform(3.4, 5))
            count += 1
        else:
            b("leaf" if not city.RUINED else "stone").rock(RNG.uniform(0.5, 1.1), (x, y, height(x, y) + 0.2), 0.7)
    print("trees", count, flush=True)
    for x, y, turn, paint in ((-62, -40, 12, "cream"), (58, -44, -20, "rose"), (74, 8, 8, "white"), (-20, 58, 6, "cream"), (46, 60, -14, "ochre"), (-86, 14, 20, "white")):
        farm(b, x, y, turn, paint)


def materials():
    mats, r = city.ground_materials(), city.RUINED

    def field(name, base, second, dull, dull2, variation=0.06):
        return surface(name, dull if r else base, dull2 if r else second, 0.95, scale=0.12, bump=0, grime=0, variation=variation)
    mats.update(
        meadow=field("Meadow", 0x93C158, 0x79AC4A, 0x8C8660, 0x777452), moss=field("ForestFloor", 0x5E9446, 0x4C7F3D, 0x6B6A4E, 0x5B5C45),
        crop=field("Crop", 0xE3C257, 0xD2AF48, 0x867C58, 0x766E4E), soil=field("Soil", 0xA9BE52, 0x98AE48, 0x6F6552, 0x625A49),
        track=field("Track", 0xD9C49C, 0xC8B188, 0x807A6E, 0x716C61), pine=field("Pine", 0x3F7F4C, 0x336B43, 0x5D6650, 0x4F5846, 0.25))
    return mats


if __name__ == "__main__":
    kit.GAME = True
    mode = sys.argv.pop(2)
    city.RUINED = mode == "ruined"
    debris.COLUMNS, debris.SPACING = 1, 1
    outskirts.__name__ = "Outskirts_" + mode.capitalize()
    produce("CityOutskirts_" + mode.capitalize(), [outskirts], materials, standing=True, view=250)
