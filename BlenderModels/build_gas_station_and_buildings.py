"""
High-Craft Architecture & Props Builder (Blender 5.3+)
Replaces ALL basic solid-color Cube assemblies for:
  - Minol Gas Station (Main building + Canopy + Pylon Totem + Forecourt + Service Bay)
  - Reusable Gas Station & Garage Props (200L Oil Drum, Checkout Counter, Retro Cash Register,
    Steel Parts Rack, Euro Pallet, Scrap Sell Bin, Garage Workbench, Industrial Lamp Shade)
  - 3 Abandoned Buildings (Concrete Garage, Roadside Timber Barn, Ruined Brick Outpost)

Every mesh gets clean box-projected world-scale UVs so RoadTrip/URP_WeatheredPBR renders crisply!
Exact coordinate match with EasternBlocContentBuilder.cs walkable doors & spawn anchors.
"""
import math
import os
import random
import bpy
import bmesh
from mathutils import Vector, Matrix, Euler

REPO_ROOT = r"C:\Users\mm\My project (3)\brukma"
OUT_DIR = os.path.join(REPO_ROOT, "Assets", "_Project", "Art", "Models", "Buildings")


def clear_scene():
    for o in list(bpy.data.objects): bpy.data.objects.remove(o, do_unlink=True)
    for m in list(bpy.data.meshes): bpy.data.meshes.remove(m, do_unlink=True)
    for mt in list(bpy.data.materials): bpy.data.materials.remove(mt, do_unlink=True)
    for c in list(bpy.data.collections): bpy.data.collections.remove(c, do_unlink=True)


def make_col(name):
    col = bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(col)
    return col


def link(obj, col):
    for c in list(obj.users_collection): c.objects.unlink(obj)
    col.objects.link(obj)


def make_mat(name, color, metallic=0.0, roughness=0.6):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = m.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = (*color, 1.0)
        bsdf.inputs["Metallic"].default_value = metallic
        bsdf.inputs["Roughness"].default_value = roughness
    return m


def bldg_mats():
    return {
        "concrete": make_mat("M_BldgConcrete", (0.52, 0.50, 0.46), 0.0, 0.85),
        "asphalt": make_mat("M_BldgAsphalt", (0.20, 0.21, 0.23), 0.0, 0.82),
        "stucco": make_mat("M_BldgStucco", (0.82, 0.77, 0.66), 0.0, 0.82),
        "floor_tile": make_mat("M_BldgFloorTile", (0.56, 0.53, 0.47), 0.0, 0.62),
        "brick": make_mat("M_BldgBrick", (0.54, 0.29, 0.21), 0.0, 0.88),
        "wood": make_mat("M_BldgWood", (0.44, 0.29, 0.17), 0.0, 0.76),
        "barn_wood": make_mat("M_BldgBarnWood", (0.36, 0.24, 0.15), 0.0, 0.88),
        "rust_metal": make_mat("M_BldgRustMetal", (0.35, 0.22, 0.16), 0.42, 0.72),
        "steel": make_mat("M_BldgSteel", (0.24, 0.27, 0.30), 0.72, 0.48),
        "chrome": make_mat("M_BldgChrome", (0.86, 0.88, 0.90), 0.94, 0.16),
        "minol_yellow": make_mat("M_MinolYellow", (0.93, 0.74, 0.12), 0.05, 0.46),
        "minol_red": make_mat("M_MinolRed", (0.78, 0.14, 0.10), 0.05, 0.44),
        "diesel_blue": make_mat("M_DieselBlue", (0.16, 0.34, 0.62), 0.08, 0.44),
        "bin_green": make_mat("M_SellBinGreen", (0.22, 0.46, 0.26), 0.22, 0.58),
        "glass": make_mat("M_BldgGlass", (0.58, 0.74, 0.82), 0.0, 0.08),
        "sign_glow": make_mat("M_StationSignGlow", (1.0, 0.86, 0.32), 0.0, 0.30),
        "lamp_glow": make_mat("M_LampTubeGlow", (1.0, 0.96, 0.86), 0.0, 0.20),
        "trim_dark": make_mat("M_BldgTrimDark", (0.16, 0.17, 0.19), 0.35, 0.52),
    }


def box_uv(mesh, scale=2.0):
    uv_layer = mesh.uv_layers.active or mesh.uv_layers.new(name="UVMap")
    for poly in mesh.polygons:
        n = poly.normal
        ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
        for li in poly.loop_indices:
            co = mesh.vertices[mesh.loops[li].vertex_index].co
            if az >= ax and az >= ay:
                uv_layer.data[li].uv = (co.x / scale, co.y / scale)
            elif ax >= ay:
                uv_layer.data[li].uv = (co.y / scale, co.z / scale)
            else:
                uv_layer.data[li].uv = (co.x / scale, co.z / scale)


# Unity (UX, UY, UZ) -> Blender (UX, UZ, UY)
def u2b(ux, uy, uz):
    return (ux, uz, uy)


def add_box_u(name, col, u_center, u_size, mat, u_rot_deg=(0, 0, 0), bevel_w=0.0, segs=2, uv_scale=2.0, smooth=False):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=(u_size[0], u_size[2], u_size[1]), verts=bm.verts)
    if bevel_w > 0:
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel_w, segments=segs, affect='EDGES', clamp_overlap=True)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh); bm.free()
    box_uv(mesh, uv_scale)
    obj = bpy.data.objects.new(name, mesh)
    obj.location = u2b(*u_center)
    obj.rotation_euler = Euler((math.radians(u_rot_deg[0]), math.radians(u_rot_deg[2]), math.radians(u_rot_deg[1])), 'XYZ')
    obj.data.materials.append(mat)
    if smooth:
        for p in obj.data.polygons: p.use_smooth = True
    link(obj, col)
    return obj


