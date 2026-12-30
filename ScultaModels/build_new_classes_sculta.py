#!/usr/bin/env python3
"""
Finished High-Detail Multi-Part Sculta Generators for the 3 Row-2 Vehicle Classes:
  1. ZIL130_Truck       — 1972 Soviet Heavy Cargo Truck (closed hood gap, flared fenders, staked wood bed, wipers, roof markers)
  2. Ikarus260_Bus      — 1972 Hungarian City Bus (rubber gaskets, transom bars, waist rub-rail, arch flares, louvers, zero z-fighting)
  3. MelkusRS1000_Sport — 1972 GDR Wedge Sports Coupe (flowing fastback B-pillar, recessed intake ducts, raised louvered spine, chin/ducktail spoilers)

Strictly single-sided DoorLeft/DoorRight/DoorLeftGlass/DoorRightGlass (NO | mirror(x) on single doors!).
Supports --render, --export, --cars ID ...
"""
import argparse
import os
import sys

REPO = r"C:\Users\mm\My project (3)\brukma"
SCULTA_DIR = os.path.join(REPO, "ScultaModels")
VEH_MODELS_ROOT = os.path.join(REPO, "Assets", "_Project", "Art", "Models", "Vehicles")
LIGHTS_MODELS_ROOT = os.path.join(REPO, "Assets", "_Project", "Art", "Models", "ModularParts", "Lights")
RENDER_DIR = r"C:\Users\mm\.gemini\antigravity\brain\31a1f160-855a-4ce6-88fd-3de71b0ba146\scratch\sculta_qa"

sys.path.insert(0, SCULTA_DIR)
from export_sculta_parts import export_part, render_preview


def wheel_code(tire_r, rim_r, tw, rim_col, metallic=0.58):
    cap_r = rim_r * 0.56
    return f"""
_tire_prof = [
    ({rim_r + 0.002:.4f}, {-tw + 0.018:.4f}),
    ({0.5 * (rim_r + tire_r):.4f}, {-tw - 0.008:.4f}),
    ({tire_r - 0.028:.4f}, {-tw:.4f}),
    ({tire_r:.4f}, {-tw * 0.48:.4f}),
    ({tire_r - 0.006:.4f}, 0.0),
    ({tire_r:.4f}, {tw * 0.48:.4f}),
    ({tire_r - 0.028:.4f}, {tw:.4f}),
    ({0.5 * (rim_r + tire_r):.4f}, {tw + 0.008:.4f}),
    ({rim_r + 0.002:.4f}, {tw - 0.018:.4f}),
    ({rim_r - 0.002:.4f}, 0.0),
    ({rim_r + 0.002:.4f}, {-tw + 0.018:.4f}),
]
tire_proto = revolve(_tire_prof, segs=30) | rot(0, 90, 0) | smooth(36)
  | mat("rubber", color=(0.10, 0.11, 0.12), metallic=0.0, roughness=0.84)

_rim_prof = [
    (0.0, 0.015),
    ({rim_r * 0.62:.4f}, 0.015),
    ({rim_r * 0.72:.4f}, {tw * 0.50:.4f}),
    ({rim_r * 0.92:.4f}, {tw * 0.58:.4f}),
    ({rim_r:.4f}, {tw * 0.72:.4f}),
    ({rim_r:.4f}, {-tw * 0.68:.4f}),
    ({rim_r * 0.85:.4f}, {-tw * 0.50:.4f}),
    ({rim_r * 0.62:.4f}, -0.015),
    (0.0, -0.015),
]
_vent = box(0.016, 0.038, {tw * 1.15:.4f})
rim_proto = revolve(_rim_prof, segs=28)
  | cut([_vent | move({rim_r * 0.80:.4f}, 0, 0) | rot(0, 0, i * 30) for i in range(12)])
  | rot(0, 90, 0)
  | smooth(32)
  | mat("rim", color={rim_col}, metallic={metallic:.2f}, roughness=0.34)

_cap_prof = [
    (0.0, {tw * 0.82:.4f}),
    ({cap_r * 0.45:.4f}, {tw * 0.78:.4f}),
    ({cap_r * 0.80:.4f}, {tw * 0.62:.4f}),
    ({cap_r:.4f}, {tw * 0.36:.4f}),
    ({cap_r:.4f}, {tw * 0.18:.4f}),
    (0.0, {tw * 0.18:.4f}),
]
hubcap_proto = revolve(_cap_prof, segs=22) | rot(0, 90, 0) | smooth(36)
  | mat("chrome", color=(0.86, 0.88, 0.90), metallic=0.88, roughness=0.14)
"""


