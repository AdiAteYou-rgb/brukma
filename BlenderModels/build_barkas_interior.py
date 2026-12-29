"""
Detailed Barkas B1000 Forward-Control Cab Interior Builder for Blender 4.1+
Generates Wartburg-grade multi-material interior geometry aligned to barkas_b1000_assembly.sculta,
renders 3 QA PNGs to scratch, saves barkas_b1000_interior.blend, and exports 11 pivot-origined
FBX meshes for Unity.

Authoring Coordinate Convention (Blender Z-up, meters):
  +X = Right (Passenger)    -X = Left (Driver, LHD)
  +Y = Forward (Nose)       -Y = Rear (Flatbed)
  +Z = Up (Roof)            -Z = Down (Floor)

Matches Unity BarkasB1000_Truck local space via (UX=BX, UY=BZ, UZ=BY):
  Cab floor top: BZ = +0.06  Inner width: BX = -0.74..+0.74
  Rear cab wall: BY = +0.41  Front bulkhead: BY = +1.94  Headliner: BZ = +1.38..+1.42
  Doghouse base: X = -0.23..+0.23, Y = 0.88..1.60, Z = 0.06..0.34
  EngineHatch hinge origin: (0, +0.88, +0.32)
  Steering hub: (-0.46, +1.56, +0.78), column tilt = 22 deg
  Gauge binnacle opening: (-0.46, +1.66, +0.78), 0.40 x 0.12 m
  Radio DIN bay: (0.0, +1.72, +0.56)
  Seats: (-0.46, +1.04, +0.06) and (+0.46, +1.04, +0.06)
  Door hinges: L (-0.86, +1.76, +0.44), R (+0.86, +1.76, +0.44)
  NOTE: Barkas DoorLeftInterior & DoorRightInterior are exported in DOOR-HINGE-LOCAL SPACE
        so they mount directly at Vector3.zero under Barkas_DoorLeft / Barkas_DoorRight!
"""

import math
import os
import sys
import bpy
import bmesh
from mathutils import Vector, Matrix, Euler

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
REPO_ROOT = os.path.dirname(SCRIPT_DIR)
BLEND_OUT = os.path.join(REPO_ROOT, "BlenderModels", "barkas_b1000_interior.blend")
FBX_DIR = os.path.join(REPO_ROOT, "Assets", "_Project", "Art", "Models", "Vehicles", "BarkasB1000")
RENDER_DIR = r"C:\Users\User\.gemini\antigravity\brain\d6273a3e-cfce-4634-8306-a561dd31d06e\scratch"

os.makedirs(os.path.dirname(BLEND_OUT), exist_ok=True)
os.makedirs(FBX_DIR, exist_ok=True)
os.makedirs(RENDER_DIR, exist_ok=True)


def clear_scene():
    for obj in list(bpy.data.objects):
        bpy.data.objects.remove(obj, do_unlink=True)
    for mesh in list(bpy.data.meshes):
        bpy.data.meshes.remove(mesh, do_unlink=True)
    for mat in list(bpy.data.materials):
        bpy.data.materials.remove(mat, do_unlink=True)
    for col in list(bpy.data.collections):
        bpy.data.collections.remove(col, do_unlink=True)
    for cam in list(bpy.data.cameras):
        bpy.data.cameras.remove(cam, do_unlink=True)
    for light in list(bpy.data.lights):
        bpy.data.lights.remove(light, do_unlink=True)


def make_collection(name):
    col = bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(col)
    return col


def link_obj(obj, col):
    for c in list(obj.users_collection):
        c.objects.unlink(obj)
    col.objects.link(obj)


def make_mat(name, color, metallic=0.0, roughness=0.5, coat=0.0, noise_bump=0.0, noise_scale=80.0):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (*color, 1.0)
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Roughness"].default_value = roughness
    if "Coat Weight" in bsdf.inputs:
        bsdf.inputs["Coat Weight"].default_value = coat
    if noise_bump > 0.0:
        tex_coord = nt.nodes.new("ShaderNodeTexCoord")
        noise = nt.nodes.new("ShaderNodeTexNoise")
        noise.inputs["Scale"].default_value = noise_scale
        noise.inputs["Detail"].default_value = 6.0
        bump = nt.nodes.new("ShaderNodeBump")
        bump.inputs["Strength"].default_value = noise_bump
        bump.inputs["Distance"].default_value = 0.002
        nt.links.new(tex_coord.outputs["Object"], noise.inputs["Vector"])
        nt.links.new(noise.outputs["Fac"], bump.inputs["Height"])
        nt.links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])
    return mat


def build_materials():
    return {
        "dash_black": make_mat("M_DashBlackVinyl", (0.048, 0.050, 0.054), metallic=0.02, roughness=0.56, noise_bump=0.08, noise_scale=240.0),
        "cab_grey": make_mat("M_BarkasPaint", (0.56, 0.52, 0.49), metallic=0.06, roughness=0.38, coat=0.25),
        "chrome": make_mat("M_TrimChrome", (0.88, 0.90, 0.92), metallic=1.0, roughness=0.12),
        "bakelite": make_mat("M_BakeliteBlack", (0.032, 0.032, 0.036), metallic=0.05, roughness=0.28, coat=0.25),
        "maroon_card": make_mat("M_BarkasMaroon", (0.38, 0.11, 0.10), metallic=0.02, roughness=0.58, noise_bump=0.10, noise_scale=200.0),
        "maroon_dark": make_mat("M_BarkasMaroonDark", (0.24, 0.07, 0.07), metallic=0.02, roughness=0.62, noise_bump=0.08, noise_scale=180.0),
        "seat_terracotta": make_mat("M_BarkasSeat", (0.74, 0.38, 0.22), metallic=0.0, roughness=0.86, noise_bump=0.18, noise_scale=300.0),
        "doghouse_vinyl": make_mat("M_BarkasDoghouse", (0.14, 0.13, 0.12), metallic=0.02, roughness=0.60, noise_bump=0.12, noise_scale=180.0),
        "rubber": make_mat("M_RubberPedal", (0.04, 0.042, 0.045), metallic=0.0, roughness=0.72),
        "headliner": make_mat("M_BarkasHeadliner", (0.74, 0.72, 0.68), metallic=0.0, roughness=0.84, noise_bump=0.06, noise_scale=180.0),
        "mirror_glass": make_mat("M_MirrorGlass", (0.86, 0.90, 0.92), metallic=0.98, roughness=0.02),
        "ivory": make_mat("M_SteeringIvory", (0.85, 0.84, 0.79), metallic=0.04, roughness=0.28, coat=0.30),
        "red_knob": make_mat("M_AccentRed", (0.65, 0.11, 0.09), metallic=0.05, roughness=0.35),
        "ext_grey": make_mat("M_ExtRefBarkas", (0.56, 0.52, 0.49), metallic=0.06, roughness=0.38),
    }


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
        for p in obj.data.polygons:
            p.use_smooth = True
    link_obj(obj, col)
    return obj