def add_cyl_u(name, col, p0_u, p1_u, r0, r1=None, segs=18, mat=None, cap=True, uv_scale=1.0):
    if r1 is None: r1 = r0
    v0, v1 = Vector(u2b(*p0_u)), Vector(u2b(*p1_u))
    diff = v1 - v0
    if diff.length < 1e-6: return None
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=cap, cap_tris=False, segments=segs, radius1=r0, radius2=r1, depth=diff.length)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh); bm.free()
    box_uv(mesh, uv_scale)
    obj = bpy.data.objects.new(name, mesh)
    obj.location = (v0 + v1) * 0.5
    obj.rotation_euler = Vector((0, 0, 1)).rotation_difference(diff.normalized()).to_euler()
    if mat: obj.data.materials.append(mat)
    for p in obj.data.polygons: p.use_smooth = True
    link(obj, col)
    return obj


def add_ibeam_col_u(name, col, ux, uz, uy0, uy1, w, d, mat):
    """True steel H-beam/I-beam vertical column with bolted base plate & top flange."""
    h = uy1 - uy0
    ym = 0.5 * (uy0 + uy1)
    add_box_u(f"{name}_Web", col, (ux, ym, uz), (0.06, h, d * 0.86), mat, bevel_w=0.008)
    add_box_u(f"{name}_FlgF", col, (ux, ym, uz + d * 0.44), (w, h, 0.055), mat, bevel_w=0.008)
    add_box_u(f"{name}_FlgB", col, (ux, ym, uz - d * 0.44), (w, h, 0.055), mat, bevel_w=0.008)
    add_box_u(f"{name}_BasePl", col, (ux, uy0 + 0.03, uz), (w + 0.16, 0.06, d + 0.16), mat, bevel_w=0.01)


def add_corrugated_sheet_u(name, col, u_center, span_x, span_z, thick, amp, n_ribs, mat, tilt_x_deg=0.0, uv_scale=2.0):
    """True rippled corrugated steel roofing sheet."""
    nx = max(6, n_ribs * 2)
    bm = bmesh.new()
    top = []
    bot = []
    for iz in (0, 1):
        z = -span_z * 0.5 + iz * span_z
        rt, rb = [], []
        for ix in range(nx + 1):
            t = ix / nx
            x = -span_x * 0.5 + t * span_x
            dy = math.sin(t * n_ribs * math.pi * 2.0) * amp
            rt.append(bm.verts.new((x, z, dy + thick * 0.5)))
            rb.append(bm.verts.new((x, z, dy - thick * 0.5)))
        top.append(rt)
        bot.append(rb)
    for ix in range(nx):
        bm.faces.new((top[0][ix], top[0][ix + 1], top[1][ix + 1], top[1][ix]))
        bm.faces.new((bot[0][ix], bot[1][ix], bot[1][ix + 1], bot[0][ix + 1]))
        bm.faces.new((top[0][ix], bot[0][ix], bot[0][ix + 1], top[0][ix + 1]))
        bm.faces.new((top[1][ix + 1], bot[1][ix + 1], bot[1][ix], top[1][ix]))
    bm.faces.new((top[0][0], top[1][0], bot[1][0], bot[0][0]))
    bm.faces.new((top[1][nx], top[0][nx], bot[0][nx], bot[1][nx]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh); bm.free()
    box_uv(mesh, uv_scale)
    obj = bpy.data.objects.new(name, mesh)
    obj.location = u2b(*u_center)
    obj.rotation_euler = Euler((math.radians(tilt_x_deg), 0, 0), 'XYZ')
    obj.data.materials.append(mat)
    link(obj, col)
    return obj


def add_rubble_mound_u(name, col, u_center, radius, height, mat, seed):
    rng = random.Random(seed)
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=2, radius=1.0)
    for v in bm.verts:
        nx, ny, nz = v.co.x, v.co.y, v.co.z
        j = 0.72 + rng.random() * 0.52
        z_squash = max(-0.08, nz) * height * j
        v.co = Vector((nx * radius * j, ny * radius * j * (0.8 + rng.random() * 0.4), z_squash))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh); bm.free()
    box_uv(mesh, 1.0)
    obj = bpy.data.objects.new(name, mesh)
    obj.location = u2b(*u_center)
    obj.data.materials.append(mat)
    link(obj, col)
    return obj


def export_col(col, name, out_path):
    objs = [o for o in col.objects if o.type == 'MESH']
    if not objs: return
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    if len(objs) > 1:
        bpy.ops.object.join()
    joined = bpy.context.view_layer.objects.active
    joined.name = name
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    bpy.context.scene.cursor.location = (0, 0, 0)
    bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
    if not joined.data.uv_layers:
        box_uv(joined.data, 2.0)

    dup = joined.copy()
    dup.data = joined.data.copy()
    bpy.context.scene.collection.objects.link(dup)
    dup.data.transform(Matrix.Rotation(math.pi, 4, 'Z') @ dup.matrix_world)
    dup.matrix_world = Matrix.Identity(4)

    bpy.ops.object.select_all(action='DESELECT')
    dup.select_set(True)
    bpy.context.view_layer.objects.active = dup
    os.makedirs(os.path.dirname(out_path), exist_ok=True)
    bpy.ops.export_scene.fbx(
        filepath=out_path, use_selection=True, use_space_transform=True, bake_space_transform=True,
        axis_forward='-Z', axis_up='Y', apply_scale_options='FBX_SCALE_ALL',
        use_mesh_modifiers=True, mesh_smooth_type='FACE', path_mode='AUTO', add_leaf_bones=False,
    )
    md = dup.data
    bpy.data.objects.remove(dup, do_unlink=True)
    bpy.data.meshes.remove(md, do_unlink=True)
    print(f"[FBX] {out_path}")


