"""
Sculpted Body-Hugging Trim & Cockpit Controls Builder (Blender 5.3+)
Reads actual Unity-space .obj car meshes so roof skins, vinyl wraps, and racing stripes
hug each car's curved body surface seamlessly (+4mm offset, zero flat floating slabs!).

Exports to:
  Assets/_Project/Art/Models/Vehicles/<CarId>/<CarId>_Trim.fbx (plus _HoodTrim / _TrunkTrim)
  Assets/_Project/Art/Models/ModularParts/Control_*.fbx
"""
import math
import os
import bpy
import bmesh
from mathutils import Vector, Matrix, Euler

REPO_ROOT = r"C:\Users\mm\My project (3)\brukma"
VEH_DIR = os.path.join(REPO_ROOT, "Assets", "_Project", "Art", "Models", "Vehicles")
MOD_DIR = os.path.join(REPO_ROOT, "Assets", "_Project", "Art", "Models", "ModularParts")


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


def make_mat(name, color, metallic=0.0, roughness=0.5):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = m.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = (*color, 1.0)
        bsdf.inputs["Metallic"].default_value = metallic
        bsdf.inputs["Roughness"].default_value = roughness
    return m


def common_mats():
    return {
        "chrome": make_mat("M_TrimChrome", (0.90, 0.92, 0.94), 0.95, 0.14),
        "ivory": make_mat("M_TrimIvory", (0.95, 0.93, 0.86), 0.05, 0.35),
        "white": make_mat("M_TrimRaceWhite", (0.96, 0.96, 0.94), 0.05, 0.25),
        "crimson": make_mat("M_TrimCrimson", (0.76, 0.11, 0.09), 0.06, 0.32),
        "taxi_yellow": make_mat("M_TrimTaxiYellow", (0.98, 0.78, 0.10), 0.05, 0.32),
        "taxi_glow": make_mat("M_TaxiSignGlow", (1.0, 0.88, 0.32), 0.0, 0.25),
        "vinyl": make_mat("M_VinylBlack", (0.08, 0.085, 0.09), 0.02, 0.72),
        "rubber": make_mat("M_RubberTrim", (0.07, 0.072, 0.075), 0.0, 0.82),
        "grille": make_mat("M_GrilleBlack", (0.05, 0.052, 0.055), 0.15, 0.60),
        "amber": make_mat("M_AmberLens", (0.95, 0.48, 0.06), 0.05, 0.20),
        "wood": make_mat("M_WoodTrim", (0.44, 0.27, 0.13), 0.0, 0.62),
        "paint": make_mat("M_BodyPaint", (0.76, 0.16, 0.16), 0.08, 0.24),
        "bakelite": make_mat("M_BakeliteBlack", (0.04, 0.04, 0.045), 0.06, 0.32),
        "steel": make_mat("M_SteelHardware", (0.48, 0.50, 0.52), 0.85, 0.38),
    }


def load_obj_tris_unity(path):
    """Loads triangles in Unity coordinates (X=right, Y=up, Z=fwd) for exact surface projection."""
    verts = []
    tris = []
    if not os.path.exists(path):
        return verts, tris
    with open(path, "r", encoding="utf-8", errors="ignore") as f:
        for line in f:
            if line.startswith("v "):
                parts = line.split()
                verts.append((float(parts[1]), float(parts[2]), float(parts[3])))
            elif line.startswith("f "):
                idx = [int(tok.split("/")[0]) - 1 for tok in line.split()[1:]]
                for i in range(1, len(idx) - 1):
                    tris.append((idx[0], idx[i], idx[i + 1]))
    return verts, tris


def sample_surface_height(verts, tris, ux, uz, min_uy=-999.0):
    """Returns highest Unity Y intersection of vertical ray at (ux, uz) against mesh triangles."""
    best = None
    for a, b, c in tris:
        va, vb, vc = verts[a], verts[b], verts[c]
        if va[1] < min_uy and vb[1] < min_uy and vc[1] < min_uy:
            continue
        # Quick XZ bounding reject
        minx = min(va[0], vb[0], vc[0])
        maxx = max(va[0], vb[0], vc[0])
        if ux < minx - 1e-4 or ux > maxx + 1e-4:
            continue
        minz = min(va[2], vb[2], vc[2])
        maxz = max(va[2], vb[2], vc[2])
        if uz < minz - 1e-4 or uz > maxz + 1e-4:
            continue
        # Barycentric in XZ
        d = (vb[2] - vc[2]) * (va[0] - vc[0]) + (vc[0] - vb[0]) * (va[2] - vc[2])
        if abs(d) < 1e-8:
            continue
        w1 = ((vb[2] - vc[2]) * (ux - vc[0]) + (vc[0] - vb[0]) * (uz - vc[2])) / d
        w2 = ((vc[2] - va[2]) * (ux - vc[0]) + (va[0] - vc[0]) * (uz - vc[2])) / d
        w3 = 1.0 - w1 - w2
        if w1 >= -0.002 and w2 >= -0.002 and w3 >= -0.002:
            y = w1 * va[1] + w2 * vb[1] + w3 * vc[1]
            if y >= min_uy and (best is None or y > best):
                best = y
    return best


def box_uv(mesh, scale=1.0):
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


