"""
Photo-Faithful Trabant 601 (Sachsenring P 601 S) Interior Builder for Blender 4.1+
Generates high-craft multi-material interior geometry aligned to trabant601_assembly.sculta,
renders 3 QA PNGs to scratch, saves trabant601_interior.blend, and exports 10 pivot-origined
FBX meshes for Unity (plus passenger seat preview in renders only).

Authoring Coordinate Convention (Blender Z-up, meters):
  +X = Right (Passenger)    -X = Left (Driver, LHD)
  +Y = Forward (Hood)       -Y = Rear (Trunk)
  +Z = Up (Roof)            -Z = Down (Floor)

Matches Unity Trabant601 local space via (UX=BX, UY=BZ, UZ=BY):
  Floor top: BZ = -0.06     Cabin inner width: BX = -0.64..+0.64
  Firewall:  BY = +0.62     Rear bulkhead:     BY = -1.06
  Headliner: BZ = +1.03..+1.06
  Steering hub: (-0.34, +0.26, +0.60), column tilt = 21 deg
  Gauge binnacle opening: center (-0.34, +0.44, +0.61), 0.40 x 0.12 m
  Radio DIN bay opening: center (+0.04, +0.44, +0.52), 0.184 x 0.062 m
  Driver seat base origin: (-0.34, -0.16, -0.05)
  Door hinges: L (-0.74, +0.56, +0.26), R (+0.74, +0.56, +0.26)
"""

import math
import os
import sys
import bpy
import bmesh
from mathutils import Vector, Matrix, Euler

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
REPO_ROOT = os.path.dirname(SCRIPT_DIR)
BLEND_OUT = os.path.join(REPO_ROOT, "BlenderModels", "trabant601_interior.blend")
FBX_DIR = os.path.join(REPO_ROOT, "Assets", "_Project", "Art", "Models", "Vehicles", "Trabant601")
RENDER_DIR = r"C:\Users\User\.gemini\antigravity\brain\d6273a3e-cfce-4634-8306-a561dd31d06e\scratch"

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
        "dash_black": make_mat("M_DashBlackVinyl", (0.045, 0.047, 0.050), metallic=0.02, roughness=0.56, noise_bump=0.08, noise_scale=240.0),
        "trabant_blue": make_mat("M_TrabantPaint", (0.56, 0.74, 0.83), metallic=0.06, roughness=0.24, coat=0.45),
        "chrome": make_mat("M_TrimChrome", (0.88, 0.90, 0.92), metallic=1.0, roughness=0.10),
        "bakelite": make_mat("M_BakeliteBlack", (0.032, 0.032, 0.036), metallic=0.05, roughness=0.28, coat=0.28),
        "parcel_black": make_mat("M_ParcelTrayBlack", (0.055, 0.055, 0.060), metallic=0.03, roughness=0.68),
        "ivory": make_mat("M_SteeringIvory", (0.86, 0.85, 0.80), metallic=0.04, roughness=0.28, coat=0.30),
        "trabant_seat_fabric": make_mat("M_TrabantSeatFabric", (0.28, 0.29, 0.31), metallic=0.0, roughness=0.88, noise_bump=0.18, noise_scale=320.0),
        "trabant_seat_vinyl": make_mat("M_TrabantSeatVinyl", (0.14, 0.145, 0.155), metallic=0.02, roughness=0.50, noise_bump=0.07, noise_scale=200.0),
        "trabant_door_card": make_mat("M_TrabantDoorCard", (0.52, 0.53, 0.54), metallic=0.02, roughness=0.54, noise_bump=0.09, noise_scale=220.0),
        "trabant_door_lower": make_mat("M_TrabantDoorLower", (0.18, 0.19, 0.20), metallic=0.02, roughness=0.56, noise_bump=0.08, noise_scale=200.0),
        "rubber": make_mat("M_RubberPedal", (0.04, 0.042, 0.045), metallic=0.0, roughness=0.72),
        "headliner": make_mat("M_TrabantHeadliner", (0.78, 0.79, 0.76), metallic=0.0, roughness=0.84, noise_bump=0.05, noise_scale=180.0),
        "mirror_glass": make_mat("M_MirrorGlass", (0.86, 0.90, 0.92), metallic=0.98, roughness=0.02),
        "red_knob": make_mat("M_AccentRed", (0.65, 0.11, 0.09), metallic=0.05, roughness=0.35),
        "ext_blue": make_mat("M_ExtRefBlue", (0.56, 0.74, 0.83), metallic=0.06, roughness=0.22, coat=0.5),
    }