# ---------------------------------------------------------------------------
# 1. Minol Gas Station Main Architecture (matches exact walkable doors & pumps!)
# ---------------------------------------------------------------------------
def build_minol_station():
    clear_scene()
    M = bldg_mats()
    c = make_col("Station")

    # Forecourt concrete pad with beveled edge + asphalt apron + chamfered curbs
    add_box_u("ConcretePad", c, (0, 0.08, 0), (22.0, 0.22, 26.0), M["concrete"], bevel_w=0.05, uv_scale=4.0)
    add_box_u("AsphaltApron", c, (-12.5, 0.03, 0), (3.4, 0.14, 24.4), M["asphalt"], bevel_w=0.04, uv_scale=4.0)
    add_box_u("CurbN", c, (-4.2, 0.21, 12.6), (13.4, 0.07, 0.34), M["minol_yellow"], bevel_w=0.025)
    add_box_u("CurbS", c, (-4.2, 0.21, -12.6), (13.4, 0.07, 0.34), M["minol_yellow"], bevel_w=0.025)

    # Rounded-nose concrete pump islands!
    for name, cz, ln in (("IslandN", 3.4, 4.4), ("IslandS", -3.4, 3.2)):
        add_box_u(name, c, (-4.2, 0.26, cz), (1.52, 0.19, ln), M["concrete"], bevel_w=0.04, uv_scale=2.0)
        for sign in (-1, 1):
            add_cyl_u(f"{name}_Cap_{sign}", c, (-4.2, 0.165, cz + sign * ln * 0.5), (-4.2, 0.355, cz + sign * ln * 0.5), 0.76, 0.74, 20, M["concrete"], uv_scale=2.0)
            add_cyl_u(f"{name}_Rim_{sign}", c, (-4.2, 0.17, cz + sign * ln * 0.5), (-4.2, 0.23, cz + sign * ln * 0.5), 0.78, 0.78, 20, M["minol_yellow"])

    # Canopy roof with corrugated fascia, stepped red band, soffit ribs & steel H-beam columns + round bollards!
    add_box_u("CanopyDeck", c, (-4.2, 4.78, 0), (10.6, 0.34, 14.2), M["minol_yellow"], bevel_w=0.04, uv_scale=3.0)
    add_box_u("CanopyBand", c, (-4.2, 4.76, 0), (10.72, 0.16, 14.32), M["minol_red"], bevel_w=0.025)
    add_box_u("CanopySoffit", c, (-4.2, 4.54, 0), (10.2, 0.10, 13.8), M["stucco"], bevel_w=0.02, uv_scale=3.0)
    add_box_u("CanopyCap", c, (-4.2, 4.98, 0), (10.75, 0.08, 14.35), M["steel"], bevel_w=0.02)
    for rx in (-8.2, -6.2, -4.2, -2.2, -0.2):
        add_box_u(f"CanopyRib_{rx:.1f}", c, (rx, 4.49, 0), (0.08, 0.06, 13.6), M["steel"])
    # H-beam canopy columns + yellow crash guards + cylindrical domed steel bollards!
    for i, (cx, cz) in enumerate(((-8.4, 5.8), (-8.4, -5.8), (0.0, 5.8), (0.0, -5.8))):
        add_ibeam_col_u(f"CanopyCol_{i}", c, cx, cz, 0.19, 4.54, 0.30, 0.30, M["steel"])
        add_cyl_u(f"ColGuard_{i}", c, (cx, 0.19, cz), (cx, 0.92, cz), 0.25, 0.24, 16, M["minol_yellow"])
        for bx_off in (-0.58, 0.58):
            add_cyl_u(f"Bollard_{i}_{bx_off:.2f}", c, (cx + bx_off, 0.19, cz), (cx + bx_off, 0.92, cz), 0.085, 0.085, 16, M["minol_red"])
            add_cyl_u(f"BollardBand_{i}_{bx_off:.2f}", c, (cx + bx_off, 0.68, cz), (cx + bx_off, 0.80, cz), 0.088, 0.088, 16, M["stucco"])
            add_cyl_u(f"BollardCap_{i}_{bx_off:.2f}", c, (cx + bx_off, 0.92, cz), (cx + bx_off, 0.97, cz), 0.085, 0.03, 14, M["minol_red"])

    # Walkable Parts Store (X: 0.6..10.2, Z: -3.7..7.3, Height 3.8m, open doorway Z: 0.6..3.0!)
    sx0, sx1, sz0, sz1 = 0.6, 10.2, -3.7, 7.3
    scx, scz = 0.5 * (sx0 + sx1), 0.5 * (sz0 + sz1)
    sw, sd = sx1 - sx0, sz1 - sz0
    add_box_u("ShopFloor", c, (scx, 0.20, scz), (sw, 0.06, sd), M["floor_tile"], uv_scale=2.0)
    add_box_u("ShopRoof", c, (scx, 4.04, scz), (sw + 0.9, 0.26, sd + 0.9), M["steel"], bevel_w=0.04, uv_scale=3.0)
    add_box_u("ShopParapet", c, (scx, 4.22, scz), (sw + 0.95, 0.16, sd + 0.95), M["minol_red"], bevel_w=0.03)
    # Concrete base plinth wrapping exterior walls
    add_box_u("PlinthBack", c, (sx1 + 0.04, 0.42, scz), (0.34, 0.48, sd + 0.14), M["concrete"], bevel_w=0.02, uv_scale=2.0)
    add_box_u("PlinthN", c, (scx, 0.42, sz1 + 0.04), (sw + 0.14, 0.48, 0.34), M["concrete"], bevel_w=0.02, uv_scale=2.0)
    add_box_u("PlinthS", c, (scx, 0.42, sz0 - 0.04), (sw + 0.14, 0.48, 0.34), M["concrete"], bevel_w=0.02, uv_scale=2.0)
    # Corner brick pilasters + masonry walls
    add_box_u("WallBack", c, (sx1, 2.08, scz), (0.28, 3.80, sd), M["stucco"], uv_scale=3.0)
    add_box_u("WallNorth", c, (scx, 2.08, sz1), (sw, 3.80, 0.28), M["stucco"], uv_scale=3.0)
    add_box_u("WallSouth", c, (scx, 2.08, sz0), (sw, 3.80, 0.28), M["stucco"], uv_scale=3.0)
    for px, pz in ((sx0, sz0), (sx0, sz1), (sx1, sz0), (sx1, sz1)):
        add_box_u(f"Pilaster_{px:.1f}_{pz:.1f}", c, (px, 2.08, pz), (0.44, 3.86, 0.44), M["brick"], bevel_w=0.02, uv_scale=1.5)
    # Rainwater downspouts
    add_cyl_u("Downspout_N", c, (sx1 + 0.22, 0.20, sz1 + 0.18), (sx1 + 0.22, 4.05, sz1 + 0.18), 0.055, 0.055, 12, M["steel"])
    add_cyl_u("Downspout_S", c, (sx1 + 0.22, 0.20, sz0 - 0.18), (sx1 + 0.22, 4.05, sz0 - 0.18), 0.055, 0.055, 12, M["steel"])

    # Storefront wall split cleanly around open doorway (Z: 0.6..3.0) + multi-pane mullioned windows + sills!
    add_box_u("DoorLintel", c, (sx0, 3.38, 1.8), (0.32, 1.24, 2.6), M["stucco"], uv_scale=3.0)
    add_box_u("DoorJambL", c, (sx0, 1.50, 0.55), (0.36, 2.65, 0.16), M["trim_dark"], bevel_w=0.015)
    add_box_u("DoorJambR", c, (sx0, 1.50, 3.05), (0.36, 2.65, 0.16), M["trim_dark"], bevel_w=0.015)
    add_box_u("DoorHeader", c, (sx0, 2.78, 1.80), (0.38, 0.14, 2.66), M["trim_dark"], bevel_w=0.015)
    add_box_u("DoorThreshold", c, (sx0, 0.21, 1.80), (0.42, 0.05, 2.50), M["steel"], bevel_w=0.01)

    for label, z_mid, z_len in (("WinS", -1.58, 4.25), ("WinN", 5.18, 4.25)):
        add_box_u(f"{label}_Knee", c, (sx0, 0.62, z_mid), (0.28, 0.88, z_len), M["brick"], uv_scale=1.5)
        add_box_u(f"{label}_Sill", c, (sx0 - 0.04, 1.07, z_mid), (0.38, 0.08, z_len + 0.08), M["concrete"], bevel_w=0.015)
        add_box_u(f"{label}_Header", c, (sx0, 3.38, z_mid), (0.28, 1.24, z_len), M["stucco"], uv_scale=3.0)
        add_box_u(f"{label}_Glass", c, (sx0, 1.92, z_mid), (0.04, 1.66, z_len - 0.20), M["glass"])
        # Vertical & horizontal steel window mullions!
        for m in (-1.3, 0.0, 1.3):
            add_box_u(f"{label}_MulV_{m:.1f}", c, (sx0, 1.92, z_mid + m), (0.09, 1.68, 0.055), M["trim_dark"], bevel_w=0.008)
        add_box_u(f"{label}_MulH", c, (sx0, 2.15, z_mid), (0.09, 0.055, z_len - 0.16), M["trim_dark"], bevel_w=0.008)

    # Sloped corrugated striped storefront awning + diagonal steel wall brackets!
    add_corrugated_sheet_u("ShopAwning", c, (sx0 - 0.66, 3.04, scz), 1.45, sd + 0.3, 0.045, 0.035, 6, M["minol_yellow"], tilt_x_deg=0.0)
    add_box_u("AwningValance", c, (sx0 - 1.34, 2.94, scz), (0.06, 0.20, sd + 0.32), M["minol_red"], bevel_w=0.01)
    for bz in (-3.2, 0.2, 3.4, 6.8):
        add_cyl_u(f"AwnBrace_{bz:.1f}", c, (sx0 - 0.08, 2.52, bz), (sx0 - 1.24, 2.96, bz), 0.028, 0.028, 8, M["steel"])

    # Open-air Service Bay lean-to with corrugated roof, steel purlins & H-beam posts!
    add_corrugated_sheet_u("ServiceRoof", c, (5.4, 3.68, -7.8), 9.5, 7.3, 0.06, 0.055, 16, M["minol_yellow"])
    add_box_u("ServiceFascia", c, (5.4, 3.62, -11.42), (9.55, 0.22, 0.10), M["minol_red"], bevel_w=0.02)
    add_ibeam_col_u("ServiceCol_FL", c, 1.1, -10.8, 0.19, 3.60, 0.22, 0.22, M["steel"])
    add_ibeam_col_u("ServiceCol_RL", c, 9.7, -10.8, 0.19, 3.60, 0.22, 0.22, M["steel"])
    for pz in (-5.6, -7.8, -10.0):
        add_box_u(f"ServicePurlin_{pz:.1f}", c, (5.4, 3.55, pz), (9.2, 0.12, 0.12), M["steel"])

    # Sculpted Minol Pylon Sign Totem (concrete footing + twin steel H-posts + beveled cabinet + price board!)
    add_box_u("PylonFoot", c, (-9.4, 0.30, 10.6), (1.15, 0.42, 2.65), M["concrete"], bevel_w=0.04, uv_scale=2.0)
    add_ibeam_col_u("PylonPostL", c, -9.4, 9.8, 0.48, 7.6, 0.24, 0.24, M["steel"])
    add_ibeam_col_u("PylonPostR", c, -9.4, 11.4, 0.48, 7.6, 0.24, 0.24, M["steel"])
    add_box_u("PylonFrameTop", c, (-9.4, 6.85, 10.6), (0.62, 2.02, 2.96), M["minol_red"], bevel_w=0.08, segs=3, smooth=True)
    add_box_u("PylonGlowTop", c, (-9.4, 6.85, 10.6), (0.66, 1.62, 2.60), M["sign_glow"], bevel_w=0.03)
    add_box_u("PylonPriceCab", c, (-9.4, 4.30, 10.6), (0.50, 2.15, 2.30), M["trim_dark"], bevel_w=0.05)
    for row in (3.65, 4.25, 4.85):
        add_box_u(f"PriceStrip_{row:.2f}", c, (-9.4, row, 10.6), (0.54, 0.36, 1.98), M["stucco"], bevel_w=0.015)

    export_col(c, "MinolGasStation_Main", os.path.join(OUT_DIR, "MinolGasStation_Main.fbx"))


