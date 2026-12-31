#!/usr/bin/env python3
"""
Parametric Sculta 0.4.6 generator for Beatall Diesel (Classic Beetle Foundation)
Measured from Beatall.fbx: W=1.54m, L=4.04m, Roof=1.13m, Sill=-0.14m, wheel hub Z=-0.020
Sculta coords: +X = Right, +Y = Forward, +Z = Up (meters)

Usage:
  python build_beatall_sculta.py --render
  python build_beatall_sculta.py --export
  python build_beatall_sculta.py --render --export
"""
import argparse
import math
import os
import subprocess
import sys

REPO = r"d:\UnityGames\brukma"
SCULTA_DIR = os.path.join(REPO, "ScultaModels")
VEH_OUT_DIR = os.path.join(REPO, "Assets", "_Project", "Art", "Models", "Vehicles", "Beatall")
LIGHTS_OUT_DIR = os.path.join(REPO, "Assets", "_Project", "Art", "Models", "ModularParts", "Lights")
SCRATCH_QA = r"C:\Users\User\.gemini\antigravity\brain\460d3b46-6d9b-4c8a-b6c3-3d79676edb3c\scratch\sculta_qa"

sys.path.insert(0, SCULTA_DIR)
from export_sculta_parts import export_part, render_preview


def fillet_poly(pts, radius=0.04, segs=3):
    """Round every corner of a closed 2D polygon with circular-arc segments."""
    n = len(pts)
    out = []
    for i in range(n):
        p0 = pts[(i - 1) % n]
        p1 = pts[i]
        p2 = pts[(i + 1) % n]
        v1x, v1y = p0[0] - p1[0], p0[1] - p1[1]
        v2x, v2y = p2[0] - p1[0], p2[1] - p1[1]
        l1 = math.hypot(v1x, v1y)
        l2 = math.hypot(v2x, v2y)
        if l1 < 1e-6 or l2 < 1e-6 or radius <= 0:
            out.append(p1)
            continue
        u1x, u1y = v1x / l1, v1y / l1
        u2x, u2y = v2x / l2, v2y / l2
        dot = max(-0.9999, min(0.9999, u1x * u2x + u1y * u2y))
        ang = math.acos(dot)
        if ang > math.pi - 0.02 or ang < 0.05:
            out.append(p1)
            continue
        half = ang * 0.5
        t = min(radius / math.tan(half), l1 * 0.42, l2 * 0.42)
        if t < 1e-4:
            out.append(p1)
            continue
        s1 = (p1[0] + u1x * t, p1[1] + u1y * t)
        s2 = (p1[0] + u2x * t, p1[1] + u2y * t)
        # Quadratic bezier approx along corner (super clean & never self-intersects)
        for k in range(segs + 1):
            u = k / segs
            iu = 1.0 - u
            px = iu * iu * s1[0] + 2 * iu * u * p1[0] + u * u * s2[0]
            py = iu * iu * s1[1] + 2 * iu * u * p1[1] + u * u * s2[1]
            out.append((px, py))
    return out


def rounded_rect_pts(w, h, cx=0.0, cy=0.0, r=0.1, segs=4):
    hw, hh = w * 0.5, h * 0.5
    r = min(r, hw * 0.9, hh * 0.9)
    pts = []
    corners = [
        (cx + hw - r, cy + hh - r, 0.0, math.pi * 0.5),
        (cx - hw + r, cy + hh - r, math.pi * 0.5, math.pi),
        (cx - hw + r, cy - hh + r, math.pi, math.pi * 1.5),
        (cx + hw - r, cy - hh + r, math.pi * 1.5, math.pi * 2.0),
    ]
    for ox, oy, a0, a1 in corners:
        for k in range(segs + 1):
            a = a0 + (a1 - a0) * (k / segs)
            pts.append((ox + math.cos(a) * r, oy + math.sin(a) * r))
    return pts


def fmt(pts):
    return "[" + ", ".join(f"({x:.4f},{y:.4f})" for x, y in pts) + "]"


def ext_yz(pts, x0, x1, r=0.0, segs=3):
    """Extrude 2D (Y_car, Z_car) polygon along car X axis [x0, x1]."""
    p = fillet_poly(pts, r, segs) if r > 0 else pts
    # Local (u, v, w) -> rot(90, 0, 90) -> (w, u, v) = (X, Y, Z)
    return f"extrude2d({fmt(p)}, {x0:.4f}, {x1:.4f}) | rot(90, 0, 90)"


def ext_xz(pts, y0, y1, r=0.0, segs=3):
    """Extrude 2D (X_car, Z_car) polygon along car Y axis [y0, y1]."""
    p = fillet_poly(pts, r, segs) if r > 0 else pts
    # Local (u, v, w) -> rot(90, 0, 0) -> (u, -w, v), so w in [-y1, -y0] -> Y in [y0, y1]
    return f"extrude2d({fmt(p)}, {-y1:.4f}, {-y0:.4f}) | rot(90, 0, 0)"