# ---------------------------------------------------------------------------
# Geometry Helpers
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
    bmesh.ops.create_cone(bm, cap_ends=cap, cap_tris=False, segments=segs, radius1=r0, radius2=r1, depth=length)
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
    bm = bmesh.new()
    rings = []
    for r, z in profile_rz:
        ring = []
        for i in range(segs):
            a = 2.0 * math.pi * i / segs
            ring.append(bm.verts.new((r * math.cos(a), r * math.sin(a), z)))
        rings.append(ring)
    for j in range(len(rings) - 1):
        r_a, r_b = rings[j], rings[j + 1]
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
            ring.append(bm.verts.new(p + n * (math.cos(a) * radius) + b * (math.sin(a) * radius)))
        rings.append(ring)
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
# 1. INTERIOR CABIN (Dashboard, Parcel Shelf, Headliner, Pillars, Mats, Rear Bench)
# ---------------------------------------------------------------------------
def build_interior_cabin(col, M):
    # --- A. Ribbed Black Rubber Floor Mat, Low Tunnel & Firewall Insulation ---
    floor_yz = [
        (-0.98, 0.02),
        (-0.98, -0.062),
        (0.58, -0.062),
        (0.64, 0.24),
        (0.64, 0.42),
        (0.61, 0.42),
        (0.61, 0.23),
        (0.55, -0.044),
        (-0.94, -0.044),
        (-0.94, 0.02),
    ]
    add_loft_profile_x("Rubber_FloorMat", col, -0.635, 0.635, floor_yz, M["rubber"], x_segs=4, smooth=False)

    # Ribbed floor mat ridges + driver heel mat
    for side in (-1, 1):
        for r in range(7):
            add_box(f"FloorRib_{side}_{r}", col, (side * 0.34, 0.02 + r * 0.056, -0.040), (0.34, 0.014, 0.006), M["bakelite"])
        add_box(f"Sill_Scuff_{side}", col, (side * 0.625, 0.05, -0.026), (0.038, 1.18, 0.018), M["rubber"], bevel_width=0.004)
        add_box(f"KickPanel_{side}", col, (side * 0.628, 0.49, 0.20), (0.018, 0.26, 0.40), M["trabant_door_lower"], bevel_width=0.003)

    # Subtle low center tunnel (FWD flat-floor Trabant feel)
    tunnel_xz = [(-0.085, -0.046), (-0.070, 0.008), (-0.035, 0.022), (0.035, 0.022), (0.070, 0.008), (0.085, -0.046)]
    bm = bmesh.new()
    rings = [[bm.verts.new((x, y, z)) for (x, z) in tunnel_xz] for y in (-0.90, -0.25, 0.35, 0.61)]
    for s in range(len(rings) - 1):
        for i in range(len(tunnel_xz)):
            ni = (i + 1) % len(tunnel_xz)
            bm.faces.new((rings[s][i], rings[s + 1][i], rings[s + 1][ni], rings[s][ni]))
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    tm = bpy.data.meshes.new("Floor_Tunnel")
    bm.to_mesh(tm); bm.free()
    tunnel = bpy.data.objects.new("Floor_Tunnel", tm)
    tunnel.data.materials.append(M["rubber"])
    for p in tunnel.data.polygons: p.use_smooth = True
    link_obj(tunnel, col)

    add_box("Firewall_Insulation", col, (0.0, 0.605, 0.22), (1.24, 0.024, 0.44), M["parcel_black"])

    # --- B. Iconic Trabant 601 S Two-Tone Dashboard ---
    # Upper matte-black padded crash pad with open cutout for live 3D gauge cluster at (-0.34, 0.44, 0.61)!
    pad_yz = [
        (0.422, 0.548),
        (0.412, 0.578),
        (0.420, 0.640),
        (0.448, 0.668),
        (0.515, 0.682),
        (0.578, 0.675),
        (0.610, 0.548),
    ]
    add_loft_profile_x("Dash_Pad_Right", col, -0.145, 0.558, pad_yz, M["dash_black"], x_segs=4, smooth=True)
    add_loft_profile_x("Dash_Pad_Left", col, -0.558, -0.535, pad_yz, M["dash_black"], x_segs=2, smooth=True)

    # Molded overhanging instrument binnacle brow & frame around (-0.34, 0.44, 0.61)
    brow_yz = [
        (0.400, 0.662),
        (0.406, 0.682),
        (0.480, 0.690),
        (0.575, 0.676),
        (0.585, 0.654),
        (0.442, 0.660),
    ]
    add_loft_profile_x("Dash_BinnacleBrow", col, -0.545, -0.135, brow_yz, M["dash_black"], x_segs=3, smooth=True)
    add_box("Binnacle_Top", col, (-0.34, 0.436, 0.664), (0.408, 0.062, 0.016), M["bakelite"], bevel_width=0.004)
    add_box("Binnacle_Bottom", col, (-0.34, 0.432, 0.546), (0.408, 0.056, 0.018), M["bakelite"], bevel_width=0.004)
    add_box("Binnacle_Left", col, (-0.535, 0.436, 0.605), (0.020, 0.062, 0.132), M["bakelite"], bevel_width=0.004)
    add_box("Binnacle_Right", col, (-0.145, 0.436, 0.605), (0.020, 0.062, 0.132), M["bakelite"], bevel_width=0.004)
    add_box("Binnacle_BackWall", col, (-0.34, 0.515, 0.606), (0.405, 0.018, 0.132), M["bakelite"])

    # Lower pastel sky-blue painted steel dash beam (leaves open DIN radio cutout around X=+0.04, Z=0.52!)
    blue_yz = [
        (0.422, 0.546),
        (0.426, 0.456),
        (0.448, 0.432),
        (0.615, 0.432),
        (0.625, 0.546),
    ]
    add_loft_profile_x("Dash_LowerBlue_Left", col, -0.585, -0.056, blue_yz, M["trabant_blue"], x_segs=3, smooth=True)
    add_loft_profile_x("Dash_LowerBlue_Right", col, 0.136, 0.585, blue_yz, M["trabant_blue"], x_segs=3, smooth=True)
    # Thin lower blue sill under radio bay + upper brow bar above radio bay
    add_box("Dash_RadioBelow", col, (0.04, 0.522, 0.454), (0.194, 0.188, 0.048), M["trabant_blue"], bevel_width=0.003)
    add_box("Dash_RadioBack", col, (0.04, 0.560, 0.518), (0.196, 0.016, 0.095), M["bakelite"])
    add_box("Dash_RadioFrame", col, (0.04, 0.426, 0.518), (0.198, 0.018, 0.072), M["bakelite"], bevel_width=0.003)
    # Chrome strip along dash crease
    add_box("Dash_ChromeStrip", col, (0.0, 0.415, 0.548), (1.24, 0.008, 0.008), M["chrome"], bevel_width=0.002)

    # Defroster vent slots along top of black crash pad near windshield
    for side in (-1, 1):
        for i in range(4):
            add_box(f"Defrost_{side}_{i}", col, (side * (0.15 + i * 0.055), 0.545, 0.676), (0.036, 0.022, 0.005), M["bakelite"])

    # Classic Trabant piano-key rocker switches (left & center), pull choke & fuel petcock tap
    for idx, sx in enumerate((-0.555, -0.505, -0.455)):
        add_box(f"PianoSw_Frame_{idx}", col, (sx, 0.420, 0.495), (0.026, 0.018, 0.046), M["bakelite"], bevel_width=0.002)
        add_box(f"PianoSw_Key_{idx}", col, (sx, 0.408, 0.498), (0.016, 0.016, 0.026), M["ivory"] if idx == 0 else M["bakelite"], rot_deg=(-12, 0, 0), bevel_width=0.002)
    # Choke knob + red reserve fuel tap lever below center dash
    add_cylinder("Choke_Bezel", col, (-0.175, 0.422, 0.486), (-0.175, 0.410, 0.486), 0.013, 0.011, 16, M["chrome"])
    add_cylinder("Choke_Knob", col, (-0.175, 0.410, 0.486), (-0.175, 0.394, 0.486), 0.012, 0.014, 16, M["bakelite"])
    add_cylinder("FuelTap_Stem", col, (-0.105, 0.424, 0.460), (-0.105, 0.396, 0.460), 0.008, 0.008, 12, M["chrome"])
    add_box("FuelTap_Lever", col, (-0.105, 0.392, 0.448), (0.012, 0.014, 0.036), M["red_knob"], rot_deg=(0, 18, 0), bevel_width=0.002)

    # Passenger-side grab handle & open dash glovebox/cubby
    add_box("Glovebox_Bezel", col, (0.395, 0.424, 0.494), (0.300, 0.010, 0.078), M["dash_black"], bevel_width=0.002)
    add_box("Glovebox_Lid", col, (0.395, 0.421, 0.494), (0.288, 0.012, 0.068), M["trabant_blue"], bevel_width=0.003)
    add_cylinder("Glovebox_Latch", col, (0.280, 0.416, 0.496), (0.280, 0.409, 0.496), 0.009, 0.008, 14, M["chrome"])

    # Full-width black under-dash parcel shelf + heater sliders
    shelf_yz = [
        (0.418, 0.382),
        (0.414, 0.376),
        (0.418, 0.326),
        (0.610, 0.326),
        (0.610, 0.338),
        (0.432, 0.338),
        (0.428, 0.382),
    ]
    add_loft_profile_x("Dash_ParcelShelf", col, -0.615, 0.615, shelf_yz, M["parcel_black"], x_segs=4, smooth=False)
    for dx in (-0.14, 0.16, 0.40):
        add_box(f"Shelf_Divider_{dx:.2f}", col, (dx, 0.50, 0.382), (0.014, 0.155, 0.095), M["parcel_black"])
    # Heater box & 2 red/black sliders
    add_box("Heater_Box", col, (0.03, 0.515, 0.380), (0.16, 0.12, 0.088), M["parcel_black"], bevel_width=0.004)
    for si, (sx, cm) in enumerate([(-0.01, M["red_knob"]), (0.04, M["bakelite"])]):
        add_box(f"Heater_Lever_{si}", col, (sx, 0.408, 0.422 - si * 0.005), (0.014, 0.022, 0.014), cm, bevel_width=0.002)

    # Side fresh-air vent nozzles
    for side in (-1, 1):
        add_box(f"SideVent_{side}", col, (side * 0.568, 0.422, 0.592), (0.062, 0.020, 0.040), M["bakelite"], bevel_width=0.003)

    # --- C. Steering Column Shroud, Ignition Lock & Left Turn-Signal Stalk ---
    tilt_rad = math.radians(21.0)
    axis_fwd = Vector((0.0, math.cos(tilt_rad), -math.sin(tilt_rad)))
    sc = Vector((-0.34, 0.26, 0.60))
    add_cylinder("Column_ShroudUpper", col, sc + axis_fwd * 0.028, sc + axis_fwd * 0.15, 0.040, 0.044, 22, M["bakelite"])
    add_cylinder("Column_TubeLower", col, sc + axis_fwd * 0.15, sc + axis_fwd * 0.42, 0.022, 0.024, 18, M["dash_black"])
    add_box("Column_Bracket", col, (-0.34, 0.428, 0.515), (0.064, 0.058, 0.050), M["bakelite"], bevel_width=0.003)
    add_cylinder("Ignition_Lock", col, (-0.305, 0.345, 0.545), (-0.285, 0.340, 0.540), 0.014, 0.013, 14, M["chrome"])
    add_cylinder("TurnSignal_Stalk", col, (-0.382, 0.310, 0.578), (-0.495, 0.305, 0.606), 0.0045, 0.004, 12, M["chrome"])
    add_cylinder("TurnSignal_Tip", col, (-0.490, 0.305, 0.605), (-0.520, 0.304, 0.612), 0.009, 0.007, 12, M["bakelite"])
    # Dash Krückstock gear shifter grommet boss at (-0.27, 0.34, 0.55)
    add_cylinder("Shifter_DashBoss", col, (-0.27, 0.425, 0.55), (-0.27, 0.335, 0.55), 0.020, 0.018, 16, M["rubber"])

    # --- D. Light-Grey Scalloped Headliner, Roof Bows, Sun Visors & Rearview Mirror ---
    hl_xs = [-0.545, -0.46, -0.22, 0.0, 0.22, 0.46, 0.545]
    hl_ys = [-0.88, -0.58, -0.26, 0.06, 0.35]
    bm = bmesh.new()
    grid = []
    for y in hl_ys:
        row = []
        yn = (y + 0.26) / 0.62
        y_drop = -0.018 * (yn * yn)
        for x in hl_xs:
            xn = x / 0.545
            z = 1.055 - 0.028 * (xn * xn) + y_drop
            row.append(bm.verts.new((x, y, z)))
        grid.append(row)
    for j in range(len(hl_ys) - 1):
        for i in range(len(hl_xs) - 1):
            bm.faces.new((grid[j][i], grid[j][i + 1], grid[j + 1][i + 1], grid[j + 1][i]))
    bmesh.ops.solidify(bm, geom=list(bm.faces), thickness=0.012)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    hlm = bpy.data.meshes.new("Headliner")
    bm.to_mesh(hlm); bm.free()
    hl = bpy.data.objects.new("Headliner", hlm)
    hl.data.materials.append(M["headliner"])
    for p in hl.data.polygons: p.use_smooth = True
    link_obj(hl, col)

    for bow_y in (-0.58, -0.24, 0.10):
        pts = [(x, bow_y, 1.038 - 0.026 * (x / 0.52) ** 2) for x in (-0.52, -0.26, 0.0, 0.26, 0.52)]
        add_tube_along_points(f"RoofBow_{bow_y:.2f}", col, pts, 0.008, 10, M["headliner"])

    for side in (-1, 1):
        add_box(f"SunVisor_{side}", col, (side * 0.255, 0.31, 0.992), (0.34, 0.016, 0.106), M["headliner"], rot_deg=(36, 0, 0), bevel_width=0.006, smooth=True)
        add_cylinder(f"SunVisor_Rod_{side}", col, (side * 0.44, 0.33, 1.026), (side * 0.39, 0.33, 1.026), 0.005, 0.005, 10, M["chrome"])
        # Inner A, B, C pillar trims
        add_tube_along_points(f"Pillar_A_{side}", col, [(side * 0.555, 0.54, 0.58), (side * 0.540, 0.43, 0.80), (side * 0.515, 0.33, 1.01)], 0.022, 10, M["headliner"])
        add_tube_along_points(f"Pillar_B_{side}", col, [(side * 0.63, -0.275, 0.0), (side * 0.625, -0.275, 0.55), (side * 0.565, -0.275, 0.82), (side * 0.535, -0.275, 1.01)], 0.026, 10, M["headliner"])
        add_tube_along_points(f"Pillar_C_{side}", col, [(side * 0.615, -0.96, 0.55), (side * 0.565, -0.88, 0.82), (side * 0.525, -0.82, 1.01)], 0.032, 10, M["headliner"])
        add_box(f"DomeLamp_{side}", col, (side * 0.522, -0.27, 0.96), (0.016, 0.062, 0.028), M["ivory"], bevel_width=0.004)

    # Center rearview mirror
    add_box("Rearview_Base", col, (0.0, 0.34, 1.028), (0.040, 0.028, 0.016), M["bakelite"], bevel_width=0.003)
    add_cylinder("Rearview_Stem", col, (0.0, 0.338, 1.020), (0.0, 0.326, 0.958), 0.0055, 0.005, 12, M["bakelite"])
    add_box("Rearview_Housing", col, (0.0, 0.318, 0.950), (0.185, 0.020, 0.052), M["bakelite"], bevel_width=0.006, smooth=True)
    add_box("Rearview_Glass", col, (0.0, 0.307, 0.950), (0.172, 0.004, 0.042), M["mirror_glass"])

    # --- E. Rear Quarter Side Trim Panels ---
    for side in (-1, 1):
        ix = side * 0.618
        add_box(f"RQ_Sill_{side}", col, (side * 0.635, -0.60, 0.565), (0.044, 0.68, 0.054), M["trabant_blue"], bevel_width=0.005)
        add_box(f"RQ_Card_{side}", col, (ix, -0.60, 0.25), (0.020, 0.68, 0.56), M["trabant_door_card"], bevel_width=0.004)
        for rib in range(6):
            add_box(f"RQ_Rib_{side}_{rib}", col, (ix - side * 0.011, -0.60, 0.08 + rib * 0.068), (0.005, 0.64, 0.006), M["trabant_door_lower"])
        add_box(f"RQ_Armrest_{side}", col, (ix - side * 0.028, -0.58, 0.42), (0.042, 0.28, 0.036), M["bakelite"], bevel_width=0.010, smooth=True)

    # --- F. Pleated Rear Bench Seat & Rear Parcel Shelf ---
    add_box("RearSeat_BaseSkirt", col, (0.0, -0.56, 0.045), (1.18, 0.28, 0.16), M["trabant_seat_vinyl"], bevel_width=0.018, smooth=True)
    for p in range(5):
        add_box(f"RearSeat_Cush_{p}", col, (0.0, -0.44 - p * 0.078, 0.155 - p * 0.008), (1.16, 0.074, 0.112), M["trabant_seat_fabric"], bevel_width=0.018, smooth=True)
    add_box("RearSeat_BackShell", col, (0.0, -0.94, 0.41), (1.16, 0.095, 0.46), M["trabant_seat_vinyl"], rot_deg=(-14, 0, 0), bevel_width=0.018, smooth=True)
    for p in range(5):
        t = p / 4.0
        add_box(f"RearSeat_BackPleat_{p}", col, (0.0, -0.85 - t * 0.095, 0.24 + t * 0.36), (1.14, 0.082, 0.078), M["trabant_seat_fabric"], rot_deg=(-14, 0, 0), bevel_width=0.020, smooth=True)
    add_cylinder("RearSeat_TopRoll", col, (-0.56, -0.96, 0.64), (0.56, -0.96, 0.64), 0.056, 0.056, 18, M["trabant_seat_fabric"])
    add_box("Rear_ParcelShelf", col, (0.0, -0.95, 0.59), (1.12, 0.20, 0.022), M["parcel_black"], bevel_width=0.004)