def add_surface_patch(name, col, verts, tris, x0, x1, z0, z1, nx, nz, min_uy, lift, thick, mat):
    """Creates a thin curved shell that hugs an OBJ surface in Blender coords (BX=UX, BY=UZ, BZ=UY)."""
    grid = []
    for j in range(nz + 1):
        uz = z0 + (z1 - z0) * (j / nz)
        row = []
        for i in range(nx + 1):
            ux = x0 + (x1 - x0) * (i / nx)
            uy = sample_surface_height(verts, tris, ux, uz, min_uy=min_uy)
            if uy is None:
                # Try slight inward clamp fallback
                uy = sample_surface_height(verts, tris, ux * 0.92, uz * 0.96, min_uy=min_uy)
            row.append((ux, uz, uy))
        grid.append(row)

    # Fill any tiny misses from neighbor rows
    for j in range(nz + 1):
        for i in range(nx + 1):
            if grid[j][i][2] is None:
                samples = []
                for dj, di in ((-1, 0), (1, 0), (0, -1), (0, 1)):
                    jj, ii = j + dj, i + di
                    if 0 <= jj <= nz and 0 <= ii <= nx and grid[jj][ii][2] is not None:
                        samples.append(grid[jj][ii][2])
                if samples:
                    grid[j][i] = (grid[j][i][0], grid[j][i][1], sum(samples) / len(samples))

    # Build top + bottom vertices (skip if completely invalid)
    if any(grid[j][i][2] is None for j in range(nz + 1) for i in range(nx + 1)):
        valid = [grid[j][i][2] for j in range(nz + 1) for i in range(nx + 1) if grid[j][i][2] is not None]
        if not valid:
            return None
        fallback = sum(valid) / len(valid)
        for j in range(nz + 1):
            for i in range(nx + 1):
                if grid[j][i][2] is None:
                    grid[j][i] = (grid[j][i][0], grid[j][i][1], fallback)

    bm = bmesh.new()
    top = [[bm.verts.new((grid[j][i][0], grid[j][i][1], grid[j][i][2] + lift)) for i in range(nx + 1)] for j in range(nz + 1)]
    bot = [[bm.verts.new((grid[j][i][0], grid[j][i][1], grid[j][i][2] + lift - thick)) for i in range(nx + 1)] for j in range(nz + 1)]
    for j in range(nz):
        for i in range(nx):
            bm.faces.new((top[j][i], top[j][i + 1], top[j + 1][i + 1], top[j + 1][i]))
            bm.faces.new((bot[j][i], bot[j + 1][i], bot[j + 1][i + 1], bot[j][i + 1]))
    # Stitch edges
    for i in range(nx):
        bm.faces.new((top[0][i], bot[0][i], bot[0][i + 1], top[0][i + 1]))
        bm.faces.new((top[nz][i + 1], bot[nz][i + 1], bot[nz][i], top[nz][i]))
    for j in range(nz):
        bm.faces.new((top[j + 1][0], bot[j + 1][0], bot[j][0], top[j][0]))
        bm.faces.new((top[j][nx], bot[j][nx], bot[j + 1][nx], top[j + 1][nx]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh); bm.free()
    box_uv(mesh, 1.0)
    obj = bpy.data.objects.new(name, mesh)
    obj.data.materials.append(mat)
    for p in obj.data.polygons: p.use_smooth = True
    link(obj, col)
    return obj


def add_box(name, col, center, size, mat, rot_deg=(0, 0, 0), bevel_w=0.0, segs=2, smooth=False):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=size, verts=bm.verts)
    if bevel_w > 0:
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel_w, segments=segs, affect='EDGES', clamp_overlap=True)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh); bm.free()
    box_uv(mesh, 0.5)
    obj = bpy.data.objects.new(name, mesh)
    obj.location = center
    obj.rotation_euler = Euler([math.radians(a) for a in rot_deg], 'XYZ')
    obj.data.materials.append(mat)
    if smooth:
        for p in obj.data.polygons: p.use_smooth = True
    link(obj, col)
    return obj


def add_cyl(name, col, p0, p1, r0, r1=None, segs=18, mat=None, cap=True):
    if r1 is None: r1 = r0
    v0, v1 = Vector(p0), Vector(p1)
    diff = v1 - v0
    if diff.length < 1e-6: return None
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=cap, cap_tris=False, segments=segs, radius1=r0, radius2=r1, depth=diff.length)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh); bm.free()
    box_uv(mesh, 0.5)
    obj = bpy.data.objects.new(name, mesh)
    obj.location = (v0 + v1) * 0.5
    obj.rotation_euler = Vector((0, 0, 1)).rotation_difference(diff.normalized()).to_euler()
    if mat: obj.data.materials.append(mat)
    for p in obj.data.polygons: p.use_smooth = True
    link(obj, col)
    return obj


