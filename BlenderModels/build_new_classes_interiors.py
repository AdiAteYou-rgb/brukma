"""
Bespoke Multi-Material Blender 5.3 Interiors for:
  - ZIL130_Truck       (sky-blue steel dash, 5 chrome dials, wide cab bench, tall shifter, heavy pedals)
  - Ikarus260_Bus      (full coach floor, driver console + 6 dials, modesty rail, 12 twin seats + rear 5-bench, grab poles!)
  - MelkusRS1000_Sport (low-slung racing buckets w/ orange bolsters, brushed-metal 4-dial motorsport dash, gated shifter)

Exports 9 multi-material FBXs matching build_wartburg353_interior.py axes & material slot names.
"""
import math
import os
import bpy
import bmesh
from mathutils import Vector, Matrix, Euler

REPO_ROOT = r"C:\Users\mm\My project (3)\brukma"
VEH_MODELS_ROOT = os.path.join(REPO_ROOT, "Assets", "_Project", "Art", "Models", "Vehicles")


def clear_scene():
    for o in list(bpy.data.objects): bpy.data.objects.remove(o, do_unlink=True)
    for m in list(bpy.data.meshes): bpy.data.meshes.remove(m, do_unlink=True)
    for mat in list(bpy.data.materials): bpy.data.materials.remove(mat, do_unlink=True)
    for c in list(bpy.data.collections): bpy.data.collections.remove(c, do_unlink=True)


def make_col(name):
    col = bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(col)
    return col


def link(obj, col):
    for c in list(obj.users_collection): c.objects.unlink(obj)
    col.objects.link(obj)


def make_mat(name, color, metallic=0.0, roughness=0.5):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = (*color, 1.0)
        bsdf.inputs["Metallic"].default_value = metallic
        bsdf.inputs["Roughness"].default_value = roughness
    return mat


def add_box(name, col, center, size, mat, rot_deg=(0, 0, 0), bevel_w=0.0):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=size, verts=bm.verts)
    if bevel_w > 0:
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel_w, segments=2, affect='EDGES', clamp_overlap=True)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh); bm.free()
    obj = bpy.data.objects.new(name, mesh)
    obj.location = center
    obj.rotation_euler = Euler([math.radians(a) for a in rot_deg], 'XYZ')
    obj.data.materials.append(mat)
    link(obj, col)
    return obj


def add_cyl(name, col, p0, p1, r0, r1=None, segs=16, mat=None):
    if r1 is None: r1 = r0
    v0, v1 = Vector(p0), Vector(p1)
    diff = v1 - v0
    if diff.length < 1e-6: return None
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=segs, radius1=r0, radius2=r1, depth=diff.length)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh); bm.free()
    obj = bpy.data.objects.new(name, mesh)
    obj.location = (v0 + v1) * 0.5
    obj.rotation_euler = Vector((0, 0, 1)).rotation_difference(diff.normalized()).to_euler()
    if mat: obj.data.materials.append(mat)
    for p in obj.data.polygons: p.use_smooth = True
    link(obj, col)
    return obj


def join_and_export(col, name, out_path):
    objs = [o for o in col.objects if o.type == 'MESH']
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.join()
    joined = bpy.context.view_layer.objects.active
    joined.name = name
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    bpy.context.scene.cursor.location = (0, 0, 0)
    bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
    if not joined.data.uv_layers: joined.data.uv_layers.new(name="UVMap")

    dup = joined.copy()
    dup.data = joined.data.copy()
    bpy.context.scene.collection.objects.link(dup)
    dup.data.transform(Matrix.Rotation(math.pi, 4, 'Z') @ dup.matrix_world)
    dup.matrix_world = Matrix.Identity(4)

    bpy.ops.object.select_all(action='DESELECT')
    dup.select_set(True)
    bpy.context.view_layer.objects.active = dup
    bpy.ops.export_scene.fbx(
        filepath=out_path, use_selection=True, use_space_transform=True, bake_space_transform=True,
        axis_forward='-Z', axis_up='Y', apply_scale_options='FBX_SCALE_ALL',
        use_mesh_modifiers=True, mesh_smooth_type='FACE', path_mode='AUTO', add_leaf_bones=False,
    )
    md = dup.data
    bpy.data.objects.remove(dup, do_unlink=True)
    bpy.data.meshes.remove(md, do_unlink=True)
    print(f"[FBX] {out_path}")


