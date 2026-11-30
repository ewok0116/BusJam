import math, os, sys
src = open(os.path.join(os.path.dirname(__file__), "build_assets.py")).read()
exec(src.split("# ----------------------------------------------------------------------------- main")[0])
import bpy
reset_scene(); bpy.context.scene.cursor.location = (0, 0, 0)
PALETTE_IMAGE = build_palette_image()
rig, mesh = build_stickman()

def tint(obj, color):
    m = shared_material().copy(); nodes = m.node_tree.nodes
    tex = next(n for n in nodes if n.type == "TEX_IMAGE"); mix = nodes.new("ShaderNodeMix"); mix.data_type = "RGBA"; mix.blend_type = "MULTIPLY"
    mix.inputs[0].default_value = 1; mix.inputs[7].default_value = (*[srgb_to_linear(v) for v in color], 1)
    m.node_tree.links.new(tex.outputs["Color"], mix.inputs[6]); m.node_tree.links.new(mix.outputs[2], nodes["Principled BSDF"].inputs["Base Color"])
    obj.data.materials[0] = m

setups = [((0.90,0.22,0.21), "Idle", -1.2), ((0.12,0.53,0.90), "Walk", -0.4), ((0.26,0.63,0.28), "Walk", 0.4), ((0.99,0.85,0.21), "Idle", 1.2)]
for i, (color, action, x) in enumerate(setups):
    bpy.ops.object.select_all(action="DESELECT"); rig.select_set(True); mesh.select_set(True); bpy.context.view_layer.objects.active = rig
    bpy.ops.object.duplicate(linked=False)
    r = bpy.context.view_layer.objects.active
    m = next(o for o in bpy.context.selected_objects if o.type == "MESH")
    m.data = m.data.copy(); tint(m, color)
    r.location = (x, 0, 0)
    r.animation_data.action = bpy.data.actions[action]
rig.hide_render = True; mesh.hide_render = True

sc = bpy.context.scene; sc.frame_set(4)
bpy.ops.mesh.primitive_plane_add(size=20); g = bpy.context.active_object
gm = bpy.data.materials.new("g"); gm.use_nodes = True; gm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.8,0.82,0.9,1); g.data.materials.append(gm)
bpy.ops.object.camera_add(location=(0, -4.2, 1.9), rotation=(math.radians(72), 0, 0)); sc.camera = bpy.context.active_object; sc.camera.data.lens = 50
bpy.ops.object.light_add(type="SUN", rotation=(math.radians(40), math.radians(10), math.radians(-30))); bpy.context.active_object.data.energy = 3.2
w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (0.55,0.75,0.92,1)
sc.render.engine = "CYCLES"; sc.cycles.samples = 48; sc.cycles.use_denoising = False
sc.render.resolution_x, sc.render.resolution_y = 1000, 560
sc.render.filepath = os.path.join(OUT, "stickman_preview.png"); bpy.ops.render.render(write_still=True)