def add_hollow_pipe(name, col, p0, p1, r_out, r_in, segs=18, mat=None, slash_deg=0.0):
    v0, v1 = Vector(p0), Vector(p1)
    diff = v1 - v0
    length = diff.length
    if length < 1e-6: return None
    bm = bmesh.new()
    ro_a, ro_b, ri_a, ri_b = [], [], [], []
    tan_s = math.tan(math.radians(slash_deg))
    for i in range(segs):
        a = 2 * math.pi * i / segs
        ca, sa = math.cos(a), math.sin(a)
        dz_slash = sa * r_out * tan_s
        ro_a.append(bm.verts.new((ca * r_out, sa * r_out, -length * 0.5 + dz_slash)))
        ro_b.append(bm.verts.new((ca * r_out, sa * r_out, length * 0.5)))
        ri_a.append(bm.verts.new((ca * r_in, sa * r_in, -length * 0.5 + dz_slash * (r_in / r_out))))
        ri_b.append(bm.verts.new((ca * r_in, sa * r_in, length * 0.5)))
    for i in range(segs):
        ni = (i + 1) % segs
        bm.faces.new((ro_a[i], ro_a[ni], ro_b[ni], ro_b[i]))
        bm.faces.new((ri_a[ni], ri_a[i], ri_b[i], ri_b[ni]))
        bm.faces.new((ro_a[ni], ro_a[i], ri_a[i], ri_a[ni]))
        bm.faces.new((ro_b[i], ro_b[ni], ri_b[ni], ri_b[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh); bm.free()
    box_uv(mesh, 0.25)
    obj = bpy.data.objects.new(name, mesh)
    obj.location = (v0 + v1) * 0.5
    obj.rotation_euler = Vector((0, 0, 1)).rotation_difference(diff.normalized()).to_euler()
    if mat: obj.data.materials.append(mat)
    for p in obj.data.polygons: p.use_smooth = True
    link(obj, col)
    return obj


def add_tube(name, col, pts, radius, segs=12, mat=None, closed=False):
    bm = bmesh.new()
    P = [Vector(p) for p in pts]
    n_pts = len(P)
    rings = []
    prev_n = None
    for idx in range(n_pts):
        p_prev = P[(idx - 1) % n_pts] if (closed or idx > 0) else P[0]
        p_next = P[(idx + 1) % n_pts] if (closed or idx < n_pts - 1) else P[-1]
        t = (p_next - p_prev).normalized()
        if prev_n is None:
            ref = Vector((0, 0, 1)) if abs(t.z) < 0.9 else Vector((1, 0, 0))
            n = (ref - t * ref.dot(t)).normalized()
        else:
            n = prev_n - t * prev_n.dot(t)
            n = (Vector((1, 0, 0)) if n.length < 1e-5 else n).normalized()
        prev_n = n
        b = t.cross(n).normalized()
        rings.append([bm.verts.new(P[idx] + n * (math.cos(2 * math.pi * s / segs) * radius) + b * (math.sin(2 * math.pi * s / segs) * radius)) for s in range(segs)])
    end_idx = n_pts if closed else n_pts - 1
    for i in range(end_idx):
        ra, rb = rings[i], rings[(i + 1) % n_pts]
        for s in range(segs):
            ns = (s + 1) % segs
            bm.faces.new((ra[s], rb[s], rb[ns], ra[ns]))
    if not closed:
        bm.faces.new(list(reversed(rings[0])))
        bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh); bm.free()
    box_uv(mesh, 0.5)
    obj = bpy.data.objects.new(name, mesh)
    if mat: obj.data.materials.append(mat)
    for p in obj.data.polygons: p.use_smooth = True
    link(obj, col)
    return obj


def add_sphere(name, col, center, radii, mat, segs=16, rings=10):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=segs, v_segments=rings, radius=1.0)
    bmesh.ops.scale(bm, vec=radii, verts=bm.verts)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh); bm.free()
    box_uv(mesh, 0.25)
    obj = bpy.data.objects.new(name, mesh)
    obj.location = center
    obj.data.materials.append(mat)
    for p in obj.data.polygons: p.use_smooth = True
    link(obj, col)
    return obj


def export_col(col, name, out_path):
    objs = [o for o in col.objects if o.type == 'MESH']
    if not objs:
        return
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
        box_uv(joined.data, 0.5)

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
# 1. Lada 2101 (Zhiguli): Bent tubular chrome rack + arched wood slats + overriders + antenna
# ---------------------------------------------------------------------------
def build_lada2101():
    clear_scene()
    M = common_mats()
    c = make_col("Trim")
    verts, tris = load_obj_tris_unity(os.path.join(VEH_DIR, "Lada2101", "Lada2101_ChassisShell.obj"))
    ry = 1.12
    # Smooth closed tubular perimeter loop with rounded bent corners
    rx, zf, zr, cr = 0.45, 0.30, -0.74, 0.08
    rail_z = ry + 0.115
    loop = [
        (-rx + cr, zf, rail_z), (rx - cr, zf, rail_z),
        (rx, zf - cr, rail_z), (rx, zr + cr, rail_z),
        (rx - cr, zr, rail_z), (-rx + cr, zr, rail_z),
        (-rx, zr + cr, rail_z), (-rx, zf - cr, rail_z),
    ]
    add_tube("RackPerimeter", c, loop, 0.013, 12, M["chrome"], closed=True)
    # Cross tubes
    for cz in (-0.64, -0.22, 0.20):
        add_cyl(f"RackCross_{cz:.2f}", c, (-rx, cz, ry + 0.075), (rx, cz, ry + 0.075), 0.011, 0.011, 10, M["chrome"])
    # Arched beveled wooden luggage slats
    for s in range(-2, 3):
        sx = s * 0.165
        add_box(f"RackSlat_{s}", c, (sx, -0.22, ry + 0.082), (0.068, 0.96, 0.018), M["wood"], bevel_w=0.005, smooth=True)
    # 4 tubular legs with rubber gutter clamps resting cleanly on the roof rails
    for side in (-1, 1):
        for lz in (0.18, -0.62):
            surf_y = sample_surface_height(verts, tris, side * 0.49, lz, min_uy=0.95) or (ry - 0.03)
            add_cyl(f"RackLeg_{side}_{lz:.2f}", c, (side * rx, lz, rail_z), (side * 0.50, lz, surf_y + 0.01), 0.012, 0.012, 10, M["chrome"])
            add_box(f"RackFoot_{side}_{lz:.2f}", c, (side * 0.50, lz, surf_y + 0.008), (0.042, 0.065, 0.024), M["rubber"], bevel_w=0.005)
        # Sculpted chrome bumper overriders with black rubber pads (front + rear)
        for sign_z, base_z in ((1, 2.045), (-1, -2.045)):
            add_box(f"Fang_{side}_{sign_z}", c, (side * 0.34, base_z, 0.07), (0.065, 0.072, 0.22), M["chrome"], bevel_w=0.016, segs=3, smooth=True)
            add_box(f"FangPad_{side}_{sign_z}", c, (side * 0.34, base_z + sign_z * 0.038, 0.07), (0.048, 0.018, 0.17), M["rubber"], bevel_w=0.006, smooth=True)
        # Tapered rear mudflaps
        add_box(f"Mudflap_{side}", c, (side * 0.66, -1.62, -0.06), (0.21, 0.016, 0.24), M["rubber"], rot_deg=(8, 0, 0), bevel_w=0.004)
    # Cylindrical chrome grille bar
    add_cyl("GrilleBar", c, (-0.46, 2.03, 0.30), (0.46, 2.03, 0.30), 0.014, 0.014, 12, M["chrome"])
    # Tapered whip antenna + spring base + ball tip
    ax, ay_u = 0.72, 1.05
    surf_a = sample_surface_height(verts, tris, ax, ay_u, min_uy=0.35) or 0.58
    add_cyl("AntBase", c, (ax, ay_u, surf_a - 0.01), (ax, ay_u, surf_a + 0.05), 0.020, 0.011, 12, M["rubber"])
    add_cyl("AntMast", c, (ax, ay_u, surf_a + 0.04), (ax + 0.02, ay_u - 0.08, surf_a + 0.78), 0.005, 0.0025, 10, M["chrome"])
    add_sphere("AntTip", c, (ax + 0.02, ay_u - 0.08, surf_a + 0.785), (0.009, 0.009, 0.009), M["chrome"], 10, 8)
    export_col(c, "Lada2101_Trim", os.path.join(VEH_DIR, "Lada2101", "Lada2101_Trim.fbx"))