def build_zil130():
    clear_scene()
    M = {
        "paint": make_mat("M_BodyPaint", (0.26, 0.54, 0.78), 0.08, 0.30),
        "dash": make_mat("M_DashBlackVinyl", (0.07, 0.07, 0.08), 0.04, 0.58),
        "chrome": make_mat("M_TrimChrome", (0.88, 0.90, 0.92), 0.94, 0.14),
        "bakelite": make_mat("M_BakeliteBlack", (0.04, 0.04, 0.045), 0.05, 0.32),
        "rubber": make_mat("M_RubberPedal", (0.05, 0.05, 0.055), 0.0, 0.80),
        "seat_f": make_mat("M_SeatFabric", (0.34, 0.24, 0.16), 0.0, 0.86),
        "seat_v": make_mat("M_SeatVinyl", (0.26, 0.18, 0.12), 0.02, 0.54),
        "card": make_mat("M_DoorCard", (0.28, 0.32, 0.36), 0.02, 0.58),
        "carpet": make_mat("M_CarpetDark", (0.14, 0.14, 0.14), 0.0, 0.92),
        "hl": make_mat("M_Headliner", (0.72, 0.72, 0.70), 0.0, 0.86),
        "dial": make_mat("M_GaugeDial", (0.86, 0.84, 0.76), 0.08, 0.28),
        "red": make_mat("M_AccentRed", (0.74, 0.12, 0.09), 0.05, 0.36),
    }
    c = make_col("Cabin")
    # High steel cab floor & tall doghouse tunnel
    add_box("CabFloor", c, (0, 0.68, 0.68), (1.72, 1.24, 0.06), M["carpet"])
    add_box("Tunnel", c, (0, 1.02, 0.82), (0.34, 0.56, 0.24), M["rubber"], bevel_w=0.02)
    add_box("RearBulkhead", c, (0, 0.06, 1.24), (1.70, 0.06, 1.12), M["paint"])
    # Upright sky-blue painted steel truck dash + 5 chrome round gauges!
    add_box("Dash", c, (0, 1.20, 1.32), (1.68, 0.24, 0.26), M["paint"], bevel_w=0.02)
    add_box("DashPad", c, (0, 1.22, 1.46), (1.68, 0.22, 0.05), M["dash"], bevel_w=0.015)
    for i, dx in enumerate((-0.62, -0.49, -0.36, -0.23, -0.10)):
        r = 0.046 if i in (1, 3) else 0.036
        add_cyl(f"Bezel_{i}", c, (dx, 1.08, 1.36), (dx, 1.055, 1.36), r, r - 0.003, 18, M["chrome"])
        add_cyl(f"Dial_{i}", c, (dx, 1.06, 1.36), (dx, 1.048, 1.36), r - 0.007, r - 0.007, 16, M["dial"])
    # Full-width ribbed vinyl truck bench seat
    add_box("BenchBase", c, (0, 0.42, 0.92), (1.56, 0.52, 0.22), M["seat_v"], bevel_w=0.03)
    for p in range(6):
        px = -0.62 + p * 0.248
        add_box(f"PleatC_{p}", c, (px, 0.43, 1.04), (0.22, 0.48, 0.06), M["seat_f"], bevel_w=0.015)
    add_box("BenchBack", c, (0, 0.19, 1.30), (1.56, 0.12, 0.56), M["seat_v"], rot_deg=(-10, 0, 0), bevel_w=0.025)
    # 3 heavy truck pedals + long curved floor shifter + handbrake + steering column
    for px in (-0.56, -0.42, -0.28):
        add_cyl(f"Pedal_{px:.2f}", c, (px, 1.24, 1.10), (px, 1.06, 0.80), 0.010, 0.010, 10, M["bakelite"])
        add_box(f"Pad_{px:.2f}", c, (px, 1.04, 0.79), (0.075, 0.02, 0.065), M["rubber"], rot_deg=(24, 0, 0))
    add_cyl("ShiftBoot", c, (0.0, 0.86, 0.71), (0.0, 0.86, 0.86), 0.065, 0.022, 14, M["rubber"])
    add_cyl("ShiftRod", c, (0.0, 0.86, 0.82), (-0.04, 0.74, 1.30), 0.012, 0.010, 12, M["chrome"])
    add_cyl("ShiftKnob", c, (-0.04, 0.74, 1.28), (-0.04, 0.72, 1.34), 0.028, 0.022, 14, M["bakelite"])
    add_cyl("Col", c, (-0.42, 0.88, 1.40), (-0.42, 1.26, 0.96), 0.036, 0.030, 16, M["bakelite"])
    add_box("Headliner", c, (0, 0.62, 2.08), (1.58, 1.10, 0.03), M["hl"])
    add_box("Mirror", c, (0, 1.12, 1.94), (0.18, 0.025, 0.06), M["bakelite"])

    dl, dr = make_col("DL"), make_col("DR")
    for col_d, side in ((dl, -1), (dr, 1)):
        ix = side * 0.86
        add_box(f"DCard_{side}", col_d, (ix, 0.78, 1.14), (0.03, 0.88, 0.64), M["card"], bevel_w=0.008)
        add_box(f"DArm_{side}", col_d, (ix - side * 0.045, 0.74, 1.22), (0.07, 0.28, 0.05), M["bakelite"], bevel_w=0.01)
        add_cyl(f"DCrank_{side}", col_d, (ix - side * 0.02, 0.98, 1.18), (ix - side * 0.06, 0.98, 1.18), 0.018, 0.014, 12, M["chrome"])
        add_box(f"DLatch_{side}", col_d, (ix - side * 0.02, 1.06, 1.34), (0.018, 0.09, 0.02), M["chrome"])

    d = os.path.join(VEH_MODELS_ROOT, "ZIL130_Truck")
    os.makedirs(d, exist_ok=True)
    join_and_export(c, "ZIL130_Truck_InteriorCabin", os.path.join(d, "ZIL130_Truck_InteriorCabin.fbx"))
    join_and_export(dl, "ZIL130_Truck_DoorLeftInterior", os.path.join(d, "ZIL130_Truck_DoorLeftInterior.fbx"))
    join_and_export(dr, "ZIL130_Truck_DoorRightInterior", os.path.join(d, "ZIL130_Truck_DoorRightInterior.fbx"))


