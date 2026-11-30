# Mock of the Unity Game scene with the final assets. Unity (x, y, z) -> Blender (x, -z, y)
# (Blender +Y = Unity -Z, matching the FBX export convention used for the assets).
import bpy, math, os
src = open("/home/claude/assets_build/build_assets.py").read()
exec(src.split("# ----------------------------------------------------------------------------- main")[0])
bpy.ops.wm.read_factory_settings(use_empty=True)

def U(x, y, z): return (x, -z, y)
def append(blend, names):
    with bpy.data.libraries.load(blend) as (src_data, dst):
        dst.objects = [n for n in src_data.objects if n in names]
    out = []
    for ob in dst.objects:
        bpy.context.collection.objects.link(ob); out.append(ob)
    return out
def dup(obj, loc):
    c = obj.copy(); c.data = obj.data.copy() if obj.type == "MESH" else obj.data
    bpy.context.collection.objects.link(c); c.location = loc; return c
def tint_mat(base, color):
    m = base.copy(); nodes = m.node_tree.nodes
    tex = next(n for n in nodes if n.type == "TEX_IMAGE"); mix = nodes.new("ShaderNodeMix"); mix.data_type="RGBA"; mix.blend_type="MULTIPLY"
    mix.inputs[0].default_value=1; mix.inputs[7].default_value=(*[srgb_to_linear(c) for c in color],1)
    m.node_tree.links.new(tex.outputs["Color"], mix.inputs[6]); m.node_tree.links.new(mix.outputs[2], nodes["Principled BSDF"].inputs["Base Color"])
    return m
def flat(color):
    m = bpy.data.materials.new("f"); m.use_nodes = True
    m.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (*[srgb_to_linear(c) for c in color], 1); return m
def block(center_u, size_u, color):
    bpy.ops.mesh.primitive_cube_add(size=1, location=U(*center_u)); o = bpy.context.active_object
    o.scale = (size_u[0], size_u[2], size_u[1]); o.data.materials.append(flat(color)); return o

W, H, SLOTS, BUSLEN = 6, 6, 5, 4.4
rows = ["GRG..G","YRRY..","RBGBYB",".#.#..","YRG.BB","RYBGY#"]
cols = {"R": (0.90,0.22,0.21), "B": (0.12,0.53,0.90), "G": (0.26,0.63,0.28), "Y": (0.99,0.85,0.21)}
WAIT_Z, SLOT_SP = 1.75, 1.05
road_near = WAIT_Z + 0.8; road_far = road_near + BUSLEN*0.39 + 0.6; road_c = (road_near + road_far)/2

# ground, board plate + frame, sidewalk underlay
block((0,-0.25,-2), (200,0.2,200), (0.47,0.76,0.33))
cz = 0.5 - H/2; bw, bd = W + 0.24, H + 0.24
block((0,-0.19,cz), (bw,0.1,bd), (0.80,0.82,0.95))
for dz in (1,-1): block((0,-0.06,cz+dz*(bd+0.22)/2), (bw+0.44,0.22,0.22), (0.98,0.94,0.84))
for dx in (1,-1): block((dx*(bw+0.22)/2,-0.06,cz), (0.22,0.22,bd), (0.98,0.94,0.84))
block((0,-0.06,(0.84+road_near)/2), (200,0.1,road_near-0.84), (0.93,0.89,0.80))

# road segments
seg = append("/home/claude/meshy_work/road_ready.blend", ["RoadSegment"])[0]
L = 1.903 * 5.79
seg.location = U(0, 0, road_c)
for i in (-2,-1,1,2): dup(seg, U(i*L, 0, road_c))

# tiles, slots, obstacles (simple stand-ins from the processed props)
bpy.ops.import_scene.fbx(filepath="/home/claude/meshy_work/out/GridTile.fbx"); tile = bpy.context.selected_objects[0]
bpy.ops.import_scene.fbx(filepath="/home/claude/meshy_work/out/SlotPlate.fbx"); slot = bpy.context.selected_objects[0]
for ob, fp in ((tile, 0.92), (slot, 0.98)):
    k = fp / max(ob.dimensions.x, ob.dimensions.y); ob.scale = (k,k,k); bpy.context.view_layer.update()
