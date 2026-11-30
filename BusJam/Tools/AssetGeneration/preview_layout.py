# Mock of the Unity scene for framing checks. Unity (x, y, z) -> Blender (x, z, y).
import math, os, sys
src = open(os.path.join(os.path.dirname(__file__), "build_assets.py")).read()
exec(src.split("# ----------------------------------------------------------------------------- main")[0])
import bpy

OUTP = os.path.join(OUT, "layout.png")
reset_scene(); bpy.context.scene.cursor.location = (0, 0, 0)
PALETTE_IMAGE = build_palette_image()

rows = ["GRG..G","YRRY..","RBGBYB",".#.#..","YRG.BB","RYBGY#"]
W, H, SLOTS, BUSLEN, PITCH, FOV = 6, 6, 5, 4.4, 68.0, 32.0
CELL, SLOT_SP, SLOT_TOP, ROAD_H = 1.0, 1.05, 0.06, -0.1
WAIT_Z, BUS_W, CURB = 1.75, BUSLEN * 0.39, 0.3
grid_top, grid_bottom = 0.5, -(H - 0.5)
road_near = WAIT_Z + 0.5 + CURB; road_far = road_near + BUS_W + 2 * CURB
bus_stop_z = (road_near + road_far) / 2
cols = {"R": (0.90,0.22,0.21), "B": (0.12,0.53,0.90), "G": (0.26,0.63,0.28), "Y": (0.99,0.85,0.21), "P": (0.56,0.14,0.67)}

def U(x, y, z): return (x, z, y)
def mat(c):
    m = bpy.data.materials.new("m"); m.use_nodes = True
    m.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (*[srgb_to_linear(v) for v in c], 1); return m
def cube(c, size, color, bev=0.0):
    bpy.ops.mesh.primitive_cube_add(size=1, location=U(*c)); o = bpy.context.active_object
    o.scale = (size[0], size[2], size[1])
    if bev:
        m = o.modifiers.new("b", "BEVEL"); m.width = bev; m.segments = 3
    o.data.materials.append(mat(color)); return o
def cell(x, y): return ((x - (W - 1) / 2) * CELL, -y * CELL)

cube((0, -0.25, -2), (200, 0.2, 200), (0.47,0.76,0.33))
cz = (grid_top + grid_bottom) / 2; bw, bd = W + 0.24, (grid_top - grid_bottom) + 0.24
cube((0, -0.19, cz), (bw, 0.1, bd), (0.80,0.82,0.95))
for dz in (1, -1): cube((0, -0.06, cz + dz * (bd + 0.22) / 2), (bw + 0.44, 0.22, 0.22), (0.98,0.94,0.84))
for dx in (1, -1): cube((dx * (bw + 0.22) / 2, -0.06, cz), (0.22, 0.22, bd), (0.98,0.94,0.84))
walk_near = grid_top + 0.12 + 0.22
cube((0, -0.05, (walk_near + road_near) / 2), (200, 0.1, road_near - walk_near), (0.93,0.89,0.80))
cube((0, ROAD_H - 0.05, bus_stop_z), (200, 0.1, road_far - road_near), (0.36,0.36,0.45))
for z in (road_near, road_far): cube((0, -0.04, z), (200, 0.12, 0.16), (0.97,0.95,0.90))
for i in range(SLOTS):
    cube(((i - (SLOTS - 1) / 2) * SLOT_SP, SLOT_TOP - 0.07, WAIT_Z), (0.9, 0.14, 0.9), (1,1,1), bev=0.06)

def passenger(x, z, color, y=0.0):
    bpy.ops.mesh.primitive_cylinder_add(radius=0.2, depth=0.45, location=U(x, y + 0.25, z)); b = bpy.context.active_object; b.data.materials.append(mat(color))
    bpy.ops.mesh.primitive_uv_sphere_add(radius=0.2, location=U(x, y + 0.62, z)); h = bpy.context.active_object; h.data.materials.append(mat(color))

for y, row in enumerate(rows):
    for x, ch in enumerate(row):
        px, pz = cell(x, y)
        if ch == "#":
            bar = build_barrier(); bar.location = U(px, -0.14, pz)
            continue
        cube((px, -0.07, pz), (0.92, 0.14, 0.92), (0.98,0.98,1), bev=0.06)
        if ch != ".": passenger(px, pz, cols[ch])
passenger((0 - 2) * SLOT_SP, WAIT_Z, cols["R"], y=SLOT_TOP); passenger((1 - 2) * SLOT_SP, WAIT_Z, cols["B"], y=SLOT_TOP)

def tinted(obj, color):
    m = shared_material().copy(); nodes = m.node_tree.nodes
    tex = next(n for n in nodes if n.type == "TEX_IMAGE"); mix = nodes.new("ShaderNodeMix"); mix.data_type = "RGBA"; mix.blend_type = "MULTIPLY"
    mix.inputs[0].default_value = 1; mix.inputs[7].default_value = (*[srgb_to_linear(v) for v in color], 1)
    m.node_tree.links.new(tex.outputs["Color"], mix.inputs[6]); m.node_tree.links.new(mix.outputs[2], nodes["Principled BSDF"].inputs["Base Color"])
    obj.data.materials[0] = m
k = BUSLEN / 2.82
for i, color in enumerate([(0.99,0.85,0.21), (0.26,0.63,0.28)]):
    bus = build_bus(); bus.scale = (k, k, k); bus.rotation_euler = (0, 0, math.pi)  # front towards +X like in Unity
    bus.location = U(-(BUSLEN + 0.35) * i, ROAD_H, bus_stop_z); tinted(bus, color)
    for s in range(2 - i):
        passenger((-0.85 + s * 0.85) * k - (BUSLEN + 0.35) * i, bus_stop_z, color, y=ROAD_H + 0.52 * k)

# camera: same math as BoardView.FitCamera
aspect = 9 / 16
half_w = max(W * 0.5 + 0.35, SLOTS * SLOT_SP * 0.5, BUSLEN * 0.5) + 0.15
min_z, max_z = grid_bottom - 0.4, road_far + 0.1
center_z = (min_z + max_z) / 2; ext_z = (max_z - min_z) / 2
tanV = math.tan(math.radians(FOV / 2)); tanH = tanV * aspect
half_depth = ext_z * math.sin(math.radians(PITCH)) + 0.6
dist = max(half_depth / tanV, (half_w + 0.3) / tanH) * 1.06
focus = (0, 0, center_z + 0.35)
fwd = (0, -math.sin(math.radians(PITCH)), math.cos(math.radians(PITCH)))
pos = tuple(focus[i] - fwd[i] * dist for i in range(3))
bpy.ops.object.camera_add(location=U(*pos), rotation=(math.radians(90 - PITCH), 0, 0))
cam = bpy.context.active_object; cam.data.sensor_fit = "VERTICAL"; cam.data.angle_y = math.radians(FOV)
sc = bpy.context.scene; sc.camera = cam
sc.render.resolution_x, sc.render.resolution_y = 540, 960
sc.render.engine = "CYCLES"; sc.cycles.samples = 32; sc.cycles.use_denoising = False
w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (0.4,0.6,0.3,1)
bpy.ops.object.light_add(type="SUN", rotation=(math.radians(25), 0, math.radians(-25))); bpy.context.active_object.data.energy = 3.2
sc.render.filepath = OUTP; bpy.ops.render.render(write_still=True)
print("[preview] camera distance", round(dist, 2))
