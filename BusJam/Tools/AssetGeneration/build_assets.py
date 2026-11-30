"""
Builds low-poly Bus Jam assets procedurally in Blender and exports Unity-ready FBX files.

Run:  blender --background --python build_assets.py -- <output_dir>

Conventions
- 1 Blender unit = 1 Unity unit, origin at ground centre, Z-up in Blender (Y-up in Unity).
- Every asset uses ONE shared material with a small colour-palette texture (Flyweight).
  Each face's UVs point at the centre of one palette cell.
- Parts that should take the team colour (bus body) are WHITE in the palette, so Unity's
  _Color tint (MaterialPropertyBlock) multiplies white -> team colour, while dark parts
  (glass, tyres) stay dark.
"""
import math
import os
import sys

import bmesh
import bpy

OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else "/tmp/assets"
os.makedirs(OUT, exist_ok=True)

# ----------------------------------------------------------------------------- palette
CELL = 32
GRID = 4  # 4x4 cells -> 128x128 texture
PALETTE = {
    "white":      (1.00, 1.00, 1.00),
    "glass":      (0.10, 0.13, 0.18),
    "trim":       (0.55, 0.57, 0.60),
    "tyre":       (0.07, 0.07, 0.08),
    "hub":        (0.82, 0.84, 0.86),
    "seat":       (0.74, 0.77, 0.86),
    "light":      (0.98, 0.96, 0.80),
    "tail":       (0.85, 0.20, 0.18),
    "concrete":   (0.74, 0.74, 0.72),
    "concrete_d": (0.58, 0.58, 0.57),
    "hazard_y":   (0.98, 0.78, 0.10),
    "hazard_k":   (0.10, 0.10, 0.10),
    "cone":       (0.98, 0.45, 0.10),
    "cone_band":  (0.97, 0.97, 0.97),
    "bush":       (0.30, 0.62, 0.28),
    "soil":       (0.42, 0.30, 0.20),
}
CELL_INDEX = {name: i for i, name in enumerate(PALETTE)}


def srgb_to_linear(c):
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def build_palette_image():
    size = CELL * GRID
    img = bpy.data.images.new("BusJam_Palette", width=size, height=size, alpha=False)
    pixels = [0.0] * (size * size * 4)
    for name, idx in CELL_INDEX.items():
        r, g, b = PALETTE[name]
        cx, cy = idx % GRID, idx // GRID
        for y in range(cy * CELL, (cy + 1) * CELL):
            for x in range(cx * CELL, (cx + 1) * CELL):
                i = (y * size + x) * 4
                # Image pixels are stored linear for float buffers; byte images expect sRGB values.
                pixels[i:i + 4] = [r, g, b, 1.0]
    img.pixels = pixels
    path = os.path.join(OUT, "BusJam_Palette.png")
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()
    return img


def cell_uv(name):
    idx = CELL_INDEX[name]
    cx, cy = idx % GRID, idx // GRID
    return ((cx + 0.5) / GRID, (cy + 0.5) / GRID)


PALETTE_IMAGE = None
SHARED_MATERIAL = None


def shared_material():
    global SHARED_MATERIAL
    if SHARED_MATERIAL:
        return SHARED_MATERIAL
    mat = bpy.data.materials.new("BusJam_Palette")
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    bsdf = nodes.get("Principled BSDF")
    tex = nodes.new("ShaderNodeTexImage")
    tex.image = PALETTE_IMAGE
    tex.interpolation = "Closest"
    mat.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.6
    SHARED_MATERIAL = mat
    return mat


# ----------------------------------------------------------------------------- helpers
def reset_scene():
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete()
    for block in (bpy.data.meshes, bpy.data.cameras, bpy.data.lights):
        for item in list(block):
            block.remove(item)


