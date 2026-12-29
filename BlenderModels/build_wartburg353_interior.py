"""
Museum-Exact 1972 Wartburg 353 Interior Builder for Blender 5.3+
Generates high-craft multi-material interior geometry aligned to the existing
Wartburg353_ChassisShell.obj exterior envelope, renders 3 QA PNGs to scratch,
saves wartburg353_interior.blend, and exports 10 pivot-origined FBX meshes for Unity.

Authoring Coordinate Convention (Blender Z-up, meters):
  +X = Right (Passenger)    -X = Left (Driver, LHD)
  +Y = Forward (Hood)       -Y = Rear (Trunk)
  +Z = Up (Roof)            -Z = Down (Floor)

Matches Unity Wartburg353_1972 local space via (BX=UX, BY=UZ, BZ=UY):
  Floor top: BZ = -0.05   Cabin inner width: BX = -0.66..+0.66
  Firewall:  BY = +0.72   Rear bulkhead:     BY = -1.14
  Headliner: BZ = +1.05..+1.07
  Steering center: (-0.36, 0.285, 0.620), column tilt = 22 deg
  Gauge binnacle opening: center (-0.36, 0.485, 0.625), 0.42 x 0.12 m
  Driver seat base origin: (-0.36, -0.08, -0.04)
  Door hinges: L (-0.78, 0.70, 0.30), R (+0.78, 0.70, 0.30)
"""

import math
import os
import sys
import bpy
import bmesh
from mathutils import Vector, Matrix, Euler

REPO_ROOT = r"C:\Users\mm\My project (3)\brukma"
BLEND_OUT = os.path.join(REPO_ROOT, "BlenderModels", "wartburg353_interior.blend")
FBX_DIR = os.path.join(REPO_ROOT, "Assets", "_Project", "Art", "Models", "Vehicles", "Wartburg353")
RENDER_DIR = r"C:\Users\mm\.gemini\antigravity\brain\391cc6a4-cc33-43cb-b360-f014072c05cb\scratch"
OBJ_SHELL_REF = os.path.join(FBX_DIR, "Wartburg353_ChassisShell.obj")

os.makedirs(os.path.dirname(BLEND_OUT), exist_ok=True)
os.makedirs(FBX_DIR, exist_ok=True)
os.makedirs(RENDER_DIR, exist_ok=True)


# ---------------------------------------------------------------------------
# Scene Cleanup & Collections
# ---------------------------------------------------------------------------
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


# ---------------------------------------------------------------------------
# Materials (cleanly named slots for URP remapping in Unity)
# ---------------------------------------------------------------------------
def make_mat(name, color, metallic=0.0, roughness=0.5, coat=0.0, noise_bump=0.0, noise_scale=80.0, transmission=0.0):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (*color, 1.0)
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Roughness"].default_value = roughness
    if "Coat Weight" in bsdf.inputs:
        bsdf.inputs["Coat Weight"].default_value = coat
    if "Transmission Weight" in bsdf.inputs and transmission > 0.0:
        bsdf.inputs["Transmission Weight"].default_value = transmission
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
        "dash_black": make_mat("M_DashBlackVinyl", (0.045, 0.047, 0.050), metallic=0.02, roughness=0.58, noise_bump=0.08, noise_scale=240.0),
        "dash_cream": make_mat("M_DashLowerCream", (0.86, 0.85, 0.79), metallic=0.08, roughness=0.28, coat=0.4),
        "paint_cream": make_mat("M_DoorUpperCream", (0.88, 0.87, 0.82), metallic=0.08, roughness=0.26, coat=0.45),
        "chrome": make_mat("M_TrimChrome", (0.88, 0.90, 0.92), metallic=1.0, roughness=0.10),
        "bakelite": make_mat("M_BakeliteBlack", (0.03, 0.03, 0.033), metallic=0.05, roughness=0.26, coat=0.3),
        "parcel_black": make_mat("M_ParcelTrayBlack", (0.055, 0.055, 0.058), metallic=0.03, roughness=0.68),
        "ivory": make_mat("M_SteeringIvory", (0.87, 0.86, 0.81), metallic=0.04, roughness=0.26, coat=0.35),
        "seat_fabric": make_mat("M_SeatFabricBeige", (0.58, 0.49, 0.36), metallic=0.0, roughness=0.88, noise_bump=0.18, noise_scale=320.0),
        "seat_vinyl": make_mat("M_SeatVinylTan", (0.64, 0.52, 0.40), metallic=0.02, roughness=0.52, noise_bump=0.06, noise_scale=180.0),
        "door_card": make_mat("M_DoorCardTan", (0.63, 0.51, 0.39), metallic=0.02, roughness=0.56, noise_bump=0.09, noise_scale=200.0),
        "carpet": make_mat("M_CarpetTan", (0.44, 0.37, 0.28), metallic=0.0, roughness=0.94, noise_bump=0.22, noise_scale=350.0),
        "rubber": make_mat("M_RubberPedal", (0.04, 0.042, 0.045), metallic=0.0, roughness=0.72),
        "headliner": make_mat("M_HeadlinerCream", (0.80, 0.78, 0.72), metallic=0.0, roughness=0.84, noise_bump=0.05, noise_scale=180.0),
        "mirror_glass": make_mat("M_MirrorGlass", (0.86, 0.90, 0.92), metallic=0.98, roughness=0.02),
        "radio_face": make_mat("M_RadioFace", (0.14, 0.14, 0.15), metallic=0.35, roughness=0.38),
        "radio_scale": make_mat("M_RadioDialScale", (0.82, 0.76, 0.56), metallic=0.05, roughness=0.30),
        "red_knob": make_mat("M_AccentRed", (0.65, 0.11, 0.09), metallic=0.05, roughness=0.35),
        "ext_yellow": make_mat("M_ExtRefYellow", (0.83, 0.72, 0.26), metallic=0.08, roughness=0.24, coat=0.5),
    }


# ---------------------------------------------------------------------------
# Geometry Helpers
# ---------------------------------------------------------------------------
def add_box(name, col, center, size, mat, rot_deg=(0, 0, 0), bevel_width=0.0, bevel_segs=2, smooth=False):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=size, verts=bm.verts)
    if bevel_width > 0.0:
        bmesh.ops.bevel(
            bm,
            geom=list(bm.edges),
            offset=bevel_width,
            segments=bevel_segs,
            affect='EDGES',
            clamp_overlap=True,
        )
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
    v0 = Vector(p0)
    v1 = Vector(p1)
    diff = v1 - v0
    length = diff.length
    if length < 1e-6:
        return None
    bm = bmesh.new()
    bmesh.ops.create_cone(
        bm,
        cap_ends=cap,
        cap_tris=False,
        segments=segs,
        radius1=r0,
        radius2=r1,
        depth=length,
    )
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    obj.location = (v0 + v1) * 0.5
    quat = Vector((0, 0, 1)).rotation_difference(diff.normalized())
    obj.rotation_euler = quat.to_euler()
    if mat:
        obj.data.materials.append(mat)
    if smooth:
        for p in obj.data.polygons:
            p.use_smooth = True
    link_obj(obj, col)
    return obj


def add_lathe_z(name, col, profile_rz, segs=24, mat=None, location=(0, 0, 0), rot_deg=(0, 0, 0), smooth=True):
    """Revolves list of (r, z) points around local Z axis."""
    bm = bmesh.new()
    rings = []
    for r, z in profile_rz:
        ring = []
        for i in range(segs):
            a = 2.0 * math.pi * i / segs
            ring.append(bm.verts.new((r * math.cos(a), r * math.sin(a), z)))
        rings.append(ring)
    for j in range(len(rings) - 1):
        r_a = rings[j]
        r_b = rings[j + 1]
        for i in range(segs):
            ni = (i + 1) % segs
            bm.faces.new((r_a[i], r_a[ni], r_b[ni], r_b[i]))
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    obj.location = location
    obj.rotation_euler = Euler([math.radians(a) for a in rot_deg], 'XYZ')
    if mat:
        obj.data.materials.append(mat)
    if smooth:
        for p in obj.data.polygons:
            p.use_smooth = True
    link_obj(obj, col)
    return obj