def add_cylinder(name, col, p0, p1, r0, r1=None, segs=20, mat=None, smooth=True, cap=True):
    if r1 is None:
        r1 = r0
    v0, v1 = Vector(p0), Vector(p1)
    diff = v1 - v0
    length = diff.length
    if length < 1e-6:
        return None
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=cap, cap_tris=False, segments=segs, radius1=r0, radius2=r1, depth=length)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    obj.location = (v0 + v1) * 0.5
    obj.rotation_euler = Vector((0, 0, 1)).rotation_difference(diff.normalized()).to_euler()
    if mat:
        obj.data.materials.append(mat)
    if smooth:
        for p in obj.data.polygons:
            p.use_smooth = True
    link_obj(obj, col)
    return obj


def add_loft_profile_x(name, col, x_min, x_max, yz_loop, mat, x_segs=1, cap_ends=True, smooth=True):
    bm = bmesh.new()
    rings = [[bm.verts.new((x_min + (x_max - x_min) * (s / x_segs), y, z)) for (y, z) in yz_loop] for s in range(x_segs + 1)]
    n = len(yz_loop)
    for s in range(x_segs):
        ra, rb = rings[s], rings[s + 1]
        for i in range(n):
            ni = (i + 1) % n
            bm.faces.new((ra[i], rb[i], rb[ni], ra[ni]))
    if cap_ends:
        bm.faces.new(list(reversed(rings[0])))
        bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    if mat:
        obj.data.materials.append(mat)
    if smooth:
        for p in obj.data.polygons:
            p.use_smooth = True
    link_obj(obj, col)
    return obj


def add_tube_along_points(name, col, points, radius, segs=16, mat=None, closed=False, cap_ends=True, smooth=True):
    bm = bmesh.new()
    n_pts = len(points)
    pts = [Vector(p) for p in points]
    rings = []
    prev_normal = None
    for idx, p in enumerate(pts):
        if closed:
            t = (pts[(idx + 1) % n_pts] - pts[(idx - 1) % n_pts]).normalized()
        elif idx == 0:
            t = (pts[1] - pts[0]).normalized()
        elif idx == n_pts - 1:
            t = (pts[-1] - pts[-2]).normalized()
        else:
            t = (pts[idx + 1] - pts[idx - 1]).normalized()
        if prev_normal is None:
            ref = Vector((0, 0, 1)) if abs(t.z) < 0.9 else Vector((1, 0, 0))
            n = (ref - t * ref.dot(t)).normalized()
        else:
            n = prev_normal - t * prev_normal.dot(t)
            if n.length < 1e-5:
                ref = Vector((0, 0, 1)) if abs(t.z) < 0.9 else Vector((1, 0, 0))
                n = (ref - t * ref.dot(t)).normalized()
            else:
                n.normalize()
        prev_normal = n
        b = t.cross(n).normalized()
        rings.append([bm.verts.new(p + n * (math.cos(2.0 * math.pi * s / segs) * radius) + b * (math.sin(2.0 * math.pi * s / segs) * radius)) for s in range(segs)])
    seg_count = n_pts if closed else n_pts - 1
    for idx in range(seg_count):
        ra, rb = rings[idx], rings[(idx + 1) % n_pts]
        for s in range(segs):
            ns = (s + 1) % segs
            bm.faces.new((ra[s], rb[s], rb[ns], ra[ns]))
    if not closed and cap_ends:
        bm.faces.new(list(reversed(rings[0])))
        bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    if mat:
        obj.data.materials.append(mat)
    if smooth:
        for p in obj.data.polygons:
            p.use_smooth = True
    link_obj(obj, col)
    return obj


def join_collection_to_single_object(col, name):
    objs = [o for o in col.objects if o.type == 'MESH']
    if not objs:
        return None
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    for o in objs:
        while len(o.modifiers):
            bpy.ops.object.modifier_apply(modifier=o.modifiers[0].name)
    bpy.ops.object.join()
    joined = bpy.context.view_layer.objects.active
    joined.name = name
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    bpy.context.scene.cursor.location = (0.0, 0.0, 0.0)
    bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
    if not joined.data.uv_layers:
        joined.data.uv_layers.new(name="UVMap")
    return joined