def finalize(obj, colour, bevel=0.0, segments=2):
    """Apply an optional bevel, then paint every face with one palette cell via UVs."""
    if bevel > 0:
        mod = obj.modifiers.new("Bevel", "BEVEL")
        mod.width = bevel
        mod.segments = segments
        mod.limit_method = "ANGLE"
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.modifier_apply(modifier=mod.name)

    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)

    mesh = obj.data
    if not mesh.uv_layers:
        mesh.uv_layers.new(name="UVMap")
    bm = bmesh.new()
    bm.from_mesh(mesh)
    uv_layer = bm.loops.layers.uv.active
    u, v = cell_uv(colour)
    for face in bm.faces:
        for loop in face.loops:
            loop[uv_layer].uv = (u, v)
    bm.to_mesh(mesh)
    bm.free()
    return obj


def box(name, size, location, colour, bevel=0.0):
    bpy.ops.mesh.primitive_cube_add(size=1, location=location)
    obj = bpy.context.active_object
    obj.name = name
    obj.scale = size
    return finalize(obj, colour, bevel)


def cylinder(name, radius, depth, location, colour, rotation=(0, 0, 0), vertices=16, bevel=0.0):
    bpy.ops.mesh.primitive_cylinder_add(vertices=vertices, radius=radius, depth=depth,
                                        location=location, rotation=rotation)
    obj = bpy.context.active_object
    obj.name = name
    return finalize(obj, colour, bevel)


def cone(name, r1, r2, depth, location, colour, vertices=16):
    bpy.ops.mesh.primitive_cone_add(vertices=vertices, radius1=r1, radius2=r2, depth=depth, location=location)
    obj = bpy.context.active_object
    obj.name = name
    return finalize(obj, colour)


def sphere(name, radius, location, colour, scale=(1, 1, 1)):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=radius, location=location)
    obj = bpy.context.active_object
    obj.name = name
    obj.scale = scale
    return finalize(obj, colour)


def join(name, parts, smooth=False):
    bpy.ops.object.select_all(action="DESELECT")
    for p in parts:
        p.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    obj = bpy.context.active_object
    obj.name = name
    obj.data.name = name
    obj.data.materials.clear()
    obj.data.materials.append(shared_material())
    # Flat shading suits the low-poly look and keeps vertex count predictable.
    for poly in obj.data.polygons:
        poly.use_smooth = smooth
    bpy.ops.object.origin_set(type="ORIGIN_CURSOR")
    return obj


def export_fbx(obj, filename):
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.export_scene.fbx(
        filepath=os.path.join(OUT, filename),
        use_selection=True,
        object_types={"MESH"},
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_UNITS",
        axis_forward="-Z",
        axis_up="Y",
        bake_space_transform=True,
        mesh_smooth_type="FACE",
        add_leaf_bones=False,
        path_mode="COPY",
        embed_textures=True,
    )


def triangle_count(obj):
    return sum(len(p.vertices) - 2 for p in obj.data.polygons)