def write_sculta_zil130():
    """1972 ZIL-130 Heavy Cargo Truck: sealed hood, flared fenders, steel-staked wood bed, roof markers, wipers."""
    code = f"""# 1972 ZIL-130 Soviet Heavy Cargo Truck — Finished Multi-Part Sculta Assembly
units("m")

front_axle_y = 2.25
rear_axle_y = -1.55
wheel_center_z = 0.14
arch_r = 0.525

# ---- 1. Steel Ladder Frame Rails & Crossmembers ----
_rail_l = box(0.11, 6.24, 0.22, at=(-0.48, -0.05, 0.52))
_rail_r = box(0.11, 6.24, 0.22, at=(0.48, -0.05, 0.52))
_cross_f = box(1.06, 0.14, 0.20, at=(0, 3.00, 0.52))
_cross_r = box(1.06, 0.14, 0.20, at=(0, -3.08, 0.52))
_frame = _rail_l | add(_rail_r) | add(_cross_f) | add(_cross_r)

# ---- 2. Iconic Sky-Blue ZIL-130 Cab & Sealed Rounded Alligator Nose ----
_cab_base = box(1.96, 1.48, 1.18, at=(0, 0.72, 1.16)) | bevel(sharp, 0.08, segs=2)
_cab_top = loft([
    (1.26, rect2d(1.94, 1.46, at=(0, 0.70), r=0.12, segs=4)),
    (1.75, rect2d(1.86, 1.36, at=(0, 0.66), r=0.11, segs=4)),
    (2.10, rect2d(1.76, 1.24, at=(0, 0.62), r=0.10, segs=4)),
    (2.22, rect2d(1.50, 1.04, at=(0, 0.60), r=0.08, segs=4)),
])
# Tall seamless nose core meets hood bottom (z=1.34) with zero side gap!
_nose_core = box(1.26, 1.84, 0.90, at=(0, 2.34, 0.94)) | bevel(sharp, 0.08, segs=3)
# Lowered fuller front fenders with smooth wheel-arch flare lips!
_fender_l = box(0.64, 1.84, 0.64, at=(-0.88, 2.34, 0.76)) | bevel(sharp, 0.09, segs=3)
_fender_r = box(0.64, 1.84, 0.64, at=(0.88, 2.34, 0.76)) | bevel(sharp, 0.09, segs=3)
# Twin-step running boards under cab doors
_step_l = box(0.28, 0.94, 0.07, at=(-1.06, 0.80, 0.44)) | add(box(0.22, 0.90, 0.06, at=(-1.02, 0.80, 0.28)))
_step_r = box(0.28, 0.94, 0.07, at=(1.06, 0.80, 0.44)) | add(box(0.22, 0.90, 0.06, at=(1.02, 0.80, 0.28)))
# Inner valance aprons sealing hood-to-fender flanks
_apron_l = box(0.10, 1.76, 0.46, at=(-0.60, 2.34, 1.15))
_apron_r = box(0.10, 1.76, 0.46, at=(0.60, 2.34, 1.15))

_master_cab = _cab_base | add(_cab_top) | add(_nose_core) | add(_fender_l) | add(_fender_r) | add(_step_l) | add(_step_r) | add(_apron_l) | add(_apron_r)

_arch_fl = cyl(arch_r, 1.1, segs=30, axis=x, at=(-0.92, front_axle_y, wheel_center_z))
_arch_fr = cyl(arch_r, 1.1, segs=30, axis=x, at=(0.92, front_axle_y, wheel_center_z))
_cab_void = box(1.66, 1.24, 1.44, at=(0, 0.68, 1.40))
_ws_cut = box(1.56, 0.48, 0.62, at=(0, 1.32, 1.72))
_rw_cut = box(1.16, 0.36, 0.40, at=(0, 0.02, 1.68))
_door_portal_l = box(0.60, 0.98, 1.38, at=(-0.98, 0.78, 1.34))
_door_portal_r = box(0.60, 0.98, 1.38, at=(0.98, 0.78, 1.34))
# Tight hood recess so hood sits flush on nose side walls with zero floating gap!
_hood_cut = box(1.18, 1.72, 0.16, at=(0, 2.34, 1.39))
_eng_void = box(1.04, 1.56, 0.74, at=(0, 2.34, 0.96))
_hl_pockets = cyl(0.115, 0.24, segs=20, axis=y, at=(-0.82, 3.22, 0.84))
  | add(cyl(0.115, 0.24, segs=20, axis=y, at=(0.82, 3.22, 0.84)))

chassis = _master_cab
  | cut(_arch_fl)
  | cut(_arch_fr)
  | cut(_cab_void)
  | cut(_ws_cut)
  | cut(_rw_cut)
  | cut(_door_portal_l)
  | cut(_door_portal_r)
  | cut(_hood_cut)
  | cut(_eng_void)
  | cut(_hl_pockets)
  | add(_frame)
  | smooth(32)
  | mat("zil_blue", color=(0.26, 0.54, 0.78), metallic=0.08, roughness=0.28)

# ---- 3. Sealed Rounded Alligator Hood & Rear Wooden Tailgate with Steel Ribs ----
hood = box(1.24, 1.78, 0.16, at=(0, 2.34, 1.39)) | bevel(sharp, 0.06, segs=3)
  | add(box(0.32, 1.52, 0.06, at=(0, 2.26, 1.47)) | bevel(sharp, 0.022, segs=2))
  | add(box(1.22, 0.16, 0.14, at=(0, 3.16, 1.34)) | bevel(sharp, 0.05, segs=2))
  | smooth(32) | mat("zil_blue", color=(0.26, 0.54, 0.78), metallic=0.08, roughness=0.28)

# Rear wooden cargo tailgate with 3 vertical dark steel stake ribs + top rim cap
_tg_rib = box(0.06, 0.10, 0.68)
trunk_lid = box(2.24, 0.08, 0.68, at=(0, -3.28, 1.18)) | bevel(sharp, 0.012, segs=1)
  | add(_tg_rib | move(-0.76, -3.29, 1.18))
  | add(_tg_rib | move( 0.00, -3.29, 1.18))
  | add(_tg_rib | move( 0.76, -3.29, 1.18))
  | add(box(2.26, 0.10, 0.045, at=(0, -3.28, 1.53)))
  | smooth(24) | mat("wood_bed", color=(0.46, 0.34, 0.22), metallic=0.0, roughness=0.82)

# ---- 4. Strictly Single-Sided Opening Cab Doors ----
_d_win_l = box(0.42, 0.78, 0.52, at=(-0.92, 0.76, 1.68))
door_left = box(0.12, 0.96, 1.32, at=(-0.93, 0.78, 1.34))
  | cut(_d_win_l)
  | smooth(28) | mat("zil_blue", color=(0.26, 0.54, 0.78), metallic=0.08, roughness=0.28)

_d_win_r = box(0.42, 0.78, 0.52, at=(0.92, 0.76, 1.68))
door_right = box(0.12, 0.96, 1.32, at=(0.93, 0.78, 1.34))
  | cut(_d_win_r)
  | smooth(28) | mat("zil_blue", color=(0.26, 0.54, 0.78), metallic=0.08, roughness=0.28)

door_left_glass = box(0.012, 0.76, 0.50, at=(-0.92, 0.76, 1.68))
  | smooth(16) | mat("glass", color=(0.64, 0.80, 0.88), alpha=0.38)
door_right_glass = box(0.012, 0.76, 0.50, at=(0.92, 0.76, 1.68))
  | smooth(16) | mat("glass", color=(0.64, 0.80, 0.88), alpha=0.38)

_hdl = box(0.032, 0.14, 0.028) | bevel(sharp, 0.005, segs=1)
door_left_chrome = _hdl | move(-1.005, 0.44, 1.18) | smooth(24) | mat("chrome", color=(0.9, 0.92, 0.94), metallic=0.9, roughness=0.12)
door_right_chrome = _hdl | move(1.005, 0.44, 1.18) | smooth(24) | mat("chrome", color=(0.9, 0.92, 0.94), metallic=0.9, roughness=0.12)

# ---- 5. Classic ZIL Grille, Headlight Bezels, Wipers, Roof Marker Lamps, Arch Flares & Steel Bed Trim ----
grille_black = box(1.12, 0.08, 0.50, at=(0, 3.22, 0.96))
  | smooth(16) | mat("grille_black", color=(0.06, 0.06, 0.07), metallic=0.1, roughness=0.72)

_g_bar = box(1.08, 0.035, 0.045)
_hl_ring = cyl(0.125, 0.045, segs=22, axis=y) | cut(cyl(0.095, 0.08, segs=22, axis=y))
_stake_rib = box(0.06, 0.065, 0.78)
chrome_trim = box(1.16, 0.040, 0.52, at=(0, 3.265, 0.96)) | cut(box(1.06, 0.08, 0.42, at=(0, 3.265, 0.96)))
  | add(_g_bar, at=[(0, 3.268, 0.80 + i * 0.105) for i in range(4)])
  | add(_hl_ring, at=[(-0.82, 3.26, 0.84), (0.82, 3.26, 0.84)])
  | add(box(0.026, 0.04, 0.48, at=(0, 3.27, 0.96)))
  | add(box(0.28, 0.03, 0.04, at=(0, -3.32, 0.96)))
  | add(box(0.04, 0.16, 0.04, at=(-0.60, 1.44, 1.45)))
  | add(box(0.04, 0.16, 0.04, at=( 0.60, 1.44, 1.45)))
  | smooth(28) | mat("chrome", color=(0.90, 0.92, 0.94), metallic=0.92, roughness=0.10)

bumper_front = box(2.36, 0.19, 0.22, at=(0, 3.32, 0.44)) | bevel(sharp, 0.018, segs=1)
  | add(box(0.18, 0.22, 0.26, at=(-0.56, 3.34, 0.44)))
  | add(box(0.18, 0.22, 0.26, at=( 0.56, 3.34, 0.44)))
  | smooth(24) | mat("steel_dark", color=(0.18, 0.20, 0.22), metallic=0.55, roughness=0.42)
bumper_rear = box(2.16, 0.15, 0.18, at=(0, -3.26, 0.52)) | bevel(sharp, 0.014, segs=1)
  | smooth(24) | mat("steel_dark", color=(0.18, 0.20, 0.22), metallic=0.55, roughness=0.42)

# Fuel tank, mudflaps, wheel-arch flares, dual windshield wipers, cargo bed steel stake ribs & top rail
_tank = cyl(0.22, 0.92, segs=18, axis=y, at=(-0.86, -0.45, 0.52))
_mud = box(0.46, 0.025, 0.46)
_wiper = box(0.42, 0.022, 0.024) | rot(0, 0, 28)
_arch_lip_l = (cyl(arch_r + 0.04, 0.09, segs=26, axis=x) | cut(cyl(arch_r - 0.01, 0.14, segs=26, axis=x)))
  | cut(box(0.3, 1.3, 0.65, at=(0, 0, -0.35)))
  | move(-1.17, front_axle_y, wheel_center_z)
_arch_lip_r = _arch_lip_l | mirror(x)
rubber_trim = _tank
  | add(_mud | move(-0.96, -2.18, 0.24))
  | add(_mud | move( 0.96, -2.18, 0.24))
  | add(_arch_lip_l)
  | add(_arch_lip_r)
  | add(_wiper | move(-0.32, 1.40, 1.49))
  | add(_wiper | move( 0.34, 1.40, 1.49))
  | add(box(0.50, 0.02, 0.12, at=(0, 3.42, 0.44)))
  | add(box(1.58, 0.04, 0.04, at=(0, 1.40, 1.44)))
  | add(box(1.58, 0.04, 0.04, at=(0, 1.34, 1.99)))
  | add(box(0.05, 0.04, 0.56, at=(-0.78, 1.37, 1.72)))
  | add(box(0.05, 0.04, 0.56, at=( 0.78, 1.37, 1.72)))
  | add(_stake_rib, at=[(-1.16, -0.22 - i * 0.94, 1.18) for i in range(4)])
  | add(_stake_rib, at=[( 1.16, -0.22 - i * 0.94, 1.18) for i in range(4)])
  | add(box(0.11, 3.32, 0.045, at=(-1.11, -1.65, 1.56)))
  | add(box(0.11, 3.32, 0.045, at=( 1.11, -1.65, 1.56)))
  | add(box(2.32, 0.11, 0.045, at=(0.00, -0.05, 1.66)))
  | smooth(24) | mat("rubber_black", color=(0.10, 0.10, 0.11), metallic=0.05, roughness=0.76)

# Front turn signals + 3 iconic Soviet amber cab roof clearance lights!
_sig = cyl(0.052, 0.045, segs=14, axis=y)
_roof_lamp = box(0.08, 0.10, 0.06) | bevel(sharp, 0.015, segs=2)
front_signals = (_sig | move(-0.82, 3.26, 1.04)) | add(_sig | move(0.82, 3.26, 1.04))
  | add(_roof_lamp | move(-0.24, 1.14, 2.24))
  | add(_roof_lamp | move( 0.00, 1.14, 2.24))
  | add(_roof_lamp | move( 0.24, 1.14, 2.24))
  | smooth(20) | mat("amber", color=(0.95, 0.46, 0.05), metallic=0.04, roughness=0.18)

glass = box(1.52, 0.018, 0.56, at=(0, 1.38, 1.72))
  | add(box(1.12, 0.018, 0.36, at=(0, 0.02, 1.68)))
  | smooth(16) | mat("glass", color=(0.64, 0.80, 0.88), alpha=0.38)

# ---- 6. Hollow Wooden High-Sided Cargo Bed (trunk_bay) + Front Engine Bay + Spare Wheel ----
_bed_floor = box(2.30, 3.30, 0.12, at=(0, -1.65, 0.78))
_bed_front = box(2.30, 0.10, 0.84, at=(0, -0.05, 1.24))
_bed_side_l = box(0.10, 3.30, 0.72, at=(-1.10, -1.65, 1.18))
_bed_side_r = box(0.10, 3.30, 0.72, at=(1.10, -1.65, 1.18))
trunk_bay = _bed_floor | add(_bed_front) | add(_bed_side_l) | add(_bed_side_r)
  | smooth(16) | mat("wood_bed", color=(0.46, 0.34, 0.22), metallic=0.0, roughness=0.82)

engine_bay = box(1.08, 1.56, 0.06, at=(0, 2.34, 0.60))
  | add(box(1.10, 0.08, 0.70, at=(0, 1.54, 0.96)))
  | add(box(1.10, 0.08, 0.62, at=(0, 3.12, 0.92)))
  | add(box(0.06, 1.56, 0.66, at=(-0.53, 2.34, 0.94)))
  | add(box(0.06, 1.56, 0.66, at=( 0.53, 2.34, 0.94)))
  | smooth(20) | mat("engine_bay", color=(0.14, 0.15, 0.16), metallic=0.25, roughness=0.64)

engine_bay_details = box(0.76, 0.10, 0.50, at=(0, 2.98, 0.92))
  | add(cyl(0.18, 0.12, segs=18, axis=y, at=(0, 2.86, 0.94)))
  | add(box(0.32, 0.24, 0.26, at=(0.34, 2.02, 0.80)) | bevel(sharp, 0.01, segs=1))
  | add(cyl(0.16, 0.22, segs=16, at=(-0.32, 2.18, 1.06)))
  | smooth(24) | mat("engine_details", color=(0.28, 0.30, 0.34), metallic=0.48, roughness=0.44)

spare_wheel = cyl(0.44, 0.24, segs=22, at=(0.0, -2.18, 0.42))
  | smooth(28) | mat("rubber_spare", color=(0.12, 0.12, 0.13), metallic=0.08, roughness=0.78)

# ---- 7. Flush Swappable Lights ----
hl_body = cyl(0.105, 0.068, segs=20, axis=y) | cut(cyl(0.090, 0.05, segs=20, axis=y, at=(0, 0.022, 0)))
  | smooth(28) | mat("chrome", color=(0.90, 0.92, 0.94), metallic=0.92, roughness=0.10)
hl_lens = cyl(0.088, 0.022, segs=20, axis=y, at=(0, 0.028, 0))
  | smooth(28) | mat("headlight", color=(1.0, 0.94, 0.78), metallic=0.08, roughness=0.08)

tl_body = cyl(0.082, 0.052, segs=18, axis=y) | cut(cyl(0.068, 0.04, segs=18, axis=y, at=(0, -0.016, 0)))
  | smooth(22) | mat("chrome", color=(0.90, 0.92, 0.94), metallic=0.92, roughness=0.10)
tl_lens = cyl(0.065, 0.020, segs=18, axis=y, at=(0, -0.022, 0))
  | smooth(22) | mat("taillight_red", color=(0.92, 0.10, 0.06), metallic=0.05, roughness=0.18)

dashboard = box(1.58, 0.24, 0.18, at=(0, 1.20, 1.28)) | mat("dash_black", color=(0.12, 0.12, 0.13))
seats = box(1.48, 0.52, 0.44, at=(0, 0.42, 0.96)) | mat("seat_vinyl", color=(0.35, 0.26, 0.18))

{wheel_code(0.47, 0.25, 0.175, "(0.24, 0.26, 0.28)", 0.35)}

wheels_tire = inst(tire_proto, at=[(-0.96, front_axle_y, wheel_center_z), (0.96, front_axle_y, wheel_center_z), (-0.96, rear_axle_y, wheel_center_z), (0.96, rear_axle_y, wheel_center_z)])
wheels_rim = inst(rim_proto, at=[(-0.96, front_axle_y, wheel_center_z), (0.96, front_axle_y, wheel_center_z), (-0.96, rear_axle_y, wheel_center_z), (0.96, rear_axle_y, wheel_center_z)], rot=[(0, 0, 180), (0, 0, 0), (0, 0, 180), (0, 0, 0)])
wheels_hubcap = inst(hubcap_proto, at=[(-0.96, front_axle_y, wheel_center_z), (0.96, front_axle_y, wheel_center_z), (-0.96, rear_axle_y, wheel_center_z), (0.96, rear_axle_y, wheel_center_z)], rot=[(0, 0, 180), (0, 0, 0), (0, 0, 180), (0, 0, 0)])
"""
    p = os.path.join(SCULTA_DIR, "zil130_truck_assembly.sculta")
    with open(p, "w", encoding="utf-8", newline="\n") as f:
        f.write(code)
    return p


