"""
Bespoke Multi-Material Interior Builder for Beatall Diesel (Classic Beetle Foundation)
Matches exact coordinate & FBX export conventions of build_eastern_bloc_interiors.py:
  Blender Z-up: +X = Right (Passenger), -X = Left (Driver, LHD), +Y = Forward, +Z = Up
  FBX export:   rot180(Z) + axis_forward='-Z', axis_up='Y', bake_space_transform=True
                -> Unity (UX, UY, UZ) = (BX, BZ, BY)

Exports 3 multi-material FBXs to Assets/_Project/Art/Models/Vehicles/Beatall/:
  - Beatall_InteriorCabin.fbx
  - Beatall_DoorLeftInterior.fbx
  - Beatall_DoorRightInterior.fbx
"""
import math
import os
import bpy
import bmesh
from mathutils import Vector, Euler

OUT_DIR = r"d:\UnityGames\brukma\Assets\_Project\Art\Models\Vehicles\Beatall"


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
    obj.rotation_mode = 'QUATERNION'
    obj.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(diff.normalized())
    if mat:
        obj.data.materials.append(mat)
    if smooth:
        for poly in obj.data.polygons:
            poly.use_smooth = True
    link_obj(obj, col)
    return obj


def join_collection(col, name):
    objs = [o for o in col.objects if o.type == 'MESH']
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.join()
    res = bpy.context.view_layer.objects.active
    res.name = name
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    return res


def export_fbx(obj, filepath):
    bpy.ops.object.select_all(action='DESELECT')
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    # Match build_eastern_bloc_interiors.py: rot180(Z) + axis_forward='-Z', axis_up='Y'
    obj.rotation_euler = Euler((0.0, 0.0, math.pi), 'XYZ')
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    bpy.ops.export_scene.fbx(
        filepath=filepath,
        use_selection=True,
        global_scale=1.0,
        apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_ALL',
        bake_space_transform=True,
        axis_forward='-Z',
        axis_up='Y',
        object_types={'MESH'},
        use_mesh_modifiers=True,
        mesh_smooth_type='FACE',
        path_mode='AUTO',
    )
    print(f"EXPORTED FBX: {filepath}")


def build_materials():
    return {
        "dash_black": make_mat("M_DashBlackVinyl", (0.055, 0.057, 0.060), 0.02, 0.56),
        "chrome": make_mat("M_TrimChrome", (0.88, 0.90, 0.92), 0.95, 0.12),
        "bakelite": make_mat("M_BakeliteBlack", (0.035, 0.035, 0.038), 0.05, 0.28, 0.25),
        "rubber": make_mat("M_RubberPedal", (0.045, 0.046, 0.050), 0.0, 0.78),
        "seat_fabric": make_mat("M_SeatFabric", (0.48, 0.36, 0.24), 0.0, 0.88),
        "seat_vinyl": make_mat("M_SeatVinyl", (0.38, 0.28, 0.18), 0.02, 0.52),
        "door_card": make_mat("M_DoorCard", (0.44, 0.32, 0.21), 0.02, 0.56),
        "door_lower": make_mat("M_DoorLower", (0.24, 0.17, 0.12), 0.02, 0.62),
        "carpet": make_mat("M_CarpetDark", (0.14, 0.13, 0.12), 0.0, 0.94),
        "headliner": make_mat("M_Headliner", (0.82, 0.80, 0.75), 0.0, 0.86),
        "body_paint": make_mat("M_BodyPaint", (0.86, 0.36, 0.09), 0.10, 0.24, 0.45),
    }