# ----------------------------------------------------------------------------- assets
def build_bus():
    """
    Open-top city bus (sightseeing style), 2.7 x 1.0 footprint, so the seated passengers are
    visible from the top-down game camera. Seats sit at local x = -0.85 / 0 / +0.85 (Unity),
    seat surface height SEAT_Y = 0.52 (see BusView in code).
    Front of the bus points to Blender -X, which becomes Unity +X (driving direction).
    """
    parts = []
    L, W = 2.7, 1.0
    floor_bottom, floor_top = 0.16, 0.44
    wall_top = 0.80
    t = 0.08  # wall thickness
    wall_h = wall_top - floor_top
    wall_z = floor_top + wall_h / 2

    # Chassis / floor and walls (team colour).
    parts.append(box("Floor", (L, W, floor_top - floor_bottom), (0, 0, (floor_top + floor_bottom) / 2), "white", bevel=0.05))
    for side in (-1, 1):
        parts.append(box("SideWall", (L, t, wall_h), (0, side * (W / 2 - t / 2), wall_z), "white", bevel=0.025))
    parts.append(box("FrontWall", (t, W, wall_h), (-L / 2 + t / 2, 0, wall_z), "white", bevel=0.025))
    parts.append(box("BackWall", (t, W, wall_h), (L / 2 - t / 2, 0, wall_z), "white", bevel=0.025))

    # Window row on both sides (dark glass, stays dark when tinted).
    windows = 5
    win_start, win_end = -L / 2 + 0.62, L / 2 - 0.14  # leave room for the door at the front
    usable = win_end - win_start
    win_w = usable / windows - 0.08
    for side in (-1, 1):
        for i in range(windows):
            x = win_start + (i + 0.5) * (usable / windows)
            parts.append(box("Window", (win_w, 0.02, 0.17), (x, side * (W / 2 + 0.002), 0.62), "glass"))
        parts.append(box("Door", (0.22, 0.02, 0.40), (-L / 2 + 0.42, side * (W / 2 + 0.004), 0.42), "glass"))

    # Windshield, destination sign, rear window.
    parts.append(box("Windshield", (0.02, W - 0.16, 0.30), (-L / 2 - 0.003, 0, 0.58), "glass"))
    parts.append(box("SignBoard", (0.03, W - 0.36, 0.07), (-L / 2 - 0.008, 0, 0.765), "light"))
    parts.append(box("RearWindow", (0.02, W - 0.24, 0.16), (L / 2 + 0.003, 0, 0.62), "glass"))

    # Interior deck and three benches facing forward (-X).
    parts.append(box("Deck", (L - 2 * t, W - 2 * t, 0.01), (0, 0, floor_top + 0.005), "trim"))
    for seat_x in (-0.85, 0.0, 0.85):
        bx = -seat_x  # X is mirrored on import to Unity
        parts.append(box("Seat", (0.40, W - 2 * t - 0.06, 0.08), (bx, 0, floor_top + 0.04), "seat", bevel=0.015))
        parts.append(box("Backrest", (0.06, W - 2 * t - 0.06, 0.22), (bx + 0.20, 0, floor_top + 0.13), "seat", bevel=0.015))

    # Bumpers and lights.
    parts.append(box("BumperFront", (0.08, W + 0.02, 0.10), (-L / 2 - 0.02, 0, 0.22), "trim", bevel=0.02))
    parts.append(box("BumperBack", (0.08, W + 0.02, 0.10), (L / 2 + 0.02, 0, 0.22), "trim", bevel=0.02))
    for side in (-1, 1):
        parts.append(box("Headlight", (0.03, 0.14, 0.08), (-L / 2 - 0.02, side * 0.33, 0.33), "light"))
        parts.append(box("Taillight", (0.03, 0.12, 0.08), (L / 2 + 0.02, side * 0.35, 0.33), "tail"))

    # Wheels.
    for wx in (-0.82, 0.82):
        for side in (-1, 1):
            y = side * (W / 2 - 0.03)
            parts.append(cylinder("Tyre", 0.18, 0.14, (wx, y, 0.18), "tyre", rotation=(math.pi / 2, 0, 0), vertices=14))
            parts.append(cylinder("Hub", 0.08, 0.15, (wx, y, 0.18), "hub", rotation=(math.pi / 2, 0, 0), vertices=10))

    return join("Bus", parts)


def build_barrier():
    """Concrete block with a hazard-striped top band. Fits a 1x1 cell (0.9 footprint)."""
    parts = [box("Block", (0.86, 0.86, 0.42), (0, 0, 0.21), "concrete", bevel=0.06)]
    parts.append(box("Base", (0.9, 0.9, 0.06), (0, 0, 0.03), "concrete_d", bevel=0.02))
    stripes = 6
    w = 0.86 / stripes
    for i in range(stripes):
        colour = "hazard_y" if i % 2 == 0 else "hazard_k"
        x = -0.43 + w * (i + 0.5)
        parts.append(box("Stripe", (w, 0.88, 0.10), (x, 0, 0.40), colour))
    return join("Barrier", parts)


