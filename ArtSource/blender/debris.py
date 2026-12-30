"""The carryable debris of Green Valley: one mesh per piece, all sharing one baked texture.

    python debris.py OUTPUT_FOLDER [texture size] [samples]

Writes Debris.fbx, Debris_Color.png, Debris_Normal.png and Debris_Sheet.png, a render made
with only the baked textures. Every piece is centred on its own origin.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy  # noqa: E402
import bmesh  # noqa: E402  (needs bpy first)
from mathutils import Vector  # noqa: E402
import kit  # noqa: E402
from kit import RNG, Part, matrix, surface  # noqa: E402

COLUMNS, SPACING = 5, 2.7
PIECES = []


def piece(function):
    PIECES.append(function)
    return function


class Builder:
    """Collects one piece's parts, one mesh per material."""

    def __init__(self, materials):
        self.materials, self.parts = materials, {}

    def __call__(self, material, chamfer=0.0):
        key = (material, chamfer)
        if key not in self.parts:
            self.parts[key] = Part(material, self.materials[material], bpy.context.scene.collection)
        return self.parts[key]

    def finish(self, name, standing=False):
        objects = []
        for (_, chamfer), part in self.parts.items():
            obj = part.build()
            if chamfer:
                mod = obj.modifiers.new("Chamfer", "BEVEL")
                mod.width, mod.segments, mod.limit_method, mod.angle_limit = chamfer, 3 if chamfer >= 0.05 else 1, "ANGLE", math.radians(40)
                bpy.ops.object.select_all(action="DESELECT")
                obj.select_set(True)
                bpy.context.view_layer.objects.active = obj
                bpy.ops.object.modifier_move_to_index(modifier="Chamfer", index=0)
            objects.append(obj)
        obj = join(objects, name)
        corners = [v.co for v in obj.data.vertices]
        middle = [(min(c[a] for c in corners) + max(c[a] for c in corners)) / 2 for a in range(3)]
        if standing:
            middle = [0.0, 0.0, 0.0]
        for v in obj.data.vertices:
            for a in range(3):
                v.co[a] -= middle[a]
        obj["middle"] = middle
        return obj


def join(objects, name):
    bpy.ops.object.select_all(action="DESELECT")
    for obj in objects:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.object.convert(target="MESH")
    if len(objects) > 1:
        bpy.ops.object.join()
    obj = bpy.context.view_layer.objects.active
    obj.name = obj.data.name = name
    return obj


def splintered(length, width, left=True, right=True):
    """A plank outline whose broken ends run to uneven points."""
    def end(x, sign):
        n = 6
        return [(x + sign * RNG.uniform(-0.14, 0.2) * (1 if i % 2 else 0.2), width * (i / (n - 1) - 0.5)) for i in range(n)]
    square = lambda x: [(x, -width / 2), (x, width / 2)]
    a = end(length / 2, 1) if right else square(length / 2)
    b = end(-length / 2, -1) if left else square(-length / 2)
    return a + b[::-1]


def nail(b, x, y, z):
    b("iron").tube(0.022, 0.022, 0.03, (x, y, z), sides=6)


# Wood ----------------------------------------------------------------------

@piece
def Wood_Plank(b):
    b("wood").box((2.0, 0.3, 0.075), jitter=0.012)
    for x in (-0.85, 0.85):
        for y in (-0.08, 0.08):
            nail(b, x, y, 0.035)


@piece
def Wood_PlankBroken(b):
    b("wood", 0.012).prism(splintered(1.5, 0.32, left=False), 0.08, matrix(rot=(90, 0, 0)))
    b("wood", 0.012).prism(splintered(0.7, 0.13), 0.05, matrix((0.1, 0.05, 0.065), (90, 0, 14)))
    nail(b, -0.6, 0.07, 0.04)
    nail(b, -0.6, -0.08, 0.04)


@piece
def Wood_Beam(b):
    b("wood").box((1.9, 0.27, 0.27), bevel=0.035, jitter=0.012)
    b("wood", 0.015).prism(splintered(0.5, 0.26, left=False), 0.24, matrix((1.1, 0, 0), (90, 0, 0)))
    for x in (-0.7, 0.35):
        b("iron").box((0.09, 0.31, 0.31), (x, 0, 0), bevel=0.012)


@piece
def Wood_Shutter(b):
    for x in (-0.36, 0.36):
        b("paint").box((0.11, 1.35, 0.08), (x, 0, 0), jitter=0.004)
    for y in (-0.62, 0.0, 0.62):
        b("paint").box((0.62, 0.11, 0.075), (0, y, 0), jitter=0.004)
    for k in range(11):
        y = -0.51 + k * 0.102
        if abs(y) < 0.07 or k in (2, 8):
            continue
        b("paint").box((0.62, 0.1, 0.02), (0, y, 0), (28, 0, RNG.uniform(-5, 5) if k == 7 else 0), bevel=0.005)