# ---------------------------------------------------------------------------
# 2. FRONT DOOR INTERIOR CARDS (Authored in chassis space; mounted at -hingePos in Unity!)
# ---------------------------------------------------------------------------
def build_door_interior(col, side, M):
    ix = side * 0.638
    # Pastel blue painted steel upper beltline rail
    add_box(f"DoorInt_UpperSill_{side}", col, (side * 0.658, 0.16, 0.565), (0.050, 0.77, 0.058), M["trabant_blue"], bevel_width=0.006, smooth=True)
    # Two-tone grey embossed vinyl upper card + charcoal lower kick band
    add_box(f"DoorInt_CardUpper_{side}", col, (ix, 0.16, 0.35), (0.020, 0.76, 0.36), M["trabant_door_card"], bevel_width=0.004)
    add_box(f"DoorInt_CardLower_{side}", col, (ix, 0.16, 0.06), (0.022, 0.76, 0.24), M["trabant_door_lower"], bevel_width=0.004)
    for rib in range(5):
        add_box(f"DoorInt_Rib_{side}_{rib}", col, (ix - side * 0.011, 0.16, 0.22 + rib * 0.062), (0.005, 0.72, 0.006), M["trabant_door_lower"])
    # Open lower map pocket
    add_box(f"DoorInt_Pocket_{side}", col, (ix - side * 0.028, 0.10, 0.085), (0.036, 0.44, 0.115), M["bakelite"], bevel_width=0.008, smooth=True)
    # Padded black armrest/pull handle (positioned aft of Y=0.34 so WindowCrank zone at Y=0.34 stays clean!)
    add_box(f"DoorInt_Armrest_{side}", col, (ix - side * 0.042, 0.02, 0.375), (0.056, 0.245, 0.040), M["bakelite"], bevel_width=0.014, smooth=True)
    # Interior chrome latch trigger & lock pin
    add_box(f"DoorInt_Latch_{side}", col, (ix - side * 0.016, 0.39, 0.545), (0.016, 0.064, 0.014), M["chrome"], bevel_width=0.002)
    add_cylinder(f"DoorInt_LockPin_{side}", col, (side * 0.646, -0.18, 0.585), (side * 0.646, -0.18, 0.618), 0.006, 0.005, 10, M["chrome"])


