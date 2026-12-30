# Art source

Models are written as Blender Python (Blender 5.3 as the `bpy` module), so every building is reproducible.

- `blender/kit.py`: modelling, material, lighting and render helpers.
- `blender/bakery.py`: Green Valley bakery, `ruined` and `restored`.
- `blender/export_unity.py`: light mesh, baked colour and normal textures, FBX.
- `blender/debris.py`: the 20 carryable debris pieces on one shared texture.
- `blender/props.py`: sorting containers, material cubes, wheelbarrow and the robot Bolt.
- `blender/city.py`, `blender/city_preview.py`: the 12 places of the city, streets, river and layout.
- `blender/outskirts.py`: river, hills, woods, fields, farms and roads around the city.
- `blender/machines.py`: truck, crane, demolition blocks and the water and power tiles.
- `blender/blocks.py`: storey pieces that stack into the buildings the crane brings down.
- `blender/yard.py`: wrecks for the sliding yard, the truck bed and what is loaded on it.
- `blender/characters.py`: Marta, Theo, Rosa, Emil and Nadia, six jointed pieces each.
- `blender/check_fbx.py`: renders an exported FBX with only its baked textures.

The sign needs `REBUILD_FONT` to point at M PLUS Rounded 1c (SIL Open Font License).