def ext_xy(pts, z0, z1, r=0.0, segs=3):
    """Extrude 2D (X_car, Y_car) polygon along car Z axis [z0, z1]."""
    p = fillet_poly(pts, r, segs) if r > 0 else pts
    return f"extrude2d({fmt(p)}, {z0:.4f}, {z1:.4f})"


def generate_sculta_source():
    front_axle_y = 1.22
    rear_axle_y = -1.20
    wheel_center_z = -0.02
    arch_r = 0.340
    hub_x = 0.625

    # ---- Central Beetle body tub ----
    tub_side_pts = [
        (-1.84, -0.10), (-1.95, 0.04), (-1.93, 0.27), (-1.79, 0.45),
        (-1.54, 0.56), (-1.12, 0.60), (0.68, 0.63), (1.22, 0.59),
        (1.62, 0.48), (1.88, 0.30), (1.94, 0.08), (1.80, -0.11),
    ]
    tub_cross_pts = [
        (-0.54, -0.13), (-0.61, 0.06), (-0.635, 0.32), (-0.605, 0.51),
        (-0.515, 0.625), (0.0, 0.680), (0.515, 0.625), (0.605, 0.51),
        (0.635, 0.32), (0.61, 0.06), (0.54, -0.13),
    ]
    tub_plan_pts = [
        (-0.37, -1.96), (0.37, -1.96), (0.56, -1.56), (0.635, -0.84),
        (0.635, 0.68), (0.55, 1.48), (0.37, 1.95), (-0.37, 1.95),
        (-0.55, 1.48), (-0.635, 0.68), (-0.635, -0.84), (-0.56, -1.56),
    ]

    # ---- Domed Beetle greenhouse loft + side profile clamp ----
    gh_s0 = rounded_rect_pts(1.22, 2.02, 0.0, -0.34, 0.24, segs=4)
    gh_s1 = rounded_rect_pts(1.14, 1.82, 0.0, -0.30, 0.23, segs=4)
    gh_s2 = rounded_rect_pts(1.05, 1.56, 0.0, -0.25, 0.22, segs=4)
    gh_s3 = rounded_rect_pts(0.95, 1.30, 0.0, -0.21, 0.20, segs=4)
    gh_s4 = rounded_rect_pts(0.82, 1.02, 0.0, -0.17, 0.19, segs=4)
    gh_s5 = rounded_rect_pts(0.56, 0.66, 0.0, -0.15, 0.15, segs=4)

    gh_side_clamp = [
        (-1.68, 0.42), (-1.36, 0.69), (-0.98, 0.935), (-0.56, 1.085),
        (-0.18, 1.135), (0.18, 1.120), (0.42, 1.030), (0.69, 0.575),
        (0.76, 0.42),
    ]

    # ---- Sweeping Rounded Beetle Fenders ----
    f_fend_side = [
        (0.70, -0.13), (0.74, 0.16), (0.92, 0.43), (1.22, 0.50),
        (1.56, 0.46), (1.79, 0.30), (1.80, 0.03), (1.66, -0.12),
    ]
    f_fend_plan_r = [
        (0.40, 0.68), (0.69, 0.74), (0.775, 1.12),
        (0.770, 1.48), (0.68, 1.80), (0.40, 1.81),
    ]
    f_fend_cross_r = [
        (0.38, -0.15), (0.765, -0.15), (0.770, 0.22),
        (0.665, 0.45), (0.48, 0.515), (0.38, 0.515),
    ]

    r_fend_side = [
        (-1.86, -0.11), (-1.89, 0.16), (-1.74, 0.40), (-1.46, 0.50),
        (-1.12, 0.53), (-0.84, 0.42), (-0.72, 0.16), (-0.70, -0.13),
    ]
    r_fend_plan_r = [
        (0.40, -1.89), (0.67, -1.83), (0.760, -1.46),
        (0.765, -1.06), (0.68, -0.74), (0.40, -0.68),
    ]
    r_fend_cross_r = [
        (0.38, -0.15), (0.765, -0.15), (0.770, 0.23),
        (0.665, 0.46), (0.48, 0.535), (0.38, 0.535),
    ]

    # ---- Cabin Voids & Window Cutouts ----
    cab_s0 = rounded_rect_pts(1.08, 1.82, 0.0, -0.32, 0.14, segs=3)
    cab_s1 = rounded_rect_pts(0.97, 1.62, 0.0, -0.30, 0.13, segs=3)
    cab_s2 = rounded_rect_pts(0.83, 1.32, 0.0, -0.28, 0.12, segs=3)
    cab_s3 = rounded_rect_pts(0.72, 1.06, 0.0, -0.25, 0.10, segs=3)

    ws_cut_pts = [(0.32, 0.625), (0.80, 0.560), (0.48, 0.990), (0.24, 0.990)]
    rw_cut_pts = [(-1.32, 0.640), (-0.70, 0.640), (-0.52, 0.995), (-0.98, 0.995)]
    door_portal_hi_pts = [(-0.42, 0.520), (0.58, 0.520), (0.35, 0.980), (-0.42, 0.980)]
    rsw_cut_pts = [(-0.98, 0.580), (-0.48, 0.580), (-0.48, 0.960), (-0.80, 0.915)]

    door_win_pts = [(-0.36, 0.590), (0.49, 0.590), (0.31, 0.945), (-0.36, 0.945)]
    door_reg_pts = [(-0.415, -0.070), (0.575, -0.070), (0.575, 0.540), (0.352, 0.978), (-0.415, 0.978)]

    # Glass panes tucked cleanly inside window frames!
    ws_glass_pts = [(0.675, 0.575), (0.430, 0.985), (0.414, 0.985), (0.659, 0.575)]
    rw_glass_pts = [(-1.145, 0.655), (-0.840, 0.985), (-0.824, 0.985), (-1.129, 0.655)]
    rsw_glass_pts = [(-0.965, 0.585), (-0.485, 0.585), (-0.485, 0.955), (-0.795, 0.910)]

    # Curved chrome bumpers
    bmp_plan = [
        (-0.79, -0.14), (-0.79, -0.02), (-0.62, 0.065), (0.0, 0.095),
        (0.62, 0.065), (0.79, -0.02), (0.79, -0.14), (0.745, -0.14),
        (0.745, -0.03), (0.59, 0.030), (0.0, 0.056), (-0.59, 0.030),
        (-0.745, -0.03), (-0.745, -0.14),
    ]

    tire_prof = [
        (0.172, -0.076), (0.232, -0.094), (0.278, -0.088), (0.305, -0.042),
        (0.301, 0.0), (0.305, 0.042), (0.278, 0.088), (0.232, 0.094),
        (0.172, 0.076), (0.168, 0.0), (0.172, -0.076),
    ]
    rim_prof = [
        (0.0, 0.012), (0.106, 0.012), (0.124, 0.044), (0.158, 0.052),
        (0.172, 0.066), (0.172, -0.062), (0.146, -0.046), (0.106, -0.014),
        (0.0, -0.014),
    ]
    cap_prof = [
        (0.0, 0.088), (0.052, 0.082), (0.086, 0.064), (0.108, 0.040),
        (0.108, 0.018), (0.0, 0.018),
    ]

    code = f"""# Beatall Diesel (Classic Beetle Foundation) — Sculta 0.4.6 Parametric Multi-Part Assembly
units("m")

front_axle_y = {front_axle_y:.4f}
rear_axle_y = {rear_axle_y:.4f}
wheel_center_z = {wheel_center_z:.4f}
arch_r = {arch_r:.4f}
hub_x = {hub_x:.4f}

# ---- 1. Central Rounded Beetle Body Tub ----
_tub_side = {ext_yz(tub_side_pts, -0.70, 0.70, r=0.06, segs=3)}
_tub_cross = {ext_xz(tub_cross_pts, -2.05, 2.05, r=0.045, segs=3)}
_tub_plan = {ext_xy(tub_plan_pts, -0.30, 0.90, r=0.095, segs=3)}
_central_tub = _tub_side | intersect(_tub_cross) | intersect(_tub_plan)

# ---- 2. Domed Beetle Greenhouse ----
_gh_loft = loft([
    (0.4900, {fmt(gh_s0)}),
    (0.6800, {fmt(gh_s1)}),
    (0.8700, {fmt(gh_s2)}),
    (1.0000, {fmt(gh_s3)}),
    (1.0800, {fmt(gh_s4)}),
    (1.1300, {fmt(gh_s5)}),
])
_gh_clamp = {ext_yz(gh_side_clamp, -0.72, 0.72, r=0.05, segs=3)}
_greenhouse = _gh_loft | intersect(_gh_clamp)

# ---- 3. Iconic Sweeping Rounded Beetle Fenders + Integrated Light Pods ----
_f_fender_r = ({ext_yz(f_fend_side, -0.82, 0.82, r=0.055, segs=3)})
  | intersect({ext_xy(f_fend_plan_r, -0.22, 0.62, r=0.075, segs=3)})
  | intersect({ext_xz(f_fend_cross_r, 0.60, 1.92, r=0.065, segs=3)})
_f_fender_l = _f_fender_r | mirror(x)

_r_fender_r = ({ext_yz(r_fend_side, -0.82, 0.82, r=0.055, segs=3)})
  | intersect({ext_xy(r_fend_plan_r, -0.22, 0.65, r=0.075, segs=3)})
  | intersect({ext_xz(r_fend_cross_r, -1.96, -0.62, r=0.065, segs=3)})
_r_fender_l = _r_fender_r | mirror(x)

# Integrated round Beetle headlight barrels sculpted directly into the front fenders
_hl_pod_r = cyl(0.118, 0.34, segs=24, axis=y, at=(0.5600, 1.5900, 0.2850))
_hl_pod_l = _hl_pod_r | mirror(x)

# Integrated rear taillight pods sculpted onto the rear fenders
_tl_pod_r = cyl(0.078, 0.22, segs=20, axis=y, at=(0.5750, -1.7300, 0.2650))
_tl_pod_l = _tl_pod_r | mirror(x)

_master_body = _central_tub
  | add(_greenhouse)
  | add(_f_fender_r)
  | add(_f_fender_l)
  | add(_r_fender_r)
  | add(_r_fender_l)
  | add(_hl_pod_r)
  | add(_hl_pod_l)
  | add(_tl_pod_r)
  | add(_tl_pod_l)

# ---- 4. Wheel Arches, Cabin Void, Windows, Cooler Bay & Diesel Engine Bay ----
_arch_f = cyl(arch_r, 2.10, segs=32, axis=x, at=(0, front_axle_y, wheel_center_z))
_arch_r = cyl(arch_r, 2.10, segs=32, axis=x, at=(0, rear_axle_y, wheel_center_z))

_cabin_void_lo = box(1.12, 1.56, 0.64, at=(0, -0.14, 0.23))
_cabin_void_hi = loft([
    (0.50, {fmt(cab_s0)}),
    (0.72, {fmt(cab_s1)}),
    (0.96, {fmt(cab_s2)}),
    (1.03, {fmt(cab_s3)}),
])

_ws_cut = {ext_yz(ws_cut_pts, -0.455, 0.455, r=0.025, segs=2)}
_rw_cut = {ext_yz(rw_cut_pts, -0.420, 0.420, r=0.04, segs=3)}
_door_portal_lo = box(1.85, 1.00, 0.65, at=(0, 0.08, 0.245))
_door_portal_hi = {ext_yz(door_portal_hi_pts, -0.92, 0.92)}
_rear_side_win_cut = {ext_yz(rsw_cut_pts, -0.92, 0.92, r=0.055, segs=3)}

_hood_slab = box(0.92, 1.04, 0.62, at=(0, 1.32, 0.44))
_cooler_bay_cut = box(0.78, 0.80, 0.42, at=(0, 1.28, 0.20))

_trunk_slab = box(0.84, 0.72, 0.40, at=(0, -1.54, 0.42))
_engine_bay_cut = box(0.74, 0.58, 0.40, at=(0, -1.52, 0.16))

_hl_pockets = cyl(0.098, 0.16, segs=24, axis=y, at=(-0.5600, 1.7200, 0.2850))
  | add(cyl(0.098, 0.16, segs=24, axis=y, at=(0.5600, 1.7200, 0.2850)))
_tl_pockets = cyl(0.062, 0.12, segs=20, axis=y, at=(-0.5750, -1.8100, 0.2650))
  | add(cyl(0.062, 0.12, segs=20, axis=y, at=(0.5750, -1.8100, 0.2650)))

_lip_ring = cyl(arch_r + 0.012, 0.048, segs=32, axis=x)
  | cut(cyl(arch_r - 0.002, 0.120, segs=32, axis=x))
  | cut(box(0.20, 0.90, 0.56, at=(0, 0, -0.24)))
_eyebrow_fl = _lip_ring | move(-0.715, front_axle_y, wheel_center_z)
_eyebrow_fr = _lip_ring | move(0.715, front_axle_y, wheel_center_z)
_eyebrow_rl = _lip_ring | move(-0.715, rear_axle_y, wheel_center_z)
_eyebrow_rr = _lip_ring | move(0.715, rear_axle_y, wheel_center_z)

chassis = _master_body
  | cut(_arch_f)
  | cut(_arch_r)
  | cut(_cabin_void_lo)
  | cut(_cabin_void_hi)
  | cut(_ws_cut)
  | cut(_rw_cut)
  | cut(_door_portal_lo)
  | cut(_door_portal_hi)
  | cut(_rear_side_win_cut)
  | cut(_hood_slab)
  | cut(_cooler_bay_cut)
  | cut(_trunk_slab)
  | cut(_engine_bay_cut)
  | cut(_hl_pockets)
  | cut(_tl_pockets)
  | add(_eyebrow_fl)
  | add(_eyebrow_fr)
  | add(_eyebrow_rl)
  | add(_eyebrow_rr)
  | smooth(42)
  | mat("body_paint", color=(0.86, 0.36, 0.09), metallic=0.10, roughness=0.22)

# ---- 5. Hinged Front Hood (Cooler/Radiator) & Rear Engine Lid (Diesel) ----
hood = _central_tub
  | intersect(box(0.90, 1.02, 0.62, at=(0, 1.32, 0.44)))
  | cut(box(0.78, 0.88, 0.40) | rot(-16, 0, 0) | move(0, 1.30, 0.18))
  | smooth(42)
  | mat("body_paint", color=(0.86, 0.36, 0.09), metallic=0.10, roughness=0.22)

trunk_lid = _central_tub
  | intersect(box(0.82, 0.70, 0.54, at=(0, -1.54, 0.38)))
  | cut(box(0.72, 0.58, 0.34) | rot(26, 0, 0) | move(0, -1.52, 0.12))
  | smooth(42)
  | mat("body_paint", color=(0.86, 0.36, 0.09), metallic=0.10, roughness=0.22)

# ---- 6. Hinged Doors (Clean — NO duplicate mirror!) ----
_d_win_cut_l = {ext_yz(door_win_pts, -0.94, -0.42, r=0.032, segs=2)}
_d_reg_l = box(0.42, 0.985, 1.24, at=(-0.60, 0.08, 0.46))
  | intersect({ext_yz(door_reg_pts, -0.94, -0.42)})

door_left = _master_body
  | intersect(_d_reg_l)
  | cut(_cabin_void_lo)
  | cut(_cabin_void_hi)
  | cut(_d_win_cut_l)
  | smooth(42)
  | mat("body_paint", color=(0.86, 0.36, 0.09), metallic=0.10, roughness=0.22)

_d_win_cut_r = {ext_yz(door_win_pts, 0.42, 0.94, r=0.032, segs=2)}
_d_reg_r = box(0.42, 0.985, 1.24, at=(0.60, 0.08, 0.46))
  | intersect({ext_yz(door_reg_pts, 0.42, 0.94)})

door_right = _master_body
  | intersect(_d_reg_r)
  | cut(_cabin_void_lo)
  | cut(_cabin_void_hi)
  | cut(_d_win_cut_r)
  | smooth(42)
  | mat("body_paint", color=(0.86, 0.36, 0.09), metallic=0.10, roughness=0.22)

door_left_glass = {ext_yz(door_win_pts, -0.005, 0.005, r=0.032, segs=2)}
  | move(0, 0, -0.77)
  | rot(0, 12.5, 0)
  | move(-0.518, 0, 0.77)
  | smooth(24)
  | mat("glass", color=(0.64, 0.80, 0.88), metallic=0.0, roughness=0.06, alpha=0.38, transmission=0.68)

door_right_glass = {ext_yz(door_win_pts, -0.005, 0.005, r=0.032, segs=2)}
  | move(0, 0, -0.77)
  | rot(0, -12.5, 0)
  | move(0.518, 0, 0.77)
  | smooth(24)
  | mat("glass", color=(0.64, 0.80, 0.88), metallic=0.0, roughness=0.06, alpha=0.38, transmission=0.68)

_handle_proto = box(0.022, 0.130, 0.020) | bevel(sharp, 0.005, segs=2)
  | add(cyl(0.009, 0.018, segs=10, axis=x, at=(0.007, -0.045, 0)))
door_left_chrome = _handle_proto | rot(0, 0, 180) | move(-0.628, -0.250, 0.455)
  | smooth(30) | mat("chrome", color=(0.90, 0.92, 0.94), metallic=0.94, roughness=0.10)
door_right_chrome = _handle_proto | move(0.628, -0.250, 0.455)
  | smooth(30) | mat("chrome", color=(0.90, 0.92, 0.94), metallic=0.94, roughness=0.10)

# ---- 7. Rear Engine Lid Louvers & Front Intake ----
_louver = box(0.460, 0.026, 0.014) | rot(30, 0, 0)
grille_black = (_louver | move(0, -1.440, 0.460))
  | add(_louver | move(0, -1.485, 0.435))
  | add(_louver | move(0, -1.530, 0.408))
  | add(_louver | move(0, -1.575, 0.378))
  | add(_louver | move(0, -1.620, 0.346))
  | add(box(0.420, 0.040, 0.060, at=(0, 1.915, 0.120)))
  | smooth(20)
  | mat("grille_black", color=(0.06, 0.06, 0.07), metallic=0.1, roughness=0.72)

# ---- 8. Classic Chrome Trim ----
_hl_ring = cyl(0.114, 0.044, segs=24, axis=y) | cut(cyl(0.090, 0.080, segs=24, axis=y))
_side_spear_l = box(0.016, 2.380, 0.014, at=(-0.630, 0.060, 0.495)) | bevel(sharp, 0.004, segs=1)
_side_spear_r = _side_spear_l | mirror(x)
_hood_strip = tube([(0, 0.82, 0.620), (0, 1.16, 0.600), (0, 1.48, 0.530), (0, 1.78, 0.375), (0, 1.88, 0.245)], r=0.009, segs=10)
_wiper = box(0.320, 0.011, 0.011) | rot(0, 0, -8) | rot(32, 0, 0)
_wipers = (_wiper | move(-0.16, 0.685, 0.630)) | add(_wiper | move(0.16, 0.685, 0.630))
_exhaust_l = cyl(0.019, 0.20, segs=14, axis=y, at=(-0.220, -1.940, -0.065))
  | cut(cyl(0.014, 0.24, segs=14, axis=y, at=(-0.220, -1.950, -0.065)))
_exhaust_r = _exhaust_l | mirror(x)
_rear_handle = box(0.046, 0.022, 0.072, at=(0, -1.785, 0.295)) | bevel(sharp, 0.006, segs=2)

chrome_trim = (_hl_ring | move(-0.5600, 1.7550, 0.2850))
  | add(_hl_ring | move(0.5600, 1.7550, 0.2850))
  | add(_side_spear_l)
  | add(_side_spear_r)
  | add(_hood_strip)
  | add(_wipers)
  | add(_exhaust_l)
  | add(_exhaust_r)
  | add(_rear_handle)
  | smooth(32)
  | mat("chrome", color=(0.90, 0.92, 0.94), metallic=0.94, roughness=0.10)

# ---- 9. Flush Headlights & Teardrop Taillights (origin-centered for Unity slots!) ----
hl_body = cyl(0.094, 0.072, segs=24, axis=y) | cut(cyl(0.082, 0.048, segs=24, axis=y, at=(0, 0.024, 0)))
  | smooth(32) | mat("chrome", color=(0.90, 0.92, 0.94), metallic=0.94, roughness=0.10)
hl_lens = cyl(0.080, 0.026, segs=24, axis=y, at=(0, 0.028, 0))
  | smooth(32) | mat("headlight", color=(1.0, 0.90, 0.68), metallic=0.06, roughness=0.08)

tl_body = cyl(0.060, 0.056, segs=20, axis=y) | cut(cyl(0.048, 0.036, segs=20, axis=y, at=(0, -0.018, 0)))
  | smooth(24) | mat("chrome", color=(0.90, 0.92, 0.94), metallic=0.94, roughness=0.10)
tl_lens = cyl(0.047, 0.024, segs=20, axis=y, at=(0, -0.028, 0))
  | smooth(24) | mat("taillight_red", color=(0.88, 0.11, 0.06), metallic=0.05, roughness=0.16)

# ---- 10. Fender-Top Amber Turn Signals ----
_sig_pod = box(0.062, 0.125, 0.042) | bevel(top_rim, 0.016, segs=2) | bevel(sharp, 0.006, segs=1)
front_signals = (_sig_pod | move(-0.5600, 1.4400, 0.4950))
  | add(_sig_pod | move(0.5600, 1.4400, 0.4950))
  | smooth(28) | mat("amber", color=(0.96, 0.48, 0.06), metallic=0.04, roughness=0.18)

# ---- 11. Curved Chrome Bumpers with Overriders ----
_bmp_blade = {ext_xy(bmp_plan, -0.050, 0.050, r=0.018, segs=3)}
  | bevel(top_rim, 0.014, segs=2)
  | bevel(bottom_rim, 0.014, segs=2)
_ov_bar = box(0.042, 0.068, 0.165) | bevel(sharp, 0.012, segs=2)
_bmp_full = _bmp_blade
  | add(_ov_bar | move(-0.38, 0.065, 0.030))
  | add(_ov_bar | move(0.38, 0.065, 0.030))
  | smooth(36)
  | mat("chrome", color=(0.90, 0.92, 0.94), metallic=0.94, roughness=0.10)

bumper_front = _bmp_full | move(0, 1.9450, 0.0400)
bumper_rear = _bmp_full | rot(0, 0, 180) | move(0, -1.9650, 0.0450)

# ---- 12. Iconic Running Boards & Plates ----
_rb_l = box(0.215, 1.560, 0.034, at=(-0.675, 0.010, -0.105)) | bevel(sharp, 0.008, segs=2)
_rb_r = _rb_l | mirror(x)
_plate_f = box(0.420, 0.018, 0.102, at=(0, 2.048, 0.040))
_plate_r = box(0.420, 0.018, 0.102, at=(0, -2.068, 0.045))
rubber_trim = _rb_l
  | add(_rb_r)
  | add(_plate_f)
  | add(_plate_r)
  | smooth(28)
  | mat("rubber_black", color=(0.09, 0.09, 0.10), metallic=0.0, roughness=0.78)

# ---- 13. Fixed Automotive Glass ----
_ws_glass = {ext_yz(ws_glass_pts, -0.448, 0.448)}
_rw_glass = {ext_yz(rw_glass_pts, -0.412, 0.412)}
_rsw_l = {ext_yz(rsw_glass_pts, -0.005, 0.005, r=0.050, segs=3)}
  | move(0, 0, -0.77)
  | rot(0, 12.5, 0)
  | move(-0.518, 0, 0.77)
_rsw_r = _rsw_l | mirror(x)

glass = _ws_glass
  | add(_rw_glass)
  | add(_rsw_l)
  | add(_rsw_r)
  | smooth(24)
  | mat("glass", color=(0.64, 0.80, 0.88), metallic=0.0, roughness=0.06, alpha=0.38, transmission=0.68)

# ---- 14. Revolved Tire, Vented Steel Rim & Domed Hubcap ----
tire_proto = revolve({fmt(tire_prof)}, segs=28) | rot(0, 90, 0) | smooth(36)
  | mat("rubber", color=(0.10, 0.11, 0.12), metallic=0.0, roughness=0.84)

_vent = box(0.014, 0.028, 0.09)
_vents = (_vent | move(0.1400, 0, 0))
  | add(_vent | move(0.1400, 0, 0) | rot(0, 0, 36))
  | add(_vent | move(0.1400, 0, 0) | rot(0, 0, 72))
  | add(_vent | move(0.1400, 0, 0) | rot(0, 0, 108))
  | add(_vent | move(0.1400, 0, 0) | rot(0, 0, 144))
  | add(_vent | move(0.1400, 0, 0) | rot(0, 0, 180))
  | add(_vent | move(0.1400, 0, 0) | rot(0, 0, 216))
  | add(_vent | move(0.1400, 0, 0) | rot(0, 0, 252))
  | add(_vent | move(0.1400, 0, 0) | rot(0, 0, 288))
  | add(_vent | move(0.1400, 0, 0) | rot(0, 0, 324))
rim_proto = revolve({fmt(rim_prof)}, segs=28)
  | cut(_vents)
  | rot(0, 90, 0)
  | smooth(32)
  | mat("rim", color=(0.86, 0.87, 0.88), metallic=0.72, roughness=0.28)

hubcap_proto = revolve({fmt(cap_prof)}, segs=24) | rot(0, 90, 0) | smooth(38)
  | mat("chrome", color=(0.90, 0.92, 0.94), metallic=0.94, roughness=0.10)

# ---- 15. Rear Diesel Engine Bay & Front Radiator/Cooler Bay ----
_eb_floor = box(0.74, 0.58, 0.028, at=(0, -1.52, -0.04))
_eb_front = box(0.78, 0.036, 0.36, at=(0, -1.23, 0.14))
_eb_rear = box(0.78, 0.032, 0.28, at=(0, -1.81, 0.10))
_eb_side_l = box(0.028, 0.58, 0.34, at=(-0.37, -1.52, 0.13))
_eb_side_r = _eb_side_l | mirror(x)
engine_bay = _eb_floor
  | add(_eb_front)
  | add(_eb_rear)
  | add(_eb_side_l)
  | add(_eb_side_r)
  | smooth(24)
  | mat("engine_bay", color=(0.14, 0.15, 0.16), metallic=0.22, roughness=0.64)

_eb_bat = box(0.18, 0.14, 0.15, at=(0.24, -1.44, 0.045)) | bevel(sharp, 0.008, segs=1)
_eb_muff = cyl(0.046, 0.32, segs=14, axis=x, at=(0, -1.72, 0.020))
_eb_hose1 = tube([(-0.18, -1.27, 0.12), (-0.18, -1.52, 0.14)], r=0.022, segs=10)
_eb_hose2 = tube([(0.18, -1.27, 0.12), (0.18, -1.52, 0.14)], r=0.022, segs=10)
engine_bay_details = _eb_bat
  | add(_eb_muff)
  | add(_eb_hose1)
  | add(_eb_hose2)
  | smooth(24)
  | mat("engine_details", color=(0.26, 0.28, 0.31), metallic=0.45, roughness=0.44)

_tb_floor = box(0.78, 0.88, 0.028, at=(0, 1.30, -0.04))
_tb_bulk = box(0.82, 0.036, 0.42, at=(0, 0.86, 0.17))
_tb_nose = box(0.82, 0.032, 0.30, at=(0, 1.74, 0.11))
_tb_side_l = box(0.028, 0.88, 0.36, at=(-0.39, 1.30, 0.14))
_tb_side_r = _tb_side_l | mirror(x)
trunk_bay = _tb_floor
  | add(_tb_bulk)
  | add(_tb_nose)
  | add(_tb_side_l)
  | add(_tb_side_r)
  | smooth(24)
  | mat("trunk_liner", color=(0.16, 0.16, 0.17), metallic=0.12, roughness=0.76)

# ---- 16. Scene Preview Placement ----
wheels_tire = inst(tire_proto, at=[
    (-hub_x, front_axle_y, wheel_center_z),
    (hub_x, front_axle_y, wheel_center_z),
    (-hub_x, rear_axle_y, wheel_center_z),
    (hub_x, rear_axle_y, wheel_center_z),
])
wheels_rim = inst(rim_proto, at=[
    (-hub_x, front_axle_y, wheel_center_z),
    (hub_x, front_axle_y, wheel_center_z),
    (-hub_x, rear_axle_y, wheel_center_z),
    (hub_x, rear_axle_y, wheel_center_z),
], rot=[(0, 0, 180), (0, 0, 0), (0, 0, 180), (0, 0, 0)])
wheels_hubcap = inst(hubcap_proto, at=[
    (-hub_x, front_axle_y, wheel_center_z),
    (hub_x, front_axle_y, wheel_center_z),
    (-hub_x, rear_axle_y, wheel_center_z),
    (hub_x, rear_axle_y, wheel_center_z),
], rot=[(0, 0, 180), (0, 0, 0), (0, 0, 180), (0, 0, 0)])
hl_preview = (hl_body | move(-0.56, 1.72, 0.285))
  | add(hl_lens | move(-0.56, 1.72, 0.285))
  | add(hl_body | move(0.56, 1.72, 0.285))
  | add(hl_lens | move(0.56, 1.72, 0.285))
tl_preview = (tl_body | move(-0.575, -1.81, 0.265))
  | add(tl_lens | move(-0.575, -1.81, 0.265))
  | add(tl_body | move(0.575, -1.81, 0.265))
  | add(tl_lens | move(0.575, -1.81, 0.265))
"""
    return code


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--render", action="store_true")
    parser.add_argument("--export", action="store_true")
    args = parser.parse_args()

    sculta_path = os.path.join(SCULTA_DIR, "beatall_assembly.sculta")
    src = generate_sculta_source()
    with open(sculta_path, "w", encoding="utf-8", newline="\n") as f:
        f.write(src)
    print(f"Wrote {sculta_path} ({len(src)} chars)")

    if args.render:
        os.makedirs(SCRATCH_QA, exist_ok=True)
        for view, sz in [("quad", 1024), ("front", 768), ("back", 768), ("right", 768)]:
            render_preview(sculta_path, os.path.join(SCRATCH_QA, f"beatall_{view}.png"), view=view, size=sz)

    if args.export:
        os.makedirs(VEH_OUT_DIR, exist_ok=True)
        os.makedirs(LIGHTS_OUT_DIR, exist_ok=True)
        exports = [
            ("chassis", os.path.join(VEH_OUT_DIR, "Beatall_ChassisShell.obj")),
            ("hood", os.path.join(VEH_OUT_DIR, "Beatall_Hood.obj")),
            ("trunk_lid", os.path.join(VEH_OUT_DIR, "Beatall_TrunkLid.obj")),
            ("door_left", os.path.join(VEH_OUT_DIR, "Beatall_DoorLeft.obj")),
            ("door_right", os.path.join(VEH_OUT_DIR, "Beatall_DoorRight.obj")),
            ("door_left_chrome", os.path.join(VEH_OUT_DIR, "Beatall_DoorLeftChrome.obj")),
            ("door_right_chrome", os.path.join(VEH_OUT_DIR, "Beatall_DoorRightChrome.obj")),
            ("door_left_glass", os.path.join(VEH_OUT_DIR, "Beatall_DoorLeftGlass.obj")),
            ("door_right_glass", os.path.join(VEH_OUT_DIR, "Beatall_DoorRightGlass.obj")),
            ("bumper_front", os.path.join(VEH_OUT_DIR, "Beatall_BumperFront.obj")),
            ("bumper_rear", os.path.join(VEH_OUT_DIR, "Beatall_BumperRear.obj")),
            ("grille_black", os.path.join(VEH_OUT_DIR, "Beatall_GrilleBlack.obj")),
            ("chrome_trim", os.path.join(VEH_OUT_DIR, "Beatall_ChromeTrim.obj")),
            ("rubber_trim", os.path.join(VEH_OUT_DIR, "Beatall_RubberTrim.obj")),
            ("front_signals", os.path.join(VEH_OUT_DIR, "Beatall_FrontSignals.obj")),
            ("glass", os.path.join(VEH_OUT_DIR, "Beatall_Glass.obj")),
            ("engine_bay", os.path.join(VEH_OUT_DIR, "Beatall_EngineBay.obj")),
            ("engine_bay_details", os.path.join(VEH_OUT_DIR, "Beatall_EngineBayDetails.obj")),
            ("trunk_bay", os.path.join(VEH_OUT_DIR, "Beatall_TrunkBay.obj")),
            ("tire_proto", os.path.join(VEH_OUT_DIR, "Beatall_WheelTire.obj")),
            ("rim_proto", os.path.join(VEH_OUT_DIR, "Beatall_WheelRim.obj")),
            ("hubcap_proto", os.path.join(VEH_OUT_DIR, "Beatall_WheelHubcap.obj")),
            ("hl_body", os.path.join(LIGHTS_OUT_DIR, "Headlight_Beatall.obj")),
            ("hl_lens", os.path.join(LIGHTS_OUT_DIR, "Headlight_Lens_Beatall.obj")),
            ("tl_body", os.path.join(LIGHTS_OUT_DIR, "Taillight_Beatall.obj")),
            ("tl_lens", os.path.join(LIGHTS_OUT_DIR, "Taillight_Lens_Beatall.obj")),
        ]
        ok = True
        for expr, dst in exports:
            if not export_part(src, expr, dst):
                ok = False
        if not ok:
            raise SystemExit(1)


if __name__ == "__main__":
    main()
