"""
Bespoke Multi-Material Interior Builder for all 7 ~1970-1973 Eastern Bloc Cars (Blender 5.3+)
Matches exact coordinate & FBX export conventions of build_wartburg353_interior.py:
  Blender Z-up: +X = Right (Passenger), -X = Left (Driver, LHD), +Y = Forward, +Z = Up
  FBX export:   rot180(Z) + axis_forward='-Z', axis_up='Y', bake_space_transform=True
                -> Unity (UX, UY, UZ) = (BX, BZ, BY)

Exports 21 multi-material FBXs (3 per car) to Assets/_Project/Art/Models/Vehicles/<CarId>/:
  - <CarId>_InteriorCabin.fbx
  - <CarId>_DoorLeftInterior.fbx
  - <CarId>_DoorRightInterior.fbx
"""

import math
import os
import sys
import bpy
import bmesh
from mathutils import Vector, Matrix, Euler

REPO_ROOT = r"C:\Users\mm\My project (3)\brukma"
VEH_MODELS_ROOT = os.path.join(REPO_ROOT, "Assets", "_Project", "Art", "Models", "Vehicles")


def clear_scene():
    for obj in list(bpy.data.objects):
        bpy.data.objects.remove(obj, do_unlink=True)
    for mesh in list(bpy.data.meshes):
        bpy.data.meshes.remove(mesh, do_unlink=True)
    for mat in list(bpy.data.materials):
        bpy.data.materials.remove(mat, do_unlink=True)
    for col in list(bpy.data.collections):
        bpy.data.collections.remove(col, do_unlink=True)


def make_collection(name):
    col = bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(col)
    return col


def link_obj(obj, col):
    for c in list(obj.users_collection):
        c.objects.unlink(obj)
    col.objects.link(obj)


def make_mat(name, color, metallic=0.0, roughness=0.5, coat=0.0):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = (*color, 1.0)
        bsdf.inputs["Metallic"].default_value = metallic
        bsdf.inputs["Roughness"].default_value = roughness
        if "Coat Weight" in bsdf.inputs:
            bsdf.inputs["Coat Weight"].default_value = coat
    return mat


def build_materials(car):
    p = car["paint"]
    sf = car["seat_fabric"]
    sv = car["seat_vinyl"]
    dc = car["door_card"]
    dl = car["door_lower"]
    return {
        "dash_black": make_mat("M_DashBlackVinyl", (0.055, 0.057, 0.060), 0.02, 0.56),
        "chrome": make_mat("M_TrimChrome", (0.88, 0.90, 0.92), 0.95, 0.12),
        "bakelite": make_mat("M_BakeliteBlack", (0.035, 0.035, 0.038), 0.05, 0.28, 0.25),
        "rubber": make_mat("M_RubberPedal", (0.045, 0.046, 0.050), 0.0, 0.78),
        "seat_fabric": make_mat("M_SeatFabric", sf, 0.0, 0.88),
        "seat_vinyl": make_mat("M_SeatVinyl", sv, 0.02, 0.52),
        "door_card": make_mat("M_DoorCard", dc, 0.02, 0.56),
        "door_lower": make_mat("M_DoorLower", dl, 0.02, 0.62),
        "carpet": make_mat("M_CarpetDark", (0.14, 0.13, 0.12), 0.0, 0.94),
        "headliner": make_mat("M_Headliner", (0.80, 0.78, 0.73), 0.0, 0.86),
        "mirror_glass": make_mat("M_MirrorGlass", (0.86, 0.90, 0.92), 0.98, 0.03),
        "accent_red": make_mat("M_AccentRed", (0.72, 0.12, 0.09), 0.06, 0.36),
        "gauge_dial": make_mat("M_GaugeDial", (0.84, 0.82, 0.72), 0.08, 0.28),
        "body_paint": make_mat("M_BodyPaint", p, 0.08, 0.26, 0.45),
        "wood_trim": make_mat("M_WoodTrim", (0.34, 0.19, 0.09), 0.05, 0.34, 0.3),
    }


# ---------------------------------------------------------------------------
# Mesh Helpers
# ---------------------------------------------------------------------------
def add_box(name, col, center, size, mat, rot_deg=(0, 0, 0), bevel_width=0.0, bevel_segs=2, smooth=False):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=size, verts=bm.verts)
    if bevel_width > 0.0:
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel_width, segments=bevel_segs, affect='EDGES', clamp_overlap=True)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    obj.location = center
    obj.rotation_euler = Euler([math.radians(a) for a in rot_deg], 'XYZ')
    obj.data.materials.append(mat)
    if smooth:
        for poly in obj.data.polygons:
            poly.use_smooth = True
    link_obj(obj, col)
    return obj


def add_cylinder(name, col, p0, p1, r0, r1=None, segs=18, mat=None, smooth=True):
    if r1 is None:
        r1 = r0
    v0, v1 = Vector(p0), Vector(p1)
    diff = v1 - v0
    length = diff.length
    if length < 1e-6:
        return None
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=segs, radius1=r0, radius2=r1, depth=length)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    obj.location = (v0 + v1) * 0.5
    obj.rotation_euler = Vector((0, 0, 1)).rotation_difference(diff.normalized()).to_euler()
    if mat:
        obj.data.materials.append(mat)
    if smooth:
        for poly in obj.data.polygons:
            poly.use_smooth = True
    link_obj(obj, col)
    return obj


def add_loft_x(name, col, x_min, x_max, yz_loop, mat, x_segs=3, smooth=True):
    bm = bmesh.new()
    rings = []
    for s in range(x_segs + 1):
        x = x_min + (x_max - x_min) * (s / x_segs)
        rings.append([bm.verts.new((x, y, z)) for (y, z) in yz_loop])
    n = len(yz_loop)
    for s in range(x_segs):
        ra, rb = rings[s], rings[s + 1]
        for i in range(n):
            ni = (i + 1) % n
            bm.faces.new((ra[i], rb[i], rb[ni], ra[ni]))
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    obj.data.materials.append(mat)
    if smooth:
        for poly in obj.data.polygons:
            poly.use_smooth = True
    link_obj(obj, col)
    return obj


