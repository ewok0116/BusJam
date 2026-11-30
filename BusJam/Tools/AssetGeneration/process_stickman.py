"""Meshy stickman -> game-ready: decimated (prep_stickman.py), palette UV (white, tintable),
smooth shading, rigged and animated with the shared rig (Idle/Walk), exported as Stickman.fbx."""
import bpy, os, sys
src = open("/home/claude/assets_build/build_assets.py").read()
exec(src.split("# ----------------------------------------------------------------------------- main")[0])
OUT = sys.argv[sys.argv.index("--") + 1]; os.makedirs(OUT, exist_ok=True)
bpy.ops.wm.open_mainfile(filepath="/home/claude/meshy_work/stickman_norm.blend")
PALETTE_IMAGE = build_palette_image()
bpy.context.scene.cursor.location = (0, 0, 0)
mesh = [x for x in bpy.data.objects if x.type == "MESH"][0]
mesh.name = mesh.data.name = "Stickman"
bpy.context.view_layer.objects.active = mesh
finalize(mesh, "white")
mesh.data.materials.clear(); mesh.data.materials.append(shared_material())
for p in mesh.data.polygons: p.use_smooth = True
J = dict(hips=(0.30, 0.62), head_top=1.0, leg_x=0.10, leg_top=0.31,
         shoulder=(0.13, 0.58), hand=(0.20, 0.32),
         head_blend=(0.62, 0.67), arm_blend_x=(0.11, 0.135), arm_blend_z=(0.53, 0.60),
         arm_low=(0.27, 0.31), leg_blend=(0.28, 0.34))
arm, mesh = rig_and_animate(mesh, J)
print("[tris]", sum(len(p.vertices) - 2 for p in mesh.data.polygons), "dims", tuple(round(d, 2) for d in mesh.dimensions))
export_character(arm, mesh, "Stickman.fbx")
bpy.ops.wm.save_as_mainfile(filepath="/home/claude/meshy_work/stickman_ready.blend")
print("[exported]")