# ---------------------------------------------------------------------------
# 2. Polski Fiat 125p: Surface-hugging ivory roof skin + streamlined TAXI lamp + spears
# ---------------------------------------------------------------------------
def build_fiat125p():
    clear_scene()
    M = common_mats()
    c = make_col("Trim")
    verts, tris = load_obj_tris_unity(os.path.join(VEH_DIR, "PolskiFiat125p", "PolskiFiat125p_ChassisShell.obj"))
    add_surface_patch("IvoryRoofSkin", c, verts, tris, -0.56, 0.56, -0.78, 0.34, 8, 8, min_uy=1.02, lift=0.008, thick=0.010, mat=M["ivory"])
    ry = sample_surface_height(verts, tris, 0.0, -0.04, min_uy=1.02) or 1.12
    # Streamlined beveled TAXI roof lamp housing with rubber gasket feet
    add_box("TaxiBase", c, (0.0, -0.04, ry + 0.025), (0.38, 0.16, 0.036), M["rubber"], bevel_w=0.012, segs=3, smooth=True)
    add_box("TaxiBody", c, (0.0, -0.04, ry + 0.095), (0.34, 0.12, 0.115), M["taxi_glow"], bevel_w=0.022, segs=3, smooth=True)
    add_box("TaxiCap", c, (0.0, -0.04, ry + 0.155), (0.31, 0.10, 0.022), M["vinyl"], bevel_w=0.008, segs=2, smooth=True)
    for side in (-1, 1):
        # Tapered chrome side spear molding
        add_box(f"ChromeSpear_{side}", c, (side * 0.838, -0.06, 0.36), (0.016, 3.65, 0.024), M["chrome"], bevel_w=0.006, smooth=True)
        # Flush slim checkered Warsaw taxi band
        for k in range(8):
            zk = -0.82 + k * 0.115
            add_box(f"TaxiChk_{side}_{k}", c, (side * 0.840, zk, 0.28), (0.010, 0.108, 0.068), M["taxi_yellow"] if k % 2 == 0 else M["vinyl"], bevel_w=0.002)
    # Beveled grille surround frame
    add_box("GrilleTop", c, (0.0, 2.11, 0.385), (1.28, 0.035, 0.024), M["chrome"], bevel_w=0.006, smooth=True)
    add_box("GrilleBot", c, (0.0, 2.11, 0.225), (1.28, 0.035, 0.024), M["chrome"], bevel_w=0.006, smooth=True)
    for sx in (-0.63, 0.63):
        add_box(f"GrilleSide_{sx:.2f}", c, (sx, 2.11, 0.305), (0.024, 0.035, 0.18), M["chrome"], bevel_w=0.006, smooth=True)
    export_col(c, "PolskiFiat125p_Trim", os.path.join(VEH_DIR, "PolskiFiat125p", "PolskiFiat125p_Trim.fbx"))


# ---------------------------------------------------------------------------
# 3. Dacia 1300: Surface-hugging black vinyl roof + louver vents + round twin exhausts
# ---------------------------------------------------------------------------
def build_dacia1300():
    clear_scene()
    M = common_mats()
    c = make_col("Trim")
    verts, tris = load_obj_tris_unity(os.path.join(VEH_DIR, "Dacia1300", "Dacia1300_ChassisShell.obj"))
    add_surface_patch("VinylRoofSkin", c, verts, tris, -0.55, 0.55, -0.76, 0.28, 8, 8, min_uy=1.00, lift=0.008, thick=0.010, mat=M["vinyl"])
    # Raised stainless side seam ribs on vinyl roof
    for side in (-1, 1):
        pts = []
        for k in range(7):
            zk = -0.74 + k * 0.17
            uy = sample_surface_height(verts, tris, side * 0.52, zk, min_uy=1.00) or 1.10
            pts.append((side * 0.52, zk, uy + 0.010))
        add_tube(f"RoofTrimSeam_{side}", c, pts, 0.008, 8, M["chrome"])
        # Angled multi-blade C-pillar extractor louver vents
        for b in range(4):
            zb = -0.96 + b * 0.065
            add_box(f"CPillarLouver_{side}_{b}", c, (side * 0.65, zb, 0.78), (0.028, 0.042, 0.15), M["vinyl"], rot_deg=(18, 0, side * 8), bevel_w=0.004)
    # Rounded rubber bumper impact strips
    add_box("BumpStripF", c, (0.0, 2.215, 0.055), (1.54, 0.028, 0.044), M["rubber"], bevel_w=0.010, smooth=True)
    add_box("BumpStripR", c, (0.0, -2.215, 0.055), (1.54, 0.028, 0.044), M["rubber"], bevel_w=0.010, smooth=True)
    # Grille chrome bars
    add_box("GrilleBar1", c, (0.0, 2.16, 0.28), (0.98, 0.028, 0.018), M["chrome"], bevel_w=0.004, smooth=True)
    add_box("GrilleBar2", c, (0.0, 2.16, 0.215), (0.98, 0.028, 0.018), M["chrome"], bevel_w=0.004, smooth=True)
    # True round hollow-bore twin chrome slash-cut exhaust tips!
    add_hollow_pipe("Exhaust_L", c, (-0.38, -2.24, -0.09), (-0.38, -1.94, -0.09), 0.028, 0.022, 18, M["chrome"], slash_deg=18)
    add_hollow_pipe("Exhaust_R", c, (-0.30, -2.24, -0.09), (-0.30, -1.94, -0.09), 0.028, 0.022, 18, M["chrome"], slash_deg=18)
    export_col(c, "Dacia1300_Trim", os.path.join(VEH_DIR, "Dacia1300", "Dacia1300_Trim.fbx"))