# ---------------------------------------------------------------------------
# 3. LATE-MODEL TRABANT 601 S STEERING WHEEL (Origin (0,0,0), Rim in Blender XZ plane!)
# ---------------------------------------------------------------------------
def build_steering_wheel(col, M):
    R = 0.172
    segs = 44
    rim_pts = [(R * math.cos(2.0 * math.pi * i / segs), -0.028, R * math.sin(2.0 * math.pi * i / segs)) for i in range(segs)]
    add_tube_along_points("SW_Rim", col, rim_pts, 0.0145, 16, M["bakelite"], closed=True)
    # Classic matte-black Trabant 4-spoke dished hub (facing -Y driver, spin axis +Y!)
    add_cylinder("SW_Hub", col, (0, 0.028, 0), (0, -0.018, 0), 0.046, 0.042, 24, M["bakelite"])
    add_box("SW_HornPad", col, (0, -0.022, -0.004), (0.140, 0.020, 0.066), M["dash_black"], bevel_width=0.008, smooth=True)
    # Center silver Sachsenring-style ring emblem
    add_cylinder("SW_Emblem", col, (0, -0.032, -0.004), (0, -0.035, -0.004), 0.017, 0.017, 18, M["chrome"])
    # 2 main horizontal spokes + 2 lower angled spokes (tucked flush behind horn pad)
    for side in (-1, 1):
        add_box(f"SW_SpokeH_{side}", col, (side * 0.112, -0.016, 0.004), (0.125, 0.014, 0.028), M["bakelite"], rot_deg=(0, side * 6, side * 8), bevel_width=0.004)
        add_box(f"SW_SpokeL_{side}", col, (side * 0.064, -0.014, -0.094), (0.024, 0.013, 0.148), M["bakelite"], rot_deg=(0, side * 26, 0), bevel_width=0.004)


