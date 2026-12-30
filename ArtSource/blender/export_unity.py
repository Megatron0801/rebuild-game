"""Bakes the bakery's layered materials into one texture set and exports it for Unity.

    python export_unity.py ruined|restored OUTPUT_FOLDER [texture size]
"""
import os
import sys
import time

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy  # noqa: E402
import kit  # noqa: E402
from bakery import Bakery  # noqa: E402

# These keep their own simple Unity materials.
SEPARATE = {"Glass": "Glass", "LampGlow": "Glow", "GoldSeam": "Gold"}


def join(objects, name):
    bpy.ops.object.select_all(action="DESELECT")
    for obj in objects:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.object.convert(target="MESH")
    bpy.ops.object.join()
    obj = bpy.context.view_layer.objects.active
    obj.name = obj.data.name = name
    return obj


def bake(obj, name, folder, size, colour_pass):
    image = bpy.data.images.new(name, size, size, alpha=False)
    if not colour_pass:
        image.colorspace_settings.name = "Non-Color"
    for slot in obj.material_slots:
        nodes, links = slot.material.node_tree.nodes, slot.material.node_tree.links
        target = nodes.get("BakeTarget") or nodes.new("ShaderNodeTexImage")
        target.name, target.image = "BakeTarget", image
        nodes.active = target
        if colour_pass:
            bsdf = nodes["Principled BSDF"]
            colour = bsdf.inputs["Base Color"]
            emit = nodes.new("ShaderNodeEmission")
            if colour.links:
                links.new(colour.links[0].from_socket, emit.inputs[0])
            else:
                emit.inputs[0].default_value = colour.default_value
            links.new(emit.outputs[0], nodes["Material Output"].inputs["Surface"])
    scene = bpy.context.scene
    scene.render.bake.margin = 3
    bpy.ops.object.bake(type="EMIT" if colour_pass else "NORMAL")
    for slot in obj.material_slots:
        nodes, links = slot.material.node_tree.nodes, slot.material.node_tree.links
        links.new(nodes["Principled BSDF"].outputs[0], nodes["Material Output"].inputs["Surface"])
    image.filepath_raw = os.path.join(folder, name + ".png")
    image.file_format = "PNG"
    image.save()


def main():
    state, folder = sys.argv[1], os.path.abspath(sys.argv[2])
    size = int(sys.argv[3]) if len(sys.argv) > 3 else 2048
    os.makedirs(folder, exist_ok=True)
    kit.reset()
    kit.GAME = True
    Bakery(state == "ruined").build()
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 6
    label = "Bakery_" + state.capitalize()

    groups = {}
    for obj in list(bpy.data.objects):
        material = obj.active_material.name if obj.active_material else ""
        groups.setdefault(SEPARATE.get(material, "Body"), []).append(obj)
    exported = [join(objects, f"{label}_{group}") for group, objects in groups.items()]
    body = next(o for o in exported if o.name.endswith("_Body"))

    for obj in exported:
        obj.modifiers.new("Triangles", "TRIANGULATE")
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.modifier_apply(modifier="Triangles")
    started = time.time()
    bpy.ops.object.select_all(action="DESELECT")
    body.select_set(True)
    bpy.context.view_layer.objects.active = body
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=1.15, island_margin=0.0004)
    bpy.ops.object.mode_set(mode="OBJECT")
    print(f"unwrapped in {time.time() - started:.0f}s", flush=True)
    bake(body, label + "_Color", folder, size, True)
    print(f"colour done at {time.time() - started:.0f}s", flush=True)
    bake(body, label + "_Normal", folder, size, False)
    print(f"normal done at {time.time() - started:.0f}s", flush=True)

    for obj in exported:
        name = obj.name.rsplit("_", 1)[1]
        plain = bpy.data.materials.new(f"{label}_{name}" if name == "Body" else name)
        obj.data.materials.clear()
        obj.data.materials.append(plain)
        for polygon in obj.data.polygons:
            polygon.material_index = 0
        triangles = sum(len(p.vertices) - 2 for p in obj.data.polygons)
        print(f"{obj.name}: {triangles} triangles")
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.export_scene.fbx(filepath=os.path.join(folder, label + ".fbx"), use_selection=True, apply_scale_options="FBX_SCALE_ALL",
                             axis_forward="-Z", axis_up="Y", bake_space_transform=True, mesh_smooth_type="FACE", add_leaf_bones=False, bake_anim=False, use_tspace=True)


if __name__ == "__main__":
    main()