th = tile.dimensions.z; sh = slot.dimensions.z
def cell(x, y): return ((x-(W-1)/2), -y)
for y,row in enumerate(rows):
    for x,ch in enumerate(row):
        px,pz = cell(x,y)
        if ch == "#": block((px,0.1,pz),(0.9,0.45,0.9),(0.55,0.55,0.6)); continue
        dup(tile, U(px,-th,pz))
for i in range(SLOTS): dup(slot, U((i-(SLOTS-1)/2)*SLOT_SP, 0.06-sh, WAIT_Z))
tile.hide_render = slot.hide_render = True

# passengers (rigged stickman, idle pose) and buses
names = ["Rig","Stickman"]
rig, man = sorted(append("/home/claude/meshy_work/stickman_ready.blend", names), key=lambda o: o.type != "ARMATURE")
k = 0.7; rig.scale = (k,k,k)
def passenger(xu, yu, zu, color):
    r = rig.copy(); bpy.context.collection.objects.link(r); r.location = U(xu,yu,zu)
    m = man.copy(); m.data = man.data.copy(); bpy.context.collection.objects.link(m); m.parent = r
    m.modifiers["Armature"].object = r; m.data.materials[0] = tint_mat(man.data.materials[0], color)
for y,row in enumerate(rows):
    for x,ch in enumerate(row):
        if ch in cols: px,pz = cell(x,y); passenger(px, 0, pz, cols[ch])
passenger(-2*SLOT_SP, 0.06, WAIT_Z, cols["R"]); passenger(-1*SLOT_SP, 0.06, WAIT_Z, cols["B"])
rig.hide_render = man.hide_render = True

bus_parts = append("/home/claude/meshy_work/bus_ready.blend", ["BusBody","BusDetails"])
bk = BUSLEN / 1.904
for i, color in enumerate([(0.99,0.85,0.21), (0.26,0.63,0.28)]):
    for part in bus_parts:
        c = dup(part, (0,0,0)); c.scale = (bk,bk,bk); c.location = U(-(BUSLEN+0.35)*i, 0.0, road_c)
        c.rotation_euler = (0,0,math.pi)  # front towards Unity +X in this mock
        if part.name.startswith("BusBody"): c.data.materials[0] = tint_mat(part.data.materials[0], color)
for p in bus_parts: p.hide_render = True
for s in range(2):  # two seated yellow passengers on the current bus
    passenger((-0.5 + s*0.5)*bk, 0.459*bk - 0.03, road_c, (0.99,0.85,0.21))

# camera: same as CameraFitter (pitch 68, fov 32, aspect 9:16)
PITCH, FOV, aspect = 68.0, 32.0, 9/16
half_w = max(W/2+0.35+0.15, SLOTS*SLOT_SP/2, BUSLEN/2) + 0.3
min_z, max_z = -(H-0.5) - 0.4, road_c + BUSLEN*0.39/2 + 0.1
ext_z = (max_z-min_z)/2; center_z = (min_z+max_z)/2 + 0.35
tanV = math.tan(math.radians(FOV/2)); tanH = tanV*aspect
dist = max((ext_z*math.sin(math.radians(PITCH))+0.3)/tanV, half_w/tanH) * 1.04
fwd = (0, -math.sin(math.radians(PITCH)), math.cos(math.radians(PITCH)))
pos = (0 - fwd[0]*dist, 0 - fwd[1]*dist, center_z - fwd[2]*dist)
bpy.ops.object.camera_add(location=U(*pos), rotation=(math.radians(90-PITCH), 0, math.pi))
cam = bpy.context.active_object; cam.data.sensor_fit = "VERTICAL"; cam.data.angle_y = math.radians(FOV)
sc = bpy.context.scene; sc.camera = cam; sc.render.resolution_x, sc.render.resolution_y = 540, 960
sc.render.engine = "CYCLES"; sc.cycles.samples = 32; sc.cycles.use_denoising = False
w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (0.5,0.6,0.5,1)
bpy.ops.object.light_add(type="SUN", rotation=(math.radians(25),0,math.radians(155))); bpy.context.active_object.data.energy = 3.2
sc.render.filepath = "/home/claude/meshy_work/full_preview.png"; bpy.ops.render.render(write_still=True)
print("[preview done]")