def add_tube(name, col, points, radius, segs=12, mat=None):
    bm = bmesh.new()
    pts = [Vector(p) for p in points]
    rings = []
    prev_n = None
    for idx, p in enumerate(pts):
        if idx == 0:
            t = (pts[1] - pts[0]).normalized()
        elif idx == len(pts) - 1:
            t = (pts[-1] - pts[-2]).normalized()
        else:
            t = (pts[idx + 1] - pts[idx - 1]).normalized()
        if prev_n is None:
            ref = Vector((0, 0, 1)) if abs(t.z) < 0.9 else Vector((1, 0, 0))
            n = (ref - t * ref.dot(t)).normalized()
        else:
            n = prev_n - t * prev_n.dot(t)
            n = (Vector((1, 0, 0)) if n.length < 1e-5 else n).normalized()
        prev_n = n
        b = t.cross(n).normalized()
        ring = [bm.verts.new(p + n * (math.cos(2 * math.pi * s / segs) * radius) + b * (math.sin(2 * math.pi * s / segs) * radius)) for s in range(segs)]
        rings.append(ring)
    for idx in range(len(pts) - 1):
        ra, rb = rings[idx], rings[idx + 1]
        for s in range(segs):
            ns = (s + 1) % segs
            bm.faces.new((ra[s], rb[s], rb[ns], ra[ns]))
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    if mat:
        obj.data.materials.append(mat)
    for poly in obj.data.polygons:
        poly.use_smooth = True
    link_obj(obj, col)
    return obj


def join_collection(col, name):
    objs = [o for o in col.objects if o.type == 'MESH']
    if not objs:
        return None
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.join()
    joined = bpy.context.view_layer.objects.active
    joined.name = name
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    bpy.context.scene.cursor.location = (0.0, 0.0, 0.0)
    bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
    if not joined.data.uv_layers:
        joined.data.uv_layers.new(name="UVMap")
    return joined


def export_fbx(obj, out_path):
    bpy.ops.object.select_all(action='DESELECT')
    dup = obj.copy()
    dup.data = obj.data.copy()
    bpy.context.scene.collection.objects.link(dup)

    rot180 = Matrix.Rotation(math.pi, 4, 'Z')
    dup.data.transform(rot180 @ dup.matrix_world)
    dup.matrix_world = Matrix.Identity(4)

    dup.select_set(True)
    bpy.context.view_layer.objects.active = dup
    bpy.ops.export_scene.fbx(
        filepath=out_path,
        use_selection=True,
        use_space_transform=True,
        bake_space_transform=True,
        axis_forward='-Z',
        axis_up='Y',
        apply_scale_options='FBX_SCALE_ALL',
        use_mesh_modifiers=True,
        mesh_smooth_type='FACE',
        path_mode='AUTO',
        add_leaf_bones=False,
    )
    mesh_data = dup.data
    bpy.data.objects.remove(dup, do_unlink=True)
    bpy.data.meshes.remove(mesh_data, do_unlink=True)
    print(f"[FBX] Exported {out_path}")