# ---------------------------------------------------------------------------
# 1. BARKAS CAB INTERIOR
# ---------------------------------------------------------------------------
def build_interior_cabin(col, M):
    # --- A. Ribbed Rubber Cab Floor Mats, Wheel-Arch Tubs & Firewall Insulation ---
    for side in (-1, 1):
        add_box(f"FloorMat_{side}", col, (side * 0.48, 1.18, 0.068), (0.50, 1.48, 0.016), M["rubber"], bevel_width=0.004)
        for r in range(10):
            add_box(f"FloorRib_{side}_{r}", col, (side * 0.48, 0.64 + r * 0.11, 0.078), (0.42, 0.014, 0.005), M["bakelite"])
        # Inner front wheel-arch vinyl covers beside stepwells
        add_box(f"ArchCover_{side}", col, (side * 0.68, 1.24, 0.22), (0.14, 0.68, 0.30), M["rubber"], bevel_width=0.024, smooth=True)
        add_box(f"SillTread_{side}", col, (side * 0.72, 1.25, 0.088), (0.06, 0.96, 0.018), M["bakelite"], bevel_width=0.004)
    # Front inner bulkhead insulation mat
    add_box("Firewall_Mat", col, (0.0, 1.925, 0.36), (1.46, 0.028, 0.62), M["doghouse_vinyl"])

    # --- B. Quilted Doghouse Side Skirts & Latch Brackets (top open for hinged EngineHatch!) ---
    for side in (-1, 1):
        add_box(f"Doghouse_Skirt_{side}", col, (side * 0.238, 1.24, 0.20), (0.026, 0.72, 0.28), M["doghouse_vinyl"], bevel_width=0.006, smooth=True)
        for ry in (1.02, 1.24, 1.46):
            add_box(f"Doghouse_Clasp_{side}_{ry:.2f}", col, (side * 0.256, ry, 0.31), (0.016, 0.036, 0.068), M["chrome"], bevel_width=0.003)
    add_box("Doghouse_RearSkirt", col, (0.0, 0.875, 0.20), (0.49, 0.026, 0.28), M["doghouse_vinyl"], bevel_width=0.006)
    add_box("Doghouse_FrontSkirt", col, (0.0, 1.605, 0.20), (0.49, 0.026, 0.28), M["doghouse_vinyl"], bevel_width=0.006)

    # --- C. Two-Tone Industrial Barkas B1000 Dashboard ---
    # Upper matte-black padded lip (full width, leaving open recess for binnacle at X=-0.66..-0.26!)
    pad_yz = [
        (1.645, 0.695),
        (1.635, 0.735),
        (1.645, 0.815),
        (1.685, 0.855),
        (1.785, 0.872),
        (1.945, 0.865),
        (1.960, 0.695),
    ]
    add_loft_profile_x("Dash_Pad_Right", col, -0.255, 0.735, pad_yz, M["dash_black"], x_segs=4, smooth=True)
    add_loft_profile_x("Dash_Pad_Left", col, -0.735, -0.665, pad_yz, M["dash_black"], x_segs=2, smooth=True)

    # Sculpted gauge binnacle hood over (-0.46, 1.66, 0.78)
    brow_yz = [
        (1.622, 0.838),
        (1.628, 0.862),
        (1.710, 0.874),
        (1.940, 0.862),
        (1.945, 0.832),
        (1.675, 0.836),
    ]
    add_loft_profile_x("Dash_BinnacleBrow", col, -0.675, -0.245, brow_yz, M["dash_black"], x_segs=3, smooth=True)
    add_box("Binnacle_Top", col, (-0.46, 1.660, 0.840), (0.420, 0.068, 0.018), M["bakelite"], bevel_width=0.004)
    add_box("Binnacle_Bottom", col, (-0.46, 1.654, 0.714), (0.420, 0.060, 0.020), M["bakelite"], bevel_width=0.004)
    add_box("Binnacle_Left", col, (-0.660, 1.660, 0.777), (0.022, 0.068, 0.140), M["bakelite"], bevel_width=0.004)
    add_box("Binnacle_Right", col, (-0.260, 1.660, 0.777), (0.022, 0.068, 0.140), M["bakelite"], bevel_width=0.004)
    add_box("Binnacle_BackWall", col, (-0.46, 1.755, 0.778), (0.415, 0.020, 0.140), M["bakelite"])

    # Painted cab-grey stamped steel lower fascia (open DIN cutout around RadioSlot at (0.0, 1.72, 0.56)!)
    grey_yz = [
        (1.648, 0.695),
        (1.654, 0.525),
        (1.682, 0.495),
        (1.940, 0.495),
        (1.955, 0.695),
    ]
    add_loft_profile_x("Dash_LowerGrey_Left", col, -0.735, -0.105, grey_yz, M["cab_grey"], x_segs=3, smooth=True)
    add_loft_profile_x("Dash_LowerGrey_Right", col, 0.105, 0.735, grey_yz, M["cab_grey"], x_segs=3, smooth=True)
    add_box("Dash_RadioUpper", col, (0.0, 1.78, 0.648), (0.214, 0.26, 0.092), M["cab_grey"], bevel_width=0.003)
    add_box("Dash_RadioFrame", col, (0.0, 1.650, 0.560), (0.212, 0.020, 0.074), M["bakelite"], bevel_width=0.003)
    add_box("Dash_RadioBack", col, (0.0, 1.805, 0.560), (0.210, 0.018, 0.095), M["bakelite"])
    add_box("Dash_ChromeLip", col, (0.0, 1.642, 0.696), (1.46, 0.010, 0.009), M["chrome"], bevel_width=0.002)

    # Defroster slots along dash top
    for side in (-1, 1):
        for i in range(5):
            add_box(f"Defrost_{side}_{i}", col, (side * (0.16 + i * 0.072), 1.84, 0.868), (0.044, 0.028, 0.006), M["bakelite"])

    # Utility switches, fuse box cover, choke & heater levers
    for idx, sx in enumerate((-0.665, -0.605, -0.205, -0.145)):
        add_cylinder(f"SwBezel_{idx}", col, (sx, 1.646, 0.642), (sx, 1.632, 0.642), 0.014, 0.012, 16, M["chrome"])
        add_cylinder(f"SwKnob_{idx}", col, (sx, 1.633, 0.642), (sx, 1.614, 0.642), 0.013, 0.015, 16, M["bakelite"])
    # Heater control box & levers
    add_box("Heater_Panel", col, (0.17, 1.646, 0.618), (0.12, 0.020, 0.078), M["bakelite"], bevel_width=0.003)
    for si, (sx, cm) in enumerate([(0.14, M["red_knob"]), (0.17, M["bakelite"]), (0.20, M["bakelite"])]):
        add_box(f"Heater_Lever_{si}", col, (sx, 1.628, 0.625 - si * 0.010), (0.014, 0.024, 0.016), cm, bevel_width=0.002)
    # Ashtray
    add_box("Dash_Ashtray", col, (-0.18, 1.640, 0.560), (0.088, 0.024, 0.042), M["bakelite"], bevel_width=0.003)
    add_box("Dash_AshtrayPull", col, (-0.18, 1.626, 0.566), (0.048, 0.008, 0.010), M["chrome"])
    # Passenger glovebox door & iconic heavy commercial grab handle!
    add_box("Glovebox_Bezel", col, (0.48, 1.648, 0.615), (0.36, 0.010, 0.112), M["dash_black"], bevel_width=0.002)
    add_box("Glovebox_Door", col, (0.48, 1.644, 0.615), (0.348, 0.012, 0.100), M["cab_grey"], bevel_width=0.003)
    add_cylinder("Glovebox_Latch", col, (0.34, 1.638, 0.620), (0.34, 1.630, 0.620), 0.011, 0.009, 14, M["chrome"])
    add_tube_along_points("Passenger_GrabBar", col, [(0.34, 1.644, 0.755), (0.34, 1.590, 0.755), (0.60, 1.590, 0.755), (0.60, 1.644, 0.755)], 0.011, 14, M["bakelite"])

    # Side vent nozzles
    for side in (-1, 1):
        add_box(f"SideVent_{side}", col, (side * 0.688, 1.648, 0.775), (0.068, 0.024, 0.048), M["bakelite"], bevel_width=0.003)

    # --- D. Steering Column, Shaft, Ignition & Stalk ---
    tilt_rad = math.radians(22.0)
    axis_fwd = Vector((0.0, math.cos(tilt_rad), -math.sin(tilt_rad)))
    sc = Vector((-0.46, 1.56, 0.78))
    add_cylinder("Col_Shroud", col, sc + axis_fwd * 0.032, sc + axis_fwd * 0.18, 0.044, 0.048, 22, M["bakelite"])
    add_cylinder("Col_Tube", col, sc + axis_fwd * 0.18, sc + axis_fwd * 0.56, 0.024, 0.026, 18, M["dash_black"])
    add_box("Col_Bracket", col, (-0.46, 1.655, 0.665), (0.072, 0.065, 0.060), M["bakelite"], bevel_width=0.003)
    add_cylinder("Ignition_Cyl", col, (-0.422, 1.652, 0.720), (-0.398, 1.645, 0.712), 0.016, 0.015, 16, M["chrome"])
    add_cylinder("TurnStalk", col, (-0.502, 1.615, 0.752), (-0.635, 1.608, 0.784), 0.005, 0.0045, 12, M["chrome"])
    add_cylinder("TurnStalk_Tip", col, (-0.628, 1.608, 0.782), (-0.662, 1.606, 0.790), 0.010, 0.008, 12, M["bakelite"])

    # --- E. Cab Headliner, Roof Bows, Sun Visors, Rearview Mirror & Rear Bulkhead Liner ---
    add_box("Headliner_Main", col, (0.0, 1.14, 1.402), (1.42, 1.38, 0.016), M["headliner"], bevel_width=0.004)
    for by in (0.68, 1.04, 1.40, 1.72):
        add_box(f"RoofBow_{by:.2f}", col, (0.0, by, 1.390), (1.38, 0.032, 0.018), M["cab_grey"], bevel_width=0.004)
    for side in (-1, 1):
        add_box(f"SunVisor_{side}", col, (side * 0.34, 1.74, 1.330), (0.44, 0.020, 0.128), M["headliner"], rot_deg=(30, 0, 0), bevel_width=0.007, smooth=True)
        add_cylinder(f"VisorRod_{side}", col, (side * 0.58, 1.76, 1.375), (side * 0.51, 1.76, 1.375), 0.006, 0.006, 10, M["chrome"])
        # Inner A & B pillar trims
        add_tube_along_points(f"Pillar_A_{side}", col, [(side * 0.71, 1.94, 0.72), (side * 0.695, 1.86, 1.05), (side * 0.675, 1.76, 1.38)], 0.026, 10, M["cab_grey"])
        add_tube_along_points(f"Pillar_B_{side}", col, [(side * 0.715, 0.44, 0.08), (side * 0.71, 0.44, 0.72), (side * 0.685, 0.44, 1.38)], 0.032, 10, M["cab_grey"])
        # Coat hook on rear cab pillar
        add_cylinder(f"CoatHook_{side}", col, (side * 0.68, 0.46, 1.18), (side * 0.64, 0.48, 1.18), 0.007, 0.009, 10, M["bakelite"])

    # Center rearview mirror + dome lamp
    add_box("Rearview_Base", col, (0.0, 1.78, 1.375), (0.048, 0.034, 0.020), M["bakelite"], bevel_width=0.003)
    add_cylinder("Rearview_Stem", col, (0.0, 1.775, 1.365), (0.0, 1.755, 1.295), 0.006, 0.0055, 12, M["bakelite"])
    add_box("Rearview_Housing", col, (0.0, 1.745, 1.286), (0.220, 0.024, 0.062), M["bakelite"], bevel_width=0.007, smooth=True)
    add_box("Rearview_Glass", col, (0.0, 1.732, 1.286), (0.205, 0.004, 0.050), M["mirror_glass"])
    add_box("Cab_DomeLamp", col, (0.0, 1.04, 1.382), (0.115, 0.068, 0.024), M["ivory"], bevel_width=0.006, smooth=True)

    # Rear cab bulkhead maroon vinyl lower trim liner (keeps rear windows at Z=0.88..1.24 completely clear!)
    add_box("RearWall_LowerLiner", col, (0.0, 0.422, 0.46), (1.44, 0.024, 0.78), M["maroon_card"], bevel_width=0.004)
    for rib in range(6):
        add_box(f"RearWall_Rib_{rib}", col, (0.0, 0.436, 0.18 + rib * 0.11), (1.38, 0.008, 0.008), M["maroon_dark"])
    add_box("RearWall_UpperHeader", col, (0.0, 0.422, 1.32), (1.42, 0.024, 0.14), M["cab_grey"], bevel_width=0.004)