def add_loft_profile_x(name, col, x_min, x_max, yz_loop, mat, x_segs=1, cap_ends=True, smooth=True):
    """Extrudes/lofts a closed 2D (y, z) loop along X from x_min to x_max."""
    bm = bmesh.new()
    rings = []
    for s in range(x_segs + 1):
        x = x_min + (x_max - x_min) * (s / x_segs)
        ring = [bm.verts.new((x, y, z)) for (y, z) in yz_loop]
        rings.append(ring)
    n = len(yz_loop)
    for s in range(x_segs):
        ra = rings[s]
        rb = rings[s + 1]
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
    """Creates a smooth swept tube along a 3D polyline."""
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
            n = (prev_normal - t * prev_normal.dot(t))
            if n.length < 1e-5:
                ref = Vector((0, 0, 1)) if abs(t.z) < 0.9 else Vector((1, 0, 0))
                n = (ref - t * ref.dot(t)).normalized()
            else:
                n.normalize()
        prev_normal = n
        b = t.cross(n).normalized()
        ring = []
        for s in range(segs):
            a = 2.0 * math.pi * s / segs
            offset = n * (math.cos(a) * radius) + b * (math.sin(a) * radius)
            ring.append(bm.verts.new(p + offset))
        rings.append(ring)
    seg_count = n_pts if closed else n_pts - 1
    for idx in range(seg_count):
        ra = rings[idx]
        rb = rings[(idx + 1) % n_pts]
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
    """Applies modifiers, joins all mesh objects in col into one object,
    and pins its object origin explicitly at world (0,0,0) so mechanical pivots are exact."""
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
    # Explicitly bake world origin (0,0,0) into mesh vertices so pivot-origined exports stay exact!
    bpy.context.scene.cursor.location = (0.0, 0.0, 0.0)
    bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
    if not joined.data.uv_layers:
        joined.data.uv_layers.new(name="UVMap")
    return joined


def apply_subsurf(obj, levels=1):
    mod = obj.modifiers.new("Subsurf", 'SUBSURF')
    mod.levels = levels
    mod.render_levels = levels
    return mod


def bevel_obj(obj, width=0.006, segs=2):
    mod = obj.modifiers.new("Bevel", 'BEVEL')
    mod.width = width
    mod.segments = segs
    mod.limit_method = 'ANGLE'
    return mod