# ---------------------------------------------------------------------------
# Car-Specific Dashboard & Gauge Clusters
# ---------------------------------------------------------------------------
def build_dashboard(col, car, M):
    hw = car["hw_in"]
    fw_y = car["fw_y"]
    belt_z = car["belt_z"]
    drv_x = -car["seat_x"]
    dy_face = fw_y - 0.24
    dy_top = fw_y - 0.02
    dz_top = belt_z + 0.055
    dz_mid = belt_z - 0.065
    dz_bot = belt_z - 0.145
    cid = car["id"]

    # Main padded upper crash pad
    pad_yz = [
        (dy_face, dz_mid),
        (dy_face - 0.02, dz_mid + 0.04),
        (dy_face + 0.02, dz_top + 0.015),
        (dy_top, dz_top + 0.005),
        (dy_top + 0.02, dz_mid),
    ]
    add_loft_x("Dash_UpperPad", col, -hw + 0.01, hw - 0.01, pad_yz, M["dash_black"], x_segs=4)

    # Lower fascia material varies per car!
    if cid == "Moskvitch412":
        lower_mat = M["body_paint"]  # Iconic ice-mint painted steel dash
    elif cid == "ZAZ968":
        lower_mat = M["body_paint"]  # Minimalist cherry-red painted steel dash
    elif cid == "Lada2101":
        lower_mat = M["wood_trim"]   # Classic Zhiguli faux woodgrain strip
    else:
        lower_mat = M["dash_black"]

    # Lower dash beam
    lower_h = 0.085 if cid == "PolskiFiat126p" else 0.11
    add_box("Dash_LowerBeam", col, (0.0, dy_face + 0.09, dz_mid - lower_h * 0.45), (hw * 1.94, 0.16, lower_h), lower_mat, bevel_width=0.008, smooth=True)

    # Chrome trim belt strip along dash face (except tiny utilitarian 126p)
    if cid != "PolskiFiat126p":
        add_box("Dash_ChromeStrip", col, (0.0, dy_face - 0.012, dz_mid + 0.004), (hw * 1.90, 0.012, 0.010), M["chrome"], bevel_width=0.002)

    # Defroster slots on top near windshield
    for side in (-1, 1):
        for i in range(4):
            add_box(f"Defrost_{side}_{i}", col, (side * (0.10 + i * 0.055), dy_top - 0.08, dz_top + 0.012), (0.036, 0.022, 0.005), M["bakelite"])

    # Car-specific Instrument Cluster / Binnacle!
    gx = drv_x
    gz = belt_z + 0.018
    gy = dy_face - 0.025

    if cid == "Lada2101":
        # Classic horizontal ribbon speedometer pod + chrome surround
        add_box("Cluster_Hood", col, (gx, gy + 0.03, gz + 0.045), (0.34, 0.12, 0.105), M["dash_black"], bevel_width=0.012, smooth=True)
        add_box("Cluster_Frame", col, (gx, gy - 0.025, gz + 0.04), (0.30, 0.018, 0.072), M["chrome"], bevel_width=0.004)
        add_box("Cluster_Ribbon", col, (gx, gy - 0.032, gz + 0.045), (0.20, 0.010, 0.036), M["gauge_dial"])
        add_box("Cluster_RedBar", col, (gx - 0.03, gy - 0.036, gz + 0.045), (0.07, 0.006, 0.010), M["accent_red"])
        for dx in (-0.12, 0.12):
            add_cylinder(f"Dial_{dx:.2f}", col, (gx + dx, gy - 0.025, gz + 0.04), (gx + dx, gy - 0.038, gz + 0.04), 0.026, 0.024, 16, M["gauge_dial"])

    elif cid == "PolskiFiat125p":
        # Ribbon speedo flanked by twin chrome round pods + brushed silver fascia
        add_box("Dash_SilverStrip", col, (0.0, dy_face - 0.005, dz_mid - 0.02), (hw * 1.88, 0.014, 0.042), M["chrome"], bevel_width=0.002)
        add_box("Cluster_Hood", col, (gx, gy + 0.02, gz + 0.045), (0.38, 0.11, 0.108), M["dash_black"], bevel_width=0.012, smooth=True)
        add_box("Cluster_Ribbon", col, (gx, gy - 0.030, gz + 0.045), (0.16, 0.012, 0.044), M["gauge_dial"])
        for dx in (-0.13, 0.13):
            add_cylinder(f"Bezel_{dx:.2f}", col, (gx + dx, gy - 0.020, gz + 0.045), (gx + dx, gy - 0.038, gz + 0.045), 0.036, 0.034, 18, M["chrome"])
            add_cylinder(f"Dial_{dx:.2f}", col, (gx + dx, gy - 0.034, gz + 0.045), (gx + dx, gy - 0.042, gz + 0.045), 0.030, 0.028, 18, M["gauge_dial"])

    elif cid == "Dacia1300":
        # Sporty Renault 12 deep hooded 3-round-dial binnacle + center tray
        add_box("Cluster_Pod", col, (gx, gy + 0.03, gz + 0.048), (0.36, 0.15, 0.115), M["dash_black"], bevel_width=0.014, smooth=True)
        for i, dx in enumerate((-0.11, 0.0, 0.11)):
            r = 0.044 if i == 1 else 0.038
            add_cylinder(f"PodRing_{i}", col, (gx + dx, gy - 0.035, gz + 0.048), (gx + dx, gy - 0.056, gz + 0.048), r, r - 0.002, 20, M["bakelite"])
            add_cylinder(f"PodDial_{i}", col, (gx + dx, gy - 0.042, gz + 0.048), (gx + dx, gy - 0.050, gz + 0.048), r - 0.007, r - 0.007, 18, M["gauge_dial"])
            add_box(f"PodNeedle_{i}", col, (gx + dx + 0.008, gy - 0.052, gz + 0.055), (0.004, 0.004, r * 0.72), M["accent_red"], rot_deg=(0, 35, 0))
        add_box("CenterConsole_Tray", col, (0.0, fw_y - 0.24, dz_bot - 0.04), (0.20, 0.28, 0.12), M["bakelite"], bevel_width=0.008)

    elif cid == "Moskvitch412":
        # Classic painted steel dash + 3 separate protruding chrome-bezel round gauges!
        for i, dx in enumerate((-0.12, 0.0, 0.12)):
            r = 0.046 if i == 1 else 0.040
            add_cylinder(f"ChromeBezel_{i}", col, (gx + dx, gy + 0.01, gz + 0.038), (gx + dx, gy - 0.025, gz + 0.038), r, r - 0.003, 20, M["chrome"])
            add_cylinder(f"Dial_{i}", col, (gx + dx, gy - 0.020, gz + 0.038), (gx + dx, gy - 0.028, gz + 0.038), r - 0.007, r - 0.007, 18, M["gauge_dial"])
            add_box(f"Needle_{i}", col, (gx + dx, gy - 0.030, gz + 0.046), (0.004, 0.004, r * 0.65), M["accent_red"], rot_deg=(0, -30 + i * 25, 0))

    elif cid == "Skoda100":
        # Deep twin-dial binnacle + padded lower crash bar
        add_box("Cluster_Hood", col, (gx, gy + 0.02, gz + 0.045), (0.28, 0.13, 0.115), M["dash_black"], bevel_width=0.014, smooth=True)
        for i, dx in enumerate((-0.068, 0.068)):
            add_cylinder(f"Bezel_{i}", col, (gx + dx, gy - 0.035, gz + 0.045), (gx + dx, gy - 0.050, gz + 0.045), 0.046, 0.044, 20, M["chrome"])
            add_cylinder(f"Dial_{i}", col, (gx + dx, gy - 0.042, gz + 0.045), (gx + dx, gy - 0.052, gz + 0.045), 0.038, 0.038, 18, M["gauge_dial"])
        add_cylinder("CrashBar", col, (-hw + 0.05, dy_face - 0.03, dz_mid - 0.095), (hw - 0.05, dy_face - 0.03, dz_mid - 0.095), 0.028, 0.028, 14, M["dash_black"])

    elif cid == "ZAZ968":
        # Sparse minimalist painted steel dash + single large round speedo + chrome toggle row
        add_cylinder("ZAZ_Hood", col, (gx, gy + 0.02, gz + 0.035), (gx, gy - 0.025, gz + 0.035), 0.062, 0.058, 22, M["bakelite"])
        add_cylinder("ZAZ_Ring", col, (gx, gy - 0.020, gz + 0.035), (gx, gy - 0.036, gz + 0.035), 0.056, 0.054, 22, M["chrome"])
        add_cylinder("ZAZ_Dial", col, (gx, gy - 0.032, gz + 0.035), (gx, gy - 0.039, gz + 0.035), 0.048, 0.048, 20, M["gauge_dial"])
        for t in range(4):
            tx = -0.05 + t * 0.045
            add_cylinder(f"Toggle_{t}", col, (tx, dy_face - 0.005, dz_mid - 0.03), (tx, dy_face - 0.035, dz_mid - 0.03), 0.006, 0.004, 10, M["chrome"])

    else:
        # Polski Fiat 126p: compact black molded shelf + trapezoid gauge pod
        add_box("Maluch_Pod", col, (gx, gy + 0.015, gz + 0.035), (0.21, 0.11, 0.095), M["bakelite"], bevel_width=0.010, smooth=True)
        add_box("Maluch_Dial", col, (gx, gy - 0.036, gz + 0.036), (0.16, 0.008, 0.058), M["gauge_dial"])
        add_box("Maluch_Needle", col, (gx - 0.02, gy - 0.042, gz + 0.038), (0.004, 0.004, 0.036), M["accent_red"], rot_deg=(0, 28, 0))
        add_box("Maluch_Shelf", col, (0.0, dy_face + 0.04, dz_bot - 0.02), (hw * 1.90, 0.18, 0.018), M["bakelite"], bevel_width=0.004)

    # Glovebox seam & latch (except tiny 126p open shelf)
    if cid != "PolskiFiat126p":
        gx_p = hw * 0.48
        add_box("Glovebox_Door", col, (gx_p, dy_face - 0.004, dz_mid - 0.045), (hw * 0.56, 0.012, 0.088), lower_mat, bevel_width=0.004)
        add_cylinder("Glovebox_Button", col, (gx_p - hw * 0.22, dy_face - 0.012, dz_mid - 0.035), (gx_p - hw * 0.22, dy_face - 0.022, dz_mid - 0.035), 0.010, 0.009, 12, M["chrome"])

    # Steering column shroud + turn-signal stalk (swappable wheel mounts onto SteeringWheelSlot in Unity!)
    col_start = Vector((drv_x, fw_y - 0.36, belt_z + 0.04))
    col_end = Vector((drv_x, fw_y + 0.01, belt_z - 0.10))
    add_cylinder("Steering_Shroud", col, col_start, col_start.lerp(col_end, 0.42), 0.042, 0.045, 18, M["bakelite"])
    add_cylinder("Steering_Shaft", col, col_start.lerp(col_end, 0.40), col_end, 0.022, 0.022, 16, M["dash_black"])
    add_cylinder("Turn_Stalk", col, col_start + Vector((-0.035, 0.04, -0.02)), col_start + Vector((-0.145, 0.03, 0.015)), 0.005, 0.004, 10, M["chrome"])
    add_cylinder("Turn_Tip", col, col_start + Vector((-0.14, 0.03, 0.014)), col_start + Vector((-0.168, 0.03, 0.022)), 0.009, 0.007, 10, M["bakelite"])

    # Period switches & knobs on lower dash
    for i, sx in enumerate((drv_x - 0.16, drv_x - 0.11, drv_x + 0.16)):
        add_cylinder(f"Knob_{i}", col, (sx, dy_face - 0.005, dz_mid - 0.055), (sx, dy_face - 0.028, dz_mid - 0.055), 0.011, 0.013, 12, M["bakelite"])