def write_sculta_ikarus260():
    """1972 Ikarus 260 Hungarian City Bus: rubber window gaskets, sliding transom bars, waist rub-rail, wheel arch flares, louvers, zero z-fighting."""
    code = f"""# 1972 Ikarus 260 Hungarian City Bus — Finished Multi-Part Sculta Assembly
units("m")

front_axle_y = 2.35
rear_axle_y = -2.25
wheel_center_z = 0.13
arch_r = 0.535

_body_outer = box(2.42, 8.38, 2.54, at=(0, 0, 1.46)) | bevel(sharp, 0.10, segs=3)
_bus_void = box(2.18, 7.98, 2.26, at=(0, 0, 1.50))
_arch_f = cyl(arch_r, 2.75, segs=28, axis=x, at=(0, front_axle_y, wheel_center_z))
_arch_r = cyl(arch_r, 2.75, segs=28, axis=x, at=(0, rear_axle_y, wheel_center_z))

_ws_cut = box(2.08, 0.44, 1.18, at=(0, 4.10, 1.88))
_rw_cut = box(1.92, 0.44, 0.88, at=(0, -4.10, 1.96))
_side_w_l = box(0.44, 1.42, 1.06)
_door_l = box(0.48, 0.96, 2.02, at=(-1.12, 3.05, 1.32))
_door_r = box(0.48, 1.12, 2.02, at=(1.12, 3.15, 1.32))

# Front service flap & rear engine hatch cuts
_front_flap_cut = box(1.52, 0.30, 0.52, at=(0, 4.12, 0.72))
_rear_hatch_cut = box(1.62, 0.34, 0.68, at=(0, -4.12, 0.72))

chassis = _body_outer
  | cut(_bus_void)
  | cut(_arch_f)
  | cut(_arch_r)
  | cut(_ws_cut)
  | cut(_rw_cut)
  | cut(_side_w_l, at=[(-1.12, -2.90 + i * 1.65, 1.82) for i in range(4)])
  | cut(_side_w_l, at=[(1.12, -2.90 + i * 1.65, 1.82) for i in range(4)])
  | cut(_door_l)
  | cut(_door_r)
  | cut(_front_flap_cut)
  | cut(_rear_hatch_cut)
  | smooth(28)
  | mat("ikarus_yellow", color=(0.90, 0.68, 0.14), metallic=0.06, roughness=0.28)

# Front service flap (with clean recessed louver slots — zero z-fighting with grille_black!)
hood = box(1.48, 0.08, 0.48, at=(0, 4.17, 0.72)) | bevel(sharp, 0.012, segs=1)
  | add(box(1.12, 0.025, 0.036, at=(0, 4.215, 0.80)))
  | add(box(1.12, 0.025, 0.036, at=(0, 4.215, 0.72)))
  | add(box(1.12, 0.025, 0.036, at=(0, 4.215, 0.64)))
  | smooth(22) | mat("ikarus_yellow", color=(0.90, 0.68, 0.14), metallic=0.06, roughness=0.28)

# Rear diesel engine hatch with cooling louvers
trunk_lid = box(1.58, 0.08, 0.64, at=(0, -4.17, 0.72)) | bevel(sharp, 0.012, segs=1)
  | add(box(1.26, 0.024, 0.036, at=(0, -4.215, 0.86)))
  | add(box(1.26, 0.024, 0.036, at=(0, -4.215, 0.76)))
  | add(box(1.26, 0.024, 0.036, at=(0, -4.215, 0.66)))
  | add(box(1.26, 0.024, 0.036, at=(0, -4.215, 0.56)))
  | smooth(22) | mat("ikarus_yellow", color=(0.90, 0.68, 0.14), metallic=0.06, roughness=0.28)

# Strictly Single-Sided Driver Door (Left) & Wide Entry Door (Right)
door_left = box(0.10, 0.94, 1.98, at=(-1.16, 3.05, 1.32))
  | cut(box(0.32, 0.70, 0.94, at=(-1.16, 3.05, 1.76)))
  | smooth(22) | mat("ikarus_yellow", color=(0.90, 0.68, 0.14), metallic=0.06, roughness=0.28)
door_right = box(0.10, 1.10, 1.98, at=(1.16, 3.15, 1.32))
  | cut(box(0.32, 0.84, 1.24, at=(1.16, 3.15, 1.62)))
  | smooth(22) | mat("ikarus_yellow", color=(0.90, 0.68, 0.14), metallic=0.06, roughness=0.28)

door_left_glass = box(0.014, 0.68, 0.92, at=(-1.16, 3.05, 1.76))
  | smooth(16) | mat("glass", color=(0.64, 0.80, 0.88), alpha=0.38)
door_right_glass = box(0.014, 0.82, 1.22, at=(1.16, 3.15, 1.62))
  | smooth(16) | mat("glass", color=(0.64, 0.80, 0.88), alpha=0.38)

_hdl = box(0.032, 0.14, 0.03)
door_left_chrome = _hdl | move(-1.22, 2.72, 1.12) | mat("chrome", color=(0.9, 0.92, 0.94), metallic=0.9, roughness=0.14)
door_right_chrome = _hdl | move(1.22, 2.78, 1.12) | mat("chrome", color=(0.9, 0.92, 0.94), metallic=0.9, roughness=0.14)

# Recessed Front Destination Sign Box (moved cleanly above windshield; NO black block overlapping hood flap!)
grille_black = box(1.24, 0.07, 0.24, at=(0, 4.185, 2.58))
  | add(box(0.04, 1.18, 0.20, at=(1.21, -0.42, 2.54)))
  | add(box(0.04, 1.18, 0.20, at=(-1.21, -0.42, 2.54)))
  | add(box(1.16, 0.06, 0.10, at=(0, 4.19, 0.42)))
  | smooth(16) | mat("grille_black", color=(0.06, 0.06, 0.07), metallic=0.1, roughness=0.72)

# Chrome Trim: Ikarus sliding transom bars across all 4 side windows + headlight bezels + center divider + front badge bar
_hl_ring = cyl(0.118, 0.042, segs=22, axis=y) | cut(cyl(0.090, 0.08, segs=22, axis=y))
_transom_bar = box(0.032, 1.44, 0.032)
_door_seam = box(0.025, 0.028, 1.94)
chrome_trim = box(1.38, 0.032, 0.032, at=(0, 4.22, 0.42))
  | add(_hl_ring, at=[(-0.84, 4.20, 0.62), (0.84, 4.20, 0.62)])
  | add(box(0.028, 0.024, 1.16, at=(0, 4.205, 1.88)))
  | add(box(0.28, 0.025, 0.04, at=(0, -4.22, 1.12)))
  | add(box(0.032, 8.20, 0.035, at=(-1.225, 0, 1.24)))
  | add(box(0.032, 8.20, 0.035, at=( 1.225, 0, 1.24)))
  | add(_transom_bar, at=[(-1.21, -2.90 + i * 1.65, 2.08) for i in range(4)])
  | add(_transom_bar, at=[( 1.21, -2.90 + i * 1.65, 2.08) for i in range(4)])
  | add(_door_seam | move(1.215, 3.15, 1.32))
  | smooth(24) | mat("chrome", color=(0.9, 0.92, 0.94), metallic=0.92, roughness=0.12)

bumper_front = box(2.48, 0.19, 0.22, at=(0, 4.24, 0.34)) | bevel(sharp, 0.022, segs=2)
  | smooth(22) | mat("steel_dark", color=(0.16, 0.17, 0.19), metallic=0.45, roughness=0.48)
bumper_rear = box(2.48, 0.19, 0.22, at=(0, -4.24, 0.34)) | bevel(sharp, 0.022, segs=2)
  | smooth(22) | mat("steel_dark", color=(0.16, 0.17, 0.19), metallic=0.45, roughness=0.48)

# Signature black rubber details: waist rub-rail, skirt trim, ALL window gaskets, roof hatches, rear scoop, wipers, wheel arch flares!
_hatch = box(0.88, 0.88, 0.09) | bevel(sharp, 0.018, segs=1)
_wg_s_top = box(0.04, 1.48, 0.045)
_wg_s_side = box(0.04, 0.045, 1.12)
_wiper = box(0.62, 0.026, 0.028) | rot(0, 0, 18)
_b_arch = (cyl(arch_r + 0.04, 0.09, segs=26, axis=x) | cut(cyl(arch_r - 0.01, 0.14, segs=26, axis=x)))
  | cut(box(0.3, 1.3, 0.65, at=(0, 0, -0.35)))
rubber_trim = (_hatch | move(0, 1.90, 2.75))
  | add(_hatch | move(0, -1.65, 2.75))
  | add(box(1.10, 0.62, 0.11, at=(0, -3.55, 2.75)) | bevel(sharp, 0.02, segs=1))
  | add(box(2.47, 8.32, 0.085, at=(0, 0, 1.24)))
  | add(box(2.45, 8.30, 0.14, at=(0, 0, 0.24)))
  | add(box(0.54, 0.02, 0.12, at=(0, 4.34, 0.34)))
  | add(_wiper | move(-0.48, 4.21, 1.42))
  | add(_wiper | move( 0.50, 4.21, 1.42))
  | add(box(2.14, 0.04, 0.048, at=(0, 4.20, 2.47)))
  | add(box(2.14, 0.04, 0.048, at=(0, 4.20, 1.29)))
  | add(box(0.05, 0.04, 1.20, at=(-1.05, 4.20, 1.88)))
  | add(box(0.05, 0.04, 1.20, at=( 1.05, 4.20, 1.88)))
  | add(box(1.98, 0.04, 0.048, at=(0, -4.20, 2.40)))
  | add(box(1.98, 0.04, 0.048, at=(0, -4.20, 1.52)))
  | add(_wg_s_top, at=[(-1.21, -2.90 + i * 1.65, 2.36) for i in range(4)])
  | add(_wg_s_top, at=[(-1.21, -2.90 + i * 1.65, 1.29) for i in range(4)])
  | add(_wg_s_top, at=[( 1.21, -2.90 + i * 1.65, 2.36) for i in range(4)])
  | add(_wg_s_top, at=[( 1.21, -2.90 + i * 1.65, 1.29) for i in range(4)])
  | add(_wg_s_side, at=[(-1.21, -3.62 + i * 1.65, 1.82) for i in range(4)])
  | add(_wg_s_side, at=[(-1.21, -2.18 + i * 1.65, 1.82) for i in range(4)])
  | add(_wg_s_side, at=[( 1.21, -3.62 + i * 1.65, 1.82) for i in range(4)])
  | add(_wg_s_side, at=[( 1.21, -2.18 + i * 1.65, 1.82) for i in range(4)])
  | add(_b_arch | move(-1.19, front_axle_y, wheel_center_z))
  | add(_b_arch | move( 1.19, front_axle_y, wheel_center_z))
  | add(_b_arch | move(-1.19, rear_axle_y, wheel_center_z))
  | add(_b_arch | move( 1.19, rear_axle_y, wheel_center_z))
  | smooth(20) | mat("rubber_black", color=(0.09, 0.09, 0.10), metallic=0.04, roughness=0.78)

_sig = box(0.14, 0.04, 0.06)
_marker = box(0.08, 0.08, 0.05)
front_signals = (_sig | move(-0.98, 4.21, 0.48)) | add(_sig | move(0.98, 4.21, 0.48))
  | add(_marker | move(-0.96, 4.18, 2.58))
  | add(_marker | move( 0.96, 4.18, 2.58))
  | smooth(20) | mat("amber", color=(0.95, 0.46, 0.05), metallic=0.04, roughness=0.18)

_sg = box(0.016, 1.40, 1.04)
glass = box(2.04, 0.018, 1.14, at=(0, 4.18, 1.88))
  | add(box(1.88, 0.018, 0.84, at=(0, -4.18, 1.96)))
  | add(_sg, at=[(-1.20, -2.90 + i * 1.65, 1.82) for i in range(4)])
  | add(_sg, at=[( 1.20, -2.90 + i * 1.65, 1.82) for i in range(4)])
  | smooth(16) | mat("glass", color=(0.64, 0.80, 0.88), alpha=0.38)

# Front service/spare bay + Rear diesel engine bay
trunk_bay = box(1.52, 0.62, 0.06, at=(0, 3.82, 0.42))
  | add(box(1.52, 0.06, 0.56, at=(0, 3.50, 0.70)))
  | smooth(16) | mat("trunk_liner", color=(0.18, 0.17, 0.16), metallic=0.0, roughness=0.88)
spare_wheel = cyl(0.42, 0.22, segs=20, at=(0, 3.78, 0.56))
  | smooth(24) | mat("rubber_spare", color=(0.12, 0.12, 0.13), metallic=0.08, roughness=0.78)

engine_bay = box(1.64, 0.92, 0.06, at=(0, -3.68, 0.42))
  | add(box(1.64, 0.06, 0.68, at=(0, -3.22, 0.74)))
  | add(box(0.06, 0.92, 0.68, at=(-0.80, -3.68, 0.74)))
  | add(box(0.06, 0.92, 0.68, at=( 0.80, -3.68, 0.74)))
  | smooth(16) | mat("engine_bay", color=(0.14, 0.15, 0.16), metallic=0.25, roughness=0.64)
engine_bay_details = box(0.68, 0.12, 0.44, at=(-0.38, -3.86, 0.70))
  | add(box(0.34, 0.26, 0.24, at=(0.48, -3.76, 0.58)))
  | add(cyl(0.14, 0.46, segs=16, axis=x, at=(0.18, -3.96, 0.56)))
  | smooth(20) | mat("engine_details", color=(0.28, 0.30, 0.34), metallic=0.48, roughness=0.44)

# Flush Swappable Lights
hl_body = cyl(0.102, 0.065, segs=20, axis=y) | cut(cyl(0.088, 0.05, segs=20, axis=y, at=(0, 0.022, 0)))
  | smooth(26) | mat("chrome", color=(0.90, 0.92, 0.94), metallic=0.92, roughness=0.10)
hl_lens = cyl(0.086, 0.022, segs=20, axis=y, at=(0, 0.028, 0))
  | smooth(26) | mat("headlight", color=(1.0, 0.96, 0.84), metallic=0.08, roughness=0.08)

tl_body = box(0.14, 0.052, 0.34) | cut(box(0.11, 0.04, 0.30, at=(0, -0.018, 0)))
  | smooth(20) | mat("chrome", color=(0.90, 0.92, 0.94), metallic=0.92, roughness=0.10)
tl_lens = box(0.106, 0.020, 0.29, at=(0, -0.022, 0))
  | smooth(20) | mat("taillight_red", color=(0.94, 0.10, 0.06), metallic=0.05, roughness=0.18)

dashboard = box(2.10, 0.34, 0.22, at=(0, 3.85, 1.18)) | mat("dash_black", color=(0.12, 0.12, 0.13))
seats = box(0.55, 0.55, 0.45, at=(-0.65, 3.10, 0.92)) | mat("seat_vinyl", color=(0.35, 0.26, 0.18))

{wheel_code(0.46, 0.26, 0.165, "(0.76, 0.78, 0.80)", 0.55)}

wheels_tire = inst(tire_proto, at=[(-0.98, front_axle_y, wheel_center_z), (0.98, front_axle_y, wheel_center_z), (-0.98, rear_axle_y, wheel_center_z), (0.98, rear_axle_y, wheel_center_z)])
wheels_rim = inst(rim_proto, at=[(-0.98, front_axle_y, wheel_center_z), (0.98, front_axle_y, wheel_center_z), (-0.98, rear_axle_y, wheel_center_z), (0.98, rear_axle_y, wheel_center_z)], rot=[(0, 0, 180), (0, 0, 0), (0, 0, 180), (0, 0, 0)])
wheels_hubcap = inst(hubcap_proto, at=[(-0.98, front_axle_y, wheel_center_z), (0.98, front_axle_y, wheel_center_z), (-0.98, rear_axle_y, wheel_center_z), (0.98, rear_axle_y, wheel_center_z)], rot=[(0, 0, 180), (0, 0, 0), (0, 0, 180), (0, 0, 0)])
"""
    p = os.path.join(SCULTA_DIR, "ikarus260_bus_assembly.sculta")
    with open(p, "w", encoding="utf-8", newline="\n") as f:
        f.write(code)
    return p


