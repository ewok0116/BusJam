import bpy, collections, statistics
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath="/home/claude/meshy_in/road/Road.fbx")
o = [x for x in bpy.data.objects if x.type == "MESH"][0]
bpy.context.view_layer.objects.active = o; o.select_set(True)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
me = o.data
zs = [v.co.z for v in me.vertices]; ys = [v.co.y for v in me.vertices]
print("[bounds y]", round(min(ys),3), round(max(ys),3), "[z]", round(min(zs),3), round(max(zs),3))
band = collections.defaultdict(list)
for p in me.polygons:
    if p.normal.z > 0.95 and abs(p.center.x) < 0.8:
        band[round(p.center.y / 0.02) * 0.02].append(p.center.z)
for y in sorted(band):
    v = band[y]
    print(f"[y {y:+.2f}] n={len(v):5d} median z={statistics.median(v):.3f} min={min(v):.3f}")