# ---------------------------------------------------------------------------
# Seats (Front Buckets + Rear Bench)
# ---------------------------------------------------------------------------
def build_seat_pair_and_bench(col, car, M):
    fz = car["floor_z"]
    sx = car["seat_x"]
    sy = car["seat_y"]
    hw = car["hw_in"]
    ry = car["rear_seat_y"]
    cid = car["id"]
    seat_w = 0.40 if cid == "PolskiFiat126p" else 0.44
    has_headrest = cid in ("PolskiFiat125p", "Dacia1300", "Lada2101")

    for side in (-1, 1):
        cx = side * sx
        # Runners
        for rside in (-1, 1):
            add_box(f"Runner_{side}_{rside}", col, (cx + rside * 0.14, sy, fz + 0.015), (0.024, 0.38, 0.026), M["bakelite"])
        # Cushion tub + 5 horizontal pleats
        add_box(f"CushBase_{side}", col, (cx, sy + 0.02, fz + 0.125), (seat_w, 0.42, 0.095), M["seat_vinyl"], bevel_width=0.020, smooth=True)
        for p in range(5):
            py = sy + 0.18 - p * 0.072
            add_box(f"CushPleat_{side}_{p}", col, (cx, py, fz + 0.182 - p * 0.006), (seat_w - 0.03, 0.064, 0.050), M["seat_fabric"], bevel_width=0.016, smooth=True)
        # Reclined backrest shell + 6 pleats
        add_box(f"BackShell_{side}", col, (cx, sy - 0.21, fz + 0.41), (seat_w - 0.01, 0.082, 0.46), M["seat_vinyl"], rot_deg=(-15, 0, 0), bevel_width=0.020, smooth=True)
        for p in range(6):
            t = p / 5.0
            pz = fz + 0.24 + t * 0.34
            py = sy - 0.145 - t * 0.095
            add_box(f"BackPleat_{side}_{p}", col, (cx, py, pz), (seat_w - 0.04, 0.072, 0.062), M["seat_fabric"], rot_deg=(-15, 0, 0), bevel_width=0.016, smooth=True)
        if has_headrest:
            for ps in (-1, 1):
                add_cylinder(f"HRPost_{side}_{ps}", col, (cx + ps * 0.065, sy - 0.26, fz + 0.62), (cx + ps * 0.065, sy - 0.275, fz + 0.69), 0.006, 0.006, 10, M["chrome"])
            add_box(f"Headrest_{side}", col, (cx, sy - 0.28, fz + 0.72), (0.21, 0.075, 0.11), M["seat_fabric"], rot_deg=(-12, 0, 0), bevel_width=0.022, smooth=True)

    # Rear bench seat
    bw = hw * 1.84
    add_box("RearBench_Base", col, (0.0, ry, fz + 0.125), (bw, 0.36, 0.11), M["seat_vinyl"], bevel_width=0.020, smooth=True)
    for p in range(4):
        py = ry + 0.12 - p * 0.076
        add_box(f"RearCushPleat_{p}", col, (0.0, py, fz + 0.19 - p * 0.005), (bw - 0.04, 0.068, 0.055), M["seat_fabric"], bevel_width=0.018, smooth=True)
    add_box("RearBench_Back", col, (0.0, ry - 0.19, fz + 0.39), (bw - 0.02, 0.095, 0.42), M["seat_vinyl"], rot_deg=(-14, 0, 0), bevel_width=0.022, smooth=True)
    for p in range(5):
        t = p / 4.0
        add_box(f"RearBackPleat_{p}", col, (0.0, ry - 0.135 - t * 0.085, fz + 0.24 + t * 0.31), (bw - 0.06, 0.078, 0.064), M["seat_fabric"], rot_deg=(-14, 0, 0), bevel_width=0.018, smooth=True)
    # Rear parcel shelf
    add_box("Rear_ParcelShelf", col, (0.0, car["rb_y"] + 0.08, car["belt_z"] - 0.01), (bw + 0.04, 0.22, 0.024), M["carpet"])