def build_cones():
    """Alternative obstacle: three traffic cones on a small base."""
    parts = [box("ConeBase", (0.86, 0.86, 0.05), (0, 0, 0.025), "concrete_d", bevel=0.02)]
    for (x, y) in ((-0.2, -0.18), (0.22, -0.12), (0.0, 0.22)):
        parts.append(box("Foot", (0.26, 0.26, 0.04), (x, y, 0.07), "cone", bevel=0.01))
        parts.append(cone("Cone", 0.12, 0.025, 0.42, (x, y, 0.30), "cone", vertices=12))
        parts.append(cylinder("Band", 0.085, 0.07, (x, y, 0.30), "cone_band", vertices=12))
    return join("TrafficCones", parts)


def build_planter():
    """Alternative obstacle: stone planter with a round bush."""
    parts = [box("Planter", (0.86, 0.86, 0.32), (0, 0, 0.16), "concrete", bevel=0.05)]
    parts.append(box("Soil", (0.74, 0.74, 0.02), (0, 0, 0.32), "soil"))
    parts.append(sphere("Bush", 0.34, (0, 0, 0.46), "bush", scale=(1.0, 1.0, 0.75)))
    parts.append(sphere("Bush2", 0.18, (0.16, 0.14, 0.62), "bush"))
    return join("Planter", parts)


def build_tile():
    """Rounded "pillow" tile for grid cells and waiting slots. White so it can be tinted."""
    bpy.ops.mesh.primitive_cube_add(size=1, location=(0, 0, 0.07))
    obj = bpy.context.active_object
    obj.name = "Tile"
    obj.scale = (0.92, 0.92, 0.14)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    mod = obj.modifiers.new("Bevel", "BEVEL")
    mod.width = 0.06
    mod.segments = 3
    mod.limit_method = "ANGLE"
    bpy.ops.object.modifier_apply(modifier=mod.name)
    finalize(obj, "white")
    return join("RoundedTile", [obj])



# ----------------------------------------------------------------------------- stickman
def ellipsoid(name, radii, location, colour, bone, rotation=(0, 0, 0), segments=16, rings=10):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=segments, ring_count=rings, radius=1.0, location=location, rotation=rotation)
    obj = bpy.context.active_object
    obj.name = name
    obj.scale = radii
    finalize(obj, colour)
    group = obj.vertex_groups.new(name=bone)
    group.add([v.index for v in obj.data.vertices], 1.0, "REPLACE")
    return obj


def smoothstep(e0, e1, x):
    t = max(0.0, min(1.0, (x - e0) / (e1 - e0)))
    return t * t * (3 - 2 * t)