def write_sculta_melkus():
    """1972 Melkus RS 1000 GDR Sports Coupe: smooth fastback B-pillar (zero notch!), recessed intake ducts, chin/ducktail spoilers, raised louvered engine spine!"""
    code = f"""# 1972 Melkus RS 1000 GDR Sports Coupe — Finished Low-Slung Wedge Sculta Assembly
units("m")

front_axle_y = 1.22
rear_axle_y = -1.23
wheel_center_z = -0.03
arch_r = 0.32

# Sleek wedge lower profile + raised rear deckline (so rear engine fits 100% UNDER the closed hatch!)
_side_pts = [
    (-1.90, -0.14), (-2.00, 0.08), (-1.96, 0.44), (-1.20, 0.50),
    (0.68, 0.42), (1.88, 0.31), (2.00, 0.20), (1.92, -0.04), (1.76, -0.16),
]
_lower_side = extrude2d(_side_pts | fillet2d(0.024, segs=3), -0.96, 0.96, plane="yz")

_cross_pts = [
    (-0.74, -0.17), (-0.84, 0.00), (-0.85, 0.20), (-0.81, 0.38),
    (-0.66, 0.52), (0.66, 0.52), (0.81, 0.38), (0.85, 0.20),
    (0.84, 0.00), (0.74, -0.17),
]
_lower_cross = extrude2d(_cross_pts | fillet2d(0.032, segs=3), -2.12, 2.12, plane="xz")

_plan_pts = [
    (-0.72, -2.00), (0.72, -2.00), (0.85, -1.35), (0.83, -0.20),
    (0.85, 1.32), (0.74, 1.88), (0.58, 2.00), (-0.58, 2.00),
    (-0.74, 1.88), (-0.85, 1.32), (-0.83, -0.20), (-0.85, -1.35),
]
_lower_plan = extrude2d(_plan_pts | fillet2d(0.08, segs=4), -0.24, 0.62, plane="xy")
_lower_body = _lower_side | intersect(_lower_cross) | intersect(_lower_plan)

# Smooth aerodynamic teardrop fastback cockpit extending gracefully to rear deck!
_greenhouse = loft([
    (0.38, rect2d(1.48, 1.98, at=(0, -0.24), r=0.14, segs=4)),
    (0.56, rect2d(1.34, 1.66, at=(0, -0.22), r=0.13, segs=4)),
    (0.72, rect2d(1.18, 1.24, at=(0, -0.14), r=0.11, segs=4)),
    (0.82, rect2d(1.04, 0.92, at=(0, -0.10), r=0.09, segs=4)),
    (0.86, rect2d(0.84, 0.72, at=(0, -0.10), r=0.07, segs=4)),
])

# Rear ducktail spoiler lip sculpted directly into the tail (rot BEFORE move so it pivots around its own center!)
_ducktail = box(1.42, 0.14, 0.10) | bevel(sharp, 0.022, segs=2) | rot(-18, 0, 0) | move(0, -1.94, 0.47)
_master_body = _lower_body | add(_greenhouse) | add(_ducktail)

_arch_f = cyl(arch_r, 2.0, segs=32, axis=x, at=(0, front_axle_y, wheel_center_z))
_arch_r = cyl(arch_r, 2.0, segs=32, axis=x, at=(0, rear_axle_y, wheel_center_z))
# Tighter cabin void stops cleanly behind the B-pillar (y=-0.22) so NO rectangular rear-window notch!
_cabin_void = box(1.26, 0.98, 0.76, at=(0, 0.22, 0.36))
_ws_cut = extrude2d([(0.16, 0.40), (0.88, 0.36), (0.48, 0.78), (0.12, 0.78)], -0.55, 0.55, plane="yz")
_door_portal_l = box(0.56, 0.88, 0.88, at=(-0.78, 0.22, 0.28))
_door_portal_r = box(0.56, 0.88, 0.88, at=(0.78, 0.22, 0.28))
_hood_cut = box(1.42, 1.12, 0.18, at=(0, 1.32, 0.35))
_frunk_cut = box(1.02, 0.86, 0.34, at=(0, 1.32, 0.14))
# Clean recessed rear engine bay cut strictly inside the raised tail!
_rear_cut = box(1.36, 1.00, 0.22, at=(0, -1.36, 0.46))
_eng_cut = box(1.06, 0.84, 0.48, at=(0, -1.34, 0.18))
# Sleek recessed side NACA-style air intake ducts cut INTO the rear fenders (zero blocky stuck-on slabs!)
_duct_cut_l = box(0.14, 0.46, 0.17, at=(-0.82, -0.58, 0.24))
_duct_cut_r = box(0.14, 0.46, 0.17, at=( 0.82, -0.58, 0.24))
_hl_pockets = cyl(0.095, 0.28, segs=22, axis=y, at=(-0.58, 1.92, 0.22))
  | add(cyl(0.095, 0.28, segs=22, axis=y, at=(0.58, 1.92, 0.22)))
_tl_pockets = box(0.32, 0.16, 0.14, at=(-0.52, -1.96, 0.24))
  | add(box(0.32, 0.16, 0.14, at=(0.52, -1.96, 0.24)))

chassis = _master_body
  | cut(_arch_f)
  | cut(_arch_r)
  | cut(_cabin_void)
  | cut(_ws_cut)
  | cut(_door_portal_l)
  | cut(_door_portal_r)
  | cut(_hood_cut)
  | cut(_frunk_cut)
  | cut(_rear_cut)
  | cut(_eng_cut)
  | cut(_duct_cut_l)
  | cut(_duct_cut_r)
  | cut(_hl_pockets)
  | cut(_tl_pockets)
  | smooth(36)
  | mat("melkus_orange", color=(0.94, 0.44, 0.08), metallic=0.14, roughness=0.20)

# Hinged front hood & louvered fastback mid-engine cover (fully covers tucked engine!)
hood = _master_body
  | intersect(box(1.38, 1.08, 0.18, at=(0, 1.32, 0.35)))
  | smooth(34) | mat("melkus_orange", color=(0.94, 0.44, 0.08), metallic=0.14, roughness=0.20)

trunk_lid = _master_body
  | intersect(box(1.32, 0.96, 0.24, at=(0, -1.36, 0.46)))
  | add(box(0.86, 0.82, 0.055, at=(0, -1.36, 0.50)) | bevel(sharp, 0.018, segs=2))
  | smooth(34) | mat("melkus_orange", color=(0.94, 0.44, 0.08), metallic=0.14, roughness=0.20)

# Strictly single-sided low-slung sports doors with smooth window cutouts!
_d_reg_l = box(0.44, 0.86, 0.84, at=(-0.72, 0.22, 0.28))
door_left = _master_body | intersect(_d_reg_l) | cut(_cabin_void)
  | cut(box(0.40, 0.68, 0.30, at=(-0.72, 0.22, 0.57)))
  | smooth(34) | mat("melkus_orange", color=(0.94, 0.44, 0.08), metallic=0.14, roughness=0.20)

_d_reg_r = box(0.44, 0.86, 0.84, at=(0.72, 0.22, 0.28))
door_right = _master_body | intersect(_d_reg_r) | cut(_cabin_void)
  | cut(box(0.40, 0.68, 0.30, at=(0.72, 0.22, 0.57)))
  | smooth(34) | mat("melkus_orange", color=(0.94, 0.44, 0.08), metallic=0.14, roughness=0.20)

door_left_glass = box(0.010, 0.62, 0.26) | rot(0, 22, 0) | move(-0.635, 0.20, 0.56)
  | smooth(16) | mat("glass", color=(0.64, 0.80, 0.88), alpha=0.38)
door_right_glass = box(0.010, 0.62, 0.26) | rot(0, -22, 0) | move(0.635, 0.20, 0.56)
  | smooth(16) | mat("glass", color=(0.64, 0.80, 0.88), alpha=0.38)

_hdl = box(0.018, 0.09, 0.022)
door_left_chrome = _hdl | move(-0.845, -0.04, 0.28) | mat("chrome", color=(0.9, 0.92, 0.94), metallic=0.92, roughness=0.10)
door_right_chrome = _hdl | move( 0.845, -0.04, 0.28) | mat("chrome", color=(0.9, 0.92, 0.94), metallic=0.92, roughness=0.10)

# Nose Intake Grille + Dark Mesh Backing inside Recessed Side Air Intake Ducts!
grille_black = box(0.86, 0.06, 0.14, at=(0, 1.98, 0.08))
  | add(box(0.04, 0.44, 0.15, at=(-0.755, -0.58, 0.24)))
  | add(box(0.04, 0.44, 0.15, at=( 0.755, -0.58, 0.24)))
  | smooth(18) | mat("grille_black", color=(0.06, 0.06, 0.07), metallic=0.1, roughness=0.72)

_hl_ring = cyl(0.102, 0.04, segs=22, axis=y) | cut(cyl(0.082, 0.07, segs=22, axis=y))
_ex = cyl(0.028, 0.26, segs=14, axis=y) | cut(cyl(0.022, 0.28, segs=14, axis=y))
chrome_trim = (_hl_ring | move(-0.58, 1.94, 0.22))
  | add(_hl_ring | move( 0.58, 1.94, 0.22))
  | add(_ex | move(-0.08, -1.96, 0.02))
  | add(_ex | move( 0.08, -1.96, 0.02))
  | smooth(28) | mat("chrome", color=(0.92, 0.94, 0.96), metallic=0.94, roughness=0.08)

# Contoured Lower Front Chin Spoiler + Sleek Rear Valance Bumper
bumper_front = box(1.62, 0.16, 0.065, at=(0, 1.98, -0.05)) | bevel(sharp, 0.015, segs=2)
  | smooth(22) | mat("rubber_black", color=(0.10, 0.10, 0.11), metallic=0.12, roughness=0.58)
bumper_rear = box(1.50, 0.09, 0.070, at=(0, -1.99, 0.04)) | bevel(sharp, 0.012, segs=1)
  | smooth(22) | mat("rubber_black", color=(0.10, 0.10, 0.11), metallic=0.12, roughness=0.58)

# Dark Rubber Windshield Frame + Rear Engine Cooling Slats
rubber_trim = box(0.42, 0.018, 0.095, at=(0, 2.04, -0.01))
  | add(box(0.42, 0.018, 0.095, at=(0, -2.04, 0.14)))
  | add(box(1.10, 0.032, 0.032, at=(0, 0.70, 0.39)))
  | add(box(1.06, 0.032, 0.032, at=(0, 0.36, 0.76)))
  | add(box(0.84, 0.03, 0.022), at=[(0, -1.04 - i * 0.11, 0.53) for i in range(6)])
  | smooth(16) | mat("rubber_black", color=(0.10, 0.10, 0.11), metallic=0.04, roughness=0.76)

_fs = box(0.11, 0.036, 0.042)
front_signals = (_fs | move(-0.58, 1.98, 0.08)) | add(_fs | move(0.58, 1.98, 0.08))
  | smooth(20) | mat("amber", color=(0.95, 0.46, 0.05), metallic=0.04, roughness=0.18)

glass = extrude2d([(0.70, 0.39), (0.36, 0.76), (0.34, 0.76), (0.68, 0.39)], -0.54, 0.54, plane="yz")
  | smooth(20) | mat("glass", color=(0.64, 0.80, 0.88), alpha=0.38)

# Front Frunk + Spare Wheel & Mid-Rear Sports Engine Bay
trunk_bay = box(0.98, 0.82, 0.04, at=(0, 1.32, 0.02))
  | add(box(0.98, 0.04, 0.24, at=(0, 0.92, 0.14)))
  | add(box(0.98, 0.04, 0.18, at=(0, 1.72, 0.11)))
  | add(box(0.04, 0.82, 0.22, at=(-0.48, 1.32, 0.13)))
  | add(box(0.04, 0.82, 0.22, at=( 0.48, 1.32, 0.13)))
  | smooth(16) | mat("trunk_liner", color=(0.15, 0.14, 0.14), metallic=0.0, roughness=0.88)
spare_wheel = cyl(0.24, 0.12, segs=20, at=(0, 1.34, 0.10))
  | smooth(24) | mat("rubber_spare", color=(0.12, 0.12, 0.13), metallic=0.08, roughness=0.78)

engine_bay = box(1.04, 0.82, 0.04, at=(0, -1.34, -0.02))
  | add(box(1.04, 0.04, 0.34, at=(0, -0.94, 0.15)))
  | add(box(1.04, 0.04, 0.26, at=(0, -1.74, 0.11)))
  | add(box(0.04, 0.82, 0.30, at=(-0.50, -1.34, 0.13)))
  | add(box(0.04, 0.82, 0.30, at=( 0.50, -1.34, 0.13)))
  | smooth(16) | mat("engine_bay", color=(0.14, 0.15, 0.16), metallic=0.28, roughness=0.62)

_st = cyl(0.028, 0.08, segs=12)
engine_bay_details = (_st | move(-0.18, -1.30, 0.18))
  | add(_st | move(-0.06, -1.30, 0.18))
  | add(_st | move( 0.06, -1.30, 0.18))
  | add(_st | move( 0.18, -1.30, 0.18))
  | add(box(0.32, 0.08, 0.18, at=(0, -1.64, 0.12)))
  | add(box(0.20, 0.14, 0.14, at=(0.34, -1.16, 0.10)))
  | smooth(22) | mat("engine_details", color=(0.76, 0.78, 0.82), metallic=0.78, roughness=0.28)

# Flush Swappable Lights
hl_body = cyl(0.088, 0.060, segs=22, axis=y) | cut(cyl(0.076, 0.042, segs=22, axis=y, at=(0, 0.02, 0)))
  | smooth(28) | mat("chrome", color=(0.90, 0.92, 0.94), metallic=0.92, roughness=0.10)
hl_lens = cyl(0.074, 0.020, segs=22, axis=y, at=(0, 0.026, 0))
  | smooth(28) | mat("headlight", color=(0.96, 0.99, 1.00), metallic=0.08, roughness=0.06)

_tb = cyl(0.058, 0.042, segs=18, axis=y) | cut(cyl(0.046, 0.032, segs=18, axis=y, at=(0, -0.015, 0)))
tl_body = (_tb | move(-0.08, 0, 0)) | add(_tb | move(0.08, 0, 0))
  | smooth(24) | mat("chrome", color=(0.90, 0.92, 0.94), metallic=0.92, roughness=0.10)
_tl = cyl(0.044, 0.018, segs=18, axis=y, at=(0, -0.022, 0))
tl_lens = (_tl | move(-0.08, 0, 0)) | add(_tl | move(0.08, 0, 0))
  | smooth(24) | mat("taillight_red", color=(0.96, 0.08, 0.06), metallic=0.05, roughness=0.16)

dashboard = box(1.22, 0.22, 0.14, at=(0, 0.62, 0.36)) | mat("dash_black", color=(0.12, 0.12, 0.13))
seats = box(0.42, 0.44, 0.26, at=(-0.32, 0.02, 0.08)) | mat("seat_vinyl", color=(0.12, 0.12, 0.13))

{wheel_code(0.285, 0.185, 0.125, "(0.82, 0.84, 0.86)", 0.78)}

wheels_tire = inst(tire_proto, at=[(-0.74, front_axle_y, wheel_center_z), (0.74, front_axle_y, wheel_center_z), (-0.74, rear_axle_y, wheel_center_z), (0.74, rear_axle_y, wheel_center_z)])
wheels_rim = inst(rim_proto, at=[(-0.74, front_axle_y, wheel_center_z), (0.74, front_axle_y, wheel_center_z), (-0.74, rear_axle_y, wheel_center_z), (0.74, rear_axle_y, wheel_center_z)], rot=[(0, 0, 180), (0, 0, 0), (0, 0, 180), (0, 0, 0)])
wheels_hubcap = inst(hubcap_proto, at=[(-0.74, front_axle_y, wheel_center_z), (0.74, front_axle_y, wheel_center_z), (-0.74, rear_axle_y, wheel_center_z), (0.74, rear_axle_y, wheel_center_z)], rot=[(0, 0, 180), (0, 0, 0), (0, 0, 180), (0, 0, 0)])
"""
    p = os.path.join(SCULTA_DIR, "melkusrs1000_sport_assembly.sculta")
    with open(p, "w", encoding="utf-8", newline="\n") as f:
        f.write(code)
    return p