# ---------------------------------------------------------------------------
# Full Cabin Shell (Floorpan, Tunnel, Pedals, Shifter, Handbrake, Headliner, Pillars)
# ---------------------------------------------------------------------------
def build_interior_cabin(col, car, M):
    hw = car["hw_in"]
    fw_y = car["fw_y"]
    rb_y = car["rb_y"]
    fz = car["floor_z"]
    bz = car["belt_z"]
    hl_z = car["headliner_z"]
    drv_x = -car["seat_x"]
    cid = car["id"]

    # 1. Floorpan + firewall mat + rear bulkhead
    floor_yz = [
        (rb_y, fz + 0.02),
        (rb_y, fz - 0.015),
        (fw_y - 0.06, fz - 0.015),
        (fw_y + 0.02, fz + 0.28),
        (fw_y + 0.02, bz - 0.02),
        (fw_y - 0.01, bz - 0.02),
        (fw_y - 0.01, fz + 0.27),
        (fw_y - 0.08, fz + 0.005),
        (rb_y + 0.03, fz + 0.005),
        (rb_y + 0.03, bz - 0.04),
        (rb_y, bz - 0.04),
    ]
    add_loft_x("Floor_Carpet", col, -hw, hw, floor_yz, M["carpet"], x_segs=3, smooth=False)

    # Center tunnel (taller on RWD cars Lada/125p/Moskvitch/126p)
    tun_h = 0.14 if cid in ("Lada2101", "PolskiFiat125p", "Moskvitch412", "PolskiFiat126p") else 0.09
    tun_w = 0.095 if cid == "PolskiFiat126p" else 0.115
    tun_yz = [
        (-tun_w, fz - 0.01),
        (-tun_w * 0.78, fz + tun_h),
        (tun_w * 0.78, fz + tun_h),
        (tun_w, fz - 0.01),
    ]
    bm = bmesh.new()
    rings = [[bm.verts.new((x, y, z)) for (x, z) in tun_yz] for y in (rb_y + 0.08, 0.0, fw_y - 0.06)]
    for s in range(len(rings) - 1):
        for i in range(4):
            ni = (i + 1) % 4
            bm.faces.new((rings[s][i], rings[s + 1][i], rings[s + 1][ni], rings[s][ni]))
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    tm = bpy.data.meshes.new("CenterTunnel")
    bm.to_mesh(tm); bm.free()
    t_obj = bpy.data.objects.new("CenterTunnel", tm)
    t_obj.data.materials.append(M["carpet"])
    for poly in t_obj.data.polygons: poly.use_smooth = True
    link_obj(t_obj, col)

    # Inner sill scuff strips & kick panels
    for side in (-1, 1):
        add_box(f"Sill_Scuff_{side}", col, (side * (hw - 0.015), 0.5 * (fw_y + rb_y), fz + 0.018), (0.04, fw_y - rb_y - 0.25, 0.018), M["rubber"])
        add_box(f"KickPanel_{side}", col, (side * (hw - 0.01), fw_y - 0.15, fz + 0.22), (0.018, 0.28, 0.40), M["door_lower"])

    # Driver ribbed rubber heel mat
    add_box("HeelMat", col, (drv_x, fw_y - 0.34, fz + 0.010), (0.30, 0.30, 0.008), M["rubber"])

    # 2. Three Pedals (Clutch, Brake, Gas)
    for i, (px, pw, ph) in enumerate([(drv_x - 0.09, 0.055, 0.042), (drv_x, 0.062, 0.044), (drv_x + 0.095, 0.040, 0.145)]):
        if i < 2:
            add_cylinder(f"PedalArm_{i}", col, (px, fw_y - 0.05, bz - 0.22), (px, fw_y - 0.16, fz + 0.14), 0.008, 0.008, 10, M["bakelite"])
            add_box(f"PedalPad_{i}", col, (px, fw_y - 0.17, fz + 0.135), (pw, 0.014, ph), M["rubber"], rot_deg=(24, 0, 0), bevel_width=0.003)
        else:
            add_box("GasPedal", col, (px, fw_y - 0.14, fz + 0.09), (pw, 0.014, ph), M["rubber"], rot_deg=(-28, 0, 0), bevel_width=0.004)

    # 3. Floor Gear Shifter + Pleated Rubber Boot + Knob
    sh_y = fw_y - 0.42
    sh_z0 = fz + tun_h - 0.01
    add_cylinder("Shift_Boot", col, (0.0, sh_y, sh_z0), (0.0, sh_y, sh_z0 + 0.085), 0.048, 0.018, 14, M["rubber"])
    add_cylinder("Shift_Rod", col, (0.0, sh_y, sh_z0 + 0.06), (0.0, sh_y - 0.05, sh_z0 + 0.29), 0.008, 0.007, 12, M["chrome"])
    add_cylinder("Shift_Knob", col, (0.0, sh_y - 0.05, sh_z0 + 0.28), (0.0, sh_y - 0.06, sh_z0 + 0.325), 0.022, 0.018, 16, M["bakelite"])

    # Handbrake lever on tunnel
    hb_y = sh_y - 0.24
    add_box("Handbrake_Boot", col, (0.0, hb_y, sh_z0 + 0.015), (0.052, 0.10, 0.040), M["rubber"], bevel_width=0.010)
    add_cylinder("Handbrake_Arm", col, (0.0, hb_y, sh_z0 + 0.02), (0.0, hb_y + 0.20, sh_z0 + 0.10), 0.009, 0.009, 12, M["bakelite"])
    add_cylinder("Handbrake_Grip", col, (0.0, hb_y + 0.17, sh_z0 + 0.088), (0.0, hb_y + 0.25, sh_z0 + 0.122), 0.015, 0.014, 14, M["rubber"])

    # Iconic Polski Fiat 126p twin tunnel starter/choke levers!
    if cid == "PolskiFiat126p":
        for lx in (-0.026, 0.026):
            add_cylinder(f"MaluchLever_{lx:.2f}", col, (lx, hb_y - 0.06, sh_z0 + 0.015), (lx, hb_y - 0.01, sh_z0 + 0.105), 0.007, 0.007, 10, M["bakelite"])
            add_box(f"MaluchLeverCap_{lx:.2f}", col, (lx, hb_y - 0.005, sh_z0 + 0.11), (0.018, 0.028, 0.016), M["accent_red" if lx > 0 else "bakelite"], bevel_width=0.003)

    # 4. Dashboard & Seats
    build_dashboard(col, car, M)
    build_seat_pair_and_bench(col, car, M)

    # 5. Contoured Headliner, Roof Bows, Sun Visors & Center Rearview Mirror
    hl_y0 = car["rw_top_y"] - 0.04
    hl_y1 = car["ws_top_y"] + 0.02
    hl_hw = hw - 0.14
    hl_xs = [-hl_hw, -hl_hw * 0.5, 0.0, hl_hw * 0.5, hl_hw]
    hl_ys = [hl_y0, 0.65 * hl_y0 + 0.35 * hl_y1, 0.35 * hl_y0 + 0.65 * hl_y1, hl_y1]
    bm = bmesh.new()
    grid = []
    for y in hl_ys:
        row = []
        yn = (y - 0.5 * (hl_y0 + hl_y1)) / max(0.1, 0.5 * (hl_y1 - hl_y0))
        yd = -0.016 * yn * yn
        for x in hl_xs:
            xn = x / max(0.1, hl_hw)
            row.append(bm.verts.new((x, y, hl_z - 0.026 * xn * xn + yd)))
        grid.append(row)
    for j in range(len(hl_ys) - 1):
        for i in range(len(hl_xs) - 1):
            bm.faces.new((grid[j][i], grid[j][i + 1], grid[j + 1][i + 1], grid[j + 1][i]))
    bmesh.ops.solidify(bm, geom=list(bm.faces), thickness=0.012)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    hlm = bpy.data.meshes.new("Headliner")
    bm.to_mesh(hlm); bm.free()
    hl_obj = bpy.data.objects.new("Headliner", hlm)
    hl_obj.data.materials.append(M["headliner"])
    for poly in hl_obj.data.polygons: poly.use_smooth = True
    link_obj(hl_obj, col)

    # 2 roof bow ribs
    for f in (0.33, 0.66):
        by = hl_y0 + f * (hl_y1 - hl_y0)
        pts = [(x, by, hl_z - 0.015 - 0.024 * (x / hl_hw) ** 2) for x in (-hl_hw * 0.9, 0.0, hl_hw * 0.9)]
        add_tube(f"HeadlinerBow_{f:.2f}", col, pts, 0.008, 8, M["headliner"])

    # Twin sun visors
    for side in (-1, 1):
        add_box(f"SunVisor_{side}", col, (side * hl_hw * 0.48, hl_y1 - 0.04, hl_z - 0.055), (hl_hw * 0.68, 0.016, 0.095), M["headliner"], rot_deg=(36, 0, 0), bevel_width=0.006, smooth=True)

    # Center rearview mirror
    add_cylinder("Mirror_Stem", col, (0.0, hl_y1 - 0.01, hl_z - 0.02), (0.0, hl_y1 - 0.025, hl_z - 0.088), 0.005, 0.005, 10, M["chrome"])
    add_box("Mirror_Housing", col, (0.0, hl_y1 - 0.032, hl_z - 0.095), (0.165, 0.020, 0.048), M["bakelite"], bevel_width=0.005, smooth=True)
    add_box("Mirror_Glass", col, (0.0, hl_y1 - 0.043, hl_z - 0.095), (0.152, 0.004, 0.038), M["mirror_glass"])

    # 6. A, B, C Pillar Inner Trim
    for side in (-1, 1):
        add_tube(f"PillarA_{side}", col, [
            (side * (hw - 0.04), car["ws_bot_y"] - 0.05, bz + 0.02),
            (side * (hl_hw - 0.01), car["ws_top_y"] - 0.01, hl_z - 0.02),
        ], 0.022, 8, M["headliner"])
        b_y = car["door_y0"] - 0.015
        add_tube(f"PillarB_{side}", col, [
            (side * (hw - 0.01), b_y, fz + 0.02),
            (side * (hw - 0.02), b_y, bz),
            (side * (hl_hw - 0.01), b_y, hl_z - 0.02),
        ], 0.026, 8, M["headliner"])
        add_tube(f"PillarC_{side}", col, [
            (side * (hw - 0.04), car["rw_bot_y"] + 0.08, bz + 0.02),
            (side * (hl_hw - 0.01), car["rw_top_y"] + 0.02, hl_z - 0.02),
        ], 0.030, 8, M["headliner"])

    # 7. Fixed Rear Side Quarter Interior Panels (for 4-door rear doors & 2-door rear quarters!)
    qy0 = car["rb_y"] + 0.08
    qy1 = car["door_y0"] - 0.02
    if qy1 - qy0 > 0.25:
        qmid = 0.5 * (qy0 + qy1)
        qlen = qy1 - qy0
        for side in (-1, 1):
            ix = side * (hw - 0.012)
            add_box(f"QuarterUpper_{side}", col, (side * hw, qmid, bz - 0.02), (0.040, qlen, 0.055), M["body_paint"], bevel_width=0.005)
            add_box(f"QuarterCard_{side}", col, (ix, qmid, 0.5 * (fz + bz) + 0.02), (0.020, qlen, bz - fz - 0.05), M["door_card"])
            add_box(f"QuarterLower_{side}", col, (ix - side * 0.008, qmid, fz + 0.12), (0.012, qlen - 0.04, 0.16), M["door_lower"])


