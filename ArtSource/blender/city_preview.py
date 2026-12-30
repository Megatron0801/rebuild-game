"""Puts the exported city together on its ground and renders it: a check of what Unity will receive.

    python city_preview.py FOLDER ruined|restored|half OUTPUT.png [width] [metres shown]
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy  # noqa: E402
import kit  # noqa: E402
from city import LAYOUT  # noqa: E402

folder, state, out = sys.argv[1:4]
width = int(sys.argv[4]) if len(sys.argv) > 4 else 900
kit.reset()
done = {"ruined": [], "restored": list(LAYOUT), "half": ["bakery", "repair_shop", "water_tower", "corner_house", "power_station"]}[state]


def load(label):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=f"{folder}/{label}.fbx")
    material = bpy.data.materials.new(label)
    tree = material.node_tree
    bsdf = tree.nodes["Principled BSDF"]
    bsdf.inputs["Roughness"].default_value = 0.8
    texture = tree.nodes.new("ShaderNodeTexImage")
    texture.image = bpy.data.images.load(f"{folder}/{label}_Color.png")
    tree.links.new(texture.outputs[0], bsdf.inputs["Base Color"])
    for obj in set(bpy.data.objects) - before:
        obj.data.materials.clear()
        obj.data.materials.append(material)


for name in ("Ruined", "Restored"):
    load("City_" + name)
load("CityGround_" + ("Ruined" if state == "ruined" else "Restored"))
if os.path.exists(f"{folder}/CityOutskirts_Restored.fbx"):
    load("CityOutskirts_" + ("Ruined" if state == "ruined" else "Restored"))
for obj in list(bpy.data.objects):
    place, _, kind = obj.name.rpartition("_")
    if place in LAYOUT:
        obj.location.x, obj.location.y = LAYOUT[place][:2]
        obj.hide_render = (kind == "Restored") != (place in done)
kit.stage("cold" if state == "ruined" else "warm", target=(0, 1, 2), ortho=float(sys.argv[5]) if len(sys.argv) > 5 else 78, size=(width, int(width * 0.95)), samples=16)
bpy.data.objects["Camera"].location *= 4
bpy.data.objects["Camera"].data.clip_end = 900
kit.render(out)
print("triangles shown", sum(len(o.data.polygons) for o in bpy.data.objects if o.type == "MESH" and not o.hide_render))