BUILDERS = {
    "ZIL130_Truck": write_sculta_zil130,
    "Ikarus260_Bus": write_sculta_ikarus260,
    "MelkusRS1000_Sport": write_sculta_melkus,
}


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--render", action="store_true")
    parser.add_argument("--export", action="store_true")
    parser.add_argument("--cars", nargs="*")
    args = parser.parse_args()

    os.makedirs(RENDER_DIR, exist_ok=True)
    selected = [k for k in BUILDERS if not args.cars or k in args.cars]
    ok = True
    for cid in selected:
        sculta_path = BUILDERS[cid]()
        print(f"[SCULTA] Wrote {sculta_path}")
        if args.render:
            if not render_preview(sculta_path, os.path.join(RENDER_DIR, f"{cid}_quad.png"), view="quad", size=1024):
                ok = False
            render_preview(sculta_path, os.path.join(RENDER_DIR, f"{cid}_back.png"), view="back", size=768)
        if args.export:
            with open(sculta_path, "r", encoding="utf-8") as f:
                src = f.read()
            out_dir = os.path.join(VEH_MODELS_ROOT, cid)
            os.makedirs(out_dir, exist_ok=True)
            os.makedirs(LIGHTS_MODELS_ROOT, exist_ok=True)
            exports = [
                ("chassis",            os.path.join(out_dir, f"{cid}_ChassisShell.obj")),
                ("door_left",          os.path.join(out_dir, f"{cid}_DoorLeft.obj")),
                ("door_right",         os.path.join(out_dir, f"{cid}_DoorRight.obj")),
                ("door_left_chrome",   os.path.join(out_dir, f"{cid}_DoorLeftChrome.obj")),
                ("door_right_chrome",  os.path.join(out_dir, f"{cid}_DoorRightChrome.obj")),
                ("door_left_glass",    os.path.join(out_dir, f"{cid}_DoorLeftGlass.obj")),
                ("door_right_glass",   os.path.join(out_dir, f"{cid}_DoorRightGlass.obj")),
                ("hood",               os.path.join(out_dir, f"{cid}_Hood.obj")),
                ("trunk_lid",          os.path.join(out_dir, f"{cid}_TrunkLid.obj")),
                ("bumper_front",       os.path.join(out_dir, f"{cid}_BumperFront.obj")),
                ("bumper_rear",        os.path.join(out_dir, f"{cid}_BumperRear.obj")),
                ("grille_black",       os.path.join(out_dir, f"{cid}_GrilleBlack.obj")),
                ("chrome_trim",        os.path.join(out_dir, f"{cid}_ChromeTrim.obj")),
                ("rubber_trim",        os.path.join(out_dir, f"{cid}_RubberTrim.obj")),
                ("front_signals",      os.path.join(out_dir, f"{cid}_FrontSignals.obj")),
                ("glass",              os.path.join(out_dir, f"{cid}_Glass.obj")),
                ("engine_bay",         os.path.join(out_dir, f"{cid}_EngineBay.obj")),
                ("engine_bay_details", os.path.join(out_dir, f"{cid}_EngineBayDetails.obj")),
                ("trunk_bay",          os.path.join(out_dir, f"{cid}_TrunkBay.obj")),
                ("spare_wheel",        os.path.join(out_dir, f"{cid}_SpareWheel.obj")),
                ("tire_proto",         os.path.join(out_dir, f"{cid}_WheelTire.obj")),
                ("rim_proto",          os.path.join(out_dir, f"{cid}_WheelRim.obj")),
                ("hubcap_proto",       os.path.join(out_dir, f"{cid}_WheelHubcap.obj")),
                ("hl_body",            os.path.join(LIGHTS_MODELS_ROOT, f"Headlight_{cid}.obj")),
                ("hl_lens",            os.path.join(LIGHTS_MODELS_ROOT, f"Headlight_Lens_{cid}.obj")),
                ("tl_body",            os.path.join(LIGHTS_MODELS_ROOT, f"Taillight_{cid}.obj")),
                ("tl_lens",            os.path.join(LIGHTS_MODELS_ROOT, f"Taillight_Lens_{cid}.obj")),
            ]
            for var, out_obj in exports:
                if not export_part(src, var, out_obj):
                    print(f"[EXPORT FAIL] {cid}:{var}")
                    ok = False
    if not ok:
        sys.exit(1)
    print("[DONE] All selected new vehicle classes finished!")


if __name__ == "__main__":
    main()
