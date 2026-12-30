"""The bakery of Green Valley, ruined or restored.

    python bakery.py ruined|restored OUTPUT.png [samples] [width]
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402
import kit  # noqa: E402
from kit import RNG, Part, blob, cutter, inside, matrix, surface  # noqa: E402

W, D = 7.0, 5.6           # Footprint
GROUND, UPPER = 3.1, 2.8  # Storey heights
EAVE = GROUND + UPPER
PITCH = math.radians(41)
WALL = 0.32


class Bakery:
    def __init__(self, ruined):
        self.ruined = ruined
        self.col = bpy.context.scene.collection
        self.parts = {}
        r = ruined
        g = 0.75 if r else 0.22
        self.mat = {
            "plaster": surface("Plaster", 0xB3A68F if r else 0xF3DDB2, 0x8C8272 if r else 0xE9C893, 0.88, scale=1.1, bump=0.35, grime=g, wear=0xCBB99A if r else 0xFFF1D6, wear_amount=0.5, variation=0.05),
            "lower": surface("LowerWall", 0x6E7A70 if r else 0x4F8A78, 0x59625B if r else 0x3F7567, 0.7, scale=1.6, bump=0.25, grime=g, wear=0xA89A80, wear_amount=0.9 if r else 0.35, variation=0.12),
            "brick": surface("Brick", 0xA85A3E, 0x8A4631, 0.9, scale=5, bump=0.5, grime=g * 0.8, wear=0xD08F70, variation=0.3),
            "mortar": surface("Mortar", 0x9A9083, 0x7F766A, 0.95, scale=4, bump=0.6, grime=g),
            "stone": surface("Stone", 0xBDB4A2, 0x9F9685, 0.85, scale=2.2, bump=0.4, grime=g * 0.9, wear=0xDDD5C3, variation=0.18),
            "tile": surface("RoofTile", 0x9A5A44 if r else 0xD0673F, 0x7C4738 if r else 0xB24E31, 0.75, scale=2.4, bump=0.3, grime=g * 0.8, wear=0xE6A27C, wear_amount=0.45, variation=0.34),
            "wood": surface("Timber", 0x7C6650 if r else 0x9B6A3F, 0x5F4D3D if r else 0x7C5230, 0.8, scale=3, bump=0.45, grime=g * 0.8, wear=0xC2A27B, wear_amount=0.7, variation=0.25),
            "trim": surface("PaintedTrim", 0xA7A090 if r else 0xFFF4DF, 0x8C8576 if r else 0xF2E2C4, 0.55, scale=2, bump=0.12, grime=g * 0.7, wear=0x8A6B4B, wear_amount=0.9 if r else 0.2, variation=0.08),
            "door": surface("Door", 0x6B4B3A if r else 0xB4472F, 0x573D31 if r else 0x993A27, 0.5, scale=2, bump=0.15, grime=g * 0.7, wear=0xC79A72, wear_amount=0.6, variation=0.08),
            "iron": surface("Iron", 0x4A3B33 if r else 0x2E3438, 0x7A4A32 if r else 0x3B4247, 0.55, metal=0.6, scale=6, bump=0.2, grime=0.3, variation=0.05),
            "gold": surface("GoldSeam", 0xE8981C, 0xFFC24A, 0.25, metal=0.9, scale=5, bump=0.1, grime=0, variation=0.05, glow=0.22),
            "sign_gold": surface("Gilding", 0xE2A93B, 0xF3C766, 0.38, metal=0.8, scale=4, bump=0.1, grime=0.15, variation=0.05),
            "awning_a": surface("AwningRed", 0x8B5548 if r else 0xD24B35, 0x74463C if r else 0xBC3E2B, 0.9, scale=2, bump=0.12, grime=g * 0.6, variation=0.05),
            "awning_b": surface("AwningCream", 0xA39B8A if r else 0xFFF0D2, 0x8D8574 if r else 0xF4DFB8, 0.9, scale=2, bump=0.12, grime=g * 0.6, variation=0.05),
            "paving": surface("Paving", 0x8E8A82 if r else 0xC9BDA6, 0x747069 if r else 0xB3A68F, 0.88, scale=1.8, bump=0.35, grime=g * 0.8, wear=0xD8CFBD, wear_amount=0.4, variation=0.16),
            "cobble": surface("Cobble", 0x5F6266 if r else 0x7C7F86, 0x4B4D50 if r else 0x666A72, 0.75, scale=2, bump=0.3, grime=g * 0.7, wear=0x9EA2A8, wear_amount=0.4, variation=0.24),
            "earth": surface("Earth", 0x6A5C49, 0x54483A, 0.98, scale=1.2, bump=0.7, grime=0.3),
            "grass": surface("Grass", 0x8C8455 if r else 0x7FB24B, 0x6F6A45 if r else 0x5C9640, 0.9, scale=1.4, bump=0.3, grime=0.1, variation=0.4, translucent=0.1),
            "leaf": surface("Leaves", 0x7A7A45 if r else 0x74B043, 0x5E6236 if r else 0x4C8E3B, 0.7, scale=1.5, bump=0, grime=0, variation=0.45, translucent=0.15),
            "flower": surface("Flowers", 0xF05F7E, 0xFFB03B, 0.7, scale=9, bump=0, grime=0, variation=0.3),
            "bread": surface("Bread", 0xD08A3E, 0xA85F24, 0.65, scale=5, bump=0.3, grime=0.15, wear=0xF5D59A, wear_amount=0.9, variation=0.25),
            "dark": surface("Interior", 0x3B332C if r else 0x9A7048, 0x2B2622 if r else 0x7D5836, 0.95, scale=2, bump=0.1, grime=0.3),
            "lamp": surface("LampGlow", 0xFFD58A, 0xFFC262, 0.4, grime=0, variation=0, bump=0, glow=6.0),
            "glass": kit.glass("Glass", 0x6F8790 if r else 0xFFE2B5),
            "warm": surface("WarmRoom", 0xE9A860, 0xC47B3A, 0.9, scale=1.5, bump=0, grime=0.3, variation=0.05, glow=0.9),
            "cloth": surface("Curtain", 0xFFF3DC, 0xF1DDB8, 0.9, scale=3, bump=0.1, grime=0.1, variation=0.06, glow=0.25),
        }
        self.hole_front = blob(2.75, EAVE - 0.35, 1.75, 1.75, 22, 0.14)
        self.hole_side = blob(-1.55, EAVE - 0.25, 1.5, 1.35, 20, 0.14)

    def part(self, material, name=None, parent=None):
        key = (material, name)
        if key not in self.parts:
            self.parts[key] = Part(name or self.mat[material].name, self.mat[material], self.col, parent)
        return self.parts[key]

    def finish(self):
        for part in self.parts.values():
            part.build()

    # Walls -----------------------------------------------------------------

    def openings(self):
        """(wall, centre along the wall, bottom, width, height)"""
        return [("front", -2.2, 0.75, 1.9, 1.75), ("front", 2.2, 0.75, 1.9, 1.75), ("front", 0, 0.12, 1.35, 2.4),
                ("front", -2.2, GROUND + 0.75, 1.05, 1.45), ("front", 0, GROUND + 0.75, 1.05, 1.45), ("front", 2.2, GROUND + 0.75, 1.05, 1.45),
                ("side", -1.3, GROUND + 0.75, 1.0, 1.45), ("side", 1.3, GROUND + 0.75, 1.0, 1.45), ("side", 0.9, 0.95, 1.3, 1.5)]

    @staticmethod
    def frame(wall):
        """Local x runs along the wall, y points into the building, z is up."""
        if wall == "front":
            return matrix((0, -D / 2, 0))
        return matrix((W / 2, 0, 0), (0, 0, 90))

    def walls(self):
        cut = []
        for wall, x, z, w, h in self.openings():
            outline = [(x - w / 2, z), (x + w / 2, z), (x + w / 2, z + h), (x - w / 2, z + h)]
            cut.append(cutter(outline, 1.4, self.frame(wall)))
        gable = [(-D / 2, 0), (D / 2, 0), (D / 2, EAVE), (0, EAVE + math.tan(PITCH) * D / 2), (-D / 2, EAVE)]
        holes_core, holes_skin = [], []
        if self.ruined:
            for wall, outline in (("front", self.hole_front), ("side", self.hole_side)):
                cx = sum(p[0] for p in outline) / len(outline)
                cz = sum(p[1] for p in outline) / len(outline)
                holes_core.append(cutter(outline, 1.6, self.frame(wall)))
                wide = [(cx + (x - cx) * RNG.uniform(1.14, 1.42), cz + (z - cz) * RNG.uniform(1.14, 1.42)) for x, z in outline]
                holes_skin.append(cutter(wide, 0.5, self.frame(wall)))
            for wall, x, z, rx, rz in (("front", -3.0, 3.6, 0.5, 0.75), ("front", -1.05, 4.9, 0.42, 0.55), ("side", 2.2, 3.9, 0.55, 0.9),
                                       ("side", -0.6, 1.4, 0.7, 0.5), ("side", 0.2, 6.9, 0.7, 0.5)):
                holes_skin.append(cutter(blob(x, z, rx, rz, 16, 0.25), 0.5, self.frame(wall)))
        else:
            for wall, x, z, rx, rz in (("side", 2.15, 3.7, 0.42, 0.55), ("side", 0.0, 7.0, 0.5, 0.35)):
                holes_skin.append(cutter(blob(x, z, rx, rz, 16, 0.22), 0.5, self.frame(wall)))

        # Structure: a mortar core with real bricks on its face.
        t = WALL
        core = Part("WallCore", self.mat["mortar"], self.col)
        core.prism([(-W / 2, 0), (W / 2, 0), (W / 2, EAVE), (-W / 2, EAVE)], t, self.frame("front") @ matrix((0, t / 2 + 0.05, 0)))
        core.build(False, cut + holes_core)
        back = Part("WallBack", self.mat["dark"], self.col)
        back.prism([(-W / 2, 0), (W / 2, 0), (W / 2, EAVE), (-W / 2, EAVE)], t, matrix((0, D / 2 - t / 2, 0)))
        back.build(False)
        side = Part("SideCore", self.mat["mortar"], self.col)
        side.prism(gable, t, self.frame("side") @ matrix((0, t / 2 + 0.05, 0)))
        side.build(False, cut + holes_core)
        left = Part("LeftCore", self.mat["plaster"], self.col)
        left.prism(gable, t, matrix((-W / 2 + t / 2, 0, 0), (0, 0, 90)))
        left.build(False)

        bricks = self.part("brick")
        bw, bh = 0.44, 0.17
        for wall, half, hole in (("front", W / 2, self.hole_front), ("side", D / 2, self.hole_side)):
            frame = self.frame(wall)
            for row in range(int((EAVE + 2.4) / bh)):
                z = (row + 0.5) * bh
                x = -half + (0 if row % 2 else -bw / 2)
                while x < half:
                    x += bw
                    c = x - bw / 2
                    limit = half if z < EAVE else (0 if wall == "front" else half - (z - EAVE) / math.tan(PITCH))
                    if abs(c) > limit - 0.15 or (self.ruined and inside(hole, c, z)):
                        continue
                    if any(w == wall and abs(c - ox) < ow / 2 + 0.1 and oz - 0.05 < z < oz + oh + 0.05 for w, ox, oz, ow, oh in self.openings()):
                        continue
                    if not self.ruined and wall == "front":
                        continue
                    bricks.box((bw - 0.03, 0.2, bh - 0.025), m=frame @ matrix((c, 0.09, z), (RNG.uniform(-1, 1), 0, RNG.uniform(-1.5, 1.5))), bevel=0.018, jitter=0.006)

        # Skin: painted lower storey, plaster above.
        for wall, outline_low, outline_high in (
                ("front", [(-W / 2, 0.3), (W / 2, 0.3), (W / 2, GROUND - 0.1), (-W / 2, GROUND - 0.1)],
                 [(-W / 2, GROUND), (W / 2, GROUND), (W / 2, EAVE), (-W / 2, EAVE)]),
                ("side", [(-D / 2, 0.3), (D / 2, 0.3), (D / 2, GROUND - 0.1), (-D / 2, GROUND - 0.1)],
                 [(-D / 2, GROUND)] + [(D / 2, GROUND)] + gable[2:])):
            for material, outline in (("lower", outline_low), ("plaster", outline_high)):
                skin = Part(material + wall, self.mat[material], self.col)
                skin.prism(outline, 0.09, self.frame(wall) @ matrix((0, -0.045, 0)))
                skin.build(False, cut + holes_core + holes_skin)

        stone = self.part("stone")
        for wall, half in (("front", W / 2), ("side", D / 2)):
            frame = self.frame(wall)
            x = -half
            while x < half - 0.05:
                w = min(RNG.uniform(0.55, 0.95), half - x)
                if not (wall == "front" and abs(x + w / 2) < 0.95):
                    stone.box((w - 0.03, 0.3, 0.42), m=frame @ matrix((x + w / 2, -0.04, 0.2)), bevel=0.035, jitter=0.012)
                x += w
            for k in range(int(half * 2 / 0.7)):
                stone.box((0.68, 0.26, 0.16), m=frame @ matrix((-half + 0.35 + k * 0.7, -0.07, GROUND - 0.03)), bevel=0.03, jitter=0.006)
        # Quoins on the two visible corners.
        for x, y in ((-W / 2, -D / 2), (W / 2, -D / 2), (W / 2, D / 2)):
            for k in range(int((EAVE - 0.4) / 0.42)):
                z = 0.62 + k * 0.42
                if self.ruined and x > 0 and z > EAVE - 2.0:
                    continue
                long_x = k % 2 == 0
                stone.box((0.62 if long_x else 0.38, 0.38 if long_x else 0.62, 0.39), (x - math.copysign(0.12 if long_x else 0.0, x), y + (0.12 if not long_x else 0) * (-1 if y > 0 else 1), z), bevel=0.035, jitter=0.012)

        for obj in cut + holes_core + holes_skin:
            bpy.data.objects.remove(obj)

    # Openings --------------------------------------------------------------

    def window(self, wall, x, z, w, h, shop, index):
        f = self.frame(wall) @ matrix((x, 0, z))
        trim, stone, wood = self.part("trim"), self.part("stone"), self.part("wood")
        ruined = self.ruined
        gone = ruined and inside(self.hole_front if wall == "front" else self.hole_side, x, z + h / 2)
        if gone:
            return
        for sx in (-1, 1):
            trim.box((0.11, 0.16, h), m=f @ matrix((sx * (w / 2 - 0.05), 0.06, h / 2)))
        for sz in (0.05, h - 0.05):
            trim.box((w, 0.16, 0.11), m=f @ matrix((0, 0.06, sz)))
        cols, rows = (4, 1) if shop else (2, 3)
        lean = RNG.uniform(-6, 6) if ruined else 0
        for k in range(1, cols):
            if ruined and RNG.random() < 0.35:
                continue
            trim.box((0.055, 0.08, h - 0.12), m=f @ matrix((-w / 2 + w * k / cols, 0.05, h / 2), (0, lean, 0)), bevel=0.01)
        for k in range(1, rows):
            trim.box((w - 0.12, 0.08, 0.055), m=f @ matrix((0, 0.05, h * k / rows)), bevel=0.01)
        if shop:
            trim.box((w - 0.12, 0.08, 0.06), m=f @ matrix((0, 0.05, h * 0.74)), bevel=0.01)
        if not ruined:
            self.part("glass").box((w - 0.1, 0.02, h - 0.1), m=f @ matrix((0, 0.09, h / 2)), bevel=0)
            self.room(f, w, h, shop)
        else:
            for _ in range(4):
                sx, sz = RNG.choice((-1, 1)), RNG.choice((0, 1))
                size = RNG.uniform(0.2, 0.45)
                self.part("glass").prism([(0, 0), (-sx * size, 0), (-sx * size * 0.3, size if not sz else -size), (0, (size if not sz else -size) * 0.8)], 0.02,
                                         f @ matrix((sx * (w / 2 - 0.1), 0.09, h * sz + (0.1 if not sz else -0.1))))
        # Sill and arched lintel.
        stone.box((w + 0.34, 0.34, 0.13), m=f @ matrix((0, -0.1, -0.07)), bevel=0.03, jitter=0.006)
        if not shop:
            count = 7
            for k in range(count):
                a = (k - (count - 1) / 2) * 0.155
                stone.box((0.2, 0.2, 0.32 if k != count // 2 else 0.4), m=f @ matrix((math.sin(a) * (w * 1.12), -0.06, h + 0.08 + (math.cos(a) - 0.9) * 0.9), (0, math.degrees(a) * 0.8, 0)), bevel=0.025, jitter=0.006)
            # Shutters: slats in a frame.
            for sx in (-1, 1):
                if ruined and (index + sx) % 3 == 0:
                    continue
                tilt = RNG.uniform(5, 16) * sx if ruined and sx > 0 else 0
                s = f @ matrix((sx * (w / 2 + 0.32), -0.12, h / 2 - abs(tilt) * 0.012), (0, tilt, 0))
                paint = self.part("lower", "Shutters")
                for ex in (-1, 1):
                    paint.box((0.08, 0.07, h + 0.06), m=s @ matrix((ex * 0.23, 0, 0)), bevel=0.012)
                for ez in (-1, 0, 1):
                    paint.box((0.4, 0.07, 0.09), m=s @ matrix((0, 0, ez * h / 2)), bevel=0.012)
                for k in range(11):
                    if ruined and RNG.random() < 0.25:
                        continue
                    paint.box((0.4, 0.025, 0.1), m=s @ matrix((0, 0, -h / 2 + 0.12 + k * (h - 0.2) / 10.5), (32, RNG.uniform(-6, 6) if ruined else 0, 0)), bevel=0.006)
            if not ruined:
                wood.box((w + 0.2, 0.32, 0.26), m=f @ matrix((0, -0.32, 0.02)), bevel=0.02)
                for k in range(46):
                    p = f @ Vector((RNG.uniform(-w / 2, w / 2), -0.32 + RNG.uniform(-0.2, 0.16), 0.2 + RNG.uniform(-0.08, 0.17)))
                    self.part("leaf").leaf(RNG.uniform(0.07, 0.11), p, (RNG.uniform(-1, 1), -1, RNG.uniform(0, 1.4)))
                for k in range(15):
                    p = f @ Vector((RNG.uniform(-w / 2, w / 2), -0.36 + RNG.uniform(-0.17, 0.12), 0.32 + RNG.uniform(-0.12, 0.1)))
                    self.part("flower").rock(0.055, p, 0.8)
        if ruined and (shop or index % 2 == 0):
            for k in range(3 if shop else 2):
                wood.box((w + 0.35, 0.05, 0.2), m=f @ matrix((RNG.uniform(-0.1, 0.1), -0.13 - 0.03 * k, h * (0.25 + 0.27 * k)), (0, RNG.uniform(-16, 16), 0)), bevel=0.012, jitter=0.012)

    def room(self, f, w, h, shop):
        """A shallow lit room: the player sees shelves and curtains, not a glowing sheet."""
        self.part("warm").box((w + 0.5, 0.05, h + 0.4), m=f @ matrix((0, 0.95, h / 2)), bevel=0)
        if shop:
            wood, bread = self.part("wood"), self.part("bread")
            for z in (0.12, h * 0.42, h * 0.72):
                wood.box((w + 0.2, 0.34, 0.05), m=f @ matrix((0, 0.62, z)), bevel=0.01)
                x = -w / 2 + 0.12
                while x < w / 2 - 0.05:
                    size = RNG.uniform(0.08, 0.13)
                    long_loaf = RNG.random() < 0.4
                    bread._add(*self.ball(size, size * 0.8, size * (1.9 if long_loaf else 0.75)), f @ matrix((x, 0.58, z + size * (1.7 if long_loaf else 0.75)), (RNG.uniform(-8, 8), 0, 0)), None)
                    x += size * 2.2
        else:
            cloth = self.part("cloth")
            for sx in (-1, 1):
                for k in range(5):
                    cloth.tube(0.045, 0.06, h - 0.1, m=f @ matrix((sx * (w / 2 - 0.1 - k * 0.055), 0.24 + (k % 2) * 0.03, 0.05)), sides=8)

    def door(self):
        f = self.frame("front") @ matrix((0, 0, 0.12))
        trim, door, wood = self.part("trim"), self.part("door"), self.part("wood")
        for sx in (-1, 1):
            trim.box((0.14, 0.2, 2.4), m=f @ matrix((sx * 0.62, 0.02, 1.2)))
        trim.box((1.38, 0.2, 0.14), m=f @ matrix((0, 0.02, 2.36)))
        swing = matrix((-0.54, 0.08, 0), (0, 7 if self.ruined else 0, 28 if self.ruined else 0)) @ matrix((0.54, 0, 0))
        d = f @ swing
        for sx in (-1, 1):
            door.box((0.17, 0.08, 2.2), m=d @ matrix((sx * 0.45, 0, 1.12)), bevel=0.015)
        for z, h in ((0.12, 0.2), (0.95, 0.16), (2.12, 0.18)):
            door.box((0.8, 0.08, h), m=d @ matrix((0, 0, z)), bevel=0.015)
        door.box((0.74, 0.04, 0.7), m=d @ matrix((0, 0.01, 0.53)), bevel=0.01)
        door.box((0.5, 0.05, 0.46), m=d @ matrix((0, -0.02, 0.53)), bevel=0.04)
        if not self.ruined:
            self.part("glass").box((0.74, 0.02, 1.05), m=d @ matrix((0, 0.01, 1.55)), bevel=0)
            trim.box((0.05, 0.05, 1.0), m=d @ matrix((0, -0.01, 1.55)), bevel=0.01)
        self.part("sign_gold").tube(0.03, 0.03, 0.34, m=d @ matrix((0.41, -0.09, 1.1)), sides=8)
        for k in range(2):
            self.part("stone").box((1.9 - k * 0.35, 0.8 - k * 0.32, 0.13), (0, -D / 2 - 0.38 + k * 0.14, 0.05 + k * 0.12), bevel=0.03, jitter=0.01)
        if self.ruined:
            wood.box((1.75, 0.05, 0.22), m=f @ matrix((0, -0.16, 1.5), (0, 24, 0)), bevel=0.012)
            wood.box((1.75, 0.05, 0.2), m=f @ matrix((0, -0.2, 1.3), (0, -19, 0)), bevel=0.012)

    # Roof ------------------------------------------------------------------

    def roof(self):
        run = D / 2 + 0.45
        slope = run / math.cos(PITCH)
        rise = math.tan(PITCH) * run
        top = EAVE - math.tan(PITCH) * 0.45 + rise + 0.1
        tiles, wood = self.part("tile"), self.part("wood")
        width, step, over = 0.31, 0.36, 0.42
        half = W / 2 + over
        rot = {-1: matrix((0, 0, top), (math.degrees(PITCH), 0, 0)), 1: matrix((0, 0, top), (math.degrees(PITCH), 0, 180))}
        # In this frame +y climbs to the ridge, so y runs from -slope to 0.
        rot = {-1: matrix((0, 0, top)) @ Matrix.Rotation(PITCH, 4, "X"), 1: matrix((0, 0, top), (0, 0, 180)) @ Matrix.Rotation(PITCH, 4, "X")}
        gap = blob(2.45, -2.75, 2.1, 2.3, 26, 0.16)
        gap2 = blob(-1.7, -1.2, 0.75, 0.6, 16, 0.25)
        cols = int(half * 2 / width)
        for side, m in rot.items():
            for k in range(9):
                x = -half + 0.2 + k * (half * 2 - 0.4) / 8
                broken = self.ruined and side == -1 and x > 1.0
                length = slope * (RNG.uniform(0.45, 0.8) if broken else 1.0)
                wood.box((0.14, length, 0.2), m=m @ matrix((x, -length / 2, -0.17), (RNG.uniform(-3, 0) if broken else 0, 0, RNG.uniform(-3, 3) if broken else 0)), bevel=0.015, jitter=0.008)
            for k in range(11):
                y = -slope + 0.2 + k * (slope - 0.3) / 10
                x0, x1 = -half, half
                if self.ruined and side == -1 and -4.0 < y < -0.6:
                    x1 = RNG.uniform(0.4, 1.4)
                wood.box((x1 - x0, 0.09, 0.05), m=m @ matrix(((x0 + x1) / 2, y, -0.05)), bevel=0.008)
            deck = Part("RoofDeck", self.mat["dark"], self.col)
            if not (self.ruined and side == -1):
                deck.box((half * 2 - 0.1, slope - 0.05, 0.04), m=m @ matrix((0, -slope / 2, -0.04)), bevel=0)
                deck.build(False)
            for row in range(int(slope / step) + 1):
                y = -slope + row * step - 0.05
                for c in range(cols + 1):
                    x = -half + (c + 0.5) * width
                    if x > half:
                        continue
                    wobble = 1.0
                    if self.ruined:
                        if side == -1 and (inside(gap, x, y + 0.2) or inside(gap2, x, y + 0.2)):
                            continue
                        if RNG.random() < 0.05:
                            continue
                        wobble = 4.5
                    tiles.tile(width * 1.04, 0.47, 0.025, m @ matrix((x + RNG.uniform(-0.006, 0.006) * wobble, y, RNG.uniform(0, 0.008)), (0, RNG.uniform(-1, 1) * wobble, RNG.uniform(-0.8, 0.8) * wobble)))
        count = 24
        for k in range(count):
            x = -half + (k + 0.5) * half * 2 / count
            if self.ruined and 0.8 < x < 3.4:
                continue
            tiles.tile(0.42, 0.4, 0.03, matrix((x + 0.2, 0, top + 0.04), (0, RNG.uniform(-3, 3) if self.ruined else 0, 90)), rise=0.15)
        # Barge boards on the visible gable, and the gutter.
        for side, m in rot.items():
            edge = half + 0.03 if side == -1 else -half - 0.03
            if self.ruined and side == -1:
                self.part("trim").box((0.07, slope * 0.35, 0.3), m=m @ matrix((edge, -slope * 0.18, -0.12)))
            else:
                self.part("trim").box((0.07, slope, 0.3), m=m @ matrix((edge, -slope / 2, -0.12)))
        gutter_z = top - rise - 0.06
        for k in range(8):
            if self.ruined and k > 4:
                continue
            self.part("iron").tube(0.085, 0.085, half / 4 + 0.01, (-half + k * half / 4, -run - 0.09, gutter_z), (0, 90, 0), sides=8)
        self.part("iron").tube(0.06, 0.06, EAVE - 0.4, (-W / 2 + 0.55, -D / 2 - 0.19, 0.3), sides=8)

        # Chimney: real bricks in courses, with a stone cap.
        cx, cy, base = -1.9, 0.9, top - 1.9
        courses = 15 if not self.ruined else 11
        for row in range(courses):
            z = base + row * 0.18
            for k in range(3):
                for sy in (-1, 1):
                    if self.ruined and row > 8 and RNG.random() < 0.45:
                        continue
                    self.part("brick").box((0.29, 0.2, 0.165), (cx - 0.3 + k * 0.3, cy + sy * 0.3, z), (0, 0, RNG.uniform(-2, 2)), jitter=0.006)
                for sx in (-1, 1):
                    if k == 1:
                        self.part("brick").box((0.2, 0.42, 0.165), (cx + sx * 0.35, cy, z), (0, 0, RNG.uniform(-2, 2)), jitter=0.006)
        if not self.ruined:
            z = base + courses * 0.18
            self.part("stone").box((1.05, 0.95, 0.14), (cx, cy, z), bevel=0.03)
            for sx in (-1, 1):
                self.part("tile").tube(0.15, 0.12, 0.42, (cx + sx * 0.22, cy, z + 0.05), sides=12)

    # Shop front ------------------------------------------------------------

    def shopfront(self):
        f = self.frame("front")
        trim, wood = self.part("trim"), self.part("wood")
        for x in (-2.2, 2.2):
            for k in range(3):
                self.part("lower", "Panels").box((0.56, 0.05, 0.3), m=f @ matrix((x - 0.62 + k * 0.62, -0.11, 0.47)), bevel=0.03)
        # Sign board with a loaf in relief.
        tilt = -9 if self.ruined else 0
        s = f @ matrix((0.0, -0.2, GROUND + 0.27 - (0.18 if self.ruined else 0)), (0, tilt, 0))
        self.part("door", "SignBoard").box((3.3, 0.12, 0.56), m=s, bevel=0.04)
        gild = self.part("sign_gold")
        for z in (-0.25, 0.25):
            gild.box((3.2, 0.05, 0.045), m=s @ matrix((0, -0.07, z)), bevel=0.012)
        for sx in (-1, 1):
            gild.box((0.045, 0.05, 0.5), m=s @ matrix((sx * 1.58, -0.07, 0)), bevel=0.012)
        text = bpy.data.curves.new("SignText", "FONT")
        text.body, text.size, text.extrude, text.bevel_depth = "BAKERY", 0.38, 0.02, 0.006
        text.align_x, text.align_y, text.space_character = "CENTER", "CENTER", 1.18
        if kit.GAME:
            text.resolution_u, text.bevel_depth = 2, 0
        font = os.environ.get("REBUILD_FONT")
        if font:
            text.font = bpy.data.fonts.load(font)
        text.materials.append(self.mat["trim"] if self.ruined else self.mat["sign_gold"])
        sign = bpy.data.objects.new("SignText", text)
        sign.matrix_world = s @ matrix((0, -0.085, -0.01), (90, 0, 0))
        self.col.objects.link(sign)

        # Awnings: cloth strips that sag between the brackets.
        for x in (-2.2, 2.2):
            strips, width, reach = 9, 2.5, 1.15
            for k in range(strips):
                if self.ruined and (x > 0 and k > 3 or RNG.random() < 0.18):
                    continue
                cloth = self.part("awning_a" if k % 2 == 0 else "awning_b")
                w = width / strips
                cx = x - width / 2 + (k + 0.5) * w
                verts, faces = [], []
                rows = 7
                torn = rows - (RNG.randint(0, 3) if self.ruined else 0)
                for j in range(torn + 1):
                    t = j / rows
                    y = -0.12 - reach * t
                    z = GROUND - 0.22 - 0.62 * t - math.sin(t * math.pi) * (0.05 + (0.12 if self.ruined else 0))
                    verts += [(cx - w / 2, y, z), (cx, y, z + 0.012), (cx + w / 2, y, z)]
                if torn == rows:
                    y, z = verts[-1][1], verts[-1][2]
                    verts += [(cx - w / 2, y - 0.015, z - 0.17), (cx, y - 0.015, z - 0.28), (cx + w / 2, y - 0.015, z - 0.17)]
                for j in range(len(verts) // 3 - 1):
                    for i in range(2):
                        faces.append([j * 3 + i, j * 3 + i + 1, j * 3 + i + 4, j * 3 + i + 3])
                cloth._add(verts, faces, f, None)
            for sx in (-1, 1):
                self.part("iron").tube(0.022, 0.022, 1.3, m=f @ matrix((x + sx * width / 2, -0.1, GROUND - 0.28), (118, 0, 0)), sides=6)
        for sx in (-1, 1):
            self.lantern(f @ matrix((sx * 0.98, -0.12, 2.1)))

    def lantern(self, m):
        iron = self.part("iron")
        iron.box((0.12, 0.05, 0.3), m=m, bevel=0.01)
        iron.box((0.04, 0.3, 0.04), m=m @ matrix((0, -0.16, 0.1)), bevel=0.008)
        c = m @ matrix((0, -0.3, -0.08))
        iron.tube(0.13, 0.03, 0.12, m=c @ matrix((0, 0, 0.14)), sides=6)
        iron.tube(0.08, 0.1, 0.04, m=c @ matrix((0, 0, -0.16)), sides=6)
        if not self.ruined:
            self.part("lamp").tube(0.075, 0.1, 0.27, m=c @ matrix((0, 0, -0.13)), sides=6)

    # Surroundings ----------------------------------------------------------

    def ground(self):
        base = self.part("earth")
        base.box((13.4, 12.6, 1.0), (0, -0.6, -0.62), bevel=0.2)
        paving = self.part("paving")
        y = -D / 2 - 0.4
        for row in range(4):
            x = -6.6
            while x < 6.55:
                w = min(RNG.uniform(0.62, 1.05), 6.6 - x)
                sink = RNG.uniform(-0.06, 0.03) if self.ruined else RNG.uniform(-0.01, 0.01)
                if not (self.ruined and RNG.random() < 0.09):
                    paving.box((w - 0.035, 0.6, 0.16), (x + w / 2, y - row * 0.63, -0.06 + sink), (RNG.uniform(-3, 3) if self.ruined else 0, RNG.uniform(-3, 3) if self.ruined else 0, 0), bevel=0.03, jitter=0.01)
                x += w
        curb = y - 4 * 0.63 + 0.18
        for k in range(12):
            self.part("stone").box((1.07, 0.26, 0.3), (-6.05 + k * 1.1, curb, -0.1), (0, 0, RNG.uniform(-2, 2) if self.ruined else 0), bevel=0.045, jitter=0.012)
        cobble = self.part("cobble")
        for row in range(4):
            x = -6.6
            while x < 6.5:
                w = RNG.uniform(0.3, 0.42)
                cobble.box((w - 0.03, 0.31, 0.2), (min(x + w / 2, 6.45), curb - 0.32 - row * 0.33, -0.2 + RNG.uniform(-0.02, 0.02)), (0, 0, RNG.uniform(-4, 4)), bevel=0.06, jitter=0.012)
                x += w
        grass = self.part("grass")
        for sx, x0, x1 in ((1, W / 2 + 0.3, 6.5), (-1, -6.5, -W / 2 - 0.25)):
            grass.box((x1 - x0, 8.2, 0.12), ((x0 + x1) / 2, 1.4, -0.06), bevel=0.05)
            for _ in range((3600 if not self.ruined else 650) // (4 if kit.GAME else 1)):
                p = (RNG.uniform(x0 + 0.05, x1 - 0.05), RNG.uniform(-2.5, 5.4), 0)
                h = RNG.uniform(0.08, 0.2) * (1.7 if self.ruined and RNG.random() < 0.3 else 1)
                a = RNG.uniform(0, 6.28)
                dx, dy = math.cos(a) * 0.022, math.sin(a) * 0.022
                lean = RNG.uniform(-0.07, 0.07)
                grass._add([(p[0] - dx, p[1] - dy, 0), (p[0] + dx, p[1] + dy, 0), (p[0] + lean, p[1] + lean, h)], [[0, 1, 2]], Matrix.Identity(4), None)
        grass.box((W + 0.5, 2.7, 0.12), (0, 4.15, -0.06), bevel=0.04)

    def tree(self, x, y, height):
        wood = self.part("wood", "Trunk")
        bare = self.ruined
        p, r = Vector((x, y, 0)), 0.2
        for k in range(4):
            q = p + Vector((RNG.uniform(-0.12, 0.12), RNG.uniform(-0.12, 0.12), height * 0.16))
            wood.tube(r, r * 0.82, (q - p).length + 0.03, m=Matrix.Translation(p) @ (q - p).to_track_quat("Z", "Y").to_matrix().to_4x4(), sides=9)
            p, r = q, r * 0.82
        for k in range(8):
            a = k * 2.4
            d = Vector((math.cos(a), math.sin(a), RNG.uniform(0.6, 1.3))).normalized()
            start = p - Vector((0, 0, RNG.uniform(0, height * 0.22)))
            length = height * RNG.uniform(0.24, 0.36)
            wood.tube(0.07, 0.025, length, m=Matrix.Translation(start) @ d.to_track_quat("Z", "Y").to_matrix().to_4x4(), sides=6)
            tip = start + d * length
            if bare:
                for _ in range(3):
                    e = (d + Vector((RNG.uniform(-1, 1), RNG.uniform(-1, 1), RNG.uniform(-0.2, 0.8)))).normalized()
                    wood.tube(0.025, 0.008, length * 0.6, m=Matrix.Translation(start + d * length * RNG.uniform(0.5, 1)) @ e.to_track_quat("Z", "Y").to_matrix().to_4x4(), sides=5)
            else:
                radius = height * RNG.uniform(0.17, 0.23)
                for _ in range(230 if kit.GAME else 900):
                    n = Vector((RNG.gauss(0, 1), RNG.gauss(0, 1), RNG.gauss(0.25, 1))).normalized()
                    self.part("leaf").leaf(RNG.uniform(0.1, 0.17) * (1.75 if kit.GAME else 1), tip + n * radius * RNG.uniform(0.72, 1.05), n + Vector((0, 0, 0.4)))

    def rubble(self):
        """The fallen corner, lying where it would have landed."""
        brick, wood, tile, stone, plaster = (self.part(k) for k in ("brick", "wood", "tile", "stone", "plaster"))
        def heap(cx, cy, spread, height):
            r = min(1.0, abs(RNG.gauss(0, 0.45)))
            a = RNG.uniform(0, 6.28)
            return cx + math.cos(a) * r * spread, cy + math.sin(a) * r * spread * 0.75, (1 - r) * height * RNG.uniform(0.35, 1)
        any_angle = lambda: (RNG.uniform(0, 360), RNG.uniform(0, 360), RNG.uniform(0, 360))
        for cx, cy, spread, height, n in ((3.55, -3.85, 1.75, 1.15, 150), (4.7, -1.6, 1.3, 0.8, 80), (-3.0, -3.7, 0.8, 0.3, 22)):
            for _ in range(n):
                brick.box((0.42, 0.2, 0.16), heap(cx, cy, spread, height), any_angle(), jitter=0.015)
            for _ in range(n // 4):
                x, y, z = heap(cx, cy, spread * 1.1, height)
                self.part("mortar").rock(RNG.uniform(0.08, 0.24), (x, y, z))
                tile.tile(0.31, 0.44, 0.025, matrix(heap(cx, cy, spread * 1.15, height + 0.1), any_angle()))
            for _ in range(n // 14):
                x, y, z = heap(cx, cy, spread, height)
                plaster.prism(blob(0, 0, RNG.uniform(0.25, 0.5), RNG.uniform(0.2, 0.4), 9, 0.3), 0.08, matrix((x, y, z + 0.15), any_angle()))
        for loc, rot, length in (((3.2, -3.9, 0.95), (0, 24, 35), 3.4), ((4.3, -3.4, 0.9), (0, -28, 100), 2.8), ((2.4, -4.4, 0.4), (0, 9, -20), 2.4), ((4.9, -1.9, 0.8), (0, 33, 70), 2.6)):
            wood.box((length, 0.17, 0.21), loc, rot, bevel=0.02, jitter=0.02)
        for _ in range(16):
            stone.box((0.5, 0.34, 0.34), heap(3.7, -3.7, 1.9, 0.6), any_angle(), bevel=0.04, jitter=0.03)
        for _ in range(26):
            x, y = RNG.uniform(-5.5, 6), RNG.uniform(-5.2, -3.1)
            tall = RNG.uniform(0.25, 0.6)
            for _ in range(9):
                a, lean = RNG.uniform(0, 6.28), RNG.uniform(0.05, 0.22)
                self.part("grass")._add([(x - 0.02, y, 0), (x + 0.02, y, 0), (x + math.cos(a) * lean, y + math.sin(a) * lean, tall * RNG.uniform(0.6, 1))], [[0, 1, 2]], Matrix.Identity(4), None)
        # Ivy that climbed the left of the front.
        for _ in range(260 if kit.GAME else 620):
            t = RNG.random()
            x = -3.35 + math.sin(t * 7) * 0.25 + RNG.gauss(0, 0.28) * (1.1 - t)
            self.part("leaf").leaf(RNG.uniform(0.06, 0.12), (max(x, -3.75), -D / 2 - 0.16 - RNG.random() * 0.1, 0.1 + t * 4.4), (RNG.uniform(-0.6, 0.6), -1, RNG.uniform(-0.2, 0.7)))

    def life(self):
        """What makes the restored street feel used."""
        wood, iron, bread, trim = self.part("wood"), self.part("iron"), self.part("bread"), self.part("trim")
        front = -D / 2
        # Bread crates on a slanted stand.
        for k, x in enumerate((1.5, 2.25, 3.0)):
            m = matrix((x, front - 0.75, 0.62), (24, 0, 0))
            for sx in (-1, 1):
                wood.box((0.04, 0.6, 0.2), m=m @ matrix((sx * 0.32, 0, 0.05)), bevel=0.008)
                wood.box((0.66, 0.04, 0.2), m=m @ matrix((0, sx * 0.29, 0.05)), bevel=0.008)
            wood.box((0.66, 0.6, 0.04), m=m @ matrix((0, 0, -0.04)), bevel=0.008)
            for i in range(3):
                for j in range(2):
                    b = m @ matrix((-0.2 + i * 0.2, -0.14 + j * 0.28, 0.1), (0, 0, RNG.uniform(-15, 15)))
                    if k == 1:
                        bread._add(*self.ball(0.12, 0.12, 0.09), b, None)
                    else:
                        bread._add(*self.ball(0.075, 0.19, 0.075), b, None)
        for x in (1.2, 3.3):
            wood.box((0.07, 0.6, 0.6), (x, front - 0.78, 0.3), bevel=0.012)
        # Cafe table with two chairs.
        tx, ty = -2.3, front - 1.55
        wood.tube(0.44, 0.44, 0.05, (tx, ty, 0.76), sides=24, chamfer=0.012)
        iron.tube(0.035, 0.035, 0.74, (tx, ty, 0.03), sides=8)
        iron.tube(0.25, 0.06, 0.06, (tx, ty, 0.02), sides=12)
        for sx in (-1, 1):
            c = matrix((tx + sx * 0.82, ty + 0.05, 0.02), (0, 0, 90 * sx))
            wood.box((0.42, 0.42, 0.05), m=c @ matrix((0, 0, 0.46)), bevel=0.015)
            for px in (-1, 1):
                for py in (-1, 1):
                    iron.tube(0.018, 0.018, 0.46 if py > 0 else 0.98, m=c @ matrix((px * 0.18, py * 0.18, 0)), sides=6)
            for z in (0.68, 0.8, 0.92):
                wood.box((0.4, 0.03, 0.07), m=c @ matrix((0, -0.18, z)), bevel=0.01)
        trim.lathe([(0.045, 0), (0.06, 0.02), (0.065, 0.09), (0.055, 0.09)], (tx - 0.14, ty, 0.81))
        bread._add(*self.ball(0.12, 0.07, 0.05), matrix((tx + 0.12, ty - 0.08, 0.85)), None)
        # Planters by the door.
        for x in (-0.98, 0.98):
            self.part("tile").lathe([(0.17, 0), (0.23, 0.38), (0.27, 0.38), (0.27, 0.45), (0.21, 0.45)], (x, front - 0.55, 0.02), sides=16)
            for _ in range(90 if kit.GAME else 330):
                n = Vector((RNG.gauss(0, 1), RNG.gauss(0, 1), RNG.gauss(0, 1))).normalized()
                self.part("leaf").leaf(RNG.uniform(0.045, 0.075) * (1.8 if kit.GAME else 1), Vector((x, front - 0.55, 0.82)) + Vector((n.x * 0.29, n.y * 0.29, n.z * 0.38)) * RNG.uniform(0.85, 1.03), n)
        # Low garden wall with flowers on the open side.
        for k in range(7):
            self.part("stone").box((0.3, 0.8, 0.42), (6.3, -1.9 + k * 0.83, 0.18), bevel=0.05, jitter=0.02)
        for _ in range(130):
            self.part("flower").rock(RNG.uniform(0.045, 0.075), (RNG.uniform(5.2, 5.95), RNG.uniform(-2.0, 3.6), RNG.uniform(0.16, 0.34)), 0.8)
        self.lamp_post(5.6, -4.9)

    @staticmethod
    def ball(rx, ry, rz, sides=12, rings=7):
        if kit.GAME:
            sides, rings = 7, 4
        verts, faces = [], []
        for r in range(rings + 1):
            p = math.pi * r / rings
            for s in range(sides):
                a = 2 * math.pi * s / sides
                verts.append((math.sin(p) * math.cos(a) * rx, math.sin(p) * math.sin(a) * ry, math.cos(p) * rz))
        for r in range(rings):
            for s in range(sides):
                n = (s + 1) % sides
                quad = [r * sides + s, r * sides + n, (r + 1) * sides + n, (r + 1) * sides + s]
                faces.append(quad)
        return verts, faces

    def lamp_post(self, x, y):
        iron = self.part("iron")
        iron.lathe([(0.2, 0), (0.2, 0.12), (0.12, 0.2), (0.12, 0.5), (0.07, 0.6), (0.05, 2.9), (0.09, 2.95), (0.05, 3.02), (0.05, 3.1)], (x, y, 0), sides=12)
        iron.tube(0.26, 0.05, 0.22, (x, y, 3.5), sides=6)
        iron.tube(0.12, 0.17, 0.05, (x, y, 3.08), sides=6)
        self.part("lamp").tube(0.13, 0.19, 0.38, (x, y, 3.12), sides=6)

    def seam(self):
        """The mended break: a thin line of gold where the wall had fallen."""
        gold = self.part("gold")
        def draw(wall, points, r):
            f = self.frame(wall)
            for (x0, z0), (x1, z1) in zip(points, points[1:]):
                a, b = Vector((x0, -0.095, z0)), Vector((x1, -0.095, z1))
                d = b - a
                gold.box((d.length + r * 0.8, 0.035, r * RNG.uniform(0.75, 1.2)), m=f @ Matrix.Translation((a + b) / 2) @ Matrix.Rotation(-math.atan2(d.z, d.x), 4, "Y"), bevel=0.012)
        def crack(x, z, ex, ez, n, wander):
            pts = [(x + (ex - x) * k / n + RNG.uniform(-wander, wander) * (0 < k < n), z + (ez - z) * k / n + RNG.uniform(-wander, wander) * (0 < k < n)) for k in range(n + 1)]
            return pts
        run = D / 2 + 0.45
        top = EAVE - math.tan(PITCH) * 0.45 + math.tan(PITCH) * run + 0.1
        slope = run / math.cos(PITCH)
        roof = matrix((0, 0, top)) @ Matrix.Rotation(PITCH, 4, "X")
        def on_roof(points, r):
            for (x0, y0), (x1, y1) in zip(points, points[1:]):
                a, b = Vector((x0, y0, 0.1)), Vector((x1, y1, 0.1))
                d = b - a
                gold.box((d.length + r, r * RNG.uniform(0.8, 1.2), 0.07), m=roof @ Matrix.Translation((a + b) / 2) @ Matrix.Rotation(math.atan2(d.y, d.x), 4, "Z"), bevel=0.02)
        path = crack(2.0, -0.05, 1.12, -slope - 0.02, 15, 0.17)
        on_roof(path, 0.095)
        on_roof(crack(*path[4], 3.3, -1.75, 6, 0.12), 0.06)
        on_roof(crack(*path[9], 0.1, -3.3, 5, 0.1), 0.055)
        on_roof(crack(*path[11], 2.35, -4.05, 5, 0.09), 0.05)
        draw("front", crack(1.12, EAVE - 0.15, 1.1, GROUND + 0.55, 9, 0.08), 0.075)
        draw("front", crack(3.18, GROUND + 0.02, 3.3, 0.5, 8, 0.05), 0.055)
        side = crack(-D / 2 + 0.25, 3.5, -0.2, EAVE + 0.9, 13, 0.13)
        draw("side", side, 0.085)
        draw("side", crack(*side[6], -0.25, 4.0, 5, 0.08), 0.05)

    def build(self):
        self.ground()
        self.walls()
        for i, (wall, x, z, w, h) in enumerate(self.openings()):
            if i != 2:
                self.window(wall, x, z, w, h, wall == "front" and z < GROUND or i == 8, i)
        self.door()
        self.roof()
        self.shopfront()
        inner = self.part("dark")
        inner.box((W - 0.7, D - 0.7, 0.12), (0, 0, 0.1), bevel=0)
        if self.ruined:
            for k in range(8):
                self.part("wood").box((W * (0.98 if k < 3 else 0.5), 0.5, 0.09), (0 if k < 3 else -1.6, D / 2 - 0.6 - k * 0.6, GROUND - 0.05), (0, RNG.uniform(0, 3), 0), bevel=0.01)
            self.rubble()
        else:
            inner.box((W - 0.7, D - 0.7, 0.12), (0, 0, GROUND), bevel=0)
            self.seam()
            self.life()
        self.tree(5.1, 3.4, 4.6)
        self.tree(-5.2, 2.2, 5.2)
        self.finish()


if __name__ == "__main__":
    state, out = sys.argv[1], os.path.abspath(sys.argv[2])
    samples = int(sys.argv[3]) if len(sys.argv) > 3 else 64
    width = int(sys.argv[4]) if len(sys.argv) > 4 else 1080
    kit.reset()
    Bakery(state == "ruined").build()
    kit.stage("cold" if state == "ruined" else "warm", samples=samples, size=(width, width * 5 // 4))
    triangles = sum(len(p.vertices) - 2 for o in bpy.data.objects if o.type == "MESH" for p in o.data.polygons)
    print(f"{state}: {triangles} triangles in {len(bpy.data.objects)} objects")
    kit.render(out)