# ---------------------------------------------------------------------------
# Front Door Interior Card (pivoted cleanly in chassis space!)
# ---------------------------------------------------------------------------
def build_door_interior(col, car, side, M):
    hw = car["hw_in"]
    d_y0 = car["door_y0"] + 0.025
    d_y1 = car["door_y1"] - 0.025
    d_mid = 0.5 * (d_y0 + d_y1)
    d_len = d_y1 - d_y0
    fz = car["floor_z"] + 0.05
    bz = car["belt_z"]
    ix = side * (hw + 0.015)

    # Painted steel upper window sill
    add_box(f"DoorUpperSill_{side}", col, (side * (hw + 0.036), d_mid, bz - 0.015), (0.048, d_len, 0.058), M["body_paint"], bevel_width=0.005)
    # Main vinyl door card
    add_box(f"DoorCard_{side}", col, (ix, d_mid, 0.5 * (fz + bz)), (0.020, d_len, bz - fz - 0.03), M["door_card"], bevel_width=0.004)
    # Lower scuff panel
    add_box(f"DoorScuff_{side}", col, (ix - side * 0.010, d_mid, fz + 0.095), (0.010, d_len - 0.04, 0.16), M["door_lower"])
    # Horizontal stitched embossing ribs
    for rib in range(4):
        rz = fz + 0.22 + rib * 0.068
        if rz < bz - 0.05:
            add_box(f"DoorRib_{side}_{rib}", col, (ix - side * 0.012, d_mid, rz), (0.006, d_len - 0.06, 0.006), M["seat_vinyl"])
    # Padded armrest
    add_box(f"DoorArmrest_{side}", col, (ix - side * 0.040, d_mid - 0.04, bz - 0.16), (0.056, min(0.24, d_len * 0.36), 0.040), M["bakelite"], bevel_width=0.012, smooth=True)
    # Chrome window crank + knob
    cy = d_y1 - 0.18
    add_cylinder(f"CrankBase_{side}", col, (ix - side * 0.008, cy, bz - 0.12), (ix - side * 0.024, cy, bz - 0.12), 0.016, 0.014, 14, M["chrome"])
    add_box(f"CrankArm_{side}", col, (ix - side * 0.026, cy, bz - 0.155), (0.008, 0.014, 0.072), M["chrome"], bevel_width=0.002)
    add_cylinder(f"CrankKnob_{side}", col, (ix - side * 0.028, cy, bz - 0.185), (ix - side * 0.050, cy, bz - 0.185), 0.009, 0.011, 12, M["bakelite"])
    # Latch trigger & lock pin
    add_box(f"Latch_{side}", col, (ix - side * 0.015, d_y1 - 0.10, bz - 0.06), (0.014, 0.060, 0.014), M["bakelite"])
    add_cylinder(f"LockPin_{side}", col, (side * (hw + 0.025), d_y0 + 0.05, bz + 0.015), (side * (hw + 0.025), d_y0 + 0.05, bz + 0.042), 0.005, 0.005, 10, M["chrome"])