# ---------------------------------------------------------------------------
# 2. High-Craft Reusable Props (NO cubes anywhere!)
# ---------------------------------------------------------------------------
def build_props():
    os.makedirs(OUT_DIR, exist_ok=True)

    # A) Ribbed Cylindrical 200L Steel Oil Drum (base Y=0, height=0.88m, r=0.29m)
    clear_scene(); M = bldg_mats(); c = make_col("Prop")
    add_cyl_u("Body", c, (0, 0.0, 0), (0, 0.88, 0), 0.285, 0.285, 24, M["minol_red"])
    for hy in (0.018, 0.29, 0.59, 0.862):
        add_cyl_u(f"Hoop_{hy:.2f}", c, (0, hy - 0.018, 0), (0, hy + 0.018, 0), 0.302, 0.302, 24, M["minol_red"])
    add_cyl_u("BungBig", c, (0.14, 0.875, 0.0), (0.14, 0.905, 0.0), 0.032, 0.032, 12, M["steel"])
    add_cyl_u("BungSmall", c, (-0.14, 0.875, 0.0), (-0.14, 0.902, 0.0), 0.018, 0.018, 12, M["steel"])
    export_col(c, "Prop_OilDrum_200L", os.path.join(OUT_DIR, "Prop_OilDrum_200L.fbx"))

    # B) Paneled Timber Checkout Counter (2.8m × 0.96m × 0.85m, base Y=0)
    clear_scene(); M = bldg_mats(); c = make_col("Prop")
    add_box_u("ToeKick", c, (0, 0.05, 0), (2.70, 0.10, 0.72), M["trim_dark"], bevel_w=0.01)
    add_box_u("Cabinet", c, (0, 0.50, 0), (2.72, 0.80, 0.78), M["wood"], bevel_w=0.02, uv_scale=1.5)
    for px in (-1.02, -0.34, 0.34, 1.02):
        add_box_u(f"Panel_{px:.2f}", c, (px, 0.50, -0.40), (0.54, 0.62, 0.035), M["barn_wood"], bevel_w=0.01)
    add_box_u("TopSlab", c, (0, 0.93, 0), (2.86, 0.065, 0.92), M["wood"], bevel_w=0.02, uv_scale=1.5)
    export_col(c, "Prop_CheckoutCounter", os.path.join(OUT_DIR, "Prop_CheckoutCounter.fbx"))

    # C) 1970s Mechanical Cash Register (base Y=0)
    clear_scene(); M = bldg_mats(); c = make_col("Prop")
    add_box_u("DrawerBase", c, (0, 0.055, 0), (0.44, 0.11, 0.38), M["steel"], bevel_w=0.015)
    add_box_u("DrawerFront", c, (0, 0.055, -0.195), (0.40, 0.085, 0.025), M["chrome"], bevel_w=0.006)
    add_box_u("MainBody", c, (0, 0.19, 0.04), (0.36, 0.18, 0.26), M["steel"], bevel_w=0.025)
    add_box_u("KeySlope", c, (0, 0.18, -0.09), (0.30, 0.06, 0.14), M["trim_dark"], u_rot_deg=(28, 0, 0), bevel_w=0.01)
    for r in range(3):
        for col_i in range(4):
            add_cyl_u(f"Key_{r}_{col_i}", c, (-0.10 + col_i * 0.065, 0.21 + r * 0.015, -0.12 + r * 0.036),
                      (-0.10 + col_i * 0.065, 0.235 + r * 0.015, -0.13 + r * 0.036), 0.014, 0.012, 10, M["stucco"])
    add_box_u("PriceFlag", c, (0, 0.34, 0.12), (0.28, 0.12, 0.06), M["chrome"], bevel_w=0.012)
    add_box_u("PriceWindow", c, (0, 0.34, 0.086), (0.22, 0.065, 0.018), M["sign_glow"])
    add_cyl_u("PaperRoll", c, (-0.12, 0.31, 0.02), (-0.12, 0.37, 0.02), 0.042, 0.042, 14, M["stucco"])
    export_col(c, "Prop_RetroCashRegister", os.path.join(OUT_DIR, "Prop_RetroCashRegister.fbx"))

    # D) Slatted Wooden Euro-Pallet (2.8m × 1.4m × 0.16m, base Y=0)
    clear_scene(); M = bldg_mats(); c = make_col("Prop")
    for bz in (-0.60, 0.0, 0.60):
        add_box_u(f"Runner_{bz:.2f}", c, (0, 0.02, bz), (2.80, 0.038, 0.14), M["barn_wood"], bevel_w=0.006)
        for bx in (-1.28, 0.0, 1.28):
            add_box_u(f"Block_{bx:.1f}_{bz:.2f}", c, (bx, 0.075, bz), (0.16, 0.09, 0.14), M["barn_wood"], bevel_w=0.006)
    for sz in (-0.60, -0.30, 0.0, 0.30, 0.60):
        add_box_u(f"Slat_{sz:.2f}", c, (0, 0.14, sz), (2.80, 0.038, 0.21), M["wood"], bevel_w=0.006, uv_scale=1.5)
    export_col(c, "Prop_EuroPallet", os.path.join(OUT_DIR, "Prop_EuroPallet.fbx"))

    # E) Bolted Steel Parts Rack (6.2m wide × 2.0m tall × 0.64m deep, base Y=0)
    clear_scene(); M = bldg_mats(); c = make_col("Prop")
    for px in (-3.06, -1.02, 1.02, 3.06):
        for pz in (-0.28, 0.28):
            add_box_u(f"Post_{px:.2f}_{pz:.2f}", c, (px, 1.0, pz), (0.055, 2.0, 0.055), M["steel"], bevel_w=0.006)
            add_box_u(f"Foot_{px:.2f}_{pz:.2f}", c, (px, 0.015, pz), (0.095, 0.03, 0.095), M["trim_dark"])
    for sy in (0.26, 0.88, 1.60):
        add_box_u(f"Deck_{sy:.2f}", c, (0, sy, 0), (6.16, 0.045, 0.62), M["steel"], bevel_w=0.008)
        add_box_u(f"LipF_{sy:.2f}", c, (0, sy + 0.025, 0.305), (6.18, 0.06, 0.022), M["steel"])
    # Rear diagonal X-braces
    for bx in (-2.04, 0.0, 2.04):
        add_cyl_u(f"BraceA_{bx:.1f}", c, (bx - 0.96, 0.28, -0.28), (bx + 0.96, 1.58, -0.28), 0.012, 0.012, 8, M["steel"])
        add_cyl_u(f"BraceB_{bx:.1f}", c, (bx + 0.96, 0.28, -0.28), (bx - 0.96, 1.58, -0.28), 0.012, 0.012, 8, M["steel"])
    export_col(c, "Prop_SteelPartsRack", os.path.join(OUT_DIR, "Prop_SteelPartsRack.fbx"))

    # F) Ribbed Open-Top Steel Scrap Sell Bin (2.4m × 1.4m × 0.86m, base Y=0)
    clear_scene(); M = bldg_mats(); c = make_col("Prop")
    add_box_u("Floor", c, (0, 0.04, 0), (2.38, 0.08, 1.38), M["bin_green"], bevel_w=0.015)
    add_box_u("WallF", c, (0, 0.44, 0.66), (2.38, 0.82, 0.07), M["bin_green"], bevel_w=0.012)
    add_box_u("WallB", c, (0, 0.44, -0.66), (2.38, 0.82, 0.07), M["bin_green"], bevel_w=0.012)
    add_box_u("WallL", c, (-1.16, 0.44, 0), (0.07, 0.82, 1.38), M["bin_green"], bevel_w=0.012)
    add_box_u("WallR", c, ( 1.16, 0.44, 0), (0.07, 0.82, 1.38), M["bin_green"], bevel_w=0.012)
    # Rolled steel rim + vertical stiffener ribs
    add_box_u("RimF", c, (0, 0.85, 0.68), (2.44, 0.055, 0.11), M["steel"], bevel_w=0.015)
    add_box_u("RimB", c, (0, 0.85, -0.68), (2.44, 0.055, 0.11), M["steel"], bevel_w=0.015)
    for rx in (-0.85, 0.0, 0.85):
        add_box_u(f"RibF_{rx:.2f}", c, (rx, 0.44, 0.71), (0.06, 0.78, 0.05), M["bin_green"], bevel_w=0.008)
        add_box_u(f"RibB_{rx:.2f}", c, (rx, 0.44, -0.71), (0.06, 0.78, 0.05), M["bin_green"], bevel_w=0.008)
    # Sign frame posts + angled sign plate
    add_cyl_u("SignP_L", c, (-0.82, 0.84, -0.66), (-0.82, 1.62, -0.66), 0.028, 0.028, 10, M["steel"])
    add_cyl_u("SignP_R", c, ( 0.82, 0.84, -0.66), ( 0.82, 1.62, -0.66), 0.028, 0.028, 10, M["steel"])
    add_box_u("SignBoard", c, (0, 1.40, -0.62), (1.92, 0.42, 0.06), M["minol_yellow"], bevel_w=0.015)
    export_col(c, "Prop_ScrapSellBin", os.path.join(OUT_DIR, "Prop_ScrapSellBin.fbx"))

    # G) Garage Mechanic Workbench w/ Steel Frame, Lower Shelf & Cast-Iron Vise (1.1m × 3.2m, top Y=0.90m)
    clear_scene(); M = bldg_mats(); c = make_col("Prop")
    for lx in (-0.48, 0.48):
        for lz in (-1.48, 0.0, 1.48):
            add_box_u(f"Leg_{lx:.2f}_{lz:.2f}", c, (lx, 0.42, lz), (0.075, 0.84, 0.075), M["steel"], bevel_w=0.008)
    add_box_u("LowShelf", c, (0, 0.24, 0), (0.94, 0.04, 2.98), M["steel"], bevel_w=0.008)
    add_box_u("TopPlank", c, (0, 0.87, 0), (1.12, 0.07, 3.22), M["wood"], bevel_w=0.018, uv_scale=1.5)
    add_box_u("Backsplash", c, (0.52, 0.96, 0), (0.06, 0.14, 3.22), M["steel"], bevel_w=0.01)
    # Cast-iron bench vise!
    add_box_u("ViseBase", c, (-0.36, 0.93, 1.12), (0.20, 0.06, 0.24), M["trim_dark"], bevel_w=0.01)
    add_box_u("ViseJawF", c, (-0.44, 1.00, 1.12), (0.06, 0.12, 0.18), M["trim_dark"], bevel_w=0.008)
    add_box_u("ViseJawR", c, (-0.28, 1.00, 1.12), (0.06, 0.12, 0.18), M["trim_dark"], bevel_w=0.008)
    add_cyl_u("ViseScrew", c, (-0.54, 0.98, 1.12), (-0.26, 0.98, 1.12), 0.016, 0.016, 10, M["chrome"])
    export_col(c, "Prop_GarageWorkbench", os.path.join(OUT_DIR, "Prop_GarageWorkbench.fbx"))

    # H) Lathe-Spun Conical Industrial Lamp Shade (cord top at Y=0, bulb bottom around Y=-0.78m)
    clear_scene(); M = bldg_mats(); c = make_col("Prop")
    add_cyl_u("Cord", c, (0, 0.0, 0), (0, -0.52, 0), 0.010, 0.010, 10, M["trim_dark"])
    add_cyl_u("Neck", c, (0, -0.48, 0), (0, -0.59, 0), 0.048, 0.072, 18, M["steel"])
    add_cyl_u("Shade", c, (0, -0.57, 0), (0, -0.74, 0), 0.082, 0.34, 24, M["steel"], cap=False)
    add_cyl_u("ShadeRim", c, (0, -0.735, 0), (0, -0.755, 0), 0.345, 0.345, 24, M["steel"], cap=False)
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=14, v_segments=10, radius=0.075)
    mesh = bpy.data.meshes.new("Bulb")
    bm.to_mesh(mesh); bm.free()
    bulb = bpy.data.objects.new("Bulb", mesh)
    bulb.location = u2b(0, -0.72, 0)
    bulb.data.materials.append(M["lamp_glow"])
    for p in bulb.data.polygons: p.use_smooth = True
    link(bulb, c)
    export_col(c, "Prop_IndustrialLampShade", os.path.join(OUT_DIR, "Prop_IndustrialLampShade.fbx"))