# ---------------------------------------------------------------------------
# 4. ZAZ-968 (Zaporozhets): Sculpted aerodynamic teardrop "EARS" scoops + cream roof skin
# ---------------------------------------------------------------------------
def build_zaz968():
    clear_scene()
    M = common_mats()
    c = make_col("Trim")
    verts, tris = load_obj_tris_unity(os.path.join(VEH_DIR, "ZAZ968", "ZAZ968_ChassisShell.obj"))
    add_surface_patch("CreamRoofSkin", c, verts, tris, -0.54, 0.54, -0.68, 0.28, 8, 8, min_uy=0.92, lift=0.008, thick=0.010, mat=M["ivory"])
    # True lofted aerodynamic teardrop ZAZ-968 rear fender intake "EARS"!
    for side in (-1, 1):
        bm = bmesh.new()
        sections = [
            (-0.74, 0.06, 0.125, 0.115),
            (-0.82, 0.10, 0.135, 0.128),
            (-1.02, 0.11, 0.130, 0.122),
            (-1.26, 0.08, 0.098, 0.095),
            (-1.42, 0.03, 0.052, 0.052),
        ]
        rings = []
        n_seg = 12
        for sy, out_w, hh, _ in sections:
            ring = []
            for k in range(n_seg):
                a = 2 * math.pi * k / n_seg
                cx = math.cos(a)
                cz = math.sin(a)
                # Flatten inner side against body fender, bulge outer side smoothly!
                x_loc = (0.81 + max(0.0, cx) * out_w) * side
                z_loc = 0.35 + cz * hh
                ring.append(bm.verts.new((x_loc, sy, z_loc)))
            rings.append(ring)
        for i in range(len(rings) - 1):
            ra, rb = rings[i], rings[i + 1]
            for k in range(n_seg):
                nk = (k + 1) % n_seg
                if side > 0: bm.faces.new((ra[k], ra[nk], rb[nk], rb[k]))
                else: bm.faces.new((ra[nk], ra[k], rb[k], rb[nk]))
        bm.faces.new(rings[-1] if side > 0 else list(reversed(rings[-1])))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        mesh = bpy.data.meshes.new(f"EarFairing_{side}")
        bm.to_mesh(mesh); bm.free()
        box_uv(mesh, 0.4)
        obj = bpy.data.objects.new(f"EarFairing_{side}", mesh)
        obj.data.materials.append(M["paint"])
        for p in obj.data.polygons: p.use_smooth = True
        link(obj, c)
        # Recessed dark intake throat + horizontal louver fins + chrome rim
        add_box(f"EarMouth_{side}", c, (side * 0.855, -0.75, 0.35), (0.095, 0.04, 0.18), M["grille"], bevel_w=0.012, smooth=True)
        for lv in (-0.05, 0.0, 0.05):
            add_box(f"EarFin_{side}_{lv:.2f}", c, (side * 0.865, -0.732, 0.35 + lv), (0.085, 0.022, 0.010), M["chrome"], bevel_w=0.002)
        add_box(f"EarTrim_{side}", c, (side * 0.915, -1.04, 0.35), (0.014, 0.50, 0.024), M["chrome"], bevel_w=0.005, smooth=True)
    # Contoured chrome nose eyebrow + sleek tapered hood spear flush against hood!
    add_box("NoseEyebrow", c, (0.0, 1.87, 0.34), (0.94, 0.036, 0.028), M["chrome"], bevel_w=0.010, smooth=True)
    h_verts, h_tris = load_obj_tris_unity(os.path.join(VEH_DIR, "ZAZ968", "ZAZ968_Hood.obj"))
    if h_verts:
        add_surface_patch("NoseSpearFlush", c, h_verts, h_tris, -0.022, 0.022, 1.28, 1.72, 2, 5, min_uy=0.35, lift=0.008, thick=0.012, mat=M["chrome"])
    export_col(c, "ZAZ968_Trim", os.path.join(VEH_DIR, "ZAZ968", "ZAZ968_Trim.fbx"))

    # Rear engine-lid louvers (exported separately at car origin so we attach to TrunkLid_Hinge!)
    clear_scene()
    M = common_mats()
    c2 = make_col("TrunkTrim")
    t_verts, t_tris = load_obj_tris_unity(os.path.join(VEH_DIR, "ZAZ968", "ZAZ968_TrunkLid.obj"))
    for i in range(4):
        zi = -1.16 - i * 0.125
        uy = sample_surface_height(t_verts, t_tris, 0.0, zi, min_uy=0.30) or 0.49
        add_box(f"RearLouver_{i}", c2, (0.0, zi, uy + 0.008), (0.74, 0.042, 0.014), M["grille"], rot_deg=(12, 0, 0), bevel_w=0.003)
    export_col(c2, "ZAZ968_TrunkTrim", os.path.join(VEH_DIR, "ZAZ968", "ZAZ968_TrunkTrim.fbx"))