@piece
def Wood_Crate(b):
    s = 0.42
    for x in (-s, s):
        for y in (-s, s):
            b("wood").box((0.1, 0.1, 0.84), (x, y, 0.42))
    for k in range(3):
        z = 0.14 + k * 0.28
        for sign in (-1, 1):
            if not (k == 2 and sign == -1):
                b("wood").box((0.98, 0.045, 0.23), (0, sign * (s + 0.07), z), (0, RNG.uniform(-2, 2), 0), jitter=0.008)
            b("wood").box((0.045, 0.92, 0.23), (sign * (s + 0.07), 0, z), (RNG.uniform(-2, 2), 0, 0), jitter=0.008)
    b("wood").box((0.9, 0.9, 0.05), (0, 0, 0.05))


# Metal ---------------------------------------------------------------------

@piece
def Metal_Pipe(b):
    b("copper").tube(0.12, 0.12, 1.25, (0, 0, 0), (0, 90, 0), sides=14)
    for k in range(4):
        b("copper").tube(0.12, 0.12, 0.085, (-0.02 - 0.07 * k * 0.9, 0.0 + 0.018 * k * k, 0), (0, 90, 180 - 26 * k), sides=14)
    b("copper").tube(0.12, 0.12, 0.45, (-0.23, 0.17, 0), (0, 90, 100), sides=14)
    for x, y, r in ((1.2, 0, 0), (0.12, 0, 0), (-0.3, 0.55, 100)):
        b("iron").tube(0.17, 0.17, 0.08, (x, y, 0), (0, 90, r), sides=14, chamfer=0.015)


@piece
def Metal_Sheet(b):
    n, w, top = 16, 1.3, []
    for i in range(n + 1):
        x = (i / n - 0.5) * w
        top.append((x, 0.045 * math.cos(i * math.pi / 2) + 0.12 * (i / n) ** 3))
    # Drawn as strips so that the outline stays convex.
    for i in range(n):
        b("sheet").prism([top[i], top[i + 1], (top[i + 1][0], top[i + 1][1] - 0.025), (top[i][0], top[i][1] - 0.025)], 1.0, matrix(), var=0.5)


@piece
def Metal_Girder(b):
    f, t, h = 0.17, 0.035, 0.18
    outline = [(-f, -h), (f, -h), (f, -h + t), (t / 2, -h + t), (t / 2, h - t), (f, h - t), (f, h), (-f, h), (-f, h - t), (-t / 2, h - t), (-t / 2, -h + t), (-f, -h + t)]
    b("rust", 0.008).prism(outline, 1.8, matrix(rot=(0, 0, 90)))
    for x in (-0.75, 0.75):
        for y in (-0.11, 0.11):
            b("iron").tube(0.03, 0.03, 0.03, (x, y, 0.18), sides=6)


@piece
def Metal_Barrel(b):
    r, h = 0.36, 1.0
    profile = [(r - 0.03, 0.03), (r - 0.03, 0.0), (r, 0.0), (r, 0.04), (r - 0.02, 0.06)]
    for z in (0.34, 0.66):
        profile += [(r - 0.02, z - 0.04), (r + 0.015, z), (r - 0.02, z + 0.04)]
    profile += [(r - 0.02, h - 0.06), (r, h - 0.04), (r, h), (r - 0.03, h), (r - 0.03, h - 0.03)]
    b("drum").lathe(profile, sides=18, var=0.5)
    b("iron").tube(0.05, 0.05, 0.04, (0.17, 0.05, h - 0.035), sides=8)


@piece
def Metal_Gutter(b):
    n, r = 8, 0.16
    for i in range(n):
        a0, a1 = math.pi * (1 + i / n), math.pi * (1 + (i + 1) / n)
        quad = [(r * math.cos(a0), r * math.sin(a0)), (r * math.cos(a1), r * math.sin(a1)),
                ((r - 0.025) * math.cos(a1), (r - 0.025) * math.sin(a1)), ((r - 0.025) * math.cos(a0), (r - 0.025) * math.sin(a0))]
        b("iron").prism(quad, 1.5, matrix(rot=(0, 0, 90)), var=0.5)
    for x in (-0.55, 0.5):
        b("rust").box((0.07, 0.38, 0.05), (x, 0, 0.0))


# Concrete and masonry ------------------------------------------------------