# ---------------------------------------------------------------------------
# 4. TRABANT 601 BUCKET SEAT WITH ICONIC HOLLOW OPEN-FRAME HEADREST!
#    (Matches the unmistakable open trapezoidal headrest with center strut in user photo!)
# ---------------------------------------------------------------------------
def build_driver_seat(col, M):
    for side in (-1, 1):
        add_box(f"Seat_Runner_{side}", col, (side * 0.16, 0.0, 0.016), (0.026, 0.42, 0.026), M["bakelite"], bevel_width=0.003)
        add_cylinder(f"Seat_LegF_{side}", col, (side * 0.16, 0.15, 0.025), (side * 0.16, 0.16, 0.135), 0.011, 0.011, 12, M["bakelite"])
        add_cylinder(f"Seat_LegR_{side}", col, (side * 0.16, -0.14, 0.025), (side * 0.16, -0.15, 0.115), 0.011, 0.011, 12, M["bakelite"])

    # Dark vinyl side bolster shell
    add_box("Seat_CushionBase", col, (0.0, 0.02, 0.150), (0.46, 0.44, 0.100), M["trabant_seat_vinyl"], bevel_width=0.022, smooth=True)
    for side in (-1, 1):
        add_box(f"Seat_CushBolster_{side}", col, (side * 0.195, 0.03, 0.215), (0.072, 0.42, 0.068), M["trabant_seat_vinyl"], bevel_width=0.020, smooth=True)
    # 5 charcoal woven cloth cushion pleats
    for p in range(5):
        add_box(f"Seat_CushPleat_{p}", col, (0.0, 0.185 - p * 0.076, 0.214 - p * 0.006), (0.34, 0.072, 0.056), M["trabant_seat_fabric"], bevel_width=0.016, smooth=True)

    # Reclined backrest shell + side bolsters + cloth center pleats
    add_box("Seat_BackShell", col, (0.0, -0.215, 0.445), (0.45, 0.080, 0.47), M["trabant_seat_vinyl"], rot_deg=(-16, 0, 0), bevel_width=0.022, smooth=True)
    for side in (-1, 1):
        add_box(f"Seat_BackBolster_{side}", col, (side * 0.192, -0.205, 0.445), (0.068, 0.088, 0.46), M["trabant_seat_vinyl"], rot_deg=(-16, 0, 0), bevel_width=0.020, smooth=True)
        add_cylinder(f"Seat_ReclineKnob_{side}", col, (side * 0.238, -0.155, 0.20), (side * 0.258, -0.155, 0.20), 0.026, 0.024, 16, M["bakelite"])
    for p in range(6):
        t = p / 5.0
        add_box(f"Seat_BackPleat_{p}", col, (0.0, -0.150 - t * 0.112, 0.255 + t * 0.375), (0.33, 0.074, 0.068), M["trabant_seat_fabric"], rot_deg=(-16, 0, 0), bevel_width=0.018, smooth=True)

    # Top bolster roll
    add_cylinder("Seat_TopRoll", col, (-0.210, -0.280, 0.662), (0.210, -0.280, 0.662), 0.058, 0.058, 20, M["trabant_seat_vinyl"])

    # ICONIC TRABANT 601 HOLLOW OPEN-FRAME TRAPEZOIDAL HEADREST WITH CENTER STRUT!
    # Clearly visible through the windows in the user's reference photo!
    hr_y = -0.305
    hr_bot = 0.720
    hr_top = 0.875
    # Twin chrome/black mounting posts
    for side in (-1, 1):
        add_cylinder(f"Seat_HRPost_{side}", col, (side * 0.072, -0.280, 0.665), (side * 0.072, hr_y, hr_bot + 0.02), 0.007, 0.007, 12, M["bakelite"])
    # Swept trapezoidal molded matte-black rubber/foam outer frame (hollow interior!)
    hr_loop = [
        (-0.118, hr_y, hr_bot),
        (0.118, hr_y, hr_bot),
        (0.096, hr_y - 0.024, hr_top),
        (-0.096, hr_y - 0.024, hr_top),
    ]
    add_tube_along_points("Seat_HRFrame", col, hr_loop, 0.018, 14, M["rubber"], closed=True)
    # Signature vertical center strut dividing the hollow trapezoid into two windows!
    add_box("Seat_HRCenterStrut", col, (0.0, hr_y - 0.012, (hr_bot + hr_top) * 0.5), (0.030, 0.034, hr_top - hr_bot + 0.008), M["rubber"], rot_deg=(-9, 0, 0), bevel_width=0.008, smooth=True)