# ---------------------------------------------------------------------------
# 5. Polski Fiat 126p: Wrap-around rounded polyurethane bumpers + tubular roof basket
# ---------------------------------------------------------------------------
def build_fiat126p():
    clear_scene()
    M = common_mats()
    c = make_col("Trim")
    verts, tris = load_obj_tris_unity(os.path.join(VEH_DIR, "PolskiFiat126p", "PolskiFiat126p_ChassisShell.obj"))
    for label, by in (("FrontBumper", 1.54), ("RearBumper", -1.54)):
        add_box(label, c, (0.0, by, 0.04), (1.44, 0.11, 0.13), M["vinyl"], bevel_w=0.028, segs=3, smooth=True)
        for side in (-1, 1):
            add_box(f"{label}_Wrap_{side}", c, (side * 0.70, by - (0.14 if by > 0 else -0.14), 0.04), (0.055, 0.28, 0.12), M["vinyl"], bevel_w=0.018, segs=3, smooth=True)
    for side in (-1, 1):
        add_box(f"RubStrip_{side}", c, (side * 0.715, -0.02, 0.16), (0.026, 2.30, 0.052), M["vinyl"], bevel_w=0.010, smooth=True)
        add_box(f"Rocker_{side}", c, (side * 0.695, 0.0, -0.08), (0.045, 1.54, 0.065), M["vinyl"], bevel_w=0.008)
    # Tubular bent-wire roof parcel basket
    ry = sample_surface_height(verts, tris, 0.0, -0.18, min_uy=0.95) or 1.06
    rx, zf, zr, cr = 0.37, 0.24, -0.60, 0.06
    loop = [
        (-rx + cr, zf, ry + 0.095), (rx - cr, zf, ry + 0.095),
        (rx, zf - cr, ry + 0.095), (rx, zr + cr, ry + 0.095),
        (rx - cr, zr, ry + 0.095), (-rx + cr, zr, ry + 0.095),
        (-rx, zr + cr, ry + 0.095), (-rx, zf - cr, ry + 0.095),
    ]
    add_tube("BasketRim", c, loop, 0.011, 10, M["vinyl"], closed=True)
    for cz in (-0.50, -0.18, 0.14):
        add_cyl(f"BasketBar_{cz:.2f}", c, (-rx, cz, ry + 0.06), (rx, cz, ry + 0.06), 0.009, 0.009, 8, M["vinyl"])
    for side in (-1, 1):
        for lz in (0.14, -0.50):
            add_cyl(f"BasketFoot_{side}_{lz:.2f}", c, (side * rx, lz, ry + 0.095), (side * 0.40, lz, ry - 0.01), 0.010, 0.010, 8, M["vinyl"])
    export_col(c, "PolskiFiat126p_Trim", os.path.join(VEH_DIR, "PolskiFiat126p", "PolskiFiat126p_Trim.fbx"))