@piece
def Concrete_Slab(b):
    outline = kit.blob(0, 0, 0.72, 0.52, 9, 0.2)
    b("concrete", 0.025).prism(outline, 0.22, matrix(rot=(90, 0, 0)))
    for k, y in enumerate((-0.25, 0.02, 0.27)):
        b("iron").tube(0.024, 0.024, 0.42 + 0.08 * k, (0.5, y, 0.02), (0, 90 - 12 * k, RNG.uniform(-14, 14)), sides=6)


@piece
def Concrete_Chunk(b):
    b("concrete", 0.03).prism(kit.blob(0, 0, 0.44, 0.36, 7, 0.2), 0.42, matrix(rot=(90, 0, 0)))
    b("concrete", 0.02).prism(kit.blob(0, 0, 0.26, 0.2, 6, 0.2), 0.2, matrix((0.05, 0.02, 0.27), (80, 8, 30)))
    for y in (-0.08, 0.1):
        b("iron").tube(0.022, 0.022, 0.34, (0.32, y, 0.03), (0, 78, y * 160), sides=6)


@piece
def Concrete_Block(b):
    # A hollow building block, one corner knocked off.
    b("concrete").box((0.86, 0.1, 0.4), (0, -0.17, 0), bevel=0.02, jitter=0.012)
    b("concrete").box((0.72, 0.1, 0.4), (-0.07, 0.17, 0), bevel=0.02, jitter=0.02)
    for x in (-0.38, 0.0, 0.33):
        b("concrete").box((0.1, 0.26, 0.38), (x, 0, 0), bevel=0.015, jitter=0.01)


@piece
def Concrete_Quoin(b):
    b("stone").box((0.8, 0.5, 0.42), bevel=0.05, jitter=0.035)


@piece
def Concrete_Bricks(b):
    # Three courses still held together by mortar.
    for row in range(3):
        for k in range(3 if row < 2 else 2):
            x = -0.46 + k * 0.45 + (0.2 if row % 2 else 0)
            b("brick").box((0.42, 0.24, 0.165), (x, 0, row * 0.19), (0, 0, RNG.uniform(-3, 3)), bevel=0.018, jitter=0.012)
    b("mortar").box((1.15, 0.19, 0.36), (0.05, 0, 0.1), jitter=0.02)


# Glass, fragile ------------------------------------------------------------

@piece
def Glass_Shard(b):
    b("glass", 0.008).prism([(-0.45, -0.38), (0.3, -0.42), (0.5, 0.05), (0.12, 0.62), (-0.2, 0.2)], 0.04, matrix(rot=(90, 0, 0)))


@piece
def Glass_Pieces(b):
    for outline, x, y, z, r in (([(-0.3, -0.25), (0.28, -0.12), (0.05, 0.38)], -0.2, -0.05, 0.0, 10),
                                ([(-0.2, -0.3), (0.25, -0.2), (0.2, 0.2), (-0.12, 0.3)], 0.25, 0.1, 0.045, 60),
                                ([(-0.15, -0.12), (0.2, -0.1), (0.02, 0.22)], 0.05, -0.32, 0.03, -30)):
        b("glass", 0.006).prism(outline, 0.035, matrix((x, y, z), (90, 0, r)))


@piece
def Glass_Window(b):
    w, h = 0.82, 1.15
    for x in (-w / 2, w / 2):
        b("trim").box((0.1, h + 0.1, 0.09), (x, 0, 0))
    for y in (-h / 2, h / 2):
        b("trim").box((w, 0.1, 0.09), (0, y, 0))
    b("trim").box((0.05, h, 0.06), (0, 0, 0))
    b("trim").box((w, 0.05, 0.06), (0, 0.1, 0))
    b("glass").box((w - 0.05, h - 0.05, 0.02), (0, 0, 0), var=0.6)


@piece
def Glass_Lantern(b):
    b("iron").tube(0.2, 0.17, 0.07, sides=6, chamfer=0.01)
    b("glass").tube(0.13, 0.18, 0.4, (0, 0, 0.07), sides=6, var=0.7)
    for i in range(6):
        a = math.pi * i / 3
        b("iron").box((0.025, 0.025, 0.42), (0.165 * math.cos(a), 0.165 * math.sin(a), 0.27), bevel=0.004)
    b("iron").tube(0.25, 0.07, 0.17, (0, 0, 0.47), sides=6)
    b("iron").tube(0.045, 0.045, 0.1, (0, 0, 0.63), sides=8)