# ---------------------------------------------------------------------------
# 1. INTERIOR CABIN (Dashboard, Console, Headliner, Pillars, Carpet, Rear Bench)
# ---------------------------------------------------------------------------
def build_interior_cabin(col, M):
    # --- A. Floor Carpet, Transmission Tunnel, Firewall Mat & Heel Pad ---
    floor_profile = [
        (-0.98, 0.02),
        (-0.98, -0.052),
        (0.68, -0.052),
        (0.76, 0.28),
        (0.76, 0.42),
        (0.73, 0.42),
        (0.73, 0.27),
        (0.65, -0.036),
        (-0.94, -0.036),
        (-0.94, 0.02),
    ]
    add_loft_profile_x("Carpet_Floor", col, -0.665, 0.665, floor_profile, M["carpet"], x_segs=4, smooth=False)

    # Low sculpted center tunnel (column shift keeps floor uncluttered!)
    tunnel_profile = [
        (-0.10, -0.042),
        (-0.085, 0.015),
        (-0.04, 0.030),
        (0.04, 0.030),
        (0.085, 0.015),
        (0.10, -0.042),
    ]
    bm = bmesh.new()
    rings = []
    for y in (-0.92, -0.25, 0.45, 0.72):
        rings.append([bm.verts.new((x, y, z)) for (x, z) in tunnel_profile])
    for s in range(len(rings) - 1):
        for i in range(len(tunnel_profile)):
            ni = (i + 1) % len(tunnel_profile)
            bm.faces.new((rings[s][i], rings[s + 1][i], rings[s + 1][ni], rings[s][ni]))
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    tm = bpy.data.meshes.new("Carpet_Tunnel")
    bm.to_mesh(tm); bm.free()
    tunnel = bpy.data.objects.new("Carpet_Tunnel", tm)
    tunnel.data.materials.append(M["carpet"])
    for p in tunnel.data.polygons: p.use_smooth = True
    link_obj(tunnel, col)

    # Inner rocker sill strips (black rubber scuff plates matching 1972 Wartburg)
    for side in (-1, 1):
        add_box(f"Sill_Scuff_{side}", col, (side * 0.648, 0.05, -0.022), (0.042, 1.32, 0.018), M["rubber"], bevel_width=0.004)
        add_box(f"KickPanel_{side}", col, (side * 0.652, 0.56, 0.19), (0.018, 0.30, 0.42), M["door_card"], bevel_width=0.003)

    # Driver ribbed black rubber heel mat right under the pedals
    add_box("Floor_HeelMat", col, (-0.36, 0.32, -0.031), (0.34, 0.34, 0.008), M["rubber"], bevel_width=0.002)
    for r in range(6):
        ry = 0.20 + r * 0.046
        add_box(f"Floor_HeelRib_{r}", col, (-0.36, ry, -0.025), (0.28, 0.012, 0.005), M["bakelite"])

    # Front firewall lower insulation card
    add_box("Firewall_Insulation", col, (0.0, 0.708, 0.22), (1.30, 0.024, 0.44), M["carpet"])

    # --- B. Iconic 1972 Two-Tone Dashboard ---
    # 1) Matte-black padded upper crash pad (runs full width, open recess for binnacle at X=-0.565..-0.155!)
    pad_yz = [
        (0.468, 0.532),
        (0.456, 0.558),
        (0.462, 0.625),
        (0.486, 0.665),
        (0.555, 0.684),
        (0.700, 0.678),
        (0.720, 0.532),
    ]
    # Right side of dash (from binnacle right edge to right A-pillar)
    add_loft_profile_x("Dash_Pad_Right", col, -0.155, 0.655, pad_yz, M["dash_black"], x_segs=4, smooth=True)
    # Left wing of dash (left of binnacle)
    add_loft_profile_x("Dash_Pad_Left", col, -0.655, -0.565, pad_yz, M["dash_black"], x_segs=2, smooth=True)
    # Top overhanging brow hood right across the instrument binnacle (matches museum photo!)
    brow_yz = [
        (0.442, 0.672),
        (0.448, 0.689),
        (0.520, 0.696),
        (0.700, 0.682),
        (0.710, 0.662),
        (0.482, 0.668),
    ]
    add_loft_profile_x("Dash_BinnacleBrow", col, -0.578, -0.142, brow_yz, M["dash_black"], x_segs=3, smooth=True)

    # Raised molded instrument binnacle frame (keeps opening around (-0.36, 0.485, 0.625) wide open for live gauges!)
    # Top bezel rail, bottom bezel rail, left cheek, right cheek
    add_box("Binnacle_Top", col, (-0.36, 0.482, 0.674), (0.436, 0.068, 0.018), M["bakelite"], bevel_width=0.004)
    add_box("Binnacle_Bottom", col, (-0.36, 0.476, 0.548), (0.436, 0.056, 0.022), M["bakelite"], bevel_width=0.004)
    add_box("Binnacle_Left", col, (-0.568, 0.482, 0.611), (0.022, 0.068, 0.138), M["bakelite"], bevel_width=0.004)
    add_box("Binnacle_Right", col, (-0.152, 0.482, 0.611), (0.022, 0.068, 0.138), M["bakelite"], bevel_width=0.004)
    # Recessed dark backplate far behind the Unity gauge cluster (BY = 0.54, Unity cluster Z = 0.485)
    add_box("Binnacle_BackWall", col, (-0.36, 0.565, 0.612), (0.430, 0.020, 0.140), M["bakelite"])
    # Upper lip/crest chrome trim strip under the black crash pad
    add_box("Dash_ChromeBeltStrip", col, (0.0, 0.453, 0.530), (1.30, 0.010, 0.009), M["chrome"], bevel_width=0.002)

    # 2) Bright Cream-White Stamped Steel Lower Fascia (iconic 1972 museum photo feature!)
    cream_yz = [
        (0.458, 0.526),
        (0.462, 0.432),
        (0.484, 0.408),
        (0.680, 0.408),
        (0.700, 0.526),
    ]
    add_loft_profile_x("Dash_LowerCream", col, -0.654, 0.654, cream_yz, M["dash_cream"], x_segs=4, smooth=True)

    # Soft defroster vent slots recessed flush along top of black crash pad near windshield
    for side in (-1, 1):
        for i in range(5):
            vx = side * (0.14 + i * 0.052)
            add_box(f"DefrostSlot_{side}_{i}", col, (vx, 0.615, 0.678), (0.036, 0.026, 0.005), M["bakelite"], rot_deg=(-2, 0, 0))

    # Side fresh-air vent nozzles at far left & far right of dash
    for side in (-1, 1):
        add_box(f"SideVent_Frame_{side}", col, (side * 0.595, 0.460, 0.588), (0.068, 0.024, 0.044), M["bakelite"], bevel_width=0.003)
        for v in range(3):
            add_box(f"SideVent_Louver_{side}_{v}", col, (side * 0.595, 0.450, 0.576 + v * 0.012), (0.056, 0.008, 0.004), M["dash_black"])

    # --- C. Authentic 1972 Switches, Heater Sliders, RFT Berlin Radio & Ashtray ---
    # Left of steering column: Wiper & light pull switches + choke knob
    for idx, (sx, sz, lbl) in enumerate([(-0.565, 0.478, "LightSwitch"), (-0.505, 0.478, "WiperSwitch"), (-0.455, 0.452, "ChokeKnob")]):
        add_cylinder(f"{lbl}_Bezel", col, (sx, 0.460, sz), (sx, 0.448, sz), 0.013, 0.011, 16, M["chrome"])
        add_cylinder(f"{lbl}_Knob", col, (sx, 0.449, sz), (sx, 0.432, sz), 0.012, 0.014, 16, M["bakelite"])

    # Right of steering column (clearly visible in ref_interior_museum.jpg!):
    # Vertical rocker switch + circular rotary switch on white fascia
    add_box("Dash_VerticalSwitch_Frame", col, (-0.125, 0.454, 0.474), (0.022, 0.018, 0.052), M["bakelite"], bevel_width=0.002)
    add_box("Dash_VerticalSwitch_Tab", col, (-0.125, 0.442, 0.478), (0.012, 0.016, 0.030), M["bakelite"], rot_deg=(-14, 0, 0), bevel_width=0.002)
    add_cylinder("Dash_RotarySwitch_Bezel", col, (-0.045, 0.458, 0.474), (-0.045, 0.446, 0.474), 0.026, 0.024, 20, M["bakelite"])
    add_cylinder("Dash_RotarySwitch_Ring", col, (-0.045, 0.446, 0.474), (-0.045, 0.440, 0.474), 0.019, 0.017, 20, M["chrome"])
    add_box("Dash_RotarySwitch_Bar", col, (-0.045, 0.436, 0.474), (0.008, 0.014, 0.032), M["bakelite"], rot_deg=(0, 35, 0), bevel_width=0.001)

    # Central RFT Berlin period radio faceplate & knobs
    add_box("Radio_Bezel", col, (0.135, 0.456, 0.472), (0.175, 0.020, 0.058), M["bakelite"], bevel_width=0.003)
    add_box("Radio_Faceplate", col, (0.135, 0.448, 0.472), (0.160, 0.010, 0.048), M["radio_face"], bevel_width=0.002)
    add_box("Radio_DialScale", col, (0.135, 0.442, 0.479), (0.112, 0.004, 0.019), M["radio_scale"])
    for k in range(5):
        add_box(f"Radio_Btn_{k}", col, (0.095 + k * 0.020, 0.440, 0.460), (0.016, 0.012, 0.010), M["ivory"], bevel_width=0.001)
    for rx in (0.064, 0.206):
        add_cylinder(f"Radio_Knob_{rx:.2f}", col, (rx, 0.446, 0.472), (rx, 0.430, 0.472), 0.011, 0.010, 16, M["bakelite"])
        add_cylinder(f"Radio_KnobCap_{rx:.2f}", col, (rx, 0.430, 0.472), (rx, 0.428, 0.472), 0.007, 0.007, 16, M["chrome"])

    # Passenger-side grab handle & glovebox lid seam on cream fascia
    add_box("Glovebox_Seam", col, (0.435, 0.459, 0.468), (0.310, 0.006, 0.088), M["dash_black"], bevel_width=0.002)
    add_box("Glovebox_Door", col, (0.435, 0.456, 0.468), (0.300, 0.010, 0.078), M["dash_cream"], bevel_width=0.003)
    add_cylinder("Glovebox_Latch", col, (0.315, 0.451, 0.472), (0.315, 0.444, 0.472), 0.010, 0.009, 14, M["chrome"])

    # Small passenger ashtray on center lower edge
    add_box("Dash_Ashtray", col, (0.285, 0.452, 0.398), (0.076, 0.026, 0.034), M["bakelite"], bevel_width=0.003)
    add_box("Dash_AshtrayPull", col, (0.285, 0.438, 0.404), (0.044, 0.008, 0.010), M["chrome"])

    # Deep Full-Width Black Under-Dash Parcel Tray (signature 1972 Wartburg 353 shelf!)
    tray_yz = [
        (0.452, 0.340),
        (0.446, 0.336),
        (0.452, 0.284),
        (0.700, 0.284),
        (0.700, 0.298),
        (0.468, 0.298),
        (0.462, 0.340),
    ]
    add_loft_profile_x("Dash_ParcelTray_Right", col, -0.14, 0.648, tray_yz, M["parcel_black"], x_segs=3, smooth=False)
    add_loft_profile_x("Dash_ParcelTray_Left", col, -0.648, -0.52, tray_yz, M["parcel_black"], x_segs=2, smooth=False)
    # Tray vertical dividers
    for dx in (-0.135, 0.055, 0.365):
        add_box(f"Tray_Divider_{dx:.2f}", col, (dx, 0.545, 0.348), (0.016, 0.175, 0.115), M["parcel_black"])
    # Heater/defroster box & sliders mounted under center edge of cream fascia
    add_box("Heater_Box", col, (0.02, 0.560, 0.345), (0.19, 0.14, 0.105), M["parcel_black"], bevel_width=0.004)
    for si, (sx, col_mat) in enumerate([(-0.02, M["red_knob"]), (0.02, M["bakelite"]), (0.06, M["bakelite"])]):
        add_box(f"Heater_Slot_{si}", col, (sx, 0.456, 0.382), (0.008, 0.018, 0.036), M["bakelite"])
        add_box(f"Heater_Lever_{si}", col, (sx, 0.440, 0.386 - si * 0.006), (0.014, 0.022, 0.014), col_mat, bevel_width=0.002)

    # --- D. Steering Column Shroud, Ignition Lock & Left Turn-Signal Stalk ---
    # Column runs along tilted axis from steering center (-0.36, 0.285, 0.620) down-forward at 22 deg to firewall
    tilt_rad = math.radians(22.0)
    axis_fwd = Vector((0.0, math.cos(tilt_rad), -math.sin(tilt_rad)))
    sc = Vector((-0.36, 0.285, 0.620))
    p_hub = sc + axis_fwd * 0.032
    p_collar_end = sc + axis_fwd * 0.145
    p_firewall = sc + axis_fwd * 0.460
    add_cylinder("Column_CollarUpper", col, p_hub, p_collar_end, 0.044, 0.048, 24, M["ivory"])
    add_cylinder("Column_TubeLower", col, p_collar_end, p_firewall, 0.024, 0.026, 20, M["dash_black"])
    # Support bracket up to lower dash fascia
    add_box("Column_Bracket", col, (-0.36, 0.470, 0.505), (0.072, 0.065, 0.055), M["bakelite"], bevel_width=0.003)
    # Column gear-shifter ball-joint boss on RIGHT side of collar at (-0.31, 0.33, 0.58)
    add_cylinder("Column_ShiftBoss", col, (-0.33, 0.33, 0.58), (-0.295, 0.33, 0.58), 0.022, 0.020, 18, M["ivory"])
    # Ignition cylinder on lower-right of collar
    add_cylinder("Ignition_Lock", col, (-0.328, 0.372, 0.562), (-0.305, 0.366, 0.556), 0.015, 0.014, 16, M["chrome"])
    # Left-side turn signal / headlight flasher stalk
    add_cylinder("TurnSignal_Stalk", col, (-0.402, 0.330, 0.592), (-0.528, 0.325, 0.622), 0.0045, 0.004, 12, M["chrome"])
    add_cylinder("TurnSignal_Tip", col, (-0.522, 0.325, 0.621), (-0.554, 0.324, 0.629), 0.009, 0.007, 12, M["bakelite"])

    # --- E. Cream Scalloped Headliner, Roof Bows, Sun Visors & Rearview Mirror ---
    # Inner roof fits strictly below outer roof (outer roof top = 1.16, edges = 1.05..1.09)
    hl_xs = [-0.575, -0.50, -0.25, 0.0, 0.25, 0.50, 0.575]
    hl_ys = [-0.90, -0.60, -0.26, 0.08, 0.39]
    bm = bmesh.new()
    grid = []
    for y in hl_ys:
        row = []
        # slight front/rear arch drop
        y_norm = (y + 0.25) / 0.65
        y_drop = -0.020 * (y_norm * y_norm)
        for x in hl_xs:
            x_norm = x / 0.575
            z = 1.068 - 0.032 * (x_norm * x_norm) + y_drop
            row.append(bm.verts.new((x, y, z)))
        grid.append(row)
    for j in range(len(hl_ys) - 1):
        for i in range(len(hl_xs) - 1):
            bm.faces.new((grid[j][i], grid[j][i + 1], grid[j + 1][i + 1], grid[j + 1][i]))
    bmesh.ops.solidify(bm, geom=list(bm.faces), thickness=0.014)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    hl_mesh = bpy.data.meshes.new("Headliner_Shell")
    bm.to_mesh(hl_mesh); bm.free()
    hl = bpy.data.objects.new("Headliner_Shell", hl_mesh)
    hl.data.materials.append(M["headliner"])
    for p in hl.data.polygons: p.use_smooth = True
    link_obj(hl, col)

    # 3 subtle transverse roof-bow seam ribs (classic Wartburg scalloped headliner look!)
    for bow_y in (-0.58, -0.18, 0.16):
        pts = [(x, bow_y, 1.050 - 0.030 * (x / 0.55) ** 2) for x in (-0.55, -0.28, 0.0, 0.28, 0.55)]
        add_tube_along_points(f"Headliner_Bow_{bow_y:.2f}", col, pts, 0.009, 10, M["headliner"])

    # Overhead side grab rails / cantrails
    for side in (-1, 1):
        add_tube_along_points(
            f"Roof_Cantrail_{side}",
            col,
            [(side * 0.562, -0.82, 1.022), (side * 0.568, -0.25, 1.035), (side * 0.558, 0.36, 1.018)],
            0.018, 10, M["headliner"]
        )

    # Twin padded cream sun visors flanking rearview mirror (matches ref_interior_museum.jpg!)
    for side in (-1, 1):
        add_box(f"SunVisor_{side}", col, (side * 0.275, 0.345, 1.005), (0.375, 0.018, 0.118), M["headliner"], rot_deg=(36, 0, 0), bevel_width=0.007, smooth=True)
        add_cylinder(f"SunVisor_Rod_{side}", col, (side * 0.48, 0.365, 1.038), (side * 0.42, 0.365, 1.038), 0.005, 0.005, 10, M["chrome"])
        add_cylinder(f"SunVisor_Clip_{side}", col, (side * 0.11, 0.368, 1.038), (side * 0.11, 0.368, 1.022), 0.006, 0.005, 10, M["ivory"])

    # Wide chrome-stemmed center rearview mirror
    add_box("Rearview_Base", col, (0.0, 0.378, 1.040), (0.044, 0.032, 0.018), M["chrome"], bevel_width=0.003)
    add_cylinder("Rearview_Stem", col, (0.0, 0.376, 1.032), (0.0, 0.362, 0.968), 0.0055, 0.005, 12, M["chrome"])
    add_box("Rearview_Housing", col, (0.0, 0.354, 0.960), (0.195, 0.022, 0.056), M["ivory"], bevel_width=0.006, smooth=True)
    add_box("Rearview_Glass", col, (0.0, 0.342, 0.960), (0.180, 0.004, 0.044), M["mirror_glass"])

    # --- F. Inner A, B, C Pillar Trim ---
    for side in (-1, 1):
        # A-pillar inner trim running cleanly inside exterior windshield frame
        add_tube_along_points(
            f"Pillar_A_{side}",
            col,
            [(side * 0.618, 0.640, 0.560), (side * 0.588, 0.515, 0.805), (side * 0.556, 0.388, 1.028)],
            0.026, 10, M["headliner"]
        )
        # B-pillar inner trim between front and rear doors
        add_tube_along_points(
            f"Pillar_B_{side}",
            col,
            [(side * 0.658, -0.022, -0.01), (side * 0.650, -0.022, 0.53), (side * 0.592, -0.022, 0.82), (side * 0.560, -0.022, 1.022)],
            0.030, 10, M["headliner"]
        )
        # C-pillar inner trim
        add_tube_along_points(
            f"Pillar_C_{side}",
            col,
            [(side * 0.645, -0.96, 0.53), (side * 0.595, -0.88, 0.82), (side * 0.555, -0.84, 1.015)],
            0.036, 10, M["headliner"]
        )
        # Interior dome lamp on B-pillar top (period Wartburg detail!)
        add_box(f"DomeLamp_{side}", col, (side * 0.545, -0.02, 0.975), (0.018, 0.068, 0.030), M["ivory"], bevel_width=0.004)

    # --- G. Rear Inner Door Panels (Left & Right, fixed to body) ---
    for side in (-1, 1):
        ix = side * 0.645
        # Cream upper painted sill cap matching museum photo
        add_box(f"RearDoor_UpperSill_{side}", col, (side * 0.668, -0.45, 0.525), (0.048, 0.82, 0.065), M["paint_cream"], bevel_width=0.006, smooth=True)
        # Embossed tan vinyl lower door panel
        add_box(f"RearDoor_Card_{side}", col, (ix, -0.45, 0.23), (0.022, 0.82, 0.53), M["door_card"], bevel_width=0.004)
        # Horizontal stitched embossing ribs (iconic museum detail!)
        for rib in range(7):
            rz = 0.06 + rib * 0.062
            add_box(f"RearDoor_Rib_{side}_{rib}", col, (ix - side * 0.012, -0.45, rz), (0.006, 0.78, 0.006), M["seat_vinyl"])
        # Black latch trigger & lock pin
        add_box(f"RearDoor_Latch_{side}", col, (ix - side * 0.014, -0.18, 0.515), (0.014, 0.068, 0.014), M["bakelite"], bevel_width=0.002)
        add_cylinder(f"RearDoor_LockPin_{side}", col, (side * 0.652, -0.10, 0.548), (side * 0.652, -0.10, 0.580), 0.006, 0.005, 10, M["chrome"])
        # Recessed black rear ashtray
        add_box(f"RearDoor_Ashtray_{side}", col, (ix - side * 0.015, -0.19, 0.388), (0.014, 0.095, 0.062), M["bakelite"], bevel_width=0.003)
        # Chrome window crank with knob
        add_cylinder(f"RearDoor_CrankBase_{side}", col, (ix - side * 0.008, -0.34, 0.402), (ix - side * 0.024, -0.34, 0.402), 0.018, 0.015, 16, M["chrome"])
        add_box(f"RearDoor_CrankArm_{side}", col, (ix - side * 0.026, -0.34, 0.362), (0.008, 0.016, 0.082), M["chrome"], bevel_width=0.002)
        add_cylinder(f"RearDoor_CrankKnob_{side}", col, (ix - side * 0.028, -0.34, 0.326), (ix - side * 0.056, -0.34, 0.326), 0.010, 0.012, 14, M["bakelite"])

    # --- H. Pleated Rear Bench Seat & Rear Parcel Shelf ---
    # Rear cushion vinyl front apron
    add_box("RearSeat_BaseSkirt", col, (0.0, -0.52, 0.045), (1.24, 0.28, 0.16), M["seat_vinyl"], bevel_width=0.018, smooth=True)
    # 6 wide horizontally-pleated cushions (matches woven beige museum interior!)
    for p in range(6):
        py = -0.38 - p * 0.072
        add_box(f"RearSeat_CushPleat_{p}", col, (0.0, py, 0.155 - p * 0.008), (1.22, 0.068, 0.115), M["seat_fabric"], bevel_width=0.020, smooth=True)
    # Rear backrest shell
    add_box("RearSeat_BackShell", col, (0.0, -0.94, 0.39), (1.22, 0.10, 0.48), M["seat_vinyl"], rot_deg=(-15, 0, 0), bevel_width=0.020, smooth=True)
    # 6 horizontal backrest pleats + rounded top bolster roll
    for p in range(6):
        t = p / 5.0
        pz = 0.22 + t * 0.40
        py = -0.83 - t * 0.105
        add_box(f"RearSeat_BackPleat_{p}", col, (0.0, py, pz), (1.20, 0.088, 0.074), M["seat_fabric"], rot_deg=(-15, 0, 0), bevel_width=0.022, smooth=True)
    add_cylinder("RearSeat_TopRoll", col, (-0.59, -0.96, 0.65), (0.59, -0.96, 0.65), 0.062, 0.062, 18, M["seat_fabric"])
    # Rear parcel shelf
    add_box("Rear_ParcelShelf", col, (0.0, -1.07, 0.56), (1.26, 0.26, 0.024), M["carpet"], bevel_width=0.004)