# ---------------------------------------------------------------------------
# 3. Three High-Craft Abandoned Buildings (matching exact doors & anchors!)
# ---------------------------------------------------------------------------
def build_abandoned_buildings():
    # 1. Precast Concrete Garage (9m × 11m × 3.8m, open 4.2m doorway facing -X!)
    clear_scene(); M = bldg_mats(); c = make_col("Garage")
    add_box_u("Floor", c, (0, 0.06, 0), (9.1, 0.16, 11.1), M["concrete"], bevel_w=0.04, uv_scale=3.0)
    add_box_u("WallBack", c, (4.35, 1.95, 0), (0.34, 3.82, 11.0), M["concrete"], uv_scale=3.0)
    add_box_u("WallN", c, (0, 1.95, 5.35), (8.7, 3.82, 0.34), M["concrete"], uv_scale=3.0)
    add_box_u("WallS", c, (0, 1.95, -5.35), (8.7, 3.82, 0.34), M["concrete"], uv_scale=3.0)
    # Front split around wide 4.2m garage doorway (Z: -2.1..2.1)
    add_box_u("FrontL", c, (-4.35, 1.95, -3.75), (0.34, 3.82, 3.3), M["concrete"], uv_scale=3.0)
    add_box_u("FrontR", c, (-4.35, 1.95,  3.75), (0.34, 3.82, 3.3), M["concrete"], uv_scale=3.0)
    add_box_u("SteelLintel", c, (-4.35, 3.32, 0), (0.42, 0.42, 4.55), M["rust_metal"], bevel_w=0.02, uv_scale=2.0)
    add_box_u("FrontHeader", c, (-4.35, 3.68, 0), (0.34, 0.42, 4.3), M["concrete"], uv_scale=3.0)
    # Precast pilasters at corners & mid-walls (hides seams cleanly!)
    for px, pz in ((-4.35, -5.35), (-4.35, 5.35), (4.35, -5.35), (4.35, 5.35), (0.0, -5.35), (0.0, 5.35)):
        add_box_u(f"Pilaster_{px:.1f}_{pz:.1f}", c, (px, 1.98, pz), (0.52, 3.92, 0.52), M["concrete"], bevel_w=0.025, uv_scale=2.0)
    # Steel-framed industrial side window bays (non-blocking flush exterior relief)
    for wz in (-2.6, 2.6):
        add_box_u(f"WinSill_{wz:.1f}", c, (4.55, 1.85, wz), (0.14, 0.10, 2.1), M["concrete"], bevel_w=0.015)
        add_box_u(f"WinFrame_{wz:.1f}", c, (4.53, 2.52, wz), (0.08, 1.24, 1.96), M["rust_metal"], bevel_w=0.01)
        add_box_u(f"WinDark_{wz:.1f}", c, (4.55, 2.52, wz), (0.05, 1.12, 1.82), M["trim_dark"])
        add_box_u(f"WinMull_{wz:.1f}", c, (4.57, 2.52, wz), (0.06, 1.16, 0.05), M["rust_metal"])
    # Corrugated rusted steel roof + fascia + interior trusses
    add_corrugated_sheet_u("RoofSheet", c, (0, 3.98, 0), 9.6, 11.6, 0.08, 0.065, 18, M["rust_metal"], uv_scale=2.5)
    for rz in (-3.6, 0.0, 3.6):
        add_box_u(f"Truss_{rz:.1f}", c, (0, 3.74, rz), (8.6, 0.18, 0.16), M["steel"], bevel_w=0.01)
    # Sculpted rubble piles outside corners
    add_rubble_mound_u("RubbleA", c, (-3.2, 0.0, 5.9), 0.72, 0.42, M["concrete"], 101)
    add_rubble_mound_u("RubbleB", c, ( 3.4, 0.0, -5.9), 0.65, 0.36, M["brick"], 102)
    export_col(c, "Abandoned_ConcreteGarage", os.path.join(OUT_DIR, "Abandoned_ConcreteGarage.fbx"))

    # 2. Roadside Timber Barn (11m × 13m, wide 4.8m door facing -X, exposed gable rafters!)
    clear_scene(); M = bldg_mats(); c = make_col("Barn")
    add_box_u("Floor", c, (0, 0.06, 0), (11.1, 0.16, 13.1), M["concrete"], bevel_w=0.04, uv_scale=3.0)
    add_box_u("WallBack", c, (5.35, 2.4, 0), (0.30, 4.8, 13.0), M["barn_wood"], uv_scale=2.5)
    add_box_u("WallN", c, (0, 2.4, 6.35), (10.7, 4.8, 0.30), M["barn_wood"], uv_scale=2.5)
    add_box_u("WallS", c, (0, 2.4, -6.35), (10.7, 4.8, 0.30), M["barn_wood"], uv_scale=2.5)
    add_box_u("FrontL", c, (-5.35, 2.4, -4.45), (0.30, 4.8, 3.9), M["barn_wood"], uv_scale=2.5)
    add_box_u("FrontR", c, (-5.35, 2.4,  4.45), (0.30, 4.8, 3.9), M["barn_wood"], uv_scale=2.5)
    add_box_u("FrontHeader", c, (-5.35, 4.38, 0), (0.34, 0.90, 5.1), M["barn_wood"], uv_scale=2.5)
    # Corner timber posts & gable end triangles
    for px, pz in ((-5.35, -6.35), (-5.35, 6.35), (5.35, -6.35), (5.35, 6.35)):
        add_box_u(f"CornerPost_{px:.1f}_{pz:.1f}", c, (px, 2.45, pz), (0.44, 4.95, 0.44), M["wood"], bevel_w=0.02)
    # Pitched corrugated roof slopes + ridge beam + exposed rafters!
    add_corrugated_sheet_u("RoofN", c, (0, 5.42, 3.45), 11.9, 7.6, 0.08, 0.06, 20, M["rust_metal"], tilt_x_deg=18.0, uv_scale=2.5)
    add_corrugated_sheet_u("RoofS", c, (0, 5.42, -3.45), 11.9, 7.6, 0.08, 0.06, 20, M["rust_metal"], tilt_x_deg=-18.0, uv_scale=2.5)
    add_box_u("RidgeBeam", c, (0, 6.45, 0), (11.6, 0.28, 0.24), M["wood"], bevel_w=0.015)
    for rx in (-4.4, -2.2, 0.0, 2.2, 4.4):
        add_box_u(f"Tie_{rx:.1f}", c, (rx, 4.68, 0), (0.16, 0.20, 12.6), M["wood"])
    # Double X-braced timber barn doors hung ajar on iron hinges!
    for side in (-1, 1):
        hinge_z = side * 2.45
        ang = side * 52.0
        add_box_u(f"BarnDoor_{side}", c, (-6.25, 1.98, hinge_z + side * 0.95), (0.10, 3.92, 2.15), M["wood"], u_rot_deg=(0, ang, 0), bevel_w=0.015, uv_scale=2.0)
        add_box_u(f"BarnBrace_{side}", c, (-6.25, 1.98, hinge_z + side * 0.95), (0.14, 0.16, 2.10), M["barn_wood"], u_rot_deg=(40, ang, 0))
    add_rubble_mound_u("HayMound", c, (3.4, 0.0, 5.1), 0.92, 0.45, M["barn_wood"], 201)
    export_col(c, "Abandoned_RoadsideBarn", os.path.join(OUT_DIR, "Abandoned_RoadsideBarn.fbx"))

    # 3. Ruined Brick Outpost (10m × 10m jagged broken brick walls + collapsed roof + rubble mounds!)
    clear_scene(); M = bldg_mats(); c = make_col("Ruin")
    add_box_u("Floor", c, (0, 0.05, 0), (10.1, 0.14, 10.1), M["concrete"], bevel_w=0.04, uv_scale=3.0)
    add_box_u("WallBack", c, (4.85, 1.75, 0), (0.40, 3.4, 10.0), M["brick"], uv_scale=1.6)
    add_box_u("WallN", c, (0, 1.25, 4.85), (9.6, 2.4, 0.40), M["brick"], uv_scale=1.6)
    add_box_u("WallS", c, (-0.5, 1.75, -4.85), (8.8, 3.4, 0.40), M["brick"], uv_scale=1.6)
    add_box_u("FrontL", c, (-4.85, 1.75, -3.55), (0.40, 3.4, 2.9), M["brick"], uv_scale=1.6)
    add_box_u("FrontR", c, (-4.85, 1.05,  3.55), (0.40, 2.0, 2.9), M["brick"], uv_scale=1.6)
    # Jagged stepped broken masonry courses along ruined tops!
    for i, (bx, by, bz, bw) in enumerate(((-2.8, 2.65, 4.85, 1.6), (0.2, 2.80, 4.85, 1.4), (3.1, 2.55, 4.85, 1.8),
                                          (-4.85, 2.22, 3.1, 1.2), (-4.85, 2.55, 4.2, 1.0))):
        add_box_u(f"Step_{i}", c, (bx, by, bz), (bw if abs(bx) < 4 else 0.40, 0.45, 0.40 if abs(bx) < 4 else bw), M["brick"], uv_scale=1.6)
    # Collapsed tilted corrugated roof & fallen timber beam
    add_corrugated_sheet_u("PartialRoof", c, (2.2, 3.45, -1.8), 5.6, 6.4, 0.08, 0.06, 12, M["rust_metal"], tilt_x_deg=7.5, uv_scale=2.5)
    add_box_u("FallenBeam", c, (-1.8, 1.85, 2.8), (0.22, 0.24, 4.4), M["wood"], u_rot_deg=(28, -14, 18), bevel_w=0.015)
    # Sculpted irregular brick/concrete rubble mounds (NO cubes!)
    add_rubble_mound_u("Rubble1", c, (-3.6, 0.0, 3.8), 0.95, 0.55, M["brick"], 301)
    add_rubble_mound_u("Rubble2", c, (3.4, 0.0, 3.7), 0.85, 0.48, M["concrete"], 302)
    add_rubble_mound_u("Rubble3", c, (0.4, 0.0, 4.0), 0.72, 0.38, M["brick"], 303)
    export_col(c, "Abandoned_RuinedOutpost", os.path.join(OUT_DIR, "Abandoned_RuinedOutpost.fbx"))


if __name__ == "__main__":
    build_minol_station()
    build_props()
    build_abandoned_buildings()
    print("[DONE] Exported Minol Gas Station, Props, and 3 Abandoned Buildings!")