# ---------------------------------------------------------------------------
# 2. HINGED QUILTED ENGINE DOGHOUSE HATCH (Origin at rear hinge (0,0,0)!)
# ---------------------------------------------------------------------------
def build_engine_hatch(col, M):
    # Matches previous BarkasB1000_EngineHatch.obj bounds: X=-0.23..0.23, Y=0.0..0.68, Z=0.0..0.18
    add_box("Hatch_Base", col, (0.0, 0.34, 0.082), (0.46, 0.68, 0.164), M["doghouse_vinyl"], bevel_width=0.022, smooth=True)
    # Quilted acoustic padding ribs across top face
    for r in range(6):
        add_box(f"Hatch_QuiltRib_{r}", col, (0.0, 0.10 + r * 0.092, 0.168), (0.41, 0.068, 0.020), M["doghouse_vinyl"], bevel_width=0.008, smooth=True)
    # Recessed center utility tray lip + chrome grab handle
    add_box("Hatch_TrayLip", col, (0.0, 0.48, 0.178), (0.28, 0.18, 0.014), M["bakelite"], bevel_width=0.004)
    add_tube_along_points("Hatch_PullHandle", col, [(-0.075, 0.65, 0.168), (-0.075, 0.678, 0.168), (0.075, 0.678, 0.168), (0.075, 0.65, 0.168)], 0.008, 12, M["chrome"])
    for side in (-1, 1):
        add_box(f"Hatch_LatchTab_{side}", col, (side * 0.242, 0.34, 0.045), (0.018, 0.042, 0.056), M["chrome"], bevel_width=0.003)


