#!/usr/bin/env python3
"""Export the packed ciudadortogonal Blender scene for the Unity runtime."""

import argparse
import re
import sys
from pathlib import Path

import bpy


def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1 :] if "--" in sys.argv else []
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--input", required=True, type=Path, help="Source .blend file")
    parser.add_argument("--output", required=True, type=Path, help="Unity Resources/CityOrtogonal folder")
    return parser.parse_args(argv)


def safe_filename(name):
    name = re.sub(r"[^\w.-]+", "_", name, flags=re.UNICODE).strip("._")
    return name or "texture"


def main():
    args = parse_args()
    bpy.ops.wm.open_mainfile(filepath=str(args.input.resolve()))

    output = args.output.resolve()
    textures = output / "Textures"
    textures.mkdir(parents=True, exist_ok=True)

    for image in bpy.data.images:
        if image.name == "Render Result" or image.size[0] == 0 or image.size[1] == 0:
            continue
        if image.name.lower().endswith(".hdr"):
            continue

        image_name = re.sub(r"\.\d{3}$", "", image.name)
        filename = safe_filename(Path(image_name).stem) + ".png"
        image.filepath_raw = str(textures / filename)
        image.file_format = "PNG"
        image.save()

    for material in bpy.data.materials:
        if not material.name.startswith("CityOrtho_"):
            material.name = "CityOrtho_" + material.name

    start = bpy.data.objects.get("StartPoint")
    if start is None:
        start = bpy.data.objects.new("StartPoint", None)
        bpy.context.scene.collection.objects.link(start)
    start.location = (-2.66, 6.45, 0.45)
    start.rotation_euler = (0.0, 0.0, 0.0)
    start.empty_display_type = "ARROWS"

    scene_objects = list(bpy.context.view_layer.objects)
    bpy.ops.object.select_all(action="DESELECT")
    for obj in scene_objects:
        if obj.type == "MESH" or obj == start:
            obj.select_set(True)
    bpy.context.view_layer.objects.active = start

    output.mkdir(parents=True, exist_ok=True)
    bpy.ops.export_scene.fbx(
        filepath=str(output / "CityOrtogonal.fbx"),
        use_selection=True,
        object_types={"MESH", "EMPTY"},
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        path_mode="COPY",
        embed_textures=True,
        axis_forward="-Z",
        axis_up="Y",
    )
    print(f"Exported {sum(obj.type == 'MESH' for obj in scene_objects)} meshes to {output}")


if __name__ == "__main__":
    main()