# ---------------------------------------------------------------------------
# 7 Car Interior Specs (synced tightly with build_eastern_bloc_sculta.py!)
# ---------------------------------------------------------------------------
CAR_SPECS = [
    {
        "id": "Lada2101", "paint": (0.50, 0.62, 0.34),
        "hw_in": 0.65, "fw_y": 0.72, "rb_y": -1.10, "floor_z": -0.055, "belt_z": 0.54, "headliner_z": 1.03,
        "door_y0": -0.02, "door_y1": 0.72, "ws_bot_y": 0.74, "ws_top_y": 0.45, "rw_bot_y": -1.14, "rw_top_y": -0.87,
        "seat_x": 0.33, "seat_y": 0.12, "rear_seat_y": -0.62,
        "seat_fabric": (0.54, 0.34, 0.19), "seat_vinyl": (0.44, 0.27, 0.14),
        "door_card": (0.48, 0.31, 0.17), "door_lower": (0.28, 0.18, 0.10),
    },
    {
        "id": "PolskiFiat125p", "paint": (0.90, 0.89, 0.85),
        "hw_in": 0.66, "fw_y": 0.74, "rb_y": -1.14, "floor_z": -0.055, "belt_z": 0.54, "headliner_z": 1.03,
        "door_y0": -0.02, "door_y1": 0.74, "ws_bot_y": 0.76, "ws_top_y": 0.46, "rw_bot_y": -1.18, "rw_top_y": -0.90,
        "seat_x": 0.34, "seat_y": 0.12, "rear_seat_y": -0.64,
        "seat_fabric": (0.62, 0.52, 0.38), "seat_vinyl": (0.50, 0.40, 0.28),
        "door_card": (0.56, 0.46, 0.34), "door_lower": (0.34, 0.27, 0.20),
    },
    {
        "id": "Dacia1300", "paint": (0.16, 0.49, 0.54),
        "hw_in": 0.655, "fw_y": 0.70, "rb_y": -1.14, "floor_z": -0.045, "belt_z": 0.52, "headliner_z": 1.02,
        "door_y0": -0.04, "door_y1": 0.70, "ws_bot_y": 0.72, "ws_top_y": 0.36, "rw_bot_y": -1.20, "rw_top_y": -0.78,
        "seat_x": 0.33, "seat_y": 0.10, "rear_seat_y": -0.64,
        "seat_fabric": (0.28, 0.30, 0.33), "seat_vinyl": (0.20, 0.22, 0.24),
        "door_card": (0.25, 0.27, 0.30), "door_lower": (0.14, 0.15, 0.17),
    },
    {
        "id": "Moskvitch412", "paint": (0.74, 0.86, 0.83),
        "hw_in": 0.615, "fw_y": 0.72, "rb_y": -1.06, "floor_z": -0.055, "belt_z": 0.57, "headliner_z": 1.08,
        "door_y0": -0.02, "door_y1": 0.72, "ws_bot_y": 0.72, "ws_top_y": 0.43, "rw_bot_y": -1.10, "rw_top_y": -0.82,
        "seat_x": 0.31, "seat_y": 0.12, "rear_seat_y": -0.60,
        "seat_fabric": (0.48, 0.16, 0.15), "seat_vinyl": (0.38, 0.11, 0.11),
        "door_card": (0.44, 0.15, 0.14), "door_lower": (0.26, 0.09, 0.09),
    },
    {
        "id": "Skoda100", "paint": (0.36, 0.68, 0.56),
        "hw_in": 0.645, "fw_y": 0.72, "rb_y": -1.04, "floor_z": -0.055, "belt_z": 0.50, "headliner_z": 1.00,
        "door_y0": -0.02, "door_y1": 0.72, "ws_bot_y": 0.72, "ws_top_y": 0.42, "rw_bot_y": -1.08, "rw_top_y": -0.80,
        "seat_x": 0.33, "seat_y": 0.12, "rear_seat_y": -0.58,
        "seat_fabric": (0.42, 0.43, 0.38), "seat_vinyl": (0.30, 0.31, 0.27),
        "door_card": (0.38, 0.39, 0.34), "door_lower": (0.22, 0.23, 0.20),
    },
    {
        "id": "ZAZ968", "paint": (0.78, 0.13, 0.12),
        "hw_in": 0.625, "fw_y": 0.61, "rb_y": -0.94, "floor_z": -0.055, "belt_z": 0.49, "headliner_z": 0.95,
        "door_y0": -0.26, "door_y1": 0.62, "ws_bot_y": 0.62, "ws_top_y": 0.34, "rw_bot_y": -0.98, "rw_top_y": -0.72,
        "seat_x": 0.31, "seat_y": 0.04, "rear_seat_y": -0.56,
        "seat_fabric": (0.46, 0.34, 0.22), "seat_vinyl": (0.36, 0.25, 0.16),
        "door_card": (0.42, 0.30, 0.20), "door_lower": (0.24, 0.18, 0.12),
    },
    {
        "id": "PolskiFiat126p", "paint": (0.91, 0.91, 0.89),
        "hw_in": 0.55, "fw_y": 0.57, "rb_y": -1.24, "floor_z": -0.035, "belt_z": 0.46, "headliner_z": 0.97,
        "door_y0": -0.26, "door_y1": 0.58, "ws_bot_y": 0.60, "ws_top_y": 0.34, "rw_bot_y": -1.36, "rw_top_y": -1.16,
        "seat_x": 0.27, "seat_y": -0.04, "rear_seat_y": -0.78,
        "seat_fabric": (0.32, 0.30, 0.28), "seat_vinyl": (0.22, 0.20, 0.19),
        "door_card": (0.26, 0.24, 0.22), "door_lower": (0.14, 0.13, 0.12),
    },
]