# ---------------------------------------------------------------------------
# 3. DOOR INTERIOR CARDS (DOOR-HINGE-LOCAL SPACE! Origin = (0,0,0)!)
#    World hinge: L (-0.86, 1.76, 0.44), R (+0.86, 1.76, 0.44)
#    Door spans Y_local = -1.03..0.0, lower panel Z_local = -0.34..+0.24
# ---------------------------------------------------------------------------
def build_door_interior_local(col, side, M):
    # side = -1 for Left door (interior faces +X), +1 for Right door (interior faces -X)
    inward = -side  # +1 for Left, -1 for Right
    ix = inward * 0.056
    # Painted cab-grey upper beltline sill rail
    add_box(f"BkDoor_UpperSill_{side}", col, (inward * 0.042, -0.52, 0.255), (0.046, 0.96, 0.056), M["cab_grey"], bevel_width=0.006, smooth=True)
    # Maroon embossed vinyl door panel (sits high enough to clear wheel arch stepwell)
    add_box(f"BkDoor_Card_{side}", col, (ix, -0.52, 0.02), (0.022, 0.94, 0.42), M["maroon_card"], bevel_width=0.005)
    for rib in range(5):
        add_box(f"BkDoor_Rib_{side}_{rib}", col, (ix + inward * 0.012, -0.52, -0.14 + rib * 0.072), (0.006, 0.88, 0.007), M["maroon_dark"])
    # Document pocket on rear lower half
    add_box(f"BkDoor_Pocket_{side}", col, (ix + inward * 0.028, -0.68, -0.07), (0.036, 0.40, 0.14), M["maroon_dark"], bevel_width=0.008, smooth=True)
    # Commercial black padded armrest & pull grab handle
    add_box(f"BkDoor_Armrest_{side}", col, (ix + inward * 0.048, -0.46, 0.14), (0.062, 0.28, 0.042), M["bakelite"], bevel_width=0.014, smooth=True)
    # Interior chrome door latch lever & lock knob
    add_box(f"BkDoor_Latch_{side}", col, (ix + inward * 0.018, -0.22, 0.23), (0.016, 0.072, 0.016), M["chrome"], bevel_width=0.002)
    add_cylinder(f"BkDoor_LockPin_{side}", col, (inward * 0.048, -0.92, 0.275), (inward * 0.048, -0.92, 0.308), 0.006, 0.005, 10, M["chrome"])


# ---------------------------------------------------------------------------
# 4. BARKAS COMMERCIAL TRUCK STEERING WHEEL (Origin (0,0,0), Rim in Blender XZ plane!)
# ---------------------------------------------------------------------------
def build_steering_wheel(col, M):
    R = 0.205
    segs = 48
    rim_pts = [(R * math.cos(2.0 * math.pi * i / segs), -0.032, R * math.sin(2.0 * math.pi * i / segs)) for i in range(segs)]
    add_tube_along_points("SW_Rim", col, rim_pts, 0.018, 16, M["bakelite"], closed=True)
    add_cylinder("SW_Hub", col, (0, 0.032, 0), (0, -0.022, 0), 0.052, 0.046, 24, M["bakelite"])
    add_cylinder("SW_HornCap", col, (0, -0.020, 0), (0, -0.038, 0), 0.034, 0.030, 22, M["chrome"])
    add_box("SW_SpokeBar", col, (0, -0.024, 0.0), (0.392, 0.020, 0.038), M["bakelite"], bevel_width=0.006, smooth=True)
    for side in (-1, 1):
        add_box(f"SW_SpokeTrim_{side}", col, (side * 0.115, -0.035, 0.0), (0.125, 0.005, 0.010), M["chrome"])