def build_stickman():
    """
    Gummy crowd character in the style of the reference: big round head, soft torso, short
    chunky limbs, all blended into ONE smooth surface (union of ellipsoids -> voxel remesh ->
    smoothing -> decimation). White so it can be tinted. Faces Blender -Y (Unity +Z).
    Smoothly weighted to a small generic rig (Hips, Head, LegL/R, ArmL/R).
    Actions: Idle (soft bob) and Walk (leg/arm swing + bob), both loopable.
    """
    shapes = [
        ("Head",      (0.20, 0.20, 0.20),    (0, 0, 0.80),      (0, 0, 0)),
        ("Torso",     (0.130, 0.115, 0.19),  (0, 0, 0.47),      (0, 0, 0)),
        ("ShoulderL", (0.062, 0.062, 0.062), (0.150, 0, 0.590), (0, 0, 0)),
        ("ShoulderR", (0.062, 0.062, 0.062), (-0.150, 0, 0.590), (0, 0, 0)),
        ("ArmL",      (0.056, 0.056, 0.150), (0.198, 0, 0.455), (0, 0, 0)),
        ("ArmR",      (0.056, 0.056, 0.150), (-0.198, 0, 0.455), (0, 0, 0)),
        ("LegL",      (0.066, 0.066, 0.165), (0.078, 0, 0.165), (0, 0, 0)),
        ("LegR",      (0.066, 0.066, 0.165), (-0.078, 0, 0.165), (0, 0, 0)),
    ]
    parts = []
    for name, radii, loc, rot in shapes:
        bpy.ops.mesh.primitive_uv_sphere_add(segments=32, ring_count=16, radius=1.0, location=loc, rotation=rot)
        obj = bpy.context.active_object
        obj.name = name
        obj.scale = radii
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
        parts.append(obj)

    bpy.ops.object.select_all(action="DESELECT")
    for p in parts:
        p.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    mesh = bpy.context.active_object
    mesh.name = mesh.data.name = "Stickman"

    # One watertight surface: overlapping parts fuse at the neck, shoulders and hips.
    remesh = mesh.modifiers.new("Remesh", "REMESH")
    remesh.mode = "VOXEL"
    remesh.voxel_size = 0.012
    bpy.ops.object.modifier_apply(modifier=remesh.name)
    smooth = mesh.modifiers.new("Smooth", "SMOOTH")
    smooth.factor = 0.6
    smooth.iterations = 6
    bpy.ops.object.modifier_apply(modifier=smooth.name)
    decimate = mesh.modifiers.new("Decimate", "DECIMATE")
    decimate.ratio = 0.12
    bpy.ops.object.modifier_apply(modifier=decimate.name)
    bpy.ops.object.origin_set(type="ORIGIN_CURSOR")

    finalize(mesh, "white")
    mesh.data.materials.clear()
    mesh.data.materials.append(shared_material())
    for poly in mesh.data.polygons:
        poly.use_smooth = True

    joints = dict(hips=(0.28, 0.64), head_top=1.0, leg_x=0.080, leg_top=0.29,
                  shoulder=(0.17, 0.60), hand=(0.198, 0.30),
                  head_blend=(0.62, 0.70), arm_blend_x=(0.140, 0.170), arm_blend_z=(0.57, 0.64), leg_blend=(0.24, 0.31))
    return rig_and_animate(mesh, joints)


