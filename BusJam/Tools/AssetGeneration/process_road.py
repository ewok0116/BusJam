"""Meshy road + grass segment -> game-ready, baked to game units:
 - rotated so the sidewalk faces the board (Blender +Y = Unity -Z)
 - scaled so the road band is BusWidth + 0.6 = 2.316 units wide
 - origin on the road's centre line, sidewalk top at height 0 (the walking plane)
 - decimated 842k -> ~12k triangles, UVs kept (uses the original texture)"""
import bpy, math, os, sys
OUT = sys.argv[sys.argv.index("--") + 1]; os.makedirs(OUT, exist_ok=True)
ROAD_MIN_Y, ROAD_MAX_Y = -0.27, 0.13       # measured road band (model space)
SIDEWALK_TOP = -0.048                      # measured
TARGET_ROAD_WIDTH = 4.4 * 0.39 + 0.6       # matches the game layout for a 4.4 long bus
S = TARGET_ROAD_WIDTH / (ROAD_MAX_Y - ROAD_MIN_Y)

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath="/home/claude/meshy_in/road/Road.fbx")
o = [x for x in bpy.data.objects if x.type == "MESH"][0]
bpy.context.view_layer.objects.active = o; o.select_set(True)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
tris = sum(len(p.vertices) - 2 for p in o.data.polygons)
m = o.modifiers.new("d", "DECIMATE"); m.ratio = 12000 / tris; bpy.ops.object.modifier_apply(modifier=m.name)

road_center_y = (ROAD_MIN_Y + ROAD_MAX_Y) / 2
for v in o.data.vertices:
    x, y, z = v.co.x, v.co.y - road_center_y, v.co.z - SIDEWALK_TOP
    v.co.x, v.co.y, v.co.z = -x * S, -y * S, z * S      # rotate 180 deg about Z, then scale
o.data.update()
o.name = o.data.name = "RoadSegment"
for p in o.data.polygons: p.use_smooth = True

img = bpy.data.images.load("/home/claude/meshy_in/road/Road_BaseColor.png")
mat = bpy.data.materials.new("RoadSegment"); mat.use_nodes = True
tex = mat.node_tree.nodes.new("ShaderNodeTexImage"); tex.image = img
mat.node_tree.links.new(tex.outputs["Color"], mat.node_tree.nodes["Principled BSDF"].inputs["Base Color"])
o.data.materials.clear(); o.data.materials.append(mat)

ys = [v.co.y for v in o.data.vertices]; zs = [v.co.z for v in o.data.vertices]
print("[segment] tris", sum(len(p.vertices) - 2 for p in o.data.polygons), "dims", tuple(round(d, 3) for d in o.dimensions),
      "y range", round(min(ys), 3), round(max(ys), 3), "z range", round(min(zs), 3), round(max(zs), 3), "scale", round(S, 3))
bpy.ops.wm.save_as_mainfile(filepath="/home/claude/meshy_work/road_ready.blend")
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, "RoadSegment.fbx"), use_selection=True, object_types={"MESH"},
    apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y", bake_space_transform=True,
    mesh_smooth_type="FACE", add_leaf_bones=False, path_mode="STRIP")
print("[exported]")