# ---------------------------------------------------------------------------
# 5. BARKAS SCULPTED TERRACOTTA TRUCK SEAT (Origin at base (0,0,0)!)
# ---------------------------------------------------------------------------
def build_driver_seat(col, M):
    # Tubular commercial steel pedestal & slide runners
    for side in (-1, 1):
        add_box(f"Seat_Runner_{side}", col, (side * 0.17, 0.0, 0.016), (0.030, 0.44, 0.028), M["bakelite"], bevel_width=0.003)
        add_cylinder(f"Seat_PedF_{side}", col, (side * 0.17, 0.16, 0.026), (side * 0.17, 0.16, 0.24), 0.014, 0.014, 12, M["bakelite"])
        add_cylinder(f"Seat_PedR_{side}", col, (side * 0.17, -0.15, 0.026), (side * 0.17, -0.15, 0.23), 0.014, 0.014, 12, M["bakelite"])
        add_cylinder(f"Seat_CrossBrace_{side}", col, (side * 0.17, 0.16, 0.12), (side * 0.17, -0.15, 0.12), 0.010, 0.010, 10, M["bakelite"])
        add_box(f"Seat_ReclineArm_{side}", col, (side * 0.252, -0.19, 0.38), (0.012, 0.044, 0.20), M["chrome"], rot_deg=(-12, 0, 0), bevel_width=0.004)
        add_cylinder(f"Seat_ReclineBolt_{side}", col, (side * 0.244, -0.17, 0.29), (side * 0.268, -0.17, 0.29), 0.020, 0.018, 16, M["chrome"])

    # Lower cushion vinyl tub + 5 plump ribbed terracotta pleats
    add_box("Seat_CushionTub", col, (0.0, 0.02, 0.265), (0.48, 0.46, 0.105), M["maroon_dark"], bevel_width=0.024, smooth=True)
    for p in range(5):
        add_box(f"Seat_CushPleat_{p}", col, (0.0, 0.18 - p * 0.080, 0.332 - p * 0.005), (0.44, 0.076, 0.062), M["seat_terracotta"], bevel_width=0.020, smooth=True)

    # Reclined backrest shell + 6 terracotta pleats + top bolster + compact headrest
    add_box("Seat_BackShell", col, (0.0, -0.21, 0.59), (0.47, 0.090, 0.52), M["maroon_dark"], rot_deg=(-12, 0, 0), bevel_width=0.024, smooth=True)
    for p in range(6):
        t = p / 5.0
        add_box(f"Seat_BackPleat_{p}", col, (0.0, -0.148 - t * 0.094, 0.385 + t * 0.415), (0.43, 0.082, 0.072), M["seat_terracotta"], rot_deg=(-12, 0, 0), bevel_width=0.020, smooth=True)
    add_cylinder("Seat_TopRoll", col, (-0.215, -0.255, 0.825), (0.215, -0.255, 0.825), 0.048, 0.048, 20, M["seat_terracotta"])
    for side in (-1, 1):
        add_cylinder(f"Seat_HRPost_{side}", col, (side * 0.075, -0.255, 0.850), (side * 0.075, -0.270, 0.925), 0.007, 0.007, 12, M["chrome"])
    add_box("Seat_Headrest", col, (0.0, -0.272, 0.958), (0.238, 0.078, 0.112), M["seat_terracotta"], rot_deg=(-10, 0, 0), bevel_width=0.016, bevel_segs=2, smooth=True)


# ---------------------------------------------------------------------------
# 6. 5 PIVOT-ORIGINED ANIMATED CONTROLS (Exact mechanical pivot at (0,0,0)!)
# ---------------------------------------------------------------------------
def build_top_hung_pedal(col, name, arm_drop_z, arm_back_y, pad_w, pad_h, M):
    pts = [(0.0, 0.0, 0.0), (0.0, arm_back_y * 0.36, arm_drop_z * 0.34), (0.0, arm_back_y * 0.78, arm_drop_z * 0.76), (0.0, arm_back_y, arm_drop_z)]
    add_tube_along_points(f"{name}_Arm", col, pts, 0.009, 12, M["bakelite"])
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=20, radius1=0.5, radius2=0.5, depth=1.0)
    bmesh.ops.scale(bm, vec=(pad_w, pad_h, 0.016), verts=bm.verts)
    bmesh.ops.bevel(bm, geom=list(bm.edges), offset=0.003, segments=2, affect='EDGES', clamp_overlap=True)
    pm = bpy.data.meshes.new(f"{name}_Pad")
    bm.to_mesh(pm); bm.free()
    pad = bpy.data.objects.new(f"{name}_Pad", pm)
    pad.location = (0.0, arm_back_y - 0.010, arm_drop_z)
    pad.rotation_euler = Euler((math.radians(68), 0.0, 0.0), 'XYZ')
    pad.data.materials.append(M["rubber"])
    for p in pad.data.polygons: p.use_smooth = True
    link_obj(pad, col)
    for r in range(4):
        add_box(f"{name}_Rib_{r}", col, (0.0, arm_back_y - 0.018 + (r - 1.5) * 0.004, arm_drop_z - pad_h * 0.28 + r * pad_h * 0.19), (pad_w * 0.76, 0.005, 0.005), M["bakelite"], rot_deg=(-22, 0, 0))


def build_gas_pedal(col, M):
    add_box("Gas_HingeBase", col, (0.0, 0.0, 0.010), (0.048, 0.038, 0.018), M["bakelite"], bevel_width=0.003)
    add_box("Gas_OrganBlade", col, (0.0, 0.068, 0.118), (0.046, 0.018, 0.248), M["rubber"], rot_deg=(-30, 0, 0), bevel_width=0.006, smooth=True)
    for r in range(8):
        t = (r + 1) / 9.0
        add_box(f"Gas_Rib_{r}", col, (0.0, 0.136 * t - 0.009, 0.236 * t + 0.005), (0.038, 0.006, 0.006), M["bakelite"], rot_deg=(-30, 0, 0))