def rig_and_animate(mesh, J):
    """
    Soft region weights + small generic rig (Hips, Head, LegL/R, ArmL/R) + Idle/Walk actions.
    J holds the joint layout of a ~1.0 tall character standing at the origin, facing -Y.
    """
    # Smooth skin weights by body region (blended at the joints so bending looks soft).
    groups = {n: mesh.vertex_groups.new(name=n) for n in ("Hips", "Head", "LegL", "LegR", "ArmL", "ArmR")}
    for v in mesh.data.vertices:
        x, z = v.co.x, v.co.z
        w = {}
        w["Head"] = smoothstep(J["head_blend"][0], J["head_blend"][1], z)
        arm = smoothstep(J["arm_blend_x"][0], J["arm_blend_x"][1], abs(x)) * (1 - smoothstep(J["arm_blend_z"][0], J["arm_blend_z"][1], z))
        low = J.get("arm_low")
        if low:
            arm *= smoothstep(low[0], low[1], z)  # keeps wide thighs/feet out of the arm weights
        w["ArmL" if x > 0 else "ArmR"] = arm
        leg = 1 - smoothstep(J["leg_blend"][0], J["leg_blend"][1], z)
        w["LegL" if x > 0 else "LegR"] = w.get("LegL" if x > 0 else "LegR", 0) + leg * (1 - arm)
        rest = max(0.0, 1.0 - sum(w.values()))
        w["Hips"] = rest
        total = sum(w.values()) or 1.0
        for name, value in w.items():
            if value > 0.001:
                groups[name].add([v.index], value / total, "REPLACE")

    bpy.ops.object.armature_add(enter_editmode=True, location=(0, 0, 0))
    arm = bpy.context.active_object
    arm.name = "Rig"
    arm.data.name = "Rig"
    eb = arm.data.edit_bones
    hips = eb[0]
    hips.name = "Hips"
    hips.head, hips.tail = (0, 0, J["hips"][0]), (0, 0, J["hips"][1])

    def bone(name, head, tail, parent):
        b = eb.new(name)
        b.head, b.tail = head, tail
        b.parent = eb[parent]
        b.roll = 0
        return b

    bone("Head", (0, 0, J["hips"][1]), (0, 0, J["head_top"]), "Hips")
    bone("LegL", (J["leg_x"], 0, J["leg_top"]), (J["leg_x"], 0, 0.0), "Hips")
    bone("LegR", (-J["leg_x"], 0, J["leg_top"]), (-J["leg_x"], 0, 0.0), "Hips")
    bone("ArmL", (J["shoulder"][0], 0, J["shoulder"][1]), (J["hand"][0], 0, J["hand"][1]), "Hips")
    bone("ArmR", (-J["shoulder"][0], 0, J["shoulder"][1]), (-J["hand"][0], 0, J["hand"][1]), "Hips")
    bpy.ops.object.mode_set(mode="OBJECT")

    mesh.parent = arm
    mod = mesh.modifiers.new("Armature", "ARMATURE")
    mod.object = arm

    # ---- animations
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="POSE")
    for pb in arm.pose.bones:
        pb.rotation_mode = "XYZ"
    arm.animation_data_create()
    scene = bpy.context.scene

    def key(pb_name, frame, rot=None, loc=None):
        pb = arm.pose.bones[pb_name]
        if rot is not None:
            pb.rotation_euler = tuple(math.radians(a) for a in rot)
            pb.keyframe_insert("rotation_euler", frame=frame)
        if loc is not None:
            pb.location = loc
            pb.keyframe_insert("location", frame=frame)

    def reset_pose():
        for pb in arm.pose.bones:
            pb.rotation_euler = (0, 0, 0)
            pb.location = (0, 0, 0)

    # Idle: 40 frames, gentle breathing bob and arm sway.
    idle = bpy.data.actions.new("Idle")
    idle.use_fake_user = True
    arm.animation_data.action = idle
    reset_pose()
    for f, bob, sway in ((1, 0.0, 0), (21, 0.018, 4), (41, 0.0, 0)):
        key("Hips", f, rot=(0, 0, 0), loc=(0, bob, 0))       # bone-local Y = world up for the Hips bone
        key("ArmL", f, rot=(0, 0, sway))
        key("ArmR", f, rot=(0, 0, -sway))
        key("Head", f, rot=(sway * 0.5, 0, 0))
        key("LegL", f, rot=(0, 0, 0))
        key("LegR", f, rot=(0, 0, 0))

    # Walk: 24 frames, opposite leg/arm swing and a bob on each step.
    walk = bpy.data.actions.new("Walk")
    walk.use_fake_user = True
    arm.animation_data.action = walk
    reset_pose()
    swing = 32
    for f, phase in ((1, 1), (7, 0), (13, -1), (19, 0), (25, 1)):
        bob = 0.035 if phase == 0 else 0.0
        key("Hips", f, rot=(0, 0, 0), loc=(0, bob, 0))
        key("LegL", f, rot=(swing * phase, 0, 0))
        key("LegR", f, rot=(-swing * phase, 0, 0))
        key("ArmL", f, rot=(-swing * 0.8 * phase, 0, 0))
        key("ArmR", f, rot=(swing * 0.8 * phase, 0, 0))
        key("Head", f, rot=(0, 0, 0))

    for action in (idle, walk):
        for fc in action.fcurves:
            for kp in fc.keyframe_points:
                kp.interpolation = "BEZIER"

    arm.animation_data.action = idle
    bpy.ops.object.mode_set(mode="OBJECT")
    scene.frame_start, scene.frame_end = 1, 41
    return arm, mesh


def export_character(arm, mesh, filename):
    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    mesh.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.export_scene.fbx(
        filepath=os.path.join(OUT, filename),
        use_selection=True,
        object_types={"ARMATURE", "MESH"},
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_UNITS",
        axis_forward="-Z",
        axis_up="Y",
        bake_space_transform=False,   # applying the transform is unreliable with armatures
        mesh_smooth_type="FACE",
        add_leaf_bones=False,
        use_armature_deform_only=True,
        bake_anim=True,
        bake_anim_use_all_actions=True,
        bake_anim_use_nla_strips=False,
        bake_anim_force_startend_keying=True,
        path_mode="COPY",
        embed_textures=True,
    )