# ---------------------------------------------------------------------------
# 5. 5 PIVOT-ORIGINED ANIMATED CONTROLS (Exact mechanical pivot at (0,0,0)!)
# ---------------------------------------------------------------------------
def build_top_hung_pedal(col, name, arm_drop_z, arm_back_y, pad_w, pad_h, M):
    pts = [(0.0, 0.0, 0.0), (0.0, arm_back_y * 0.36, arm_drop_z * 0.34), (0.0, arm_back_y * 0.78, arm_drop_z * 0.76), (0.0, arm_back_y, arm_drop_z)]
    add_tube_along_points(f"{name}_Arm", col, pts, 0.008, 12, M["bakelite"])
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=20, radius1=0.5, radius2=0.5, depth=1.0)
    bmesh.ops.scale(bm, vec=(pad_w, pad_h, 0.014), verts=bm.verts)
    bmesh.ops.bevel(bm, geom=list(bm.edges), offset=0.003, segments=2, affect='EDGES', clamp_overlap=True)
    pm = bpy.data.meshes.new(f"{name}_Pad")
    bm.to_mesh(pm); bm.free()
    pad = bpy.data.objects.new(f"{name}_Pad", pm)
    pad.location = (0.0, arm_back_y - 0.010, arm_drop_z)
    pad.rotation_euler = Euler((math.radians(68), 0.0, 0.0), 'XYZ')
    pad.data.materials.append(M["rubber"])
    for p in pad.data.polygons: p.use_smooth = True
    link_obj(pad, col)
    for r in range(3):
        add_box(f"{name}_Rib_{r}", col, (0.0, arm_back_y - 0.017 + (r - 1) * 0.004, arm_drop_z - pad_h * 0.24 + r * pad_h * 0.24), (pad_w * 0.74, 0.005, 0.005), M["bakelite"], rot_deg=(-22, 0, 0))


