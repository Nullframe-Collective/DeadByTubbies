"""Build metrically scaled Blender sources and Y-up FBXs from Blender in batch mode."""

import argparse
import json
import math
import sys
from pathlib import Path

import bpy
from mathutils import Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
import industrial
from meshkit import ROOT, materials


def model(asset, mat):
    lo, hi = asset.bounds()
    contact = [v + part.pivot for part in asset.parts for v in part.points
               if v.z + part.pivot.z < lo[2] + .075]
    center = [(min(v[i] for v in contact) + max(v[i] for v in contact)) * .5 for i in (0,1)]
    ground = Vector((-center[0], -center[1], -lo[2]))
    root = bpy.data.objects.new("deadbytubbies." + asset.key, None)
    bpy.context.collection.objects.link(root)
    armature = asset.rig(root, ground) if asset.rig else None
    triangles = 0
    for part in asset.parts:
        obj = part.finish(mat, root)
        obj.location += ground
        triangles += len(obj.data.loop_triangles)
        if armature:
            names = {name for weight in part.weights if weight for name in weight}
            groups = {name: obj.vertex_groups.new(name=name) for name in sorted(names)}
            for index, weight in enumerate(part.weights):
                if not weight or not math.isclose(sum(weight.values()), 1.0):
                    raise ValueError(asset.key + " has an unweighted vertex")
                for name, value in weight.items():
                    groups[name].add([index], value, 'REPLACE')
            modifier = obj.modifiers.new("Humanoid Skin", 'ARMATURE')
            modifier.object = armature
            modifier.use_deform_preserve_volume = True
    for name, position in asset.sockets.items():
        socket = bpy.data.objects.new(name, None)
        bpy.context.collection.objects.link(socket)
        socket.parent = root
        world = Vector(position) + ground
        socket.location = world
        socket.empty_display_size = .045
        socket["DBT_Socket"] = True
        if armature and name in ("Grip_R", "Wrist_R", "ShoulderMount_L"):
            socket.parent = armature
            socket.parent_type = 'BONE'
            socket.parent_bone = {"ShoulderMount_L": "LeftShoulder", "Wrist_R": "RightLowerArm", "Grip_R": "RightHand"}[name]
            bpy.context.view_layer.update()
            transform = socket.matrix_world.copy()
            transform.translation = world
            socket.matrix_world = transform
    if triangles > 5000:
        raise ValueError(asset.key + " exceeds 5,000 triangles: " + str(triangles))
    info = {"id": "deadbytubbies." + asset.key, "triangles": triangles,
            "size": [round(hi[i]-lo[i], 3) for i in (0, 2, 1)],
            "parts": [part.name for part in asset.parts], "sockets": list(asset.sockets), "humanoid": bool(armature)}
    print(json.dumps(info), flush=True)
    return root, info


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.unit_settings.system = 'METRIC'
    bpy.context.scene.unit_settings.scale_length = 1.0
    return materials()


def export(builders):
    out = ROOT / "Export"
    out.mkdir(parents=True, exist_ok=True)
    entries = []
    for build in builders:
        mat = reset()
        root, info = model(build(), mat)
        entries.append(info)
        path = out / info["id"]
        bpy.ops.object.select_all(action='SELECT')
        bpy.context.view_layer.objects.active = root
        bpy.ops.export_scene.fbx(filepath=str(path) + ".fbx", use_selection=True,
                                 axis_forward='-Z', axis_up='Y', apply_unit_scale=True,
                                 apply_scale_options='FBX_SCALE_UNITS', mesh_smooth_type='EDGE',
                                 object_types={'EMPTY', 'MESH', 'ARMATURE'}, use_mesh_modifiers=True,
                                 add_leaf_bones=False, use_armature_deform_only=True, bake_anim=False,
                                 path_mode='RELATIVE')
        bpy.ops.file.pack_all()
        bpy.context.preferences.filepaths.save_version = 0
        bpy.ops.wm.save_as_mainfile(filepath=str(path) + ".blend")
    (out / "Models.json").write_text(json.dumps({"models": entries}, indent=2) + "\n", encoding="utf-8")


def render_setup(width, height, samples=12):
    scene = bpy.context.scene
    scene.render.engine = 'CYCLES'
    scene.cycles.samples = samples
    scene.cycles.use_denoising = True
    scene.cycles.max_bounces = 5
    scene.render.film_transparent = True
    scene.render.image_settings.color_mode = 'RGBA'
    scene.render.resolution_x = width
    scene.render.resolution_y = height
    scene.render.resolution_percentage = 100
    scene.view_settings.view_transform = 'AgX'
    scene.view_settings.exposure = .32
    world = bpy.data.worlds.new("Studio ambient")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (.22, .28, .33, 1)
    world.node_tree.nodes["Background"].inputs[1].default_value = .28
    scene.world = world
    return scene