@piece
def Glass_Jars(b):
    # The baker's jars, still whole in their tray.
    b("wood").box((0.86, 0.5, 0.05), (0, 0, 0))
    for y in (-0.25, 0.25):
        b("wood").box((0.9, 0.045, 0.2), (0, y, 0.08))
    for x in (-0.44, 0.44):
        b("wood").box((0.045, 0.5, 0.2), (x, 0, 0.08))
    for k, x in enumerate((-0.27, 0.0, 0.27)):
        b("glass").lathe([(0.1, 0.0), (0.12, 0.03), (0.12, 0.27), (0.08, 0.34), (0.08, 0.38)], (x, 0.02 * (k - 1), 0.03), sides=10, var=0.35 + 0.25 * k)
        b("bread").tube(0.095, 0.095, 0.05, (x, 0.02 * (k - 1), 0.4), sides=10, chamfer=0.01)


def materials():
    return {
        "wood": surface("Wood", 0xA8784A, 0x7F5836, 0.8, scale=3, bump=0.5, grime=0.35, wear=0xDDB98A, wear_amount=0.85, variation=0.22),
        "paint": surface("OldPaint", 0xC98A4B, 0xA66B38, 0.7, scale=2.5, bump=0.3, grime=0.35, wear=0xB08A62, wear_amount=1.0, variation=0.12),
        "iron": surface("Iron", 0x55687A, 0x3F5060, 0.55, scale=6, bump=0.2, grime=0.25, wear=0x9BA5AB, wear_amount=0.7, variation=0.08),
        "copper": surface("PipeSteel", 0x7F97AE, 0x64809A, 0.45, scale=3.5, bump=0.2, grime=0.3, wear=0xC4D4E2, wear_amount=0.8, variation=0.08),
        "rust": surface("Girder", 0x6C87A2, 0x55708B, 0.7, scale=5, bump=0.4, grime=0.35, wear=0xA8623C, wear_amount=0.8, variation=0.12),
        "sheet": surface("RoofSheet", 0x8FA6BA, 0x7C94AA, 0.6, scale=2.2, bump=0.2, grime=0.3, wear=0xC4CED0, wear_amount=0.7, variation=0.06),
        "drum": surface("Drum", 0x3F7FA0, 0x33698A, 0.55, scale=2.5, bump=0.2, grime=0.4, wear=0xA8623C, wear_amount=1.0, variation=0.06),
        "concrete": surface("Concrete", 0xB9B4A9, 0x98938A, 0.92, scale=3, bump=0.7, grime=0.35, wear=0xDDD8CC, wear_amount=0.7, variation=0.12),
        "stone": surface("Stone", 0xCDC1A8, 0xAFA38D, 0.85, scale=2.4, bump=0.5, grime=0.3, wear=0xEBE2CE, wear_amount=0.7, variation=0.08),
        "brick": surface("Brick", 0xB9603F, 0x96492F, 0.9, scale=5, bump=0.6, grime=0.3, wear=0xDE9C7C, wear_amount=0.7, variation=0.26),
        "mortar": surface("Mortar", 0xB3A998, 0x968C7D, 0.95, scale=4, bump=0.7, grime=0.3),
        "trim": surface("PaintedTrim", 0xF1E6CF, 0xDCCFB4, 0.6, scale=2, bump=0.15, grime=0.3, wear=0xA07F5B, wear_amount=0.8, variation=0.06),
        "glass": surface("GlassPaint", 0x9FD8DD, 0x6FB7C4, 0.15, scale=1.6, bump=0.0, grime=0.0, wear=0xF2FFFF, wear_amount=1.0, variation=0.14),
        "bread": surface("Lid", 0xD9A24C, 0xB97F35, 0.5, scale=4, bump=0.1, grime=0.2, variation=0.1),
    }