# ----------------------------------------------------------------------------- preview
def render_preview(objects, path):
    """Places copies side by side, tints the bus copies to show the team-colour idea, renders."""
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 64
    scene.cycles.use_denoising = False
    scene.cycles.device = "CPU"
    scene.render.resolution_x = 1400
    scene.render.resolution_y = 620
    scene.render.film_transparent = False

    world = bpy.data.worlds.new("World") if not scene.world else scene.world
    scene.world = world
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.55, 0.75, 0.92, 1)
    world.node_tree.nodes["Background"].inputs[1].default_value = 0.9

    bpy.ops.mesh.primitive_plane_add(size=40, location=(0, 0, 0))
    ground = bpy.context.active_object
    gmat = bpy.data.materials.new("Ground")
    gmat.use_nodes = True
    gmat.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.82, 0.85, 0.9, 1)
    ground.data.materials.append(gmat)

    def tinted_copy(src, tint, location):
        copy = src.copy()
        copy.data = src.data.copy()
        bpy.context.collection.objects.link(copy)
        copy.location = location
        if tint:
            mat = shared_material().copy()
            nodes = mat.node_tree.nodes
            tex = next(n for n in nodes if n.type == "TEX_IMAGE")
            mix = nodes.new("ShaderNodeMix")
            mix.data_type = "RGBA"
            mix.blend_type = "MULTIPLY"
            mix.inputs[0].default_value = 1.0
            mix.inputs[7].default_value = (*tint, 1.0)
            mat.node_tree.links.new(tex.outputs["Color"], mix.inputs[6])
            mat.node_tree.links.new(mix.outputs[2], nodes["Principled BSDF"].inputs["Base Color"])
            copy.data.materials[0] = mat
        return copy

    bus, barrier, cones, planter = objects
    red = tuple(srgb_to_linear(c) for c in (0.90, 0.22, 0.21))
    blue = tuple(srgb_to_linear(c) for c in (0.12, 0.53, 0.90))
    tinted_copy(bus, None, (-3.4, 0, 0))
    tinted_copy(bus, red, (0, 0, 0))
    tinted_copy(bus, blue, (3.4, 0, 0))
    tinted_copy(barrier, None, (-2.2, -1.9, 0))
    tinted_copy(cones, None, (0, -1.9, 0))
    tinted_copy(planter, None, (2.2, -1.9, 0))
    for o in objects:
        o.hide_render = True

    bpy.ops.object.light_add(type="SUN", location=(0, 0, 10), rotation=(math.radians(40), math.radians(15), math.radians(-30)))
    bpy.context.active_object.data.energy = 3.5

    bpy.ops.object.camera_add(location=(0, -9.0, 7.0), rotation=(math.radians(55), 0, 0))
    cam = bpy.context.active_object
    cam.data.lens = 38
    scene.camera = cam

    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


# ----------------------------------------------------------------------------- main
reset_scene()
bpy.context.scene.cursor.location = (0, 0, 0)
PALETTE_IMAGE = build_palette_image()

bus = build_bus()
export_fbx(bus, "Bus.fbx")
barrier = build_barrier()
export_fbx(barrier, "Barrier.fbx")
cones = build_cones()
export_fbx(cones, "TrafficCones.fbx")
planter = build_planter()
export_fbx(planter, "Planter.fbx")
tile = build_tile()
export_fbx(tile, "RoundedTile.fbx")
tile.hide_render = True

for o in (bus, barrier, cones, planter, tile):
    print(f"[assets] {o.name}: {triangle_count(o)} triangles, dims {tuple(round(d, 2) for d in o.dimensions)}")

render_preview([bus, barrier, cones, planter], os.path.join(OUT, "preview.png"))

# The character is built after the preview so it does not appear in the props render.
rig, stickman = build_stickman()
export_character(rig, stickman, "Stickman.fbx")
print(f"[assets] Stickman: {triangle_count(stickman)} triangles, dims {tuple(round(d, 2) for d in stickman.dimensions)}, "
      f"actions {[a.name for a in bpy.data.actions]}")
print("[assets] done")