def build_ikarus260():
    clear_scene()
    M = {
        "paint": make_mat("M_BodyPaint", (0.90, 0.68, 0.14), 0.06, 0.30),
        "dash": make_mat("M_DashBlackVinyl", (0.06, 0.06, 0.07), 0.04, 0.56),
        "chrome": make_mat("M_TrimChrome", (0.88, 0.90, 0.92), 0.92, 0.16),
        "bakelite": make_mat("M_BakeliteBlack", (0.04, 0.04, 0.045), 0.05, 0.34),
        "rubber": make_mat("M_RubberPedal", (0.06, 0.06, 0.065), 0.0, 0.84),
        "seat_f": make_mat("M_SeatFabric", (0.48, 0.18, 0.14), 0.0, 0.80),
        "seat_v": make_mat("M_SeatVinyl", (0.34, 0.12, 0.10), 0.02, 0.52),
        "card": make_mat("M_DoorCard", (0.64, 0.62, 0.56), 0.02, 0.64),
        "carpet": make_mat("M_CarpetDark", (0.16, 0.16, 0.17), 0.0, 0.90),
        "hl": make_mat("M_Headliner", (0.82, 0.80, 0.74), 0.0, 0.84),
        "dial": make_mat("M_GaugeDial", (0.86, 0.84, 0.76), 0.08, 0.28),
    }
    c = make_col("Cabin")
    # Full-length ribbed rubber bus floor & ceiling
    add_box("BusFloor", c, (0, 0.0, 0.56), (2.16, 7.90, 0.08), M["carpet"])
    add_box("BusCeiling", c, (0, 0.0, 2.58), (2.14, 7.86, 0.06), M["hl"])
    # Driver console + raised angled 6-dial instrument pod + steering column + modesty partition
    add_box("BusDash", c, (-0.52, 3.78, 1.16), (1.02, 0.36, 0.34), M["dash"], bevel_w=0.025)
    add_box("BusClusterPod", c, (-0.54, 3.68, 1.39), (0.94, 0.18, 0.18), M["dash"], rot_deg=(-12, 0, 0), bevel_w=0.02)
    for i in range(6):
        dx = -0.89 + i * 0.14
        add_cyl(f"Bezel_{i}", c, (dx, 3.60, 1.40), (dx, 3.565, 1.40), 0.046, 0.043, 18, M["chrome"])
        add_cyl(f"Dial_{i}", c, (dx, 3.58, 1.40), (dx, 3.560, 1.40), 0.039, 0.039, 16, M["dial"])
    add_cyl("Col", c, (-0.62, 3.34, 1.24), (-0.62, 3.68, 0.90), 0.038, 0.032, 16, M["bakelite"])
    add_box("DriverSeatBase", c, (-0.62, 2.86, 0.78), (0.48, 0.46, 0.36), M["seat_v"])
    add_box("DriverSeatBack", c, (-0.62, 2.66, 1.22), (0.46, 0.10, 0.58), M["seat_f"], rot_deg=(-8, 0, 0))
    add_box("ModestyRail", c, (-0.62, 2.38, 1.16), (0.86, 0.04, 1.12), M["card"])
    # 5 rows of twin passenger seats on both sides + rear 5-seat bench!
    for row in range(5):
        ry = -2.20 + row * 1.02
        for side in (-1, 1):
            sx = side * 0.68
            add_box(f"PCush_{row}_{side}", c, (sx, ry, 0.96), (0.76, 0.42, 0.08), M["seat_v"], bevel_w=0.015)
            add_box(f"PBack_{row}_{side}", c, (sx, ry - 0.19, 1.24), (0.74, 0.08, 0.50), M["seat_f"], rot_deg=(-8, 0, 0), bevel_w=0.015)
            add_cyl(f"PLeg_{row}_{side}", c, (sx - side * 0.28, ry, 0.58), (sx - side * 0.28, ry, 0.96), 0.022, 0.022, 10, M["bakelite"])
    # Rear 5-seat bench
    add_box("RearBenchC", c, (0, -3.52, 0.98), (2.06, 0.44, 0.10), M["seat_v"], bevel_w=0.02)
    add_box("RearBenchB", c, (0, -3.72, 1.28), (2.06, 0.10, 0.52), M["seat_f"], bevel_w=0.02)
    # Yellow/chrome vertical grab stanchion poles down the center aisle!
    for py in (-1.6, 0.0, 1.6, 2.55):
        add_cyl(f"PoleL_{py:.1f}", c, (-0.32, py, 0.58), (-0.32, py, 2.56), 0.022, 0.022, 12, M["paint"])
        add_cyl(f"PoleR_{py:.1f}", c, (0.32, py, 0.58), (0.32, py, 2.56), 0.022, 0.022, 12, M["paint"])
    # Overhead horizontal grab rails
    for side in (-1, 1):
        add_cyl(f"Rail_{side}", c, (side * 0.32, -2.4, 2.28), (side * 0.32, 2.6, 2.28), 0.018, 0.018, 12, M["chrome"])

    dl, dr = make_col("DL"), make_col("DR")
    add_box("DLCard", dl, (-1.10, 3.05, 0.86), (0.04, 0.84, 0.82), M["card"])
    add_box("DRCard", dr, (1.10, 3.15, 0.72), (0.04, 1.00, 0.52), M["card"])
    add_cyl("DRBar", dr, (1.06, 3.15, 1.20), (1.06, 3.15, 1.88), 0.018, 0.018, 10, M["chrome"])

    d = os.path.join(VEH_MODELS_ROOT, "Ikarus260_Bus")
    os.makedirs(d, exist_ok=True)
    join_and_export(c, "Ikarus260_Bus_InteriorCabin", os.path.join(d, "Ikarus260_Bus_InteriorCabin.fbx"))
    join_and_export(dl, "Ikarus260_Bus_DoorLeftInterior", os.path.join(d, "Ikarus260_Bus_DoorLeftInterior.fbx"))
    join_and_export(dr, "Ikarus260_Bus_DoorRightInterior", os.path.join(d, "Ikarus260_Bus_DoorRightInterior.fbx"))