# ---------------------------------------------------------------------------
# 2. FRONT DOOR INTERIOR CARDS (Parented under DoorLeft_Hinge / DoorRight_Hinge)
# ---------------------------------------------------------------------------
def build_door_interior(col, side, M):
    """side = -1 for Left (Driver), +1 for Right (Passenger). Authored in chassis space."""
    ix = side * 0.665
    # Cream painted steel upper window frame sill
    add_box(f"DoorInt_UpperSill_{side}", col, (side * 0.692, 0.34, 0.525), (0.056, 0.70, 0.064), M["paint_cream"], bevel_width=0.006, smooth=True)
    # Tan embossed vinyl lower door card
    add_box(f"DoorInt_Card_{side}", col, (ix, 0.34, 0.23), (0.022, 0.69, 0.53), M["door_card"], bevel_width=0.004)
    # Horizontal stitched creases matching museum photo
    for rib in range(7):
        rz = 0.055 + rib * 0.062
        add_box(f"DoorInt_Rib_{side}_{rib}", col, (ix - side * 0.012, 0.34, rz), (0.006, 0.66, 0.006), M["seat_vinyl"])
    # Padded black armrest / grab handle
    add_box(f"DoorInt_Armrest_{side}", col, (ix - side * 0.044, 0.24, 0.365), (0.062, 0.245, 0.042), M["bakelite"], bevel_width=0.014, smooth=True)
    # Chrome window crank with black knob
    add_cylinder(f"DoorInt_CrankBase_{side}", col, (ix - side * 0.008, 0.50, 0.405), (ix - side * 0.026, 0.50, 0.405), 0.018, 0.015, 16, M["chrome"])
    add_box(f"DoorInt_CrankArm_{side}", col, (ix - side * 0.028, 0.50, 0.365), (0.008, 0.016, 0.082), M["chrome"], bevel_width=0.002)
    add_cylinder(f"DoorInt_CrankKnob_{side}", col, (ix - side * 0.030, 0.50, 0.328), (ix - side * 0.058, 0.50, 0.328), 0.010, 0.012, 14, M["bakelite"])
    # Interior black latch trigger & vertical chrome lock pin
    add_box(f"DoorInt_Latch_{side}", col, (ix - side * 0.016, 0.56, 0.515), (0.016, 0.068, 0.014), M["bakelite"], bevel_width=0.002)
    add_cylinder(f"DoorInt_LockPin_{side}", col, (side * 0.674, 0.06, 0.548), (side * 0.674, 0.06, 0.580), 0.006, 0.005, 10, M["chrome"])