def build_gas_pedal(col, M):
    add_box("Gas_HingeBase", col, (0.0, 0.0, 0.010), (0.042, 0.034, 0.016), M["bakelite"], bevel_width=0.003)
    add_box("Gas_OrganBlade", col, (0.0, 0.062, 0.106), (0.038, 0.015, 0.224), M["rubber"], rot_deg=(-30, 0, 0), bevel_width=0.005, smooth=True)
    for r in range(7):
        t = (r + 1) / 8.0
        add_box(f"Gas_Rib_{r}", col, (0.0, 0.124 * t - 0.008, 0.212 * t + 0.004), (0.030, 0.005, 0.005), M["bakelite"], rot_deg=(-30, 0, 0))


def build_column_gear_shifter(col, M):
    """Iconic Trabant 601 Krückstock (umbrella-handle) dash-mounted shifter! Origin at dash boss (0,0,0)."""
    pts = [
        (0.0, 0.0, 0.0),
        (0.025, -0.055, -0.004),
        (0.068, -0.115, 0.006),
        (0.110, -0.145, 0.022),
    ]
    add_tube_along_points("Shifter_ChromeRod", col, pts, 0.0055, 14, M["chrome"])
    # Curved downward black Bakelite umbrella/cane handle grip!
    grip_pts = [
        (0.108, -0.144, 0.022),
        (0.126, -0.156, 0.018),
        (0.132, -0.160, -0.008),
        (0.128, -0.162, -0.048),
    ]
    add_tube_along_points("Shifter_KruckstockGrip", col, grip_pts, 0.0135, 16, M["bakelite"])


def build_handbrake_lever(col, M):
    add_cylinder("HB_Arm", col, (0.0, 0.0, 0.0), (0.0, 0.22, 0.088), 0.0085, 0.0085, 14, M["bakelite"])
    add_cylinder("HB_Grip", col, (0.0, 0.19, 0.076), (0.0, 0.285, 0.114), 0.016, 0.014, 16, M["rubber"])
    add_cylinder("HB_Button", col, (0.0, 0.283, 0.113), (0.0, 0.300, 0.120), 0.007, 0.006, 12, M["chrome"])
    add_box("HB_Boot", col, (0.0, 0.02, 0.018), (0.052, 0.10, 0.040), M["rubber"], bevel_width=0.010, smooth=True)


# ---------------------------------------------------------------------------
# 6. QA Preview Environment (EXCLUDED from FBX exports!)
# ---------------------------------------------------------------------------
def build_preview_env(col, M):
    add_box("Prev_Hood", col, (0.0, 1.15, 0.56), (1.06, 1.00, 0.06), M["ext_blue"], rot_deg=(-3, 0, 0))
    add_box("Prev_RoofCap", col, (0.0, -0.26, 1.08), (1.10, 1.16, 0.03), M["ext_blue"])
    add_box("Prev_Floor", col, (0.0, 0.0, -0.35), (12.0, 12.0, 0.04), M["headliner"])
    for side in (-1, 1):
        add_box(f"Prev_DoorSkin_{side}", col, (side * 0.70, 0.16, 0.26), (0.02, 0.78, 0.62), M["ext_blue"])

    def add_area(name, loc, target, energy, size, color=(1.0, 0.98, 0.94)):
        ld = bpy.data.lights.new(name, 'AREA')
        ld.energy = energy
        ld.size = size
        ld.color = color
        lo = bpy.data.objects.new(name, ld)
        lo.location = loc
        lo.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
        link_obj(lo, col)

    add_area("Key_Windshield", (0.2, 2.0, 1.5), (-0.1, 0.2, 0.5), 140.0, 2.0, (1.0, 0.97, 0.92))
    add_area("Fill_LeftDoor", (-2.0, -0.1, 1.1), (0.0, 0.1, 0.55), 110.0, 1.9, (0.94, 0.97, 1.0))
    add_area("Fill_RightDoor", (2.0, 0.1, 1.1), (-0.2, 0.2, 0.45), 65.0, 1.8, (1.0, 0.96, 0.88))
    add_area("Rim_Rear", (-0.5, -1.9, 1.05), (-0.1, 0.1, 0.55), 55.0, 1.5, (0.95, 0.96, 1.0))
    add_area("Footwell_Fill", (-0.20, 0.05, 0.26), (-0.34, 0.50, 0.08), 8.0, 0.45, (1.0, 0.95, 0.88))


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