def build_floor_gear_shifter(col, M):
    """Tall commercial Barkas floor gearshift stick; pivot at floor ball-joint (0,0,0)."""
    # Pleated rubber boot at base
    add_box("Shifter_BootBase", col, (0.0, 0.0, 0.025), (0.095, 0.095, 0.050), M["rubber"], bevel_width=0.014, smooth=True)
    add_cylinder("Shifter_BootCone", col, (0.0, 0.0, 0.04), (0.0, -0.02, 0.135), 0.044, 0.016, 16, M["rubber"])
    # Tall gently-curved steel rod rising toward driver
    pts = [
        (0.0, 0.0, 0.0),
        (0.0, -0.035, 0.20),
        (-0.025, -0.085, 0.42),
        (-0.048, -0.135, 0.60),
    ]
    add_tube_along_points("Shifter_Rod", col, pts, 0.0085, 14, M["chrome"])
    # Classic round Bakelite ball knob
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=20, v_segments=12, radius=0.028)
    km = bpy.data.meshes.new("Shifter_Knob")
    bm.to_mesh(km); bm.free()
    knob = bpy.data.objects.new("Shifter_Knob", km)
    knob.location = (-0.048, -0.135, 0.618)
    knob.data.materials.append(M["bakelite"])
    for p in knob.data.polygons: p.use_smooth = True
    link_obj(knob, col)


def build_handbrake_lever(col, M):
    add_box("HB_Boot", col, (0.0, 0.02, 0.022), (0.062, 0.115, 0.048), M["rubber"], bevel_width=0.012, smooth=True)
    add_cylinder("HB_Arm", col, (0.0, 0.0, 0.0), (0.0, 0.30, 0.24), 0.011, 0.011, 14, M["bakelite"])
    add_cylinder("HB_Grip", col, (0.0, 0.26, 0.208), (0.0, 0.365, 0.292), 0.019, 0.017, 16, M["rubber"])
    add_cylinder("HB_Button", col, (0.0, 0.362, 0.290), (0.0, 0.382, 0.306), 0.008, 0.007, 12, M["chrome"])


# ---------------------------------------------------------------------------
# 7. QA Preview Environment (EXCLUDED from FBX export!)
# ---------------------------------------------------------------------------
def build_preview_env(col, M):
    add_box("Prev_Floor", col, (0.0, 1.0, -0.35), (12.0, 12.0, 0.04), M["headliner"])
    add_box("Prev_RoofCap", col, (0.0, 1.14, 1.44), (1.46, 1.44, 0.03), M["ext_grey"])
    for side in (-1, 1):
        add_box(f"Prev_DoorSkin_{side}", col, (side * 0.84, 1.24, 0.38), (0.02, 1.02, 0.68), M["ext_grey"])

    def add_area(name, loc, target, energy, size, color=(1.0, 0.98, 0.94)):
        ld = bpy.data.lights.new(name, 'AREA')
        ld.energy = energy
        ld.size = size
        ld.color = color
        lo = bpy.data.objects.new(name, ld)
        lo.location = loc
        lo.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
        link_obj(lo, col)

    add_area("Key_Windshield", (0.2, 3.2, 1.8), (-0.1, 1.2, 0.7), 180.0, 2.4, (1.0, 0.97, 0.92))
    add_area("Fill_LeftDoor", (-2.2, 1.1, 1.4), (0.0, 1.2, 0.75), 130.0, 2.2, (0.94, 0.97, 1.0))
    add_area("Fill_RightDoor", (2.2, 1.2, 1.3), (-0.2, 1.3, 0.65), 75.0, 1.9, (1.0, 0.96, 0.88))
    add_area("Footwell_Fill", (-0.28, 1.25, 0.42), (-0.46, 1.76, 0.18), 10.0, 0.50, (1.0, 0.95, 0.88))


def setup_render_engine():
    scene = bpy.context.scene
    scene.render.engine = 'CYCLES'
    scene.cycles.device = 'CPU'
    scene.cycles.samples = 24
    scene.cycles.use_denoising = False
    scene.render.resolution_x = 1280
    scene.render.resolution_y = 720
    scene.render.image_settings.file_format = 'PNG'
    if not scene.world:
        scene.world = bpy.data.worlds.new("World")
    scene.world.use_nodes = True
    bg = scene.world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.78, 0.82, 0.86, 1.0)
        bg.inputs["Strength"].default_value = 0.65


def render_view(name, cam_loc, target, lens_mm=20.0):
    scene = bpy.context.scene
    cd = bpy.data.cameras.new(name)
    cd.lens = lens_mm
    cd.clip_start = 0.04
    co = bpy.data.objects.new(name, cd)
    co.location = cam_loc
    co.rotation_euler = (Vector(target) - Vector(cam_loc)).to_track_quat('-Z', 'Y').to_euler()
    scene.collection.objects.link(co)
    scene.camera = co
    out_path = os.path.join(RENDER_DIR, name)
    scene.render.filepath = out_path
    bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(co, do_unlink=True)
    bpy.data.cameras.remove(cd, do_unlink=True)
    print(f"[Render] Saved {out_path}")


def export_object_fbx(obj, filename):
    bpy.ops.object.select_all(action='DESELECT')
    dup = obj.copy()
    dup.data = obj.data.copy()
    bpy.context.scene.collection.objects.link(dup)

    rot180 = Matrix.Rotation(math.pi, 4, 'Z')
    dup.data.transform(rot180 @ dup.matrix_world)
    dup.matrix_world = Matrix.Identity(4)

    xs = [v.co.x for v in dup.data.vertices]
    ys = [v.co.y for v in dup.data.vertices]
    zs = [v.co.z for v in dup.data.vertices]
    print(f"[FBX] {filename:36s} Unity X:[{-max(xs):6.3f},{-min(xs):6.3f}] Y:[{min(zs):6.3f},{max(zs):6.3f}] Z:[{-max(ys):6.3f},{-min(ys):6.3f}]")

    dup.select_set(True)
    bpy.context.view_layer.objects.active = dup
    out_path = os.path.join(FBX_DIR, filename)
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