# ---------------------------------------------------------------------------
# 3. 1972 IVORY 2-SPOKE STEERING WHEEL (Matches museum photo Y-hub horn pad!)
# ---------------------------------------------------------------------------
def build_steering_wheel(col, M):
    center = Vector((-0.36, 0.285, 0.620))
    tilt_rad = math.radians(22.0)
    # Column axis pointing TOWARD driver (-Y, +Z)
    normal = Vector((0.0, -math.cos(tilt_rad), math.sin(tilt_rad))).normalized()
    right = Vector((1.0, 0.0, 0.0))
    up = right.cross(normal).normalized()  # tilted slightly forward at top
    # Build torus rim directly in world/chassis space around center
    R = 0.178
    segs = 48
    rim_pts = []
    for i in range(segs):
        a = 2.0 * math.pi * i / segs
        p = center + (right * math.cos(a) + up * math.sin(a)) * R
        rim_pts.append(p)
    add_tube_along_points("SteeringWheel_Rim", col, rim_pts, 0.0125, 16, M["ivory"], closed=True)

    # Dishedup central hub offset slightly forward toward column
    hub_center = center - normal * 0.022
    rot_euler = Matrix((right, up, normal)).transposed().to_euler()
    rot_deg = tuple(math.degrees(v) for v in rot_euler)

    # Sculpted Y-hub / triangular horn pad (iconic Wartburg 353 2-spoke + downward triangular apron!)
    # Top edge stays sleek & open so the entire rectangular gauge binnacle reads clearly through the wheel.
    bm = bmesh.new()
    pad_xy = [
        (-0.174, 0.016),
        (-0.174, -0.012),
        (-0.070, -0.032),
        (-0.030, -0.172),
        (0.030, -0.172),
        (0.070, -0.032),
        (0.174, -0.012),
        (0.174, 0.016),
        (0.068, 0.030),
        (0.034, 0.036),
        (-0.034, 0.036),
        (-0.068, 0.030),
    ]
    # Flip Y so the broad triangular spoke points DOWNWARD toward the bottom rim (matching ref_interior_museum.jpg)!
    front_ring = [bm.verts.new((x, y, 0.020)) for (x, y) in pad_xy]
    back_ring = [bm.verts.new((x * 0.90, y * 0.90, -0.014)) for (x, y) in pad_xy]
    n = len(pad_xy)
    for i in range(n):
        ni = (i + 1) % n
        bm.faces.new((back_ring[i], back_ring[ni], front_ring[ni], front_ring[i]))
    bm.faces.new(front_ring)
    bm.faces.new(list(reversed(back_ring)))
    bmesh.ops.bevel(bm, geom=list(bm.edges), offset=0.006, segments=2, affect='EDGES', clamp_overlap=True)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    pm = bpy.data.meshes.new("SteeringWheel_YHub")
    bm.to_mesh(pm); bm.free()
    pad = bpy.data.objects.new("SteeringWheel_YHub", pm)
    pad.location = hub_center + normal * 0.006
    # Mirror local Y inside wheel plane (180 deg around normal) so apron goes DOWN & binnacle stays wide open!
    flip_y = Matrix((right, -up, normal)).transposed().to_euler()
    pad.rotation_euler = flip_y
    pad.data.materials.append(M["ivory"])
    for p in pad.data.polygons: p.use_smooth = True
    link_obj(pad, col)

    #Wait: use consistent flip_y orientation on hub cap too
    add_cylinder("SteeringWheel_HubCap", col, hub_center + normal * 0.012, hub_center + normal * 0.030, 0.022, 0.020, 20, M["ivory"])
    add_cylinder("SteeringWheel_BossBack", col, hub_center - normal * 0.042, hub_center - normal * 0.008, 0.042, 0.044, 24, M["ivory"])