def render_view(name, cam_loc, target, lens_mm=22.0):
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
    col_preview = make_collection("PreviewOnly")

    build_interior_cabin(col_cabin, M)
    build_door_interior(col_door_l, -1, M)
    build_door_interior(col_door_r, 1, M)
    build_steering_wheel(col_wheel, M)
    build_driver_seat(col_seat_d, M)
    build_driver_seat(col_seat_p, M)
    build_top_hung_pedal(col_clutch, "Clutch", -0.21, -0.10, 0.068, 0.048, M)
    build_top_hung_pedal(col_brake, "Brake", -0.21, -0.10, 0.072, 0.050, M)
    build_gas_pedal(col_gas, M)
    build_column_gear_shifter(col_shifter, M)
    build_handbrake_lever(col_hb, M)
    build_preview_env(col_preview, M)

    obj_cabin = join_collection_to_single_object(col_cabin, "Trabant601_InteriorCabin")
    obj_door_l = join_collection_to_single_object(col_door_l, "Trabant601_DoorLeftInterior")
    obj_door_r = join_collection_to_single_object(col_door_r, "Trabant601_DoorRightInterior")
    obj_wheel = join_collection_to_single_object(col_wheel, "Trabant601_SteeringWheel")
    obj_seat_d = join_collection_to_single_object(col_seat_d, "Trabant601_DriverSeat")
    obj_seat_p = join_collection_to_single_object(col_seat_p, "PassengerSeatPreview")
    obj_clutch = join_collection_to_single_object(col_clutch, "Trabant601_PedalClutch")
    obj_brake = join_collection_to_single_object(col_brake, "Trabant601_PedalBrake")
    obj_gas = join_collection_to_single_object(col_gas, "Trabant601_PedalGas")
    obj_shifter = join_collection_to_single_object(col_shifter, "Trabant601_GearShifterColumn")
    obj_hb = join_collection_to_single_object(col_hb, "Trabant601_HandbrakeLever")

    # Place pivoted objects at mounted positions for QA renders!
    obj_wheel.location = (-0.34, 0.26, 0.60)
    obj_wheel.rotation_euler = Euler((math.radians(-21.0), 0.0, 0.0), 'XYZ')
    obj_seat_d.location = (-0.34, -0.16, -0.05)
    obj_seat_p.location = (0.34, -0.16, -0.05)
    obj_clutch.location = (-0.46, 0.58, 0.24)
    obj_brake.location = (-0.34, 0.58, 0.24)
    obj_gas.location = (-0.21, 0.46, -0.05)
    obj_shifter.location = (-0.27, 0.34, 0.55)
    obj_hb.location = (0.00, -0.08, -0.04)

    bpy.ops.wm.save_as_mainfile(filepath=BLEND_OUT)
    print(f"[Blend] Saved {BLEND_OUT}")

    if "--skip-renders" not in sys.argv:
        setup_render_engine()
        render_view("trabant_int_overview.png", (-0.50, -0.78, 0.88), (-0.04, 0.34, 0.48), lens_mm=18.0)
        render_view("trabant_int_driver_pov.png", (-0.34, -0.16, 0.84), (-0.24, 0.54, 0.52), lens_mm=19.0)
        render_view("trabant_int_pedals.png", (-0.18, 0.00, 0.34), (-0.34, 0.52, 0.14), lens_mm=21.0)

    if "--skip-export" not in sys.argv:
        # Reset pivoted objects to origin (0,0,0) before FBX export!
        for o in (obj_wheel, obj_seat_d, obj_clutch, obj_brake, obj_gas, obj_shifter, obj_hb):
            o.location = (0.0, 0.0, 0.0)
            o.rotation_euler = (0.0, 0.0, 0.0)

        export_object_fbx(obj_cabin, "Trabant601_InteriorCabin.fbx")
        export_object_fbx(obj_door_l, "Trabant601_DoorLeftInterior.fbx")
        export_object_fbx(obj_door_r, "Trabant601_DoorRightInterior.fbx")
        export_object_fbx(obj_wheel, "Trabant601_SteeringWheel.fbx")
        export_object_fbx(obj_seat_d, "Trabant601_DriverSeat.fbx")
        export_object_fbx(obj_clutch, "Trabant601_PedalClutch.fbx")
        export_object_fbx(obj_brake, "Trabant601_PedalBrake.fbx")
        export_object_fbx(obj_gas, "Trabant601_PedalGas.fbx")
        export_object_fbx(obj_shifter, "Trabant601_GearShifterColumn.fbx")
        export_object_fbx(obj_hb, "Trabant601_HandbrakeLever.fbx")
        print("[Done] Exported all 10 Trabant 601 interior FBX meshes.")


if __name__ == "__main__":
    main()