# ---------------------------------------------------------------------------
# 6. Melkus RS 1000 Sport: Airfoil wing + surface-hugging racing stripes + quad pipes
# ---------------------------------------------------------------------------
def build_melkus():
    clear_scene()
    M = common_mats()
    c = make_col("Trim")
    cv, ct = load_obj_tris_unity(os.path.join(VEH_DIR, "MelkusRS1000_Sport", "MelkusRS1000_Sport_ChassisShell.obj"))
    hv, ht = load_obj_tris_unity(os.path.join(VEH_DIR, "MelkusRS1000_Sport", "MelkusRS1000_Sport_Hood.obj"))
    tv, tt = load_obj_tris_unity(os.path.join(VEH_DIR, "MelkusRS1000_Sport", "MelkusRS1000_Sport_TrunkLid.obj"))

    # Flush curved twin white racing stripes on ROOF
    for s in (-1, 1):
        x0, x1 = (0.07, 0.18) if s > 0 else (-0.18, -0.07)
        add_surface_patch(f"RoofStripe_{s}", c, cv, ct, x0, x1, -0.56, 0.34, 3, 7, min_uy=0.72, lift=0.006, thick=0.008, mat=M["white"])
        # Sculpted NACA-style side cooling scoops (slim fender-hugging fairing)
        add_box(f"SideScoop_{s}", c, (s * 0.840, -0.52, 0.18), (0.026, 0.44, 0.17), M["vinyl"], bevel_w=0.010, segs=3, smooth=True)
        add_box(f"ScoopMouth_{s}", c, (s * 0.848, -0.31, 0.18), (0.020, 0.04, 0.13), M["grille"], bevel_w=0.005)
        # Swept spoiler pylon struts
        add_box(f"WingStrut_{s}", c, (s * 0.50, -1.86, 0.56), (0.032, 0.18, 0.16), M["vinyl"], rot_deg=(-18, 0, 0), bevel_w=0.008, smooth=True)
        # Tapered wing endplates
        add_box(f"WingEnd_{s}", c, (s * 0.77, -1.91, 0.65), (0.020, 0.28, 0.13), M["vinyl"], rot_deg=(-8, 0, 0), bevel_w=0.006, smooth=True)
        # Quad hollow-bore chrome slash-cut sport exhausts!
        add_hollow_pipe(f"SportEx_{s}_A", c, (s * 0.21, -2.08, -0.04), (s * 0.21, -1.82, -0.04), 0.026, 0.020, 16, M["chrome"], slash_deg=20)
        add_hollow_pipe(f"SportEx_{s}_B", c, (s * 0.285, -2.08, -0.04), (s * 0.285, -1.82, -0.04), 0.026, 0.020, 16, M["chrome"], slash_deg=20)
    # Campered airfoil rear wing blade (lofted airfoil cross-section!)
    bm = bmesh.new()
    airfoil = [
        (0.11, 0.018), (0.06, 0.026), (-0.02, 0.022), (-0.12, 0.004),
        (-0.12, -0.006), (-0.02, -0.008), (0.07, -0.004), (0.12, 0.006),
    ]
    rL = [bm.verts.new((-0.76, -1.90 + py, 0.64 + pz)) for py, pz in airfoil]
    rR = [bm.verts.new(( 0.76, -1.90 + py, 0.64 + pz)) for py, pz in airfoil]
    for i in range(len(airfoil)):
        ni = (i + 1) % len(airfoil)
        bm.faces.new((rL[i], rR[i], rR[ni], rL[ni]))
    bm.faces.new(list(reversed(rL)))
    bm.faces.new(rR)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new("AirfoilWing")
    bm.to_mesh(mesh); bm.free()
    box_uv(mesh, 0.5)
    wing = bpy.data.objects.new("AirfoilWing", mesh)
    wing.data.materials.append(M["vinyl"])
    for p in wing.data.polygons: p.use_smooth = True
    link(wing, c)
    export_col(c, "MelkusRS1000_Sport_Trim", os.path.join(VEH_DIR, "MelkusRS1000_Sport", "MelkusRS1000_Sport_Trim.fbx"))

    # Flush hood stripes (moves with Hood_Hinge!)
    if hv:
        clear_scene()
        M = common_mats()
        ch = make_col("HoodTrim")
        for s in (-1, 1):
            x0, x1 = (0.07, 0.18) if s > 0 else (-0.18, -0.07)
            add_surface_patch(f"HoodStripe_{s}", ch, hv, ht, x0, x1, 0.68, 1.88, 3, 9, min_uy=0.10, lift=0.006, thick=0.008, mat=M["white"])
        export_col(ch, "MelkusRS1000_Sport_HoodTrim", os.path.join(VEH_DIR, "MelkusRS1000_Sport", "MelkusRS1000_Sport_HoodTrim.fbx"))

    # Flush rear engine-lid stripes (moves with TrunkLid_Hinge!)
    if tv:
        clear_scene()
        M = common_mats()
        ct2 = make_col("TrunkTrim")
        for s in (-1, 1):
            x0, x1 = (0.07, 0.18) if s > 0 else (-0.18, -0.07)
            add_surface_patch(f"TrunkStripe_{s}", ct2, tv, tt, x0, x1, -1.86, -0.94, 3, 7, min_uy=0.20, lift=0.014, thick=0.008, mat=M["white"])
        export_col(ct2, "MelkusRS1000_Sport_TrunkTrim", os.path.join(VEH_DIR, "MelkusRS1000_Sport", "MelkusRS1000_Sport_TrunkTrim.fbx"))


# ---------------------------------------------------------------------------
# 7. ZIL-130 Truck: Round chrome exhaust stack + heat shield + domed cab markers + stake rack
# ---------------------------------------------------------------------------
def build_zil130():
    clear_scene()
    M = common_mats()
    c = make_col("Trim")
    # Beveled white radiator grille mask + steel vertical bars
    add_box("WhiteGrille", c, (0.0, 3.215, 1.00), (1.26, 0.055, 0.62), M["ivory"], bevel_w=0.018, segs=3, smooth=True)
    for g in range(-2, 3):
        add_box(f"GrilleBar_{g}", c, (g * 0.21, 3.245, 0.99), (0.032, 0.032, 0.44), M["grille"], bevel_w=0.006)
    # 3 domed teardrop amber cab-brow marker lamps with chrome bezels
    for k in (-1, 0, 1):
        mx = k * 0.28
        add_cyl(f"CabBase_{k}", c, (mx, 1.24, 2.20), (mx, 1.24, 2.24), 0.048, 0.042, 14, M["chrome"])
        add_sphere(f"CabDome_{k}", c, (mx, 1.24, 2.25), (0.038, 0.052, 0.034), M["amber"], 14, 10)
    # True round cylindrical vertical chrome exhaust stack + perforated heat shield + angled rain flapper!
    ex = 1.06
    add_cyl("ExhaustLower", c, (ex, 0.14, 0.90), (ex, 0.14, 1.18), 0.048, 0.048, 18, M["steel"])
    add_cyl("HeatShield", c, (ex, 0.14, 1.14), (ex, 0.14, 2.15), 0.068, 0.068, 20, M["chrome"])
    add_hollow_pipe("ExhaustTip", c, (ex, 0.14, 2.86), (ex, 0.14, 2.12), 0.050, 0.042, 20, M["chrome"], slash_deg=22)
    add_box("FlapperCap", c, (ex, 0.13, 2.885), (0.11, 0.12, 0.012), M["chrome"], rot_deg=(-18, 0, 0), bevel_w=0.003)
    for bz in (1.30, 1.92):
        add_box(f"StackBracket_{bz:.2f}", c, (ex - 0.08, 0.14, bz), (0.16, 0.035, 0.035), M["steel"], bevel_w=0.005)
    # Detailed beveled wooden stake-rack planks with bolted steel brackets
    for side in (-1, 1):
        add_box(f"StakeTop_{side}", c, (side * 1.13, -1.65, 1.84), (0.062, 3.22, 0.095), M["wood"], bevel_w=0.008)
        for p in range(4):
            py = -0.25 - p * 0.94
            add_box(f"StakePost_{side}_{p}", c, (side * 1.13, py, 1.66), (0.072, 0.082, 0.44), M["wood"], bevel_w=0.008)
            add_box(f"StakeClamp_{side}_{p}", c, (side * 1.13, py, 1.48), (0.082, 0.092, 0.06), M["steel"], bevel_w=0.005)
    export_col(c, "ZIL130_Truck_Trim", os.path.join(VEH_DIR, "ZIL130_Truck", "ZIL130_Truck_Trim.fbx"))