def main():
    for car in CAR_SPECS:
        cid = car["id"]
        out_dir = os.path.join(VEH_MODELS_ROOT, cid)
        os.makedirs(out_dir, exist_ok=True)

        clear_scene()
        M = build_materials(car)

        col_cabin = make_collection("InteriorCabin")
        col_dl = make_collection("DoorLeftInterior")
        col_dr = make_collection("DoorRightInterior")

        build_interior_cabin(col_cabin, car, M)
        build_door_interior(col_dl, car, -1, M)
        build_door_interior(col_dr, car, 1, M)

        obj_cabin = join_collection(col_cabin, f"{cid}_InteriorCabin")
        obj_dl = join_collection(col_dl, f"{cid}_DoorLeftInterior")
        obj_dr = join_collection(col_dr, f"{cid}_DoorRightInterior")

        export_fbx(obj_cabin, os.path.join(out_dir, f"{cid}_InteriorCabin.fbx"))
        export_fbx(obj_dl, os.path.join(out_dir, f"{cid}_DoorLeftInterior.fbx"))
        export_fbx(obj_dr, os.path.join(out_dir, f"{cid}_DoorRightInterior.fbx"))

    print(f"[DONE] Exported {len(CAR_SPECS) * 3} bespoke Eastern Bloc interior FBXs!")


if __name__ == "__main__":
    main()
