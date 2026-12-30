"""Renders an exported FBX with only its baked textures, as Unity will see it."""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy  # noqa: E402
import kit  # noqa: E402

folder, state, out = sys.argv[1:4]
kit.reset()
label = "Bakery_" + state
bpy.ops.import_scene.fbx(filepath=f"{folder}/{label}.fbx")
for mat in bpy.data.materials:
    tree = mat.node_tree
    bsdf = tree.nodes["Principled BSDF"]
    if mat.name.startswith(label):
        for kind in ("Color", "Normal"):
            tex = tree.nodes.new("ShaderNodeTexImage")
            tex.image = bpy.data.images.load(f"{folder}/{label}_{kind}.png")
            if kind == "Color":
                tree.links.new(tex.outputs[0], bsdf.inputs["Base Color"])
            else:
                tex.image.colorspace_settings.name = "Non-Color"
                bump = tree.nodes.new("ShaderNodeNormalMap")
                tree.links.new(tex.outputs[0], bump.inputs["Color"])
                tree.links.new(bump.outputs[0], bsdf.inputs["Normal"])
        bsdf.inputs["Roughness"].default_value = 0.8
    elif mat.name.startswith("Gold"):
        bsdf.inputs["Base Color"].default_value = kit.rgb(0xE8981C)
        bsdf.inputs["Metallic"].default_value = 0.9
        bsdf.inputs["Roughness"].default_value = 0.25
    elif mat.name.startswith("Glow"):
        bsdf.inputs["Emission Color"].default_value = kit.rgb(0xFFD58A)
        bsdf.inputs["Emission Strength"].default_value = 5
    elif mat.name.startswith("Glass"):
        bsdf.inputs["Alpha"].default_value = 0.3
print([(o.name, tuple(round(x, 2) for x in o.dimensions)) for o in bpy.data.objects])
kit.stage("cold" if state == "Ruined" else "warm", samples=12, size=(640, 800))
kit.render(out)
