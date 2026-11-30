import bpy, math
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath="/home/claude/meshy_in/MeshyBus.fbx")
o = [o for o in bpy.data.objects if o.type=="MESH"][0]
bpy.context.view_layer.objects.active = o; o.select_set(True)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
# weld duplicated vertices first so the collapse keeps the surface closed
bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT"); bpy.ops.mesh.remove_doubles(threshold=0.0005); bpy.ops.object.mode_set(mode="OBJECT")
for ratio in (0.012,):
    m = o.modifiers.new("dec", "DECIMATE"); m.ratio = ratio; m.use_collapse_triangulate = True
    bpy.ops.object.modifier_apply(modifier=m.name)
tris = sum(len(p.vertices)-2 for p in o.data.polygons)
print("[decimated tris]", tris)
bpy.ops.wm.save_as_mainfile(filepath="/home/claude/meshy_work/bus_dec.blend")