def main():
    clear_scene()
    M = build_materials()

    col_cabin = make_collection("InteriorCabin")
    col_hatch = make_collection("EngineHatch")
    col_door_l = make_collection("DoorLeftInterior")
    col_door_r = make_collection("DoorRightInterior")
    col_wheel = make_collection("SteeringWheel")
    col_seat_d = make_collection("DriverSeat")
    col_seat_p = make_collection("PassengerSeatPreview")
    col_clutch = make_collection("PedalClutch")
    col_brake = make_collection("PedalBrake")
    col_gas = make_collection("PedalGas")
    col_shifter = make_collection("GearShifter")
    col_hb = make_collection("HandbrakeLever")
    col_preview = make_collection("PreviewOnly")

    build_interior_cabin(col_cabin, M)
    build_engine_hatch(col_hatch, M)
    build_door_interior_local(col_door_l, -1, M)
    build_door_interior_local(col_door_r, 1, M)
    build_steering_wheel(col_wheel, M)
    build_driver_seat(col_seat_d, M)
    build_driver_seat(col_seat_p, M)
    build_top_hung_pedal(col_clutch, "Clutch", -0.24, -0.10, 0.072, 0.052, M)
    build_top_hung_pedal(col_brake, "Brake", -0.24, -0.10, 0.076, 0.054, M)
    build_gas_pedal(col_gas, M)
    build_floor_gear_shifter(col_shifter, M)
    build_handbrake_lever(col_hb, M)
    build_preview_env(col_preview, M)

    obj_cabin = join_collection_to_single_object(col_cabin, "BarkasB1000_InteriorCabin")
    obj_hatch = join_collection_to_single_object(col_hatch, "BarkasB1000_EngineHatch")
    obj_door_l = join_collection_to_single_object(col_door_l, "BarkasB1000_DoorLeftInterior")
    obj_door_r = join_collection_to_single_object(col_door_r, "BarkasB1000_DoorRightInterior")
    obj_wheel = join_collection_to_single_object(col_wheel, "BarkasB1000_SteeringWheel")
    obj_seat_d = join_collection_to_single_object(col_seat_d, "BarkasB1000_DriverSeat")
    obj_seat_p = join_collection_to_single_object(col_seat_p, "PassengerSeatPreview")
    obj_clutch = join_collection_to_single_object(col_clutch, "BarkasB1000_PedalClutch")
    obj_brake = join_collection_to_single_object(col_brake, "BarkasB1000_PedalBrake")
    obj_gas = join_collection_to_single_object(col_gas, "BarkasB1000_PedalGas")
    obj_shifter = join_collection_to_single_object(col_shifter, "BarkasB1000_GearShifter")
    obj_hb = join_collection_to_single_object(col_hb, "BarkasB1000_HandbrakeLever")

    # Mount at world coordinates for QA preview renders!
    obj_hatch.location = (0.0, 0.88, 0.32)
    obj_door_l.location = (-0.86, 1.76, 0.44)
    obj_door_r.location = (0.86, 1.76, 0.44)
    obj_wheel.location = (-0.46, 1.56, 0.78)
    obj_wheel.rotation_euler = Euler((math.radians(-22.0), 0.0, 0.0), 'XYZ')
    obj_seat_d.location = (-0.46, 1.04, 0.06)
    obj_seat_p.location = (0.46, 1.04, 0.06)
    obj_clutch.location = (-0.58, 1.84, 0.42)
    obj_brake.location = (-0.45, 1.84, 0.42)
    obj_gas.location = (-0.31, 1.66, 0.06)
    obj_shifter.location = (0.06, 1.64, 0.06)
    obj_hb.location = (-0.20, 1.28, 0.08)

    bpy.ops.wm.save_as_mainfile(filepath=BLEND_OUT)
    print(f"[Blend] Saved {BLEND_OUT}")

    if "--skip-renders" not in sys.argv:
        setup_render_engine()
        render_view("barkas_int_overview.png", (-0.64, 0.56, 1.18), (-0.04, 1.58, 0.62), lens_mm=18.0)
        render_view("barkas_int_driver_pov.png", (-0.46, 1.00, 1.08), (-0.32, 1.78, 0.72), lens_mm=19.0)
        render_view("barkas_int_pedals.png", (-0.26, 1.16, 0.56), (-0.44, 1.78, 0.24), lens_mm=20.0)

    if "--skip-export" not in sys.argv:
        # Reset pivoted objects to origin (0,0,0) before FBX export!
        for o in (obj_hatch, obj_door_l, obj_door_r, obj_wheel, obj_seat_d, obj_clutch, obj_brake, obj_gas, obj_shifter, obj_hb):
            o.location = (0.0, 0.0, 0.0)
            o.rotation_euler = (0.0, 0.0, 0.0)

        export_object_fbx(obj_cabin, "BarkasB1000_InteriorCabin.fbx")
        export_object_fbx(obj_hatch, "BarkasB1000_EngineHatch.fbx")
        export_object_fbx(obj_door_l, "BarkasB1000_DoorLeftInterior.fbx")
        export_object_fbx(obj_door_r, "BarkasB1000_DoorRightInterior.fbx")
        export_object_fbx(obj_wheel, "BarkasB1000_SteeringWheel.fbx")
        export_object_fbx(obj_seat_d, "BarkasB1000_DriverSeat.fbx")
        export_object_fbx(obj_clutch, "BarkasB1000_PedalClutch.fbx")
        export_object_fbx(obj_brake, "BarkasB1000_PedalBrake.fbx")
        export_object_fbx(obj_gas, "BarkasB1000_PedalGas.fbx")
        export_object_fbx(obj_shifter, "BarkasB1000_GearShifter.fbx")
        export_object_fbx(obj_hb, "BarkasB1000_HandbrakeLever.fbx")
        print("[Done] Exported all 11 Barkas B1000 interior FBX meshes.")


if __name__ == "__main__":
    main()
