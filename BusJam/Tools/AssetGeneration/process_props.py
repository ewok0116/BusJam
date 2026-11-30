"""Meshy tile / plate -> game-ready: decimated, centred, base on the ground, palette UV (white),
sharp edges kept via edge split, exported as FBX."""
import bpy, os, sys, math
src = open("/home/claude/assets_build/build_assets.py").read()
exec(src.split("# ----------------------------------------------------------------------------- main")[0])
OUT = sys.argv[sys.argv.index("--") + 1]; os.makedirs(OUT, exist_ok=True)

def process(src_name, out_name, target_tris):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    global PALETTE_IMAGE, SHARED_MATERIAL
    SHARED_MATERIAL = None
    PALETTE_IMAGE = build_palette_image()
    bpy.ops.import_scene.fbx(filepath=f"/home/claude/meshy_in/{src_name}.fbx")
    o = [x for x in bpy.data.objects if x.type == "MESH"][0]
    bpy.context.view_layer.objects.active = o; o.select_set(True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT"); bpy.ops.mesh.remove_doubles(threshold=0.0005); bpy.ops.object.mode_set(mode="OBJECT")
    tris = sum(len(p.vertices) - 2 for p in o.data.polygons)
    m = o.modifiers.new("d", "DECIMATE"); m.ratio = target_tris / tris; bpy.ops.object.modifier_apply(modifier=m.name)
    vs = o.data.vertices
    cx = (min(v.co.x for v in vs) + max(v.co.x for v in vs)) / 2
    cy = (min(v.co.y for v in vs) + max(v.co.y for v in vs)) / 2
    zmin = min(v.co.z for v in vs)
    for v in vs: v.co.x -= cx; v.co.y -= cy; v.co.z -= zmin
    o.data.update()
    o.name = o.data.name = out_name
    bpy.context.scene.cursor.location = (0, 0, 0)
    finalize(o, "white")
    o.data.materials.clear(); o.data.materials.append(shared_material())
    for p in o.data.polygons: p.use_smooth = True
    es = o.modifiers.new("split", "EDGE_SPLIT"); es.split_angle = math.radians(40)
    bpy.ops.object.modifier_apply(modifier=es.name)
    print(f"[{out_name}] tris", sum(len(p.vertices) - 2 for p in o.data.polygons), "dims", tuple(round(d, 3) for d in o.dimensions))
    export_fbx(o, f"{out_name}.fbx")

process("Tile", "GridTile", 900)
process("Plate", "SlotPlate", 700)