def aim(location, target):
    return (Vector(target) - Vector(location)).to_track_quat('-Z', 'Y').to_euler()


def camera(scene, position, target, width):
    data = bpy.data.cameras.new("Asset Preview")
    data.type = 'ORTHO'
    data.ortho_scale = width
    obj = bpy.data.objects.new(data.name, data)
    scene.collection.objects.link(obj)
    obj.location = position
    obj.rotation_euler = aim(position, target)
    scene.camera = obj


def light(scene, name, position, target, power, size, color):
    data = bpy.data.lights.new(name, 'AREA')
    data.energy = power
    data.size = size
    data.color = color
    obj = bpy.data.objects.new(name, data)
    scene.collection.objects.link(obj)
    obj.location = position
    obj.rotation_euler = aim(position, target)


def preview_progress(output):
    mat = reset()
    scene = render_setup(1400, 800)
    layout = ((industrial.generator, (-3.0, -.17, 0), 1.42, -.20),
              (industrial.pole_light, (-2.44, .53, 0), .89, -.10),
              (industrial.hook, (-.88, .14, 0), .91, .24),
              (industrial.gate, (2.1, .31, 0), .93, -.10),
              (industrial.gate_switch, (4.37, -.43, 0), .96, -.12))
    for builder, position, scale, azimuth in layout:
        root, _ = model(builder(), mat)
        root.location = position
        root.scale = (scale,) * 3
        root.rotation_euler.z = azimuth
    camera(scene, (2.2, -17, 5.8), (.55, 0, 1.73), 9.45)
    light(scene, "Key", (-3.5, -6, 8), (0,0,1.5), 3000, 6, (1.0,.83,.66))
    light(scene, "Fill", (5, -5, 4), (0,0,1.4), 1500, 6, (.61,.76,1))
    light(scene, "Rim", (1, 5, 7), (0,0,1.5), 3900, 6, (.72,.86,1))
    scene.render.filepath = str(output)
    bpy.ops.render.render(write_still=True)


def preview_assets(builders, output):
    output.mkdir(parents=True, exist_ok=True)
    for build in builders:
        asset = build()
        mat = reset()
        scene = render_setup(500, 420, 10)
        model(asset, mat)
        lo, hi = asset.bounds()
        extent = Vector(hi) - Vector(lo)
        target = Vector(((lo[0]+hi[0])/2, (lo[1]+hi[1])/2, extent.z*.49))
        extent_size = max(extent)
        view = Vector((.24, -1.0, .15) if asset.rig else (.62, -1, .45))
        camera_width = max(extent.x + extent.y*.46, extent.z*1.19 + extent.y*.34) * 1.26
        camera(scene, target + view*extent_size*3, target, camera_width)
        scale = extent_size
        for name, v, watts, size, color in (
            ("Key", (-1.2,-1.6,2), 116, 1.6, (1,.82,.65)),
            ("Fill", (1.4,-1.1,.72), 78, 1.5, (.65,.8,1)),
            ("Rim", (.1,1.2,1.6), 170, 1.3, (.74,.85,1)),
        ):
            light(scene, name, target+Vector(v)*scale, target, watts*scale*scale, size*scale, color)
        scene.render.filepath = str(output / (asset.key + ".png"))
        bpy.ops.render.render(write_still=True)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("mode", choices=("export", "preview", "progress"))
    parser.add_argument("--output", type=Path)
    parser.add_argument("--group", choices=("industrial", "characters", "props", "all"), default="all")
    parser.add_argument("--only", help="Render just the requested asset ID suffix")
    args = parser.parse_args(sys.argv[sys.argv.index("--") + 1:])
    if args.mode == "progress":
        preview_progress(args.output)
        return
    builders = industrial.BUILDERS
    if args.group in ("all", "props", "characters"):
        import additional
        import characters
        if args.group == "characters":
            builders = characters.BUILDERS
        else:
            builders += additional.BUILDERS
            if args.group == "all":
                builders += characters.BUILDERS
    if args.mode == "export":
        export(builders)
    else:
        if args.only:
            builders = [build for build in builders if build().key == args.only]
            if not builders:
                raise ValueError("Unknown asset: " + args.only)
        preview_assets(builders, args.output)


if __name__ == "__main__":
    main()
