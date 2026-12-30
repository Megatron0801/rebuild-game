"""RE:BUILD modelling kit: beveled primitives, layered materials and scene set-up for Blender.

Every primitive writes into a Part, one mesh per material, and gives each piece its own
random value in the "var" attribute, so bricks and tiles never share one flat colour.
"""
import math
import random

import bmesh
import bpy
from mathutils import Matrix, Vector

RNG = random.Random(7)
GAME = False  # True builds the lighter mesh that goes into Unity.


def rgb(code):
    """sRGB hex to the linear colour Blender expects."""
    def lin(c):
        c /= 255
        return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4
    return (lin(code >> 16 & 255), lin(code >> 8 & 255), lin(code & 255), 1.0)


def matrix(loc=(0, 0, 0), rot=(0, 0, 0)):
    m = Matrix.Translation(loc)
    return m @ Matrix.Rotation(math.radians(rot[2]), 4, "Z") @ Matrix.Rotation(math.radians(rot[1]), 4, "Y") \
        @ Matrix.Rotation(math.radians(rot[0]), 4, "X")


class Part:
    def __init__(self, name, material, collection, parent=None):
        self.name, self.material, self.collection = name, material, collection
        self.parent = parent or Matrix.Identity(4)
        self.verts, self.faces, self.var, self.sheets = [], [], [], set()

    def _add(self, verts, faces, m, var, sheet=False):
        """A sheet is open, so its given winding is kept: its outside cannot be worked out."""
        base = len(self.verts)
        if sheet:
            self.sheets.update(range(len(self.faces), len(self.faces) + len(faces)))
        m = self.parent @ m
        self.verts += [m @ Vector(v) for v in verts]
        self.faces += [[base + i for i in f] for f in faces]
        value = RNG.random() if var is None else var
        self.var += [value] * len(verts)

    def box(self, size, loc=(0, 0, 0), rot=(0, 0, 0), bevel=0.02, jitter=0.0, var=None, m=None):
        """A box with chamfered edges. Jitter shifts the corners, for hand-cut stone and broken pieces."""
        half = [s / 2 for s in size]
        if GAME and min(size) < 0.24:
            # Small pieces lose their chamfer: the baked texture carries the worn edge.
            verts = [[half[a] * (1 if c >> a & 1 else -1) + RNG.uniform(-jitter, jitter) for a in range(3)] for c in range(8)]
            faces = [[0, 1, 3, 2], [4, 5, 7, 6], [0, 1, 5, 4], [2, 3, 7, 6], [0, 2, 6, 4], [1, 3, 7, 5]]
            return self._add(verts, faces, m or matrix(loc, rot), var)
        bevel = min(bevel, min(half) * 0.45)
        verts, index = [], {}
        for c in range(8):
            sign = [1 if c >> a & 1 else -1 for a in range(3)]
            corner = [half[a] * sign[a] + RNG.uniform(-jitter, jitter) for a in range(3)]
            for axis in range(3):
                p = [corner[a] - (0 if a == axis else sign[a] * bevel) for a in range(3)]
                index[c, axis] = len(verts)
                verts.append(p)
        faces = []
        for axis in range(3):
            u, v, w = 1 << (axis + 1) % 3, 1 << (axis + 2) % 3, 1 << axis
            for side in (0, w):
                faces.append([index[side, axis], index[side | u, axis], index[side | u | v, axis], index[side | v, axis]])
            a1, a2 = (axis + 1) % 3, (axis + 2) % 3
            for c in (0, u, v, u | v):
                faces.append([index[c, a1], index[c | w, a1], index[c | w, a2], index[c, a2]])
        for c in range(8):
            faces.append([index[c, 0], index[c, 1], index[c, 2]])
        self._add(verts, faces, m or matrix(loc, rot), var)

    def tube(self, r0, r1, height, loc=(0, 0, 0), rot=(0, 0, 0), sides=12, var=None, m=None, chamfer=0.0):
        rings = [(r0, 0.0), (r1, height)]
        if chamfer:
            rings = [(r0 - chamfer, 0), (r0, chamfer), (r1, height - chamfer), (r1 - chamfer, height)]
        verts = [(r * math.cos(2 * math.pi * i / sides), r * math.sin(2 * math.pi * i / sides), z)
                 for r, z in rings for i in range(sides)]
        faces = [[k * sides + i, k * sides + (i + 1) % sides, (k + 1) * sides + (i + 1) % sides, (k + 1) * sides + i]
                 for k in range(len(rings) - 1) for i in range(sides)]
        faces += [list(range(sides)), list(range((len(rings) - 1) * sides, len(rings) * sides))]
        self._add(verts, faces, m or matrix(loc, rot), var)

    def lathe(self, profile, loc=(0, 0, 0), rot=(0, 0, 0), sides=16, var=None):
        verts = [(r * math.cos(2 * math.pi * i / sides), r * math.sin(2 * math.pi * i / sides), z)
                 for r, z in profile for i in range(sides)]
        faces = [[k * sides + i, k * sides + (i + 1) % sides, (k + 1) * sides + (i + 1) % sides, (k + 1) * sides + i]
                 for k in range(len(profile) - 1) for i in range(sides)]
        faces += [list(range(sides)), list(range((len(profile) - 1) * sides, len(profile) * sides))]
        self._add(verts, faces, matrix(loc, rot), var)

    def tile(self, width, length, thick, m, rise=0.07, var=None):
        """A curved clay roof tile lying along local y, its lower end lifted over the next row."""
        n = 6
        if GAME:
            n = 4
            verts = [((i / n - 0.5) * width, y, math.sin(i / n * math.pi) * rise + thick + lift + low)
                     for y, lift, low in ((0, 0.045, -0.06), (0, 0.045, 0), (length, 0, 0)) for i in range(n + 1)]
            k = n + 1
            return self._add(verts, [[r * k + i, r * k + i + 1, (r + 1) * k + i + 1, (r + 1) * k + i] for r in range(2) for i in range(n)], m, var)
        verts = []
        for y, lift in ((0, 0.045), (length, 0)):
            for layer in (0, thick):
                for i in range(n + 1):
                    t = i / n
                    verts.append(((t - 0.5) * width, y, math.sin(t * math.pi) * rise + layer + lift))
        k = n + 1
        faces = []
        for i in range(n):
            faces += [[k + i, k + i + 1, 3 * k + i + 1, 3 * k + i], [i, i + 1, 2 * k + i + 1, 2 * k + i],
                      [i, i + 1, k + i + 1, k + i], [2 * k + i, 2 * k + i + 1, 3 * k + i + 1, 3 * k + i]]
        faces += [[0, k, 3 * k, 2 * k], [n, k + n, 3 * k + n, 2 * k + n]]
        self._add(verts, faces, m, var)

    def prism(self, outline, depth, m, var=None):
        """An outline in local x/z pulled along y, centred."""
        n = len(outline)
        verts = [(x, -depth / 2, z) for x, z in outline] + [(x, depth / 2, z) for x, z in outline]
        faces = [list(range(n)), list(range(n, 2 * n))] + [[i, (i + 1) % n, n + (i + 1) % n, n + i] for i in range(n)]
        self._add(verts, faces, m, var)

    def rock(self, radius, loc, squash=0.7, var=None):
        bm = bmesh.new()
        bmesh.ops.create_icosphere(bm, subdivisions=1, radius=radius)
        for v in bm.verts:
            v.co *= RNG.uniform(0.72, 1.2)
            v.co.z *= squash
        bm.verts.index_update()
        verts = [v.co.copy() for v in bm.verts]
        faces = [[v.index for v in f.verts] for f in bm.faces]
        bm.free()
        self._add(verts, faces, matrix(loc, (RNG.uniform(0, 360),) * 3), var)

    def leaf(self, size, centre, normal, var=None):
        """A folded leaf: two triangles that share a raised spine."""
        n = Vector(normal).normalized()
        side = n.cross(Vector((RNG.uniform(-1, 1), RNG.uniform(-1, 1), RNG.uniform(-1, 1)))).normalized()
        along = n.cross(side)
        c = Vector(centre)
        verts = [c - along * size, c + side * size * 0.55 + n * size * 0.18, c + along * size * 1.1, c - side * size * 0.55 + n * size * 0.18]
        self._add(verts, [[0, 1, 2], [0, 2, 3]], Matrix.Identity(4), var)

    def build(self, smooth=True, cutters=()):
        if not self.verts:
            return None
        mesh = bpy.data.meshes.new(self.name)
        mesh.from_pydata([tuple(v) for v in self.verts], [], self.faces)
        mesh.attributes.new("var", "FLOAT", "POINT").data.foreach_set("value", self.var)
        bm = bmesh.new()
        bm.from_mesh(mesh)
        bmesh.ops.recalc_face_normals(bm, faces=[f for f in bm.faces if f.index not in self.sheets])
        bm.to_mesh(mesh)
        bm.free()
        mesh.materials.append(self.material)
        obj = bpy.data.objects.new(self.name, mesh)
        self.collection.objects.link(obj)
        for cutter in cutters:
            mod = obj.modifiers.new("Cut", "BOOLEAN")
            mod.operation, mod.solver, mod.object = "DIFFERENCE", "EXACT", cutter
        if cutters:
            depsgraph = bpy.context.evaluated_depsgraph_get()
            cut = bpy.data.meshes.new_from_object(obj.evaluated_get(depsgraph))
            obj.modifiers.clear()
            obj.data = cut
        if smooth:
            for polygon in obj.data.polygons:
                polygon.use_smooth = True
            obj.modifiers.new("Normals", "WEIGHTED_NORMAL").keep_sharp = True
            obj.data.set_sharp_from_angle(angle=math.radians(50))
        return obj