# ---------------------------------------------------------------------------
# 8. Ikarus 260 Bus: Flush transit livery bands + beveled destination visor + domed hatches
# ---------------------------------------------------------------------------
def build_ikarus260():
    clear_scene()
    M = common_mats()
    c = make_col("Trim")
    for side in (-1, 1):
        add_box(f"RedBelt_{side}", c, (side * 1.216, 0.0, 1.22), (0.014, 8.28, 0.13), M["crimson"], bevel_w=0.004)
        add_box(f"CreamBand_{side}", c, (side * 1.215, 0.0, 2.52), (0.012, 8.28, 0.25), M["ivory"], bevel_w=0.004)
    add_box("FrontRed", c, (0.0, 4.192, 1.22), (2.40, 0.016, 0.13), M["crimson"], bevel_w=0.004)
    # Beveled destination header housing with recessed glowing lens
    add_box("DestFrame", c, (0.0, 4.205, 2.58), (1.56, 0.075, 0.25), M["vinyl"], bevel_w=0.018, segs=3, smooth=True)
    add_box("DestGlow", c, (0.0, 4.242, 2.58), (1.36, 0.016, 0.155), M["taxi_glow"], bevel_w=0.005)
    # 3 stamped domed steel roof vent hatches with rubber perimeter gaskets
    for h in (-1, 0, 1):
        hz = h * 2.2
        add_box(f"HatchGasket_{h}", c, (0.0, hz, 2.74), (0.94, 0.90, 0.032), M["rubber"], bevel_w=0.012)
        add_box(f"HatchLid_{h}", c, (0.0, hz, 2.775), (0.88, 0.84, 0.055), M["ivory"], bevel_w=0.024, segs=3, smooth=True)
    export_col(c, "Ikarus260_Bus_Trim", os.path.join(VEH_DIR, "Ikarus260_Bus", "Ikarus260_Bus_Trim.fbx"))


# ---------------------------------------------------------------------------
# 9. Sculpted Interactive Cockpit Controls (replacing cube switches!)
# ---------------------------------------------------------------------------
def build_cockpit_controls():
    os.makedirs(MOD_DIR, exist_ok=True)
    # Headlight pull switch (hex chrome bezel + stalk + turned ribbed knob)
    clear_scene(); M = common_mats(); c = make_col("Ctrl")
    add_cyl("HexNut", c, (0, 0.0, 0), (0, -0.014, 0), 0.018, 0.018, 6, M["chrome"])
    add_cyl("Shaft", c, (0, -0.012, 0), (0, -0.042, 0), 0.005, 0.005, 12, M["chrome"])
    add_cyl("Knob", c, (0, -0.038, 0), (0, -0.056, 0), 0.016, 0.014, 18, M["amber"])
    add_cyl("KnobCap", c, (0, -0.055, 0), (0, -0.058, 0), 0.009, 0.009, 14, M["chrome"])
    export_col(c, "Control_HeadlightPullSwitch", os.path.join(MOD_DIR, "Control_HeadlightPullSwitch.fbx"))

    # Ignition key lock (beveled chrome bezel + cylinder + key blade & bakelite bow)
    clear_scene(); M = common_mats(); c = make_col("Ctrl")
    add_cyl("Collar", c, (0, 0.0, 0), (0, -0.018, 0), 0.020, 0.017, 18, M["chrome"])
    add_cyl("Barrel", c, (0, -0.016, 0), (0, -0.025, 0), 0.012, 0.012, 16, M["steel"])
    add_box("KeyBlade", c, (0, -0.034, 0), (0.003, 0.020, 0.012), M["chrome"], bevel_w=0.001)
    add_box("KeyBow", c, (0, -0.054, 0), (0.006, 0.026, 0.022), M["bakelite"], bevel_w=0.004, smooth=True)
    export_col(c, "Control_IgnitionKeyLock", os.path.join(MOD_DIR, "Control_IgnitionKeyLock.fbx"))

    # Handbrake lever (pleated rubber boot + angled chrome shaft + contoured grip + button!)
    clear_scene(); M = common_mats(); c = make_col("Ctrl")
    add_cyl("Boot", c, (0, 0.0, 0.0), (0, 0.0, 0.055), 0.038, 0.018, 14, M["rubber"])
    add_cyl("Shaft", c, (0, 0.0, 0.04), (0, -0.18, 0.14), 0.009, 0.009, 12, M["chrome"])
    add_cyl("Grip", c, (0, -0.16, 0.13), (0, -0.27, 0.19), 0.016, 0.015, 16, M["rubber"])
    add_cyl("Button", c, (0, -0.265, 0.188), (0, -0.285, 0.199), 0.008, 0.007, 12, M["chrome"])
    export_col(c, "Control_HandbrakeLever", os.path.join(MOD_DIR, "Control_HandbrakeLever.fbx"))


if __name__ == "__main__":
    build_lada2101()
    build_fiat125p()
    build_dacia1300()
    build_zaz968()
    build_fiat126p()
    build_melkus()
    build_zil130()
    build_ikarus260()
    build_cockpit_controls()
    print("[DONE] Exported all sculpted trim & cockpit control FBXs!")
