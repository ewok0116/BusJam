"""Turns the raw Meshy bus into a game-ready asset:
decimated mesh, palette UVs, split into BusBody (tinted in Unity) and BusDetails (fixed colours),
seat anchor empties, front pointing to Blender -X (Unity +X), wheels on the ground."""
import bpy, bmesh, math, os, sys
from mathutils import Vector
src = open("/home/claude/assets_build/build_assets.py").read()
exec(src.split("# ----------------------------------------------------------------------------- main")[0])
OUT = sys.argv[sys.argv.index("--") + 1]; os.makedirs(OUT, exist_ok=True)

bpy.ops.wm.open_mainfile(filepath="/home/claude/meshy_work/bus_dec.blend")
PALETTE_IMAGE = build_palette_image()
o = [x for x in bpy.data.objects if x.type == "MESH"][0]
o.name = "Bus"

WHEELS = [(-0.42, -0.204), (0.55, -0.204)]    # (x, z) centres, model space before rotation
TYRE_R, HUB_R = 0.135, 0.065

def classify(c, n):
    ay = abs(c.y)
    # wheels
    if c.z < -0.06 and ay > 0.2:
        for wx, wz in WHEELS:
            d = math.hypot(c.x - wx, c.z - wz)
            if d < HUB_R and abs(n.y) > 0.6: return "hub"
            if d < TYRE_R: return "tyre"
    # side windows: recessed panes on the outer walls
    if abs(n.y) > 0.7 and 0.03 < c.z < 0.245 and -0.48 < c.x < 0.77 and 0.30 < ay < 0.337: return "glass"
    # door (rear-left in the side view)
    if abs(n.y) > 0.7 and -0.17 < c.z < 0.255 and -0.75 < c.x < -0.54 and 0.30 < ay < 0.337: return "glass"
    # windshield (+X) and rear window (-X)
    if abs(n.x) > 0.7 and abs(c.x) > 0.85 and -0.02 < c.z < 0.29 and ay < 0.27: return "glass"
    # headlights on the front face
    if n.x > 0.7 and c.x > 0.88 and -0.2 < c.z < -0.06 and 0.18 < ay < 0.3: return "light"
    # interior: benches and floor
    if ay < 0.245 and abs(c.x) < 0.86 and c.z > -0.03 and c.z < 0.2:
        if n.z > 0.8 and c.z < 0.03: return "trim"
        return "seat"
    return "white"

bm = bmesh.new(); bm.from_mesh(o.data)
uv = bm.loops.layers.uv.verify()
detail_faces = []
counts = {}
for f in bm.faces:
    cls = classify(f.calc_center_median(), f.normal)
    counts[cls] = counts.get(cls, 0) + 1
    u, v = cell_uv(cls)
    for l in f.loops: l[uv].uv = (u, v)
    f.material_index = 0 if cls == "white" else 1
bm.to_mesh(o.data); bm.free()
print("[classes]", counts)

# Seat anchors: the bench tops form one strip from x=-0.75 to 0.75 at z=0.15 (three benches).
seat_x = [-0.5, 0.0, 0.5]
seat_z = 0.11
print("[seats x]", seat_x, "z", seat_z)

tags = [p.material_index for p in o.data.polygons]  # read before touching material slots

# Materials and smooth shading.
mat = shared_material()
o.data.materials.clear(); o.data.materials.append(mat)
for p in o.data.polygons: p.use_smooth = True

# Split into body / details by the face tag stored in material_index (0 body, 1 details).
def extract(name, keep_tag):
    me = o.data.copy(); me.name = name
    bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if tags[f.index] != keep_tag], context="FACES")
    for f in bm.faces: f.material_index = 0
    bm.to_mesh(me); bm.free()
    obj = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(obj)
    return obj
body = extract("BusBody", 0)
details = extract("BusDetails", 1)
bpy.data.objects.remove(o)

# Seat empties, then orient: rotate 180 about Z (front to -X) and put wheels on the ground.
root = bpy.data.objects.new("BusRoot", None); bpy.context.collection.objects.link(root)
for i, x in enumerate(seat_x):
    e = bpy.data.objects.new(f"Seat{i}", None); bpy.context.collection.objects.link(e)
    e.location = (x, 0, seat_z); e.parent = root
body.parent = root; details.parent = root
root.rotation_euler = (0, 0, math.pi)
root.location = (0, 0, 0.349)
bpy.context.view_layer.update()
for obj in (body, details):
    bpy.ops.object.select_all(action="DESELECT"); obj.select_set(True); bpy.context.view_layer.objects.active = obj
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)  # bake into vertices (world space via parent)
for obj in [x for x in bpy.data.objects if x.name.startswith("Seat")]:
    mw = obj.matrix_world.copy(); obj.parent = None; obj.matrix_world = mw
for obj in (body, details):
    mw = obj.matrix_world.copy(); obj.parent = None; obj.matrix_world = mw
bpy.data.objects.remove(root)
bpy.context.view_layer.update()
for obj in (body, details):
    bpy.ops.object.select_all(action="DESELECT"); obj.select_set(True); bpy.context.view_layer.objects.active = obj
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
print("[tris]", {x.name: sum(len(p.vertices) - 2 for p in x.data.polygons) for x in (body, details)})
print("[seats]", [(x.name, tuple(round(c, 3) for c in x.location)) for x in bpy.data.objects if x.name.startswith("Seat")])
bpy.ops.wm.save_as_mainfile(filepath="/home/claude/meshy_work/bus_ready.blend")

# Export: meshes + seat empties.
bpy.ops.object.select_all(action="SELECT")
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, "Bus.fbx"), use_selection=True, object_types={"MESH", "EMPTY"},
    apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y", bake_space_transform=True,
    mesh_smooth_type="FACE", add_leaf_bones=False, path_mode="COPY", embed_textures=True)
print("[exported]")