# ---------------------------------------------------------------------------
# 4. HORIZONTALLY-PLEATED BUCKET SEAT (Base origin at (0,0,0)!)
# ---------------------------------------------------------------------------
def build_driver_seat(col, M):
    # Tubular metal frame legs sitting at Z = 0
    for side in (-1, 1):
        add_box(f"Seat_Runner_{side}", col, (side * 0.16, 0.0, 0.016), (0.028, 0.44, 0.028), M["bakelite"], bevel_width=0.003)
        add_cylinder(f"Seat_LegF_{side}", col, (side * 0.16, 0.16, 0.025), (side * 0.16, 0.17, 0.14), 0.012, 0.012, 12, M["bakelite"])
        add_cylinder(f"Seat_LegR_{side}", col, (side * 0.16, -0.15, 0.025), (side * 0.16, -0.16, 0.12), 0.012, 0.012, 12, M["bakelite"])

    # Lower cushion vinyl tub shell
    add_box("Seat_CushionBase", col, (0.0, 0.03, 0.155), (0.48, 0.46, 0.105), M["seat_vinyl"], bevel_width=0.024, smooth=True)
    # 6 plump woven beige horizontal pleats across cushion
    for p in range(6):
        py = 0.215 - p * 0.068
        pz = 0.222 - p * 0.008
        add_box(f"Seat_CushPleat_{p}", col, (0.0, py, pz), (0.46, 0.066, 0.060), M["seat_fabric"], bevel_width=0.020, smooth=True)

    # Reclined backrest curved tan vinyl rear shell (iconic museum photo back!)
    add_box("Seat_BackShell", col, (0.0, -0.225, 0.455), (0.47, 0.088, 0.49), M["seat_vinyl"], rot_deg=(-17, 0, 0), bevel_width=0.024, smooth=True)
    # 7 horizontal woven beige backrest pleats
    for p in range(7):
        t = p / 6.0
        pz = 0.255 + t * 0.405
        py = -0.155 - t * 0.124
        w = 0.455 - 0.025 * (t ** 2)
        add_box(f"Seat_BackPleat_{p}", col, (0.0, py, pz), (w, 0.082, 0.068), M["seat_fabric"], rot_deg=(-17, 0, 0), bevel_width=0.020, smooth=True)

    # Thick rounded top shoulder bolster roll wrapping smoothly down the back (exact museum silhouette!)
    add_cylinder("Seat_ShoulderRoll", col, (-0.218, -0.295, 0.678), (0.218, -0.295, 0.678), 0.072, 0.072, 22, M["seat_fabric"])
    # Side piping welts
    for side in (-1, 1):
        add_tube_along_points(
            f"Seat_Piping_{side}",
            col,
            [(side * 0.226, 0.22, 0.20), (side * 0.228, -0.15, 0.19), (side * 0.222, -0.285, 0.665)],
            0.011, 10, M["seat_vinyl"]
        )
        # Signature chrome recline hinge arm (very prominent in ref_interior_museum.jpg!)
        add_box(f"Seat_ReclineArm_{side}", col, (side * 0.246, -0.19, 0.28), (0.012, 0.042, 0.22), M["chrome"], rot_deg=(-16, 0, 0), bevel_width=0.004, smooth=True)
        add_cylinder(f"Seat_ReclinePivot_{side}", col, (side * 0.240, -0.16, 0.19), (side * 0.264, -0.16, 0.19), 0.020, 0.019, 16, M["chrome"])
        add_cylinder(f"Seat_ReclineBolt_{side}", col, (side * 0.240, -0.22, 0.37), (side * 0.262, -0.22, 0.37), 0.010, 0.009, 14, M["bakelite"])

    # Period-compact smooth rounded headrest pad on twin chrome posts (no boxy corners!)
    for side in (-1, 1):
        add_cylinder(f"Seat_HRPost_{side}", col, (side * 0.072, -0.295, 0.715), (side * 0.072, -0.312, 0.775), 0.0065, 0.0065, 12, M["chrome"])
    bm_hr = bmesh.new()
    bmesh.ops.create_uvsphere(bm_hr, u_segments=22, v_segments=12, radius=1.0)
    bmesh.ops.scale(bm_hr, vec=(0.120, 0.042, 0.056), verts=bm_hr.verts)
    hr_mesh = bpy.data.meshes.new("Seat_Headrest")
    bm_hr.to_mesh(hr_mesh); bm_hr.free()
    hr = bpy.data.objects.new("Seat_Headrest", hr_mesh)
    hr.location = (0.0, -0.318, 0.798)
    hr.rotation_euler = Euler((math.radians(-14), 0.0, 0.0), 'XYZ')
    hr.data.materials.append(M["seat_fabric"])
    for p in hr.data.polygons: p.use_smooth = True
    link_obj(hr, col)