def place(k, count):
    rows = math.ceil(count / COLUMNS)
    return ((k % COLUMNS - (COLUMNS - 1) / 2) * SPACING, ((rows - 1) / 2 - k // COLUMNS) * SPACING, 0)


def bake(obj, name, folder, size, colour_pass, samples):
    import export_unity
    bpy.context.scene.cycles.samples = samples
    bpy.context.view_layer.objects.active = obj
    export_unity.bake(obj, name, folder, size, colour_pass)


def produce(label, makers, build_materials, assemblies=(), standing=False, view=11.5):
    """Builds, unwraps, bakes and exports a set. An assembly is a name prefix whose pieces keep
    their places under one parent, for things with moving parts."""
    folder = os.path.abspath(sys.argv[1])
    size = int(sys.argv[2]) if len(sys.argv) > 2 else 1024
    samples = int(sys.argv[3]) if len(sys.argv) > 3 else 6
    middles = {}
    os.makedirs(folder, exist_ok=True)
    kit.reset()
    bpy.context.scene.render.engine = "CYCLES"
    mats, objects = build_materials(), []
    for k, make in enumerate(makers):
        builder = Builder(mats)
        make(builder)
        obj = builder.finish(make.__name__, standing)
        obj.location = place(k, len(makers))
        middles[make.__name__] = Vector(obj["middle"])
        triangles = sum(len(p.vertices) - 2 for p in obj.data.polygons)
        print(f"{obj.name}: {triangles} triangles, {tuple(round(d, 2) for d in obj.dimensions)}", flush=True)
        obj.data.attributes.new("piece", "INT", "FACE").data.foreach_set("value", [k] * len(obj.data.polygons))
        objects.append(obj)

    sheet = join(objects, "Sheet")
    sheet.modifiers.new("Triangles", "TRIANGULATE")
    bpy.ops.object.modifier_apply(modifier="Triangles")
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=1.15, island_margin=0.002)
    bpy.ops.object.mode_set(mode="OBJECT")
    bake(sheet, f"{label}_Color", folder, size, True, samples)
    bake(sheet, f"{label}_Normal", folder, size, False, samples)

    # One plain material with the baked textures, then back to separate pieces.
    plain = bpy.data.materials.new(label)
    nodes, links = plain.node_tree.nodes, plain.node_tree.links
    bsdf = nodes["Principled BSDF"]
    bsdf.inputs["Roughness"].default_value = 0.75
    colour, normal, relief = nodes.new("ShaderNodeTexImage"), nodes.new("ShaderNodeTexImage"), nodes.new("ShaderNodeNormalMap")
    colour.image, normal.image = bpy.data.images[f"{label}_Color"], bpy.data.images[f"{label}_Normal"]
    links.new(colour.outputs[0], bsdf.inputs["Base Color"])
    links.new(normal.outputs[0], relief.inputs["Color"])
    links.new(relief.outputs[0], bsdf.inputs["Normal"])
    sheet.data.materials.clear()
    sheet.data.materials.append(plain)
    sheet.data.polygons.foreach_set("material_index", [0] * len(sheet.data.polygons))
    pieces = []
    for k, make in enumerate(makers):
        bm = bmesh.new()
        bm.from_mesh(sheet.data)
        layer = bm.faces.layers.int["piece"]
        bmesh.ops.delete(bm, geom=[f for f in bm.faces if f[layer] != k], context="FACES")
        bmesh.ops.translate(bm, vec=-Vector(place(k, len(makers))), verts=bm.verts)
        mesh = bpy.data.meshes.new(make.__name__)
        bm.to_mesh(mesh)
        bm.free()
        mesh.materials.append(plain)
        obj = bpy.data.objects.new(make.__name__, mesh)
        bpy.context.scene.collection.objects.link(obj)
        pieces.append(obj)
    bpy.data.objects.remove(sheet)
    parents = []
    for prefix in assemblies:
        parent = bpy.data.objects.new(prefix, None)
        bpy.context.scene.collection.objects.link(parent)
        parents.append(parent)
        for obj in pieces:
            if obj.name.startswith(prefix + "_"):
                obj.parent, obj.location = parent, middles[obj.name]
    bpy.ops.object.select_all(action="DESELECT")
    for obj in pieces + parents:
        obj.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(folder, f"{label}.fbx"), use_selection=True, apply_scale_options="FBX_SCALE_ALL",
                             axis_forward="-Z", axis_up="Y", bake_space_transform=True, mesh_smooth_type="FACE", add_leaf_bones=False,
                             bake_anim=False, use_tspace=True)

    ground = bpy.data.materials.new("Ground")
    ground.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = kit.rgb(0xCBBFA6)
    bpy.ops.mesh.primitive_plane_add(size=60 if not standing else 400, location=(0, 0, -0.6 if standing else 0))
    bpy.context.object.data.materials.append(ground)
    shown = [o for o in pieces if not o.parent] + parents
    for k, obj in enumerate(shown):
        spot = Vector(place(k, len(shown))) * (1 if standing else 0.72)
        obj.location = (spot.x, spot.y, obj.dimensions.z / 2 if obj.type == "MESH" and not standing else 0)
        obj.rotation_euler.z = math.radians(0 if standing else -20 if obj.type == "MESH" else 10)
    kit.stage("warm", target=(0, 0, 0), ortho=view, size=(1500, 1000), samples=16)
    kit.render(os.path.join(folder, f"{label}_Sheet.png"))


if __name__ == "__main__":
    produce("Debris", PIECES, materials)