def build_interior_cabin(col, M):
    hw = 0.54
    fz = -0.055
    bz = 0.54
    hl_z = 1.00

    # 1. Floor pan + central tunnel
    add_box("FloorPan", col, (0.0, -0.10, fz), (hw * 2.02, 1.56, 0.04), M["carpet"])
    add_box("Tunnel", col, (0.0, -0.02, fz + 0.08), (0.14, 1.48, 0.13), M["carpet"], bevel_width=0.02, smooth=True)

    # 2. Front firewall bulkhead (seals off front cooler/radiator bay cleanly!)
    add_box("Firewall", col, (0.0, 0.68, 0.24), (hw * 2.04, 0.06, 0.62), M["dash_black"])

    # 3. Rear bulkhead + parcel shelf (seals off rear Diesel engine bay cleanly!)
    add_box("RearBulkhead", col, (0.0, -0.96, 0.24), (hw * 2.04, 0.06, 0.62), M["carpet"])
    add_box("RearParcelShelf", col, (0.0, -1.08, 0.56), (hw * 1.88, 0.28, 0.06), M["carpet"])

    # 4. Classic Beetle painted-metal lower dash + black padded upper dash crash pad
    add_box("DashPaintFace", col, (0.0, 0.54, 0.48), (hw * 1.98, 0.18, 0.18), M["body_paint"], bevel_width=0.015, smooth=True)
    add_box("DashPadTop", col, (0.0, 0.56, 0.58), (hw * 1.98, 0.22, 0.06), M["dash_black"], bevel_width=0.018, smooth=True)
    add_box("GloveboxLid", col, (0.28, 0.45, 0.47), (0.28, 0.02, 0.11), M["body_paint"], bevel_width=0.004)
    add_box("GloveboxLatch", col, (0.28, 0.44, 0.49), (0.04, 0.015, 0.018), M["chrome"])
    # Classic round Beetle speedometer binnacle cowl
    add_cylinder("SpeedoBinnacle", col, (-0.30, 0.50, 0.52), (-0.30, 0.42, 0.52), 0.068, 0.062, 20, M["bakelite"])
    add_cylinder("SteeringColShroud", col, (-0.30, 0.58, 0.43), (-0.30, 0.34, 0.52), 0.036, 0.026, 14, M["bakelite"])

    # 5. Classic tan-vinyl front seats + rear bench seat
    for side in (-1, 1):
        sx = side * 0.28
        sy = -0.02
        # Seat rails + cushion
        add_box(f"SeatBase_{side}", col, (sx, sy, fz + 0.14), (0.38, 0.40, 0.11), M["seat_vinyl"], bevel_width=0.022, smooth=True)
        add_box(f"SeatInsert_{side}", col, (sx, sy + 0.01, fz + 0.195), (0.28, 0.34, 0.02), M["seat_fabric"], bevel_width=0.008, smooth=True)
        # Backrest tilted gently backward
        add_box(f"SeatBack_{side}", col, (sx, sy - 0.19, fz + 0.42), (0.37, 0.09, 0.46), M["seat_vinyl"], rot_deg=(12, 0, 0), bevel_width=0.022, smooth=True)
        add_box(f"SeatBackInsert_{side}", col, (sx, sy - 0.145, fz + 0.42), (0.27, 0.02, 0.38), M["seat_fabric"], rot_deg=(12, 0, 0), bevel_width=0.008, smooth=True)
        # Classic headrest
        add_box(f"Headrest_{side}", col, (sx, sy - 0.24, fz + 0.72), (0.20, 0.07, 0.14), M["seat_vinyl"], bevel_width=0.018, smooth=True)

    # Rear bench seat
    add_box("RearBenchBase", col, (0.0, -0.62, fz + 0.13), (hw * 1.88, 0.36, 0.12), M["seat_vinyl"], bevel_width=0.024, smooth=True)
    add_box("RearBenchBack", col, (0.0, -0.82, fz + 0.39), (hw * 1.84, 0.10, 0.44), M["seat_vinyl"], rot_deg=(10, 0, 0), bevel_width=0.024, smooth=True)

    # 6. Light curved headliner (tucked strictly inside roof header!) + rear side quarter panels
    add_box("Headliner", col, (0.0, -0.24, 0.985), (0.72, 0.72, 0.025), M["headliner"], bevel_width=0.01, smooth=True)
    for side in (-1, 1):
        ix = side * (hw - 0.02)
        add_box(f"QuarterCard_{side}", col, (ix, -0.68, 0.28), (0.025, 0.54, 0.46), M["door_card"], bevel_width=0.006)
        add_box(f"QuarterLower_{side}", col, (ix - side * 0.006, -0.68, 0.08), (0.014, 0.50, 0.18), M["door_lower"])


def build_door_interior(col, side, M):
    # Strictly INSIDE the Sculta door skin (outer X ~ ±0.625, inner cavity X ~ ±0.52) so ZERO poke-through!
    ix = side * 0.505
    d_y0 = -0.38
    d_y1 = 0.54
    d_mid = 0.5 * (d_y0 + d_y1)
    d_len = d_y1 - d_y0
    fz = 0.00
    bz = 0.52

    add_box(f"DoorCard_{side}", col, (ix, d_mid, 0.5 * (fz + bz)), (0.020, d_len, bz - fz - 0.04), M["door_card"], bevel_width=0.004)
    add_box(f"DoorLower_{side}", col, (ix - side * 0.010, d_mid, fz + 0.10), (0.010, d_len - 0.04, 0.16), M["door_lower"])
    add_box(f"DoorArmrest_{side}", col, (ix - side * 0.032, d_mid - 0.04, bz - 0.16), (0.048, 0.26, 0.038), M["bakelite"], bevel_width=0.010, smooth=True)
    # Window crank boss
    cy = d_y1 - 0.20
    add_cylinder(f"CrankBase_{side}", col, (ix - side * 0.008, cy, bz - 0.12), (ix - side * 0.024, cy, bz - 0.12), 0.016, 0.014, 14, M["chrome"])
    add_box(f"CrankArm_{side}", col, (ix - side * 0.026, cy, bz - 0.155), (0.008, 0.014, 0.072), M["chrome"], bevel_width=0.002)
    add_cylinder(f"CrankKnob_{side}", col, (ix - side * 0.028, cy, bz - 0.185), (ix - side * 0.048, cy, bz - 0.185), 0.009, 0.011, 12, M["bakelite"])
    add_box(f"Latch_{side}", col, (ix - side * 0.015, d_y1 - 0.10, bz - 0.06), (0.014, 0.056, 0.014), M["bakelite"])


def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    clear_scene()
    M = build_materials()

    col_cabin = make_collection("InteriorCabin")
    col_dl = make_collection("DoorLeftInterior")
    col_dr = make_collection("DoorRightInterior")

    build_interior_cabin(col_cabin, M)
    build_door_interior(col_dl, -1, M)
    build_door_interior(col_dr, 1, M)

    obj_cabin = join_collection(col_cabin, "Beatall_InteriorCabin")
    obj_dl = join_collection(col_dl, "Beatall_DoorLeftInterior")
    obj_dr = join_collection(col_dr, "Beatall_DoorRightInterior")

    export_fbx(obj_cabin, os.path.join(OUT_DIR, "Beatall_InteriorCabin.fbx"))
    export_fbx(obj_dl, os.path.join(OUT_DIR, "Beatall_DoorLeftInterior.fbx"))
    export_fbx(obj_dr, os.path.join(OUT_DIR, "Beatall_DoorRightInterior.fbx"))
    print("[DONE] Exported Beatall interior FBXs!")


if __name__ == "__main__":
    main()