# ---------------------------------------------------------------------------
# 5. 5 PIVOT-ORIGINED ANIMATED CONTROLS (Exact mechanical pivot at (0,0,0)!)
# ---------------------------------------------------------------------------
def build_top_hung_pedal(col, name, arm_drop_z, arm_back_y, pad_w, pad_h, M):
    """Top-hung suspended clutch/brake pedal; pivot at (0,0,0) on firewall bracket.
    Features the iconic 1972 Wartburg 353 rounded oval-pill ribbed black rubber pad."""
    pts = [
        (0.0, 0.0, 0.0),
        (0.0, arm_back_y * 0.36, arm_drop_z * 0.34),
        (0.0, arm_back_y * 0.78, arm_drop_z * 0.76),
        (0.0, arm_back_y, arm_drop_z),
    ]
    add_tube_along_points(f"{name}_Arm", col, pts, 0.0085, 12, M["bakelite"])
    # Smooth oval-pill rubber pad matching ref_interior_museum.jpg!
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=24, radius1=0.5, radius2=0.5, depth=1.0)
    bmesh.ops.scale(bm, vec=(pad_w, pad_h, 0.015), verts=bm.verts)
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
        rz = arm_drop_z - pad_h * 0.28 + r * (pad_h * 0.19)
        ry = arm_back_y - 0.018 + (r - 1.5) * 0.0036
        add_box(f"{name}_Rib_{r}", col, (0.0, ry, rz), (pad_w * 0.76, 0.005, 0.005), M["bakelite"], rot_deg=(-22, 0, 0))


def build_gas_pedal(col, M):
    """Floor-hinged slender organ-style accelerator pedal; hinge at (0,0,0) on floor.
    Top leans FORWARD (+Y) parallel to the sloped firewall carpet."""
    add_box("Gas_HingeBase", col, (0.0, 0.0, 0.010), (0.044, 0.036, 0.018), M["bakelite"], bevel_width=0.003)
    # Center of blade at (+Y = +0.066, +Z = +0.114), leaning forward toward firewall (rot_x = -30 deg!)
    add_box("Gas_OrganBlade", col, (0.0, 0.066, 0.114), (0.042, 0.016, 0.242), M["rubber"], rot_deg=(-30, 0, 0), bevel_width=0.006, smooth=True)
    for r in range(8):
        t = (r + 1) / 9.0
        # Positioned along front face (-Y side of forward-leaning blade)
        ry = 0.132 * t - 0.009
        rz = 0.228 * t + 0.005
        add_box(f"Gas_Rib_{r}", col, (0.0, ry, rz), (0.034, 0.006, 0.006), M["bakelite"], rot_deg=(-30, 0, 0))


def build_column_gear_shifter(col, M):
    """1972 Wartburg 353 Lenkradschaltung! Origin at steering-column collar ball-joint (0,0,0)."""
    # Chrome rod sweeps RIGHT (+X), slightly BACK (-Y) and UP (+Z) beside steering rim
    pts = [
        (0.0, 0.0, 0.0),
        (0.055, -0.008, -0.006),
        (0.118, -0.018, 0.002),
        (0.168, -0.028, 0.022),
    ]
    add_tube_along_points("Shifter_Rod", col, pts, 0.0058, 16, M["chrome"])
    # Elongated ivory-cream teardrop knob matching ref_interior_museum.jpg!
    profile = [
        (0.007, 0.000),
        (0.012, 0.008),
        (0.014, 0.022),
        (0.016, 0.042),
        (0.014, 0.056),
        (0.008, 0.064),
        (0.002, 0.067),
    ]
    add_lathe_z("Shifter_IvoryKnob", col, profile, 22, M["ivory"], location=(0.166, -0.028, 0.021), rot_deg=(12, 74, -10))


def build_handbrake_lever(col, M):
    """Center floor-tunnel handbrake lever; hinge pivot at (0,0,0)."""
    add_cylinder("Handbrake_Arm", col, (0.0, 0.0, 0.0), (0.0, 0.24, 0.095), 0.009, 0.009, 14, M["bakelite"])
    add_cylinder("Handbrake_Grip", col, (0.0, 0.21, 0.083), (0.0, 0.305, 0.121), 0.017, 0.015, 16, M["rubber"])
    add_cylinder("Handbrake_Button", col, (0.0, 0.303, 0.120), (0.0, 0.320, 0.127), 0.007, 0.006, 12, M["chrome"])
    # Subtle pleated rubber boot base
    add_box("Handbrake_Boot", col, (0.0, 0.02, 0.02), (0.055, 0.11, 0.045), M["rubber"], bevel_width=0.012, smooth=True)


# ---------------------------------------------------------------------------
# 6. Museum Preview Shell (EXCLUDED from FBX export — lighting & photo match)
# ---------------------------------------------------------------------------
def build_museum_preview_shell(col, M):
    # Subtle exterior hood & front fenders in yellow peeking through the windows like ref_interior_museum.jpg
    add_box("Preview_Hood", col, (0.0, 1.32, 0.50), (1.44, 1.15, 0.08), M["ext_yellow"], rot_deg=(-4, 0, 0))
    add_box("Preview_Wiper1", col, (-0.18, 0.72, 0.67), (0.36, 0.012, 0.012), M["bakelite"], rot_deg=(0, 8, -12))
    add_box("Preview_Wiper2", col, (0.20, 0.72, 0.67), (0.36, 0.012, 0.012), M["bakelite"], rot_deg=(0, 8, -12))
    # Rear floor/background studio wall for clean renders
    add_box("Preview_Floor", col, (0.0, 0.0, -0.40), (14.0, 14.0, 0.05), M["headliner"])
    # Light soft roof exterior cap so sunlight streams through windows authentically without leaking through roof
    add_box("Preview_RoofCap", col, (0.0, -0.25, 1.095), (1.16, 1.32, 0.03), M["ext_yellow"])
    # Soft studio side door skins outside the door cards so door edges read cleanly in museum render
    for side in (-1, 1):
        add_box(f"Preview_LowerDoorSkin_{side}", col, (side * 0.74, -0.05, 0.22), (0.02, 1.65, 0.58), M["ext_yellow"])
        add_box(f"Preview_RearQuarter_{side}", col, (side * 0.72, -1.02, 0.26), (0.04, 0.36, 0.58), M["ext_yellow"])
    # Soft museum window lights (area lights outside windshield & side windows)
    def add_area(name, loc, target, energy, size, color=(1.0, 0.98, 0.94)):
        ld = bpy.data.lights.new(name, 'AREA')
        ld.energy = energy
        ld.size = size
        ld.color = color
        lo = bpy.data.objects.new(name, ld)
        lo.location = loc
        direction = Vector(target) - Vector(loc)
        lo.rotation_euler = direction.to_track_quat('-Z', 'Y').to_euler()
        link_obj(lo, col)

    add_area("Key_Windshield", (0.2, 2.2, 1.6), (-0.1, 0.2, 0.5), 140.0, 2.2, (1.0, 0.97, 0.92))
    add_area("Fill_LeftDoor", (-2.0, -0.2, 1.15), (0.0, 0.15, 0.55), 110.0, 2.0, (0.94, 0.97, 1.0))
    add_area("Fill_RightDoor", (2.0, 0.1, 1.10), (-0.2, 0.25, 0.45), 65.0, 1.8, (1.0, 0.96, 0.88))
    add_area("Rim_Rear", (-0.6, -2.0, 1.05), (-0.1, 0.2, 0.55), 55.0, 1.6, (0.95, 0.96, 1.0))
    # Subtle ambient bounce inside footwell so pedals read clearly
    add_area("Footwell_Fill", (-0.22, 0.12, 0.28), (-0.36, 0.56, 0.08), 8.0, 0.45, (1.0, 0.95, 0.88))


# ---------------------------------------------------------------------------
# Camera Rendering
# ---------------------------------------------------------------------------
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


