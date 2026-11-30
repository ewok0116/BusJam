import bpy, collections
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath="/home/claude/meshy_in/Stickman.fbx")
o = [x for x in bpy.data.objects if x.type == "MESH"][0]
bpy.context.view_layer.objects.active = o; o.select_set(True)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT"); bpy.ops.mesh.remove_doubles(threshold=0.0005); bpy.ops.object.mode_set(mode="OBJECT")
m = o.modifiers.new("d", "DECIMATE"); m.ratio = 0.0045; bpy.ops.object.modifier_apply(modifier=m.name)
# normalize: height 1, feet on ground, centred
vs = o.data.vertices
zmin = min(v.co.z for v in vs); zmax = max(v.co.z for v in vs)
cx = (min(v.co.x for v in vs) + max(v.co.x for v in vs)) / 2; cy = (min(v.co.y for v in vs) + max(v.co.y for v in vs)) / 2
s = 1.0 / (zmax - zmin)
for v in vs:
    v.co.x = (v.co.x - cx) * s; v.co.y = (v.co.y - cy) * s; v.co.z = (v.co.z - zmin) * s
o.data.update()
print("[tris]", sum(len(p.vertices) - 2 for p in o.data.polygons))
# profile: for z bands, list x-extent clusters (gaps reveal arms vs torso, legs)
for zb in [i / 40 for i in range(0, 40)]:
    xs = sorted(round(v.co.x, 2) for v in vs if zb <= v.co.z < zb + 0.025)
    if not xs: continue
    segs = []; start = xs[0]; prev = xs[0]
    for x in xs[1:]:
        if x - prev > 0.03: segs.append((start, prev)); start = x
        prev = x
    segs.append((start, prev))
    print(f"[z {zb:.3f}]", segs)
bpy.ops.wm.save_as_mainfile(filepath="/home/claude/meshy_work/stickman_norm.blend")