def cutter(outline, depth, m, name="Cutter"):
    """A hidden solid that a wall subtracts."""
    part = Part(name, None, bpy.context.scene.collection)
    part.prism(outline, depth, m)
    part.material = bpy.data.materials.get("Cut") or bpy.data.materials.new("Cut")
    obj = part.build(smooth=False)
    obj.hide_render = obj.hide_viewport = False
    obj.hide_render = True
    return obj


def blob(cx, cz, rx, rz, points=18, rough=0.18):
    """A jagged closed outline."""
    out = []
    for i in range(points):
        a = 2 * math.pi * i / points
        r = 1 + RNG.uniform(-rough, rough)
        out.append((cx + math.cos(a) * rx * r, cz + math.sin(a) * rz * r))
    return out


def inside(outline, x, z):
    hit = False
    for i in range(len(outline)):
        (x0, z0), (x1, z1) = outline[i - 1], outline[i]
        if (z0 > z) != (z1 > z) and x < (x1 - x0) * (z - z0) / (z1 - z0) + x0:
            hit = not hit
    return hit


# Materials -----------------------------------------------------------------

def surface(name, base, second, rough=0.7, metal=0.0, scale=3.0, bump=0.15, wear=None, wear_amount=0.5,
            grime=0.35, variation=0.25, glow=0.0, grime_colour=0x3A3026, fine=30.0, translucent=0.0):
    """Two-tone base + per-piece variation + grime in corners + worn edges + fine relief."""
    mat = bpy.data.materials.new(name)
    tree = mat.node_tree
    nodes, links = tree.nodes, tree.links
    bsdf = nodes["Principled BSDF"]

    def node(kind, **values):
        n = nodes.new(kind)
        for key, value in values.items():
            setattr(n, key, value)
        return n

    def mix(a, b, factor, blend="MIX"):
        n = node("ShaderNodeMix", data_type="RGBA", blend_type=blend)
        for socket, value in ((n.inputs[0], factor), (n.inputs[6], a), (n.inputs[7], b)):
            if isinstance(value, bpy.types.NodeSocket):
                links.new(value, socket)
            else:
                socket.default_value = value
        return n.outputs[2]

    def math_(op, a, b=0.0, clamp=True):
        n = node("ShaderNodeMath", operation=op, use_clamp=clamp)
        for socket, value in ((n.inputs[0], a), (n.inputs[1], b)):
            if isinstance(value, bpy.types.NodeSocket):
                links.new(value, socket)
            else:
                socket.default_value = value
        return n.outputs[0]

    coords = node("ShaderNodeTexCoord").outputs["Object"]

    def noise(size, detail=5.0):
        n = node("ShaderNodeTexNoise")
        n.inputs["Scale"].default_value, n.inputs["Detail"].default_value = size, detail
        links.new(coords, n.inputs["Vector"])
        return n.outputs[0]

    def ramp(value, lo, hi):
        n = node("ShaderNodeMapRange")
        links.new(value, n.inputs[0])
        n.inputs[1].default_value, n.inputs[2].default_value = lo, hi
        return n.outputs[0]

    broad = ramp(noise(scale), 0.35, 0.68)
    colour = mix(rgb(base), rgb(second), broad)
    var = node("ShaderNodeAttribute", attribute_name="var").outputs["Fac"]
    shade = node("ShaderNodeHueSaturation")
    links.new(colour, shade.inputs["Color"])
    links.new(math_("ADD", math_("MULTIPLY", var, variation * 2, False), 1 - variation, False), shade.inputs["Value"])
    links.new(math_("ADD", math_("MULTIPLY", var, variation * 0.12, False), 0.5 - variation * 0.06, False), shade.inputs["Hue"])
    colour = shade.outputs[0]
    if grime:
        ao = node("ShaderNodeAmbientOcclusion", samples=6)
        ao.inputs["Distance"].default_value = 0.5
        corner = math_("SUBTRACT", 1.0, ramp(ao.outputs["AO"], 0.25, 0.9))
        patch = ramp(noise(scale * 0.6), 0.45, 0.75)
        colour = mix(colour, rgb(grime_colour), math_("MULTIPLY", math_("ADD", corner, math_("MULTIPLY", patch, grime * 0.7)), grime))
    if wear is not None:
        bevel = node("ShaderNodeBevel", samples=4)
        bevel.inputs["Radius"].default_value = 0.03
        dot = node("ShaderNodeVectorMath", operation="DOT_PRODUCT")
        links.new(bevel.outputs[0], dot.inputs[0])
        links.new(node("ShaderNodeNewGeometry").outputs["Normal"], dot.inputs[1])
        edge = ramp(math_("SUBTRACT", 1.0, dot.outputs["Value"]), 0.01, 0.09)
        colour = mix(colour, rgb(wear), math_("MULTIPLY", math_("MULTIPLY", edge, ramp(noise(scale * 4), 0.35, 0.6)), wear_amount))
    links.new(colour, bsdf.inputs["Base Color"])
    detail = noise(fine)
    links.new(math_("ADD", math_("MULTIPLY", detail, 0.3, False), rough - 0.15), bsdf.inputs["Roughness"])
    bsdf.inputs["Metallic"].default_value = metal
    if bump:
        relief = node("ShaderNodeBump")
        relief.inputs["Strength"].default_value, relief.inputs["Distance"].default_value = bump, 0.03
        links.new(math_("ADD", detail, math_("MULTIPLY", broad, 0.6), False), relief.inputs["Height"])
        links.new(relief.outputs[0], bsdf.inputs["Normal"])
    if glow:
        links.new(colour, bsdf.inputs["Emission Color"])
        bsdf.inputs["Emission Strength"].default_value = glow
    if translucent:
        bsdf.inputs["Subsurface Weight"].default_value = translucent
        bsdf.inputs["Subsurface Radius"].default_value = (0.1, 0.2, 0.05)
    return mat