def build_melkus():
    clear_scene()
    M = {
        "paint": make_mat("M_BodyPaint", (0.94, 0.44, 0.08), 0.14, 0.24),
        "dash": make_mat("M_DashBlackVinyl", (0.05, 0.05, 0.055), 0.04, 0.52),
        "chrome": make_mat("M_TrimChrome", (0.86, 0.88, 0.90), 0.94, 0.16),
        "bakelite": make_mat("M_BakeliteBlack", (0.035, 0.035, 0.04), 0.05, 0.30),
        "rubber": make_mat("M_RubberPedal", (0.045, 0.045, 0.05), 0.0, 0.78),
        "seat_f": make_mat("M_SeatFabric", (0.90, 0.42, 0.08), 0.0, 0.72),
        "seat_v": make_mat("M_SeatVinyl", (0.08, 0.08, 0.09), 0.04, 0.44),
        "card": make_mat("M_DoorCard", (0.09, 0.09, 0.10), 0.04, 0.48),
        "carpet": make_mat("M_CarpetDark", (0.09, 0.09, 0.10), 0.0, 0.92),
        "hl": make_mat("M_Headliner", (0.14, 0.14, 0.15), 0.0, 0.88),
        "dial": make_mat("M_GaugeDial", (0.90, 0.90, 0.86), 0.10, 0.22),
        "red": make_mat("M_AccentRed", (0.82, 0.10, 0.08), 0.06, 0.32),
    }
    c = make_col("Cabin")
    add_box("Floor", c, (0, 0.08, -0.09), (1.30, 1.24, 0.04), M["carpet"])
    add_box("Tunnel", c, (0, 0.24, 0.06), (0.20, 0.96, 0.24), M["dash"], bevel_w=0.02)
    add_box("Bulkhead", c, (0, -0.44, 0.28), (1.28, 0.06, 0.68), M["carpet"])
    # Motorsport brushed-metal & black dash + 4 round racing gauges!
    add_box("Dash", c, (0, 0.60, 0.36), (1.28, 0.24, 0.16), M["dash"], bevel_w=0.018)
    add_box("DashFace", c, (0, 0.48, 0.35), (1.22, 0.02, 0.11), M["chrome"])
    for i, dx in enumerate((-0.44, -0.32, -0.20, -0.08)):
        r = 0.042 if i in (0, 1) else 0.030
        add_cyl(f"Ring_{i}", c, (dx, 0.475, 0.355), (dx, 0.455, 0.355), r, r - 0.002, 18, M["bakelite"])
        add_cyl(f"Dial_{i}", c, (dx, 0.462, 0.355), (dx, 0.452, 0.355), r - 0.006, r - 0.006, 16, M["dial"])
        add_box(f"Ndl_{i}", c, (dx + 0.005, 0.449, 0.360), (0.004, 0.004, r * 0.65), M["red"], rot_deg=(0, 30, 0))
    # Twin low-slung racing bucket seats with orange contrast centers!
    for side in (-1, 1):
        cx = side * 0.34
        add_box(f"SCush_{side}", c, (cx, 0.04, 0.00), (0.42, 0.48, 0.08), M["seat_v"], bevel_w=0.02)
        add_box(f"SIns_{side}", c, (cx, 0.05, 0.045), (0.24, 0.42, 0.03), M["seat_f"], bevel_w=0.01)
        add_box(f"SBack_{side}", c, (cx, -0.24, 0.28), (0.42, 0.09, 0.52), M["seat_v"], rot_deg=(-22, 0, 0), bevel_w=0.02)
        add_box(f"SBIns_{side}", c, (cx, -0.20, 0.28), (0.22, 0.04, 0.44), M["seat_f"], rot_deg=(-22, 0, 0), bevel_w=0.01)
    # Short gated racing shifter + drilled pedals + steering column
    add_box("Gate", c, (0, 0.30, 0.185), (0.10, 0.12, 0.012), M["chrome"])
    add_cyl("Shifter", c, (0, 0.30, 0.18), (0, 0.28, 0.34), 0.007, 0.006, 12, M["chrome"])
    add_cyl("BallKnob", c, (0, 0.28, 0.33), (0, 0.28, 0.37), 0.020, 0.020, 14, M["chrome"])
    for px in (-0.42, -0.34, -0.25):
        add_box(f"Ped_{px:.2f}", c, (px, 0.56, 0.06), (0.042, 0.014, 0.09), M["chrome"], rot_deg=(-24, 0, 0))
    add_cyl("Col", c, (-0.34, 0.34, 0.36), (-0.34, 0.64, 0.24), 0.032, 0.026, 14, M["bakelite"])
    add_box("Headliner", c, (0, -0.06, 0.78), (0.98, 0.88, 0.025), M["hl"])

    dl, dr = make_col("DL"), make_col("DR")
    for col_d, side in ((dl, -1), (dr, 1)):
        ix = side * 0.65
        add_box(f"DCard_{side}", col_d, (ix, 0.22, 0.22), (0.025, 0.78, 0.38), M["card"])
        add_box(f"DStrip_{side}", col_d, (ix - side * 0.015, 0.22, 0.28), (0.012, 0.72, 0.05), M["seat_f"])
        add_box(f"DPull_{side}", col_d, (ix - side * 0.03, 0.28, 0.18), (0.04, 0.16, 0.03), M["bakelite"])

    d = os.path.join(VEH_MODELS_ROOT, "MelkusRS1000_Sport")
    os.makedirs(d, exist_ok=True)
    join_and_export(c, "MelkusRS1000_Sport_InteriorCabin", os.path.join(d, "MelkusRS1000_Sport_InteriorCabin.fbx"))
    join_and_export(dl, "MelkusRS1000_Sport_DoorLeftInterior", os.path.join(d, "MelkusRS1000_Sport_DoorLeftInterior.fbx"))
    join_and_export(dr, "MelkusRS1000_Sport_DoorRightInterior", os.path.join(d, "MelkusRS1000_Sport_DoorRightInterior.fbx"))


if __name__ == "__main__":
    build_zil130()
    build_ikarus260()
    build_melkus()
    print("[DONE] Exported all 9 new class interior FBXs!")