def render_view(name, cam_loc, target, lens_mm=24.0):
    scene = bpy.context.scene
    cd = bpy.data.cameras.new(name)
    cd.lens = lens_mm
    cd.clip_start = 0.04
    co = bpy.data.objects.new(name, cd)
    co.location = cam_loc
    direction = Vector(target) - Vector(cam_loc)
    co.rotation_euler = direction.to_track_quat('-Z', 'Y').to_euler()
    scene.collection.objects.link(co)
    scene.camera = co
    out_path = os.path.join(RENDER_DIR, name)
    scene.render.filepath = out_path
    bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(co, do_unlink=True)
    bpy.data.cameras.remove(cd, do_unlink=True)
    print(f"[Render] Saved {out_path}")


# ---------------------------------------------------------------------------
# FBX Export (Verified Blender Z-up LHD -> Unity Y-up +Z Forward, -X Left!)
# ---------------------------------------------------------------------------
def export_object_fbx(obj, filename):
    """Exports obj to Unity FBX by rotating a temporary copy 180 deg around Z,
    then calling export_scene.fbx(axis_forward='-Z', axis_up='Y', bake_space_transform=True).
    """
    bpy.ops.object.select_all(action='DESELECT')
    dup = obj.copy()
    dup.data = obj.data.copy()
    bpy.context.scene.collection.objects.link(dup)

    # Rotate 180 deg around Z in world space so Unity's X-flip recovers exact LHD coordinates
    rot180 = Matrix.Rotation(math.pi, 4, 'Z')
    dup.data.transform(rot180 @ dup.matrix_world)
    dup.matrix_world = Matrix.Identity(4)

    xs = [v.co.x for v in dup.data.vertices]
    ys = [v.co.y for v in dup.data.vertices]
    zs = [v.co.z for v in dup.data.vertices]
    # Expected Unity bounds after rotZ(180) + axis_conv(-Z, Y) + Unity X-flip:
    # (UX, UY, UZ) = (-dup.x, dup.z, -dup.y)
    print(
        f"[FBX] {filename:38s} Expected Unity bounds: "
        f"X:[{-max(xs):6.3f},{-min(xs):6.3f}] "
        f"Y:[{min(zs):6.3f},{max(zs):6.3f}] "
        f"Z:[{-max(ys):6.3f},{-min(ys):6.3f}]"
    )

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


# ---------------------------------------------------------------------------
# Main Build Entry Point
# ---------------------------------------------------------------------------
def main():
    clear_scene()
    M = build_materials()

    # Build each exportable part in its own collection (initially placed at exact chassis coordinates for preview!)
    col_cabin = make_collection("InteriorCabin")
    col_door_l = make_collection("DoorLeftInterior")
    col_door_r = make_collection("DoorRightInterior")
    col_wheel = make_collection("SteeringWheel")
    col_seat_d = make_collection("DriverSeat")
    col_seat_p = make_collection("PassengerSeatPreview")
    col_clutch = make_collection("PedalClutch")
    col_brake = make_collection("PedalBrake")
    col_gas = make_collection("PedalGas")
    col_shifter = make_collection("GearShifterColumn")
    col_hb = make_collection("HandbrakeLever")
    col_preview = make_collection("MuseumPreviewOnly")

    build_interior_cabin(col_cabin, M)
    build_door_interior(col_door_l, -1, M)
    build_door_interior(col_door_r, 1, M)
    build_steering_wheel(col_wheel, M)
    build_driver_seat(col_seat_d, M)
    build_driver_seat(col_seat_p, M)
    build_top_hung_pedal(col_clutch, "Clutch", -0.22, -0.11, 0.072, 0.052, M)
    build_top_hung_pedal(col_brake, "Brake", -0.22, -0.11, 0.076, 0.054, M)
    build_gas_pedal(col_gas, M)
    build_column_gear_shifter(col_shifter, M)
    build_handbrake_lever(col_hb, M)
    build_museum_preview_shell(col_preview, M)

    # Join each exportable collection into a clean single multi-material object
    obj_cabin = join_collection_to_single_object(col_cabin, "Wartburg353_InteriorCabin")
    obj_door_l = join_collection_to_single_object(col_door_l, "Wartburg353_DoorLeftInterior")
    obj_door_r = join_collection_to_single_object(col_door_r, "Wartburg353_DoorRightInterior")
    obj_wheel = join_collection_to_single_object(col_wheel, "Wartburg353_BlenderSteeringWheel")
    obj_seat_d = join_collection_to_single_object(col_seat_d, "Wartburg353_BlenderDriverSeat")
    obj_seat_p = join_collection_to_single_object(col_seat_p, "PassengerSeatPreview")
    obj_clutch = join_collection_to_single_object(col_clutch, "Wartburg353_PedalClutch")
    obj_brake = join_collection_to_single_object(col_brake, "Wartburg353_PedalBrake")
    obj_gas = join_collection_to_single_object(col_gas, "Wartburg353_PedalGas")
    obj_shifter = join_collection_to_single_object(col_shifter, "Wartburg353_GearShifterColumn")
    obj_hb = join_collection_to_single_object(col_hb, "Wartburg353_HandbrakeLever")

    # Place pivoted objects at their exact real-world mounted coordinates for QA preview renders!
    obj_seat_d.location = (-0.36, -0.08, -0.04)
    obj_seat_p.location = (0.36, -0.08, -0.04)
    obj_clutch.location = (-0.48, 0.66, 0.26)
    obj_brake.location = (-0.36, 0.66, 0.26)
    obj_gas.location = (-0.22, 0.50, -0.036)
    obj_shifter.location = (-0.31, 0.33, 0.58)
    obj_hb.location = (0.00, -0.02, 0.00)

    # Save editable .blend
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_OUT)
    print(f"[Blend] Saved {BLEND_OUT}")

    # Render 3 QA views unless --skip-renders flag passed
    if "--skip-renders" not in sys.argv:
        setup_render_engine()
        render_view("blender_int_museum_angle.png", (-0.54, -0.78, 0.86), (-0.06, 0.36, 0.48), lens_mm=19.0)
        render_view("blender_int_driver_pov.png", (-0.36, -0.18, 0.84), (-0.26, 0.58, 0.52), lens_mm=20.0)
        render_view("blender_int_footwell_pedals.png", (-0.20, 0.02, 0.36), (-0.36, 0.56, 0.14), lens_mm=22.0)

    # Export FBXs unless --skip-export flag passed
    if "--skip-export" not in sys.argv:
        # Reset pivoted objects to origin (0,0,0) before FBX export so Unity rotates around exact hinges!
        obj_seat_d.location = (0.0, 0.0, 0.0)
        obj_clutch.location = (0.0, 0.0, 0.0)
        obj_brake.location = (0.0, 0.0, 0.0)
        obj_gas.location = (0.0, 0.0, 0.0)
        obj_shifter.location = (0.0, 0.0, 0.0)
        obj_hb.location = (0.0, 0.0, 0.0)

        export_object_fbx(obj_cabin, "Wartburg353_InteriorCabin.fbx")
        export_object_fbx(obj_door_l, "Wartburg353_DoorLeftInterior.fbx")
        export_object_fbx(obj_door_r, "Wartburg353_DoorRightInterior.fbx")
        export_object_fbx(obj_wheel, "Wartburg353_BlenderSteeringWheel.fbx")
        export_object_fbx(obj_seat_d, "Wartburg353_BlenderDriverSeat.fbx")
        export_object_fbx(obj_clutch, "Wartburg353_PedalClutch.fbx")
        export_object_fbx(obj_brake, "Wartburg353_PedalBrake.fbx")
        export_object_fbx(obj_gas, "Wartburg353_PedalGas.fbx")
        export_object_fbx(obj_shifter, "Wartburg353_GearShifterColumn.fbx")
        export_object_fbx(obj_hb, "Wartburg353_HandbrakeLever.fbx")
        print("[Done] Exported all 10 Wartburg 353 interior FBX meshes.")


if __name__ == "__main__":
    main()