def glass(name, tint, glow=0.0, rough=0.08):
    mat = bpy.data.materials.new(name)
    bsdf = mat.node_tree.nodes["Principled BSDF"]
    bsdf.inputs["Base Color"].default_value = rgb(tint)
    bsdf.inputs["Roughness"].default_value = rough
    bsdf.inputs["Alpha"].default_value = 0.35 if not glow else 0.75
    if glow:
        bsdf.inputs["Emission Color"].default_value = rgb(0xFFC56B)
        bsdf.inputs["Emission Strength"].default_value = glow
    return mat


# Scene ---------------------------------------------------------------------

def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    RNG.seed(7)
    bpy.context.scene.world = bpy.data.worlds.new("World")


def stage(mood, target=(0.1, -0.4, 3.1), ortho=17.5, size=(1080, 1350), samples=64):
    """The game's camera angle and one of the two moods: 'cold' ruin or 'warm' restoration."""
    scene = bpy.context.scene
    warm = mood == "warm"
    world = scene.world.node_tree
    background = world.nodes.get("Background") or world.nodes.new("ShaderNodeBackground")
    background.inputs[0].default_value = rgb(0xB5D8EC if warm else 0xAEB4B6)
    background.inputs[1].default_value = 0.7 if warm else 0.85
    sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", "SUN"))
    sun.data.energy = 5.0 if warm else 2.6
    sun.data.color = rgb(0xFFD7A0 if warm else 0xD5DEE8)[:3]
    sun.data.angle = math.radians(2.5 if warm else 14)
    sun.rotation_euler = (math.radians(50), 0, math.radians(-28))
    scene.collection.objects.link(sun)
    camera = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
    camera.data.type, camera.data.ortho_scale = "ORTHO", ortho
    pitch, yaw = math.radians(30), math.radians(30)
    away = Vector((math.sin(yaw) * math.cos(pitch), -math.cos(yaw) * math.cos(pitch), math.sin(pitch)))
    camera.location = Vector(target) + away * 40
    camera.rotation_euler = (math.pi / 2 - pitch, 0, yaw)
    camera.data.clip_end = 200
    scene.collection.objects.link(camera)
    scene.camera = camera
    scene.render.engine = "CYCLES"
    scene.cycles.samples = samples
    scene.cycles.use_denoising = True
    scene.cycles.max_bounces = 5
    scene.render.resolution_x, scene.render.resolution_y = size
    scene.view_settings.view_transform = "AgX"
    looks = [l.identifier for l in scene.view_settings.bl_rna.properties["look"].enum_items] or []
    for look in ("AgX - Medium High Contrast", "Medium High Contrast"):
        try:
            scene.view_settings.look = look
            break
        except TypeError:
            continue
    scene.view_settings.exposure = 0.3 if warm else 0.35


def render(path):
    bpy.context.scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
