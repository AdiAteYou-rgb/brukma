#!/usr/bin/env python3
"""
Builds 7 photo-exact, distinctly proportioned, multi-part Sculta (.sculta) assemblies
for ~1970-1973 Eastern Bloc cars, matching the craft and coordinate conventions of
wartburg353_assembly.sculta:
  +X = Right, +Y = Forward, +Z = Up (meters), wheel hub rest Z = -0.02

Key improvements in this pass:
  1. Bespoke per-car cross_pts (XZ body tumble/barrel/bathtub profile) & plan_pts (XY taper).
  2. Bespoke per-car 6-station greenhouse loft (gh_stations) matching real-life silhouettes
     (fastback Dacia 1300, boxy microcar Fiat 126p, narrow tall Moskvitch 412, low ZAZ-968, etc.).
  3. Subtle wheel-arch eyebrow flare lips + signature exterior sculpting (ZAZ teardrop ears &
     360 waist ridge, Moskvitch swept tailfins & domed hood, Dacia wedge nose, Skoda teardrop
     headlamp pods & fuel flap, Fiat 126p indented waist groove & recessed black door pulls).
  4. Real under-hood & trunk/frunk spaces (4 new exported OBJs per car):
       - engine_bay, engine_bay_details, trunk_bay, spare_wheel
     tailored accurately to Front-Engine (Lada, 125p, Dacia, Moskvitch) vs.
     Rear-Engine (Skoda 100, ZAZ-968, Fiat 126p) layouts.

Supports:
  --render        : generate .sculta files + render quad & back (front) PNGs to scratch
  --export        : export all 27-29 multi-part OBJs to Vehicles/<CarId>/ & ModularParts/Lights/
  --cars ID ...   : filter specific car IDs
"""
import argparse
import math
import os
import sys

REPO = r"C:\Users\mm\My project (3)\brukma"
SCULTA_DIR = os.path.join(REPO, "ScultaModels")
VEH_MODELS_ROOT = os.path.join(REPO, "Assets", "_Project", "Art", "Models", "Vehicles")
LIGHTS_MODELS_ROOT = os.path.join(REPO, "Assets", "_Project", "Art", "Models", "ModularParts", "Lights")
RENDER_DIR = r"C:\Users\mm\.gemini\antigravity\brain\31a1f160-855a-4ce6-88fd-3de71b0ba146\scratch\sculta_qa"

sys.path.insert(0, SCULTA_DIR)
from export_sculta_parts import export_part, render_preview


def fmt_pts(pts):
    return ",\n    ".join(f"({x:.4f}, {y:.4f})" for x, y in pts)


def fmt_color(rgb):
    return f"({rgb[0]:.3f}, {rgb[1]:.3f}, {rgb[2]:.3f})"


def build_bays_code(spec, hw, front_y, rear_y, f_axle, r_axle, wz, tire_r, rim_r,
                    hood_y0, hood_y1, hood_cy, hood_len, hood_z,
                    trunk_y0, trunk_y1, trunk_cy, trunk_len, trunk_z,
                    sill_z, belt_z, is_rear_eng, cid):
    """Generates accurate stamped inner bay shells, mechanical details, trunk liners & spare wheel."""
    bay_floor_z = max(sill_z + 0.08, -0.06)
    bay_w = min(1.22, spec["W"] - 0.34)
    if cid == "PolskiFiat126p":
        bay_w = 0.96

    # Compact spare tire prototype scaled proportionally to the car's actual tire
    sp_r = round(tire_r * 0.88, 3)
    sp_rim = round(rim_r * 0.86, 3)
    sp_tw = round(0.062 if cid == "PolskiFiat126p" else 0.072, 3)

    if not is_rear_eng:
        # ---- FRONT-ENGINE LAYOUT (Lada 2101, Polski Fiat 125p, Dacia 1300, Moskvitch 412) ----
        ey0 = hood_y0 + 0.05
        ey1 = front_y - 0.13
        ec_y = 0.5 * (ey0 + ey1)
        e_len = max(0.55, ey1 - ey0)
        rad_y = ey1 - 0.09
        fw_y = ey0 + 0.03
        top_apron_z = min(hood_z - 0.15, 0.30) if cid == "Dacia1300" else min(hood_z - 0.055, 0.45)
        wall_h = max(0.24, top_apron_z - bay_floor_z)
        wall_cz = bay_floor_z + 0.5 * wall_h
        wh_r = tire_r + 0.032
        wh_x = hw - 0.25

        ty0 = rear_y + 0.11
        ty1 = trunk_y1 - 0.04
        tc_y = 0.5 * (ty0 + ty1)
        t_len = max(0.45, ty1 - ty0)
        t_top_z = min(trunk_z - 0.16, 0.26) if cid == "Dacia1300" else min(trunk_z - 0.07, 0.44)
        t_h = max(0.20, t_top_z - bay_floor_z)
        t_cz = bay_floor_z + 0.5 * t_h

        # Spare wheel stowed vertically against the left inner trunk quarter or flat in well
        spare_x = -bay_w * 0.27
        spare_y = tc_y - t_len * 0.05
        spare_z = bay_floor_z + sp_tw + 0.015
        spare_rot = "(0, 0, 0)"
        if cid in ("Lada2101", "PolskiFiat125p"):
            spare_x = -bay_w * 0.36
            spare_y = tc_y
            spare_z = bay_floor_z + sp_r * 0.80
            spare_rot = "(0, 82, 0)"

        # Slight per-car positioning for battery/booster so every bay looks authentic
        bat_x = bay_w * 0.36 if cid != "Moskvitch412" else -bay_w * 0.36
        bat_y = ey1 - 0.26
        boost_x = -bay_w * 0.28
        boost_y = fw_y + 0.10
        washer_x = -bat_x * 0.92
        washer_y = ey1 - 0.30

        return f"""
# ---- 15. Front Engine Bay, Mechanical Details, Lined Rear Trunk & Spare Wheel ----
_eb_floor = box({bay_w:.3f}, {e_len:.3f}, 0.032, at=(0, {ec_y:.3f}, {bay_floor_z:.3f}))
_eb_firewall = box({bay_w + 0.06:.3f}, 0.042, {wall_h + 0.01:.3f}, at=(0, {fw_y:.3f}, {wall_cz:.3f}))
_eb_rad_sup = box({bay_w + 0.04:.3f}, 0.048, {wall_h - 0.02:.3f}, at=(0, {ey1:.3f}, {wall_cz - 0.01:.3f}))
  | cut(box({min(0.56, bay_w - 0.38):.3f}, 0.10, {wall_h - 0.10:.3f}, at=(0, {ey1:.3f}, {wall_cz - 0.01:.3f})))
_eb_apron_l = box(0.036, {e_len:.3f}, {wall_h:.3f}, at=({-bay_w * 0.5 + 0.01:.3f}, {ec_y:.3f}, {wall_cz:.3f}))
_eb_apron_r = _eb_apron_l | mirror(x)
_eb_wh_l = cyl({wh_r:.3f}, 0.24, segs=24, axis=x, at=({-wh_x:.3f}, {f_axle:.3f}, {wz:.3f}))
  | cut(box(0.30, {wh_r * 2.4:.3f}, 0.40, at=({-wh_x:.3f}, {f_axle:.3f}, {bay_floor_z - 0.21:.3f})))
_eb_wh_r = _eb_wh_l | mirror(x)
_eb_tower_l = cyl(0.072, 0.12, segs=18, at=({-wh_x + 0.10:.3f}, {f_axle:.3f}, {bay_floor_z + wall_h * 0.72:.3f}))
_eb_tower_r = _eb_tower_l | mirror(x)

engine_bay = _eb_floor
  | add(_eb_firewall)
  | add(_eb_rad_sup)
  | add(_eb_apron_l)
  | add(_eb_apron_r)
  | add(_eb_wh_l)
  | add(_eb_wh_r)
  | add(_eb_tower_l)
  | add(_eb_tower_r)
  | smooth(28)
  | mat("engine_bay", color=(0.14, 0.15, 0.16), metallic=0.22, roughness=0.64)

# Radiator core + upper/lower tanks + cap + hoses + 12V battery + brake booster + washer bottle
_rad_core = box({min(0.54, bay_w - 0.42):.3f}, 0.052, {min(0.28, wall_h - 0.08):.3f}, at=(0, {rad_y:.3f}, {bay_floor_z + 0.18:.3f}))
  | add(box({min(0.56, bay_w - 0.40):.3f}, 0.068, 0.048, at=(0, {rad_y:.3f}, {bay_floor_z + 0.18 + min(0.14, wall_h * 0.34):.3f})) | bevel(sharp, 0.008, segs=1))
  | add(cyl(0.026, 0.026, segs=14, at=(0.14, {rad_y:.3f}, {bay_floor_z + 0.18 + min(0.175, wall_h * 0.40):.3f})))
_hose_u = tube([(0.16, {rad_y - 0.02:.3f}, {bay_floor_z + 0.29:.3f}), (0.14, {rad_y - 0.18:.3f}, {bay_floor_z + 0.30:.3f}), (0.04, {ec_y + 0.12:.3f}, {bay_floor_z + 0.27:.3f})], r=0.020, segs=10)
_hose_l = tube([(-0.18, {rad_y - 0.02:.3f}, {bay_floor_z + 0.10:.3f}), (-0.16, {rad_y - 0.18:.3f}, {bay_floor_z + 0.12:.3f}), (-0.06, {ec_y + 0.12:.3f}, {bay_floor_z + 0.14:.3f})], r=0.018, segs=10)
_bat = box(0.22, 0.16, 0.18, at=({bat_x:.3f}, {bat_y:.3f}, {bay_floor_z + 0.105:.3f})) | bevel(sharp, 0.008, segs=1)
  | add(cyl(0.014, 0.032, segs=10, at=({bat_x - 0.065:.3f}, {bat_y - 0.04:.3f}, {bay_floor_z + 0.205:.3f})))
  | add(cyl(0.014, 0.032, segs=10, at=({bat_x + 0.065:.3f}, {bat_y - 0.04:.3f}, {bay_floor_z + 0.205:.3f})))
_booster = cyl(0.105, 0.075, segs=20, axis=y, at=({boost_x:.3f}, {boost_y:.3f}, {bay_floor_z + 0.25:.3f}))
  | add(cyl(0.026, 0.11, segs=14, axis=y, at=({boost_x:.3f}, {boost_y + 0.085:.3f}, {bay_floor_z + 0.25:.3f})))
  | add(cyl(0.028, 0.048, segs=12, at=({boost_x:.3f}, {boost_y + 0.08:.3f}, {bay_floor_z + 0.295:.3f})))
_washer = box(0.11, 0.14, 0.15, at=({washer_x:.3f}, {washer_y:.3f}, {bay_floor_z + 0.10:.3f})) | bevel(sharp, 0.016, segs=2)
  | add(cyl(0.020, 0.022, segs=12, at=({washer_x:.3f}, {washer_y:.3f}, {bay_floor_z + 0.18:.3f})))
_coil = cyl(0.026, 0.10, segs=12, at=({-boost_x * 0.85:.3f}, {fw_y + 0.12:.3f}, {bay_floor_z + 0.24:.3f}))

engine_bay_details = _rad_core
  | add(_hose_u)
  | add(_hose_l)
  | add(_bat)
  | add(_booster)
  | add(_washer)
  | add(_coil)
  | smooth(26)
  | mat("engine_details", color=(0.24, 0.26, 0.29), metallic=0.45, roughness=0.46)

# Lined Rear Trunk Bay
_tb_floor = box({bay_w:.3f}, {t_len:.3f}, 0.032, at=(0, {tc_y:.3f}, {bay_floor_z:.3f}))
_tb_front = box({bay_w + 0.04:.3f}, 0.038, {t_h:.3f}, at=(0, {ty1:.3f}, {t_cz:.3f}))
_tb_rear = box({bay_w + 0.04:.3f}, 0.036, {max(0.14, t_h - 0.06):.3f}, at=(0, {ty0:.3f}, {t_cz - 0.03:.3f}))
_tb_side_l = box(0.032, {t_len:.3f}, {t_h:.3f}, at=({-bay_w * 0.5 + 0.01:.3f}, {tc_y:.3f}, {t_cz:.3f}))
_tb_side_r = _tb_side_l | mirror(x)
_tb_wh_l = cyl({wh_r * 0.94:.3f}, 0.20, segs=22, axis=x, at=({-bay_w * 0.44:.3f}, {r_axle:.3f}, {wz:.3f}))
  | cut(box(0.28, {wh_r * 2.2:.3f}, 0.36, at=({-bay_w * 0.44:.3f}, {r_axle:.3f}, {bay_floor_z - 0.19:.3f})))
_tb_wh_r = _tb_wh_l | mirror(x)

trunk_bay = _tb_floor
  | add(_tb_front)
  | add(_tb_rear)
  | add(_tb_side_l)
  | add(_tb_side_r)
  | add(_tb_wh_l)
  | add(_tb_wh_r)
  | smooth(24)
  | mat("trunk_liner", color=(0.18, 0.17, 0.16), metallic=0.0, roughness=0.88)

_sp_prof = [
    ({sp_rim:.3f}, {-sp_tw:.3f}),
    ({sp_r:.3f}, {-sp_tw * 0.65:.3f}),
    ({sp_r:.3f}, {sp_tw * 0.65:.3f}),
    ({sp_rim:.3f}, {sp_tw:.3f}),
    ({sp_rim * 0.28:.3f}, {sp_tw * 0.35:.3f}),
    (0.0, {sp_tw * 0.35:.3f}),
    (0.0, {-sp_tw * 0.35:.3f}),
    ({sp_rim * 0.28:.3f}, {-sp_tw * 0.35:.3f}),
    ({sp_rim:.3f}, {-sp_tw:.3f}),
]
spare_wheel = revolve(_sp_prof, segs=24)
  | rot{spare_rot}
  | move({spare_x:.3f}, {spare_y:.3f}, {spare_z:.3f})
  | smooth(30)
  | mat("rubber_spare", color=(0.12, 0.12, 0.13), metallic=0.08, roughness=0.74)
"""
    else:
        # ---- REAR-ENGINE LAYOUT (Skoda 100, ZAZ-968, Polski Fiat 126p) ----
        # FRONT FRUNK (trunk_bay) + STOWED SPARE WHEEL
        re_bay_w = 0.88 if cid == "PolskiFiat126p" else min(1.04, spec["W"] - 0.44)
        fy0 = hood_y0 + 0.04
        fy1 = front_y - 0.12
        fc_y = 0.5 * (fy0 + fy1)
        f_len = max(0.32, fy1 - fy0)
        f_top_z = min(hood_z - 0.13, 0.34)
        f_h = max(0.18, f_top_z - bay_floor_z)
        f_cz = bay_floor_z + 0.5 * f_h
        wh_r = tire_r + 0.028

        # Spare wheel sits angled/flat in front frunk!
        spare_x = 0.0
        spare_y = fc_y + f_len * 0.08
        spare_z = bay_floor_z + sp_tw + 0.02
        spare_rot = "(14, 0, 0)" if cid == "PolskiFiat126p" else "(8, 0, 0)"

        # REAR ENGINE BAY (engine_bay) + car-specific rear engine shroud & cooling ducts
        ry0 = rear_y + 0.10
        ry1 = trunk_y1 - 0.04
        rc_y = 0.5 * (ry0 + ry1)
        r_len = max(0.24, ry1 - ry0)
        r_top_z = min(trunk_z - 0.12, 0.33)
        r_h = max(0.18, r_top_z - bay_floor_z)
        r_cz = bay_floor_z + 0.5 * r_h

        if cid == "Skoda100":
            # Skoda 100: side-mounted radiator/fan shroud, oval air cleaner, 12V battery, coolant bottle
            details = f"""_sk_rad = box(0.10, 0.34, 0.22, at=({-re_bay_w * 0.32:.3f}, {rc_y:.3f}, {bay_floor_z + 0.15:.3f}))
_sk_shroud = cyl(0.12, 0.09, segs=18, axis=x, at=({-re_bay_w * 0.24:.3f}, {rc_y:.3f}, {bay_floor_z + 0.15:.3f}))
_sk_air = cyl(0.095, 0.065, segs=18, at=(0.08, {rc_y + 0.02:.3f}, {bay_floor_z + 0.25:.3f}))
_sk_bat = box(0.20, 0.15, 0.16, at=({re_bay_w * 0.32:.3f}, {rc_y + 0.04:.3f}, {bay_floor_z + 0.10:.3f})) | bevel(sharp, 0.008, segs=1)
_sk_tank = cyl(0.052, 0.12, segs=14, at=({-re_bay_w * 0.22:.3f}, {ry1 - 0.09:.3f}, {bay_floor_z + 0.22:.3f}))
_sk_muff = cyl(0.055, 0.38, segs=14, axis=x, at=(0.05, {ry0 + 0.08:.3f}, {bay_floor_z + 0.08:.3f}))
engine_bay_details = _sk_rad | add(_sk_shroud) | add(_sk_air) | add(_sk_bat) | add(_sk_tank) | add(_sk_muff)"""
        elif cid == "ZAZ968":
            # ZAZ-968: Air-cooled V4 cooling tin shroud + twin intake ear ducts + rear silencer + battery
            details = f"""_zaz_shroud = box(0.42, 0.32, 0.20, at=(0, {rc_y:.3f}, {bay_floor_z + 0.16:.3f})) | bevel(sharp, 0.022, segs=2)
_zaz_fan = cyl(0.11, 0.08, segs=18, axis=y, at=(0, {rc_y + 0.16:.3f}, {bay_floor_z + 0.17:.3f}))
_zaz_duct_l = tube([({-re_bay_w * 0.44:.3f}, {ry1 - 0.04:.3f}, {bay_floor_z + 0.20:.3f}), ({-re_bay_w * 0.26:.3f}, {rc_y:.3f}, {bay_floor_z + 0.22:.3f})], r=0.048, segs=12)
_zaz_duct_r = _zaz_duct_l | mirror(x)
_zaz_bat = box(0.20, 0.15, 0.16, at=({re_bay_w * 0.32:.3f}, {rc_y - 0.04:.3f}, {bay_floor_z + 0.10:.3f})) | bevel(sharp, 0.008, segs=1)
_zaz_muff = cyl(0.052, 0.36, segs=14, axis=x, at=(0, {ry0 + 0.08:.3f}, {bay_floor_z + 0.08:.3f}))
engine_bay_details = _zaz_shroud | add(_zaz_fan) | add(_zaz_duct_l) | add(_zaz_duct_r) | add(_zaz_bat) | add(_zaz_muff)"""
        else:
            # Polski Fiat 126p: compact air-cooled vertical twin duct shroud + blower + exhaust + battery
            details = f"""_f126_shroud = box(0.32, 0.18, 0.20, at=(0, {rc_y:.3f}, {bay_floor_z + 0.14:.3f})) | bevel(sharp, 0.018, segs=2)
_f126_blower = cyl(0.088, 0.075, segs=16, axis=y, at=(0.14, {rc_y:.3f}, {bay_floor_z + 0.15:.3f}))
_f126_air = cyl(0.068, 0.048, segs=14, at=(-0.10, {rc_y:.3f}, {bay_floor_z + 0.24:.3f}))
_f126_bat = box(0.16, 0.12, 0.13, at=({re_bay_w * 0.32:.3f}, {rc_y:.3f}, {bay_floor_z + 0.09:.3f})) | bevel(sharp, 0.006, segs=1)
_f126_muff = cyl(0.042, 0.28, segs=12, axis=x, at=(-0.02, {ry0 + 0.05:.3f}, {bay_floor_z + 0.07:.3f}))
engine_bay_details = _f126_shroud | add(_f126_blower) | add(_f126_air) | add(_f126_bat) | add(_f126_muff)"""

        return f"""
# ---- 15. Rear Engine Bay, Air/Water Cooling Details, Front Frunk & Spare Wheel ----
_eb_floor = box({re_bay_w:.3f}, {r_len:.3f}, 0.030, at=(0, {rc_y:.3f}, {bay_floor_z:.3f}))
_eb_front = box({re_bay_w + 0.04:.3f}, 0.036, {r_h + 0.02:.3f}, at=(0, {ry1:.3f}, {r_cz:.3f}))
_eb_rear = box({re_bay_w + 0.04:.3f}, 0.034, {max(0.12, r_h - 0.04):.3f}, at=(0, {ry0:.3f}, {r_cz - 0.02:.3f}))
_eb_side_l = box(0.030, {r_len:.3f}, {r_h:.3f}, at=({-re_bay_w * 0.5 + 0.01:.3f}, {rc_y:.3f}, {r_cz:.3f}))
_eb_side_r = _eb_side_l | mirror(x)
engine_bay = _eb_floor
  | add(_eb_front)
  | add(_eb_rear)
  | add(_eb_side_l)
  | add(_eb_side_r)
  | smooth(24)
  | mat("engine_bay", color=(0.14, 0.15, 0.16), metallic=0.22, roughness=0.64)

{details}
  | smooth(26)
  | mat("engine_details", color=(0.28, 0.30, 0.33), metallic=0.48, roughness=0.44)

# Deep Lined Front Frunk Bay
_tb_floor = box({re_bay_w:.3f}, {f_len:.3f}, 0.030, at=(0, {fc_y:.3f}, {bay_floor_z:.3f}))
_tb_bulk = box({re_bay_w + 0.04:.3f}, 0.038, {f_h + 0.02:.3f}, at=(0, {fy0:.3f}, {f_cz:.3f}))
_tb_nose = box({re_bay_w + 0.04:.3f}, 0.034, {max(0.12, f_h - 0.04):.3f}, at=(0, {fy1:.3f}, {f_cz - 0.02:.3f}))
_tb_side_l = box(0.030, {f_len:.3f}, {f_h:.3f}, at=({-re_bay_w * 0.5 + 0.01:.3f}, {fc_y:.3f}, {f_cz:.3f}))
_tb_side_r = _tb_side_l | mirror(x)
_tb_wh_l = cyl({wh_r * 0.90:.3f}, 0.16, segs=22, axis=x, at=({-re_bay_w * 0.44:.3f}, {f_axle:.3f}, {wz:.3f}))
  | cut(box(0.24, {wh_r * 2.2:.3f}, 0.36, at=({-re_bay_w * 0.44:.3f}, {f_axle:.3f}, {bay_floor_z - 0.19:.3f})))
_tb_wh_r = _tb_wh_l | mirror(x)

trunk_bay = _tb_floor
  | add(_tb_bulk)
  | add(_tb_nose)
  | add(_tb_side_l)
  | add(_tb_side_r)
  | add(_tb_wh_l)
  | add(_tb_wh_r)
  | smooth(24)
  | mat("trunk_liner", color=(0.18, 0.17, 0.16), metallic=0.0, roughness=0.88)

_sp_prof = [
    ({sp_rim:.3f}, {-sp_tw:.3f}),
    ({sp_r:.3f}, {-sp_tw * 0.65:.3f}),
    ({sp_r:.3f}, {sp_tw * 0.65:.3f}),
    ({sp_rim:.3f}, {sp_tw:.3f}),
    ({sp_rim * 0.28:.3f}, {sp_tw * 0.35:.3f}),
    (0.0, {sp_tw * 0.35:.3f}),
    (0.0, {-sp_tw * 0.35:.3f}),
    ({sp_rim * 0.28:.3f}, {-sp_tw * 0.35:.3f}),
    ({sp_rim:.3f}, {-sp_tw:.3f}),
]
spare_wheel = revolve(_sp_prof, segs=24)
  | rot{spare_rot}
  | move({spare_x:.3f}, {spare_y:.3f}, {spare_z:.3f})
  | smooth(30)
  | mat("rubber_spare", color=(0.12, 0.12, 0.13), metallic=0.08, roughness=0.74)
"""


def generate_car_sculta(spec):
    cid = spec["id"]
    hw = spec["W"] * 0.5
    front_y = spec["front_y"]
    rear_y = spec["rear_y"]
    f_axle = spec["front_axle_y"]
    r_axle = spec["rear_axle_y"]
    wz = spec["wheel_z"]
    tire_r = spec["tire_r"]
    arch_r = tire_r + 0.044
    rim_r = spec["rim_r"]
    track_x = spec["track_x"]
    belt_z = spec["belt_z"]
    sill_z = spec["sill_z"]
    roof_z = spec["roof_z"]
    paint = fmt_color(spec["paint"])
    rim_col = fmt_color(spec.get("rim_col", (0.76, 0.78, 0.81)))
    is_2door = spec.get("is_2door", False)
    is_rear_eng = spec.get("is_rear_engine", False)

    # Door extents
    d_y0 = spec["door_y0"]
    d_y1 = spec["door_y1"]
    d_mid = 0.5 * (d_y0 + d_y1)
    d_len = d_y1 - d_y0
    d_win_y0 = d_y0 + 0.052
    d_win_y1 = d_y1 - 0.082
    d_win_top_y1 = spec["door_top_y1"]

    # Bespoke per-car cross_pts, plan_pts, side_pts, gh_stations
    side_pts = spec["side_pts"]
    cross_pts = spec["cross_pts"]
    plan_pts = spec["plan_pts"]
    gh_stations = spec["gh_stations"]  # list of 6 tuples: (z, width, length, cy, r)

    gh_s_lines = []
    for idx, (gz, gw, gl, gcy, gr) in enumerate(gh_stations):
        gh_s_lines.append(f"_gh_s{idx} = rect2d({gw:.4f}, {gl:.4f}, at=(0, {gcy:.4f}), r={gr:.4f}, segs=4)")
    gh_loft_lines = ",\n    ".join(f"({gz:.4f}, _gh_s{idx})" for idx, (gz, *_) in enumerate(gh_stations))

    gh_w0, gh_len, gh_cy = gh_stations[0][1], gh_stations[0][2], gh_stations[0][3]
    gh_w1 = gh_stations[1][1]
    gh_w3 = gh_stations[3][1]
    gh_y0 = gh_cy - gh_len * 0.5
    gh_y1 = gh_cy + gh_len * 0.5

    # Cabin void matches bespoke greenhouse closely!
    v_w0, v_l0, v_cy0 = max(0.95, gh_w0 - 0.14), max(0.90, gh_len - 0.22), gh_cy
    v_w1, v_l1, v_cy1 = max(0.85, gh_w1 - 0.15), max(0.75, gh_stations[1][2] - 0.22), gh_stations[1][3]
    v_w2, v_l2, v_cy2 = max(0.72, gh_w3 - 0.13), max(0.55, gh_stations[3][2] - 0.20), gh_stations[3][3]
    v_w3, v_l3, v_cy3 = max(0.65, gh_w3 - 0.24), max(0.45, gh_stations[3][2] - 0.30), gh_stations[3][3]

    hood_y0 = spec["hood_y0"]
    hood_y1 = front_y - 0.04
    hood_len = hood_y1 - hood_y0
    hood_cy = 0.5 * (hood_y0 + hood_y1)
    hood_z = spec["hood_z"]
    hood_tilt = spec.get("hood_tilt", -3.0)

    trunk_y0 = rear_y + 0.03
    trunk_y1 = spec["trunk_y1"]
    trunk_len = trunk_y1 - trunk_y0
    trunk_cy = 0.5 * (trunk_y0 + trunk_y1)
    trunk_z = spec["trunk_z"]
    trunk_tilt = spec.get("trunk_tilt", 3.5)

    bmp_z = spec.get("bmp_z", 0.055)
    bmp_w = hw + 0.032

    ws_bot_y = spec["ws_bot_y"]
    ws_top_y = spec["ws_top_y"]
    rw_bot_y = spec["rw_bot_y"]
    rw_top_y = spec["rw_top_y"]
    ws_hw = gh_w3 * 0.48

    rwin_y0 = spec["rwin_y0"]
    rwin_y1 = d_y0 - 0.062
    rwin_top_y0 = spec["rwin_top_y0"]
    rwin_top_y1 = d_y0 - 0.062

    body_extra = spec.get("body_extra", "")
    chassis_extra_cuts = spec.get("chassis_extra_cuts", "")
    chassis_extra_adds = spec.get("chassis_extra_adds", "")
    grille_black_code = spec["grille_black_code"]
    chrome_trim_code = spec["chrome_trim_code"]
    rubber_trim_code = spec["rubber_trim_code"]
    front_signals_code = spec["front_signals_code"]
    hl_code = spec["hl_code"]
    tl_code = spec["tl_code"]
    recessed_handles = spec.get("recessed_handles", False)

    rear_handles_code = ""
    if not is_2door:
        rh_y = rwin_y0 + 0.14
        rear_handles_code = f"""
_rh_r = _handle_proto | move({hw + 0.008:.4f}, {rh_y:.4f}, {belt_z - 0.12:.4f})
_rh_l = _rh_r | mirror(x)
"""
        add_rh = "  | add(_rh_r)\n  | add(_rh_l)\n"
    else:
        add_rh = ""

    mirror_y = d_y1 - 0.18
    mirror_z = belt_z + 0.05
    mirror_x = hw + 0.02

    # Engine & trunk bay cuts strictly inside fascia walls!
    if is_rear_eng:
        _re_len = max(0.20, min(trunk_len - 0.12, 2.0 * abs(trunk_cy - (rear_y + 0.10))))
        _fr_len = max(0.28, min(hood_len - 0.18, 2.0 * abs((front_y - 0.12) - hood_cy)))
        eng_bay_cut = f"box({min(1.06, spec['W'] - 0.36):.3f}, {_re_len:.3f}, 0.44, at=(0, {trunk_cy:.3f}, 0.24))"
        trunk_bay_cut = f"box({min(1.06, spec['W'] - 0.36):.3f}, {_fr_len:.3f}, 0.42, at=(0, {hood_cy:.3f}, 0.24))"
    else:
        eng_bay_cut = f"box({min(1.22, spec['W'] - 0.34):.3f}, {max(0.60, hood_len - 0.20):.3f}, 0.52, at=(0, {hood_cy:.3f}, 0.20))"
        trunk_bay_cut = f"box({min(1.20, spec['W'] - 0.36):.3f}, {max(0.48, trunk_len - 0.16):.3f}, 0.44, at=(0, {trunk_cy:.3f}, 0.22))"

    hl_y = spec["hl_y"]
    hl_z = spec["hl_z"]
    hl_x = spec["hl_x"]
    hl_pocket_code = spec["hl_pocket_code"]
    tl_pocket_code = spec["tl_pocket_code"]
    tl_x = spec["tl_x"]
    tl_y = spec["tl_y"]
    tl_z = spec["tl_z"]
    _tw = 0.072 if cid == "PolskiFiat126p" else 0.086
    _cap_r = rim_r * (0.48 if cid == "PolskiFiat126p" else 0.62)

    _gl_bot_x = hw - 0.088
    _gl_top_x = gh_w3 * 0.470
    _gl_dx = _gl_bot_x - _gl_top_x
    _gl_dz = (roof_z - 0.10) - (belt_z + 0.03)
    _tumble_deg = math.degrees(math.atan2(_gl_dx, max(0.1, _gl_dz)))
    _gl_mid_z = 0.5 * ((belt_z + 0.03) + (roof_z - 0.10))
    _gl_pivot_x = 0.5 * (_gl_bot_x + _gl_top_x)

    _void_y0 = max(rear_y + 0.16, gh_y0 + 0.07)
    _void_y1 = min(front_y - 0.14, gh_y1 - 0.07)
    _void_len = max(0.80, _void_y1 - _void_y0)
    _void_cy = 0.5 * (_void_y0 + _void_y1)

    _rear_bench_y = max(rear_y + 0.54, rwin_y0 + 0.22)
    _rear_back_y = max(rear_y + 0.34, rwin_y0 + 0.05)

    # Door chrome handles (NO duplicate Sculta wing mirror — SideMirrorSlot_L mounts SideMirror_Wartburg!)
    if recessed_handles:
        door_chrome_code = f"""_handle_proto = box(0.016, 0.085, 0.044) | bevel(sharp, 0.004, segs=1)
door_left_chrome = box(0.006, 0.006, 0.006, at=({-hw + 0.02:.4f}, {d_y0 + 0.12:.4f}, {belt_z - 0.10:.4f}))
  | mat("chrome", color=(0.90, 0.92, 0.94), metallic=0.92, roughness=0.10)
door_right_chrome = box(0.006, 0.006, 0.006, at=({hw - 0.02:.4f}, {d_y0 + 0.12:.4f}, {belt_z - 0.10:.4f}))
  | mat("chrome", color=(0.90, 0.92, 0.94), metallic=0.92, roughness=0.10)"""
        door_black_pull_add = f"""  | add(_handle_proto | move({-hw - 0.002:.4f}, {d_y0 + 0.14:.4f}, {belt_z - 0.11:.4f}))
  | add(_handle_proto | move({hw + 0.002:.4f}, {d_y0 + 0.14:.4f}, {belt_z - 0.11:.4f}))"""
    else:
        door_chrome_code = f"""_handle_proto = box(0.022, 0.120, 0.022) | bevel(sharp, 0.004, segs=1)
  | add(cyl(0.009, 0.018, segs=10, axis=x, at=(0.006, -0.04, 0)))
door_left_chrome = _handle_proto | rot(0, 0, 180) | move({-hw - 0.008:.4f}, {d_y0 + 0.12:.4f}, {belt_z - 0.12:.4f})
  | smooth(30)
  | mat("chrome", color=(0.90, 0.92, 0.94), metallic=0.92, roughness=0.10)
door_right_chrome = _handle_proto | move({hw + 0.008:.4f}, {d_y0 + 0.12:.4f}, {belt_z - 0.12:.4f})
  | smooth(30)
  | mat("chrome", color=(0.90, 0.92, 0.94), metallic=0.92, roughness=0.10)"""
        door_black_pull_add = ""

    # Subtle sculpted wheel-arch eyebrow flare lips (segs=32 matches _arch_f/_arch_r with zero slivers!)
    lip_r_in = arch_r - 0.002
    lip_r_out = arch_r + 0.020
    lip_w = 0.072
    eyebrow_code = f"""
_lip_ring = cyl({lip_r_out:.4f}, {lip_w:.4f}, segs=32, axis=x)
  | cut(cyl({lip_r_in:.4f}, {lip_w + 0.06:.4f}, segs=32, axis=x))
  | cut(box(0.18, {lip_r_out * 2.5:.4f}, {lip_r_out * 1.6:.4f}, at=(0, 0, {-lip_r_out * 0.62:.4f})))
_eyebrow_fl = _lip_ring | move({-hw + 0.016:.4f}, front_axle_y, wheel_center_z)
_eyebrow_fr = _lip_ring | move({hw - 0.016:.4f}, front_axle_y, wheel_center_z)
_eyebrow_rl = _lip_ring | move({-hw + 0.016:.4f}, rear_axle_y, wheel_center_z)
_eyebrow_rr = _lip_ring | move({hw - 0.016:.4f}, rear_axle_y, wheel_center_z)
"""

    bays_code = build_bays_code(
        spec, hw, front_y, rear_y, f_axle, r_axle, wz, tire_r, rim_r,
        hood_y0, hood_y1, hood_cy, hood_len, hood_z,
        trunk_y0, trunk_y1, trunk_cy, trunk_len, trunk_z,
        sill_z, belt_z, is_rear_eng, cid
    )

    # Extra optional crease height
    crease_z = spec.get("crease_z", belt_z - 0.11)
    crease_code = f"  | cut(_side_crease, at=[({-hw - 0.004:.4f}, 0, {crease_z:.4f}), ({hw + 0.004:.4f}, 0, {crease_z:.4f})])"
    if cid == "ZAZ968":
        # ZAZ has a protruding 360-degree bathtub waist ridge instead of a recessed groove
        crease_code = ""
    elif cid == "PolskiFiat126p":
        crease_code = f"  | cut(box(0.036, {front_y - rear_y - 0.44:.4f}, 0.024), at=[({-hw - 0.002:.4f}, -0.04, {sill_z + 0.34:.4f}), ({hw + 0.002:.4f}, -0.04, {sill_z + 0.34:.4f})])"

    code = f"""# {spec['title']} — Photo-Exact Bespoke Multi-Part Sculta Assembly
# +X = Right, +Y = Forward, +Z = Up (meters), wheel hub rest Z = {wz:.3f}
units("m")

front_axle_y = {f_axle:.4f}
rear_axle_y = {r_axle:.4f}
wheel_center_z = {wz:.4f}
arch_r = {arch_r:.4f}

# ---- 1. Bespoke Compound-Curved Lower Body ----
_lower_side_pts = [
    {fmt_pts(side_pts)},
]
_lower_side = extrude2d(_lower_side_pts | fillet2d(0.020, segs=3), {-hw - 0.14:.4f}, {hw + 0.14:.4f}, plane="yz")

_lower_cross_pts = [
    {fmt_pts(cross_pts)},
]
_lower_cross = extrude2d(_lower_cross_pts | fillet2d(0.026, segs=3), {rear_y - 0.20:.4f}, {front_y + 0.20:.4f}, plane="xz")

_lower_plan_pts = [
    {fmt_pts(plan_pts)},
]
_lower_plan = extrude2d(_lower_plan_pts | fillet2d(0.072, segs=4), {sill_z - 0.14:.4f}, {belt_z + 0.24:.4f}, plane="xy")

_lower_body = _lower_side | intersect(_lower_cross) | intersect(_lower_plan)

# ---- 2. Bespoke 6-Station Lofted Tumblehome Greenhouse ----
{chr(10).join(gh_s_lines)}

_greenhouse = loft([
    {gh_loft_lines},
])

_master_body = _lower_body | add(_greenhouse)
{body_extra}

# ---- 3. Interior Void, Wheel Arches, Eyebrow Lips & Cutouts ----
_cabin_void_lo = box({spec['W'] - 0.24:.4f}, {_void_len:.4f}, {belt_z - sill_z + 0.06:.4f}, at=(0, {_void_cy:.4f}, {0.5 * (sill_z + belt_z) + 0.06:.4f}))
_cabin_void_hi = loft([
    ({gh_stations[0][0] + 0.02:.4f}, rect2d({v_w0:.4f}, {v_l0:.4f}, at=(0, {v_cy0:.4f}), r=0.065, segs=4)),
    ({gh_stations[1][0] + 0.02:.4f}, rect2d({v_w1:.4f}, {v_l1:.4f}, at=(0, {v_cy1:.4f}), r=0.060, segs=4)),
    ({gh_stations[3][0] - 0.03:.4f}, rect2d({v_w2:.4f}, {v_l2:.4f}, at=(0, {v_cy2:.4f}), r=0.050, segs=4)),
    ({gh_stations[3][0] + 0.01:.4f}, rect2d({v_w3:.4f}, {v_l3:.4f}, at=(0, {v_cy3:.4f}), r=0.042, segs=4)),
])

_ws_cut = extrude2d([
    ({ws_top_y - 0.14:.4f}, {belt_z + 0.045:.4f}),
    ({ws_bot_y + 0.14:.4f}, {belt_z + 0.015:.4f}),
    ({ws_top_y + 0.05:.4f}, {roof_z - 0.085:.4f}),
    ({ws_top_y - 0.18:.4f}, {roof_z - 0.085:.4f}),
], {-ws_hw:.4f}, {ws_hw:.4f}, plane="yz")

_rw_cut = extrude2d([
    ({rw_bot_y - 0.14:.4f}, {belt_z + 0.015:.4f}),
    ({rw_top_y + 0.14:.4f}, {belt_z + 0.045:.4f}),
    ({rw_top_y + 0.18:.4f}, {roof_z - 0.085:.4f}),
    ({rw_top_y - 0.05:.4f}, {roof_z - 0.085:.4f}),
], {-ws_hw + 0.02:.4f}, {ws_hw - 0.02:.4f}, plane="yz")

_door_portal_lo = box({spec['W'] + 0.28:.4f}, {d_len:.4f}, {belt_z - sill_z + 0.04:.4f}, at=(0, {d_mid:.4f}, {0.5 * (sill_z + belt_z) + 0.06:.4f}))
_door_portal_hi = extrude2d([
    ({d_y0:.4f}, {belt_z - 0.02:.4f}),
    ({d_y1:.4f}, {belt_z - 0.02:.4f}),
    ({d_win_top_y1 + 0.03:.4f}, {roof_z - 0.095:.4f}),
    ({d_y0:.4f}, {roof_z - 0.095:.4f}),
], {-hw - 0.14:.4f}, {hw + 0.14:.4f}, plane="yz")

_rear_side_win_cut = extrude2d([
    ({rwin_y0:.4f}, {belt_z + 0.035:.4f}),
    ({rwin_y1:.4f}, {belt_z + 0.035:.4f}),
    ({rwin_top_y1:.4f}, {roof_z - 0.10:.4f}),
    ({rwin_top_y0:.4f}, {roof_z - 0.10:.4f}),
], {-hw - 0.14:.4f}, {hw + 0.14:.4f}, plane="yz")

_hood_slab = box({spec['W'] + 0.12:.4f}, {hood_len:.4f}, 0.20, at=(0, {hood_cy:.4f}, {hood_z:.4f}))
_trunk_slab = box({spec['W'] + 0.12:.4f}, {trunk_len:.4f}, 0.20, at=(0, {trunk_cy:.4f}, {trunk_z:.4f}))
_engine_bay_cut = {eng_bay_cut}
_trunk_bay_cut = {trunk_bay_cut}

_arch_f = cyl(arch_r, {spec['W'] + 0.44:.4f}, segs=32, axis=x, at=(0, front_axle_y, wheel_center_z))
_arch_r = cyl(arch_r, {spec['W'] + 0.44:.4f}, segs=32, axis=x, at=(0, rear_axle_y, wheel_center_z))
{eyebrow_code}
_side_crease = box(0.024, {front_y - rear_y - 0.30:.4f}, 0.011)
_drip_l = tube([
    ({-gh_w3 * 0.5 - 0.006:.4f}, {ws_top_y - 0.04:.4f}, {roof_z - 0.082:.4f}),
    ({-gh_w3 * 0.5 - 0.004:.4f}, {gh_cy:.4f}, {roof_z - 0.068:.4f}),
    ({-gh_w3 * 0.5 - 0.006:.4f}, {rw_top_y + 0.04:.4f}, {roof_z - 0.082:.4f}),
], r=0.0075, segs=8)
_drip_r = _drip_l | mirror(x)

{hl_pocket_code}
{tl_pocket_code}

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
  | cut(_trunk_slab)
  | cut(_engine_bay_cut)
  | cut(_trunk_bay_cut)
  | cut(_hl_pockets)
  | cut(_tl_pockets)
{crease_code}
{chassis_extra_cuts}
  | add(_eyebrow_fl)
  | add(_eyebrow_fr)
  | add(_eyebrow_rl)
  | add(_eyebrow_rr)
  | add(_drip_l)
  | add(_drip_r)
{chassis_extra_adds}
  | smooth(36)
  | mat("body_paint", color={paint}, metallic=0.08, roughness=0.22)

# ---- 4. Solid Hinged Hood & Trunk Lid ----
hood = _master_body
  | intersect(box({spec['W'] + 0.08:.4f}, {hood_len:.4f}, 0.20, at=(0, {hood_cy:.4f}, {hood_z - 0.01:.4f})))
  | cut(box({spec['W'] - 0.20:.4f}, {max(0.32, hood_len - 0.14):.4f}, 0.16) | rot({hood_tilt:.2f}, 0, 0) | move(0, {hood_cy:.4f}, {hood_z - 0.12:.4f}))
  | smooth(36)
  | mat("body_paint", color={paint}, metallic=0.08, roughness=0.22)

trunk_lid = _master_body
  | intersect(box({spec['W'] + 0.08:.4f}, {trunk_len:.4f}, 0.20, at=(0, {trunk_cy:.4f}, {trunk_z - 0.01:.4f})))
  | cut(box({spec['W'] - 0.20:.4f}, {max(0.24, trunk_len - 0.12):.4f}, 0.16) | rot({trunk_tilt:.2f}, 0, 0) | move(0, {trunk_cy:.4f}, {trunk_z - 0.12:.4f}))
  | smooth(36)
  | mat("body_paint", color={paint}, metallic=0.08, roughness=0.22)

# ---- 5. Hinged Front Doors ----
_d_win_cut_l = extrude2d([
    ({d_win_y0:.4f}, {belt_z + 0.035:.4f}),
    ({d_win_y1:.4f}, {belt_z + 0.035:.4f}),
    ({d_win_top_y1 - 0.025:.4f}, {roof_z - 0.125:.4f}),
    ({d_win_y0:.4f}, {roof_z - 0.125:.4f}),
], {-hw - 0.16:.4f}, {-hw + 0.34:.4f}, plane="yz")

_d_reg_l = box(0.48, {d_len - 0.01:.4f}, {roof_z - sill_z:.4f}, at=({-hw + 0.12:.4f}, {d_mid:.4f}, {0.5 * (sill_z + roof_z):.4f}))
  | intersect(extrude2d([
      ({d_y0 + 0.004:.4f}, {sill_z + 0.06:.4f}),
      ({d_y1 - 0.004:.4f}, {sill_z + 0.06:.4f}),
      ({d_y1 - 0.004:.4f}, {belt_z + 0.01:.4f}),
      ({d_win_top_y1 + 0.028:.4f}, {roof_z - 0.098:.4f}),
      ({d_y0 + 0.004:.4f}, {roof_z - 0.098:.4f}),
  ], {-hw - 0.16:.4f}, {-hw + 0.34:.4f}, plane="yz"))

door_left = _master_body
  | intersect(_d_reg_l)
  | cut(_cabin_void_lo)
  | cut(_cabin_void_hi)
  | cut(_d_win_cut_l)
  | smooth(36)
  | mat("body_paint", color={paint}, metallic=0.08, roughness=0.22)

_d_win_cut_r = extrude2d([
    ({d_win_y0:.4f}, {belt_z + 0.035:.4f}),
    ({d_win_y1:.4f}, {belt_z + 0.035:.4f}),
    ({d_win_top_y1 - 0.025:.4f}, {roof_z - 0.125:.4f}),
    ({d_win_y0:.4f}, {roof_z - 0.125:.4f}),
], {hw - 0.34:.4f}, {hw + 0.16:.4f}, plane="yz")

_d_reg_r = box(0.48, {d_len - 0.01:.4f}, {roof_z - sill_z:.4f}, at=({hw - 0.12:.4f}, {d_mid:.4f}, {0.5 * (sill_z + roof_z):.4f}))
  | intersect(extrude2d([
      ({d_y0 + 0.004:.4f}, {sill_z + 0.06:.4f}),
      ({d_y1 - 0.004:.4f}, {sill_z + 0.06:.4f}),
      ({d_y1 - 0.004:.4f}, {belt_z + 0.01:.4f}),
      ({d_win_top_y1 + 0.028:.4f}, {roof_z - 0.098:.4f}),
      ({d_y0 + 0.004:.4f}, {roof_z - 0.098:.4f}),
  ], {hw - 0.34:.4f}, {hw + 0.16:.4f}, plane="yz"))

door_right = _master_body
  | intersect(_d_reg_r)
  | cut(_cabin_void_lo)
  | cut(_cabin_void_hi)
  | cut(_d_win_cut_r)
  | smooth(36)
  | mat("body_paint", color={paint}, metallic=0.08, roughness=0.22)

door_left_glass = extrude2d([
    ({d_win_y0:.4f}, {belt_z + 0.035:.4f}),
    ({d_win_y1:.4f}, {belt_z + 0.035:.4f}),
    ({d_win_top_y1 - 0.025:.4f}, {roof_z - 0.125:.4f}),
    ({d_win_y0:.4f}, {roof_z - 0.125:.4f}),
], -0.006, 0.006, plane="yz")
  | move(0, 0, {-_gl_mid_z:.4f})
  | rot(0, {_tumble_deg:.2f}, 0)
  | move({-_gl_pivot_x:.4f}, 0, {_gl_mid_z:.4f})
  | smooth(24)
  | mat("glass", color=(0.64, 0.80, 0.88), metallic=0.0, roughness=0.06, alpha=0.38, transmission=0.68)

door_right_glass = extrude2d([
    ({d_win_y0:.4f}, {belt_z + 0.035:.4f}),
    ({d_win_y1:.4f}, {belt_z + 0.035:.4f}),
    ({d_win_top_y1 - 0.025:.4f}, {roof_z - 0.125:.4f}),
    ({d_win_y0:.4f}, {roof_z - 0.125:.4f}),
], -0.006, 0.006, plane="yz")
  | move(0, 0, {-_gl_mid_z:.4f})
  | rot(0, {-_tumble_deg:.2f}, 0)
  | move({_gl_pivot_x:.4f}, 0, {_gl_mid_z:.4f})
  | smooth(24)
  | mat("glass", color=(0.64, 0.80, 0.88), metallic=0.0, roughness=0.06, alpha=0.38, transmission=0.68)

{door_chrome_code}
{rear_handles_code}

# ---- 6. Grille Black Cavity ----
{grille_black_code}

# ---- 7. Chrome Trim ----
_sill_strip = box(0.016, {f_axle - r_axle - 0.62:.4f}, 0.018)
_sill_l = _sill_strip | move({-hw + 0.068:.4f}, {0.5 * (f_axle + r_axle):.4f}, {sill_z + 0.016:.4f})
_sill_r = _sill_strip | move({hw - 0.068:.4f}, {0.5 * (f_axle + r_axle):.4f}, {sill_z + 0.016:.4f})
_wiper = box({min(0.36, spec['W'] * 0.22):.4f}, 0.012, 0.012) | rot(0, 0, -6) | rot(26, 0, 0)
_wipers = (_wiper | move(-0.18, {ws_bot_y + 0.02:.4f}, {belt_z + 0.072:.4f})) | add(_wiper | move(0.16, {ws_bot_y + 0.02:.4f}, {belt_z + 0.072:.4f}))
_exhaust = cyl(0.020, 0.22, segs=14, axis=y, at=({-hw * 0.50:.4f}, {rear_y - 0.03:.4f}, {sill_z + 0.03:.4f}))
  | cut(cyl(0.015, 0.24, segs=14, axis=y, at=({-hw * 0.50:.4f}, {rear_y - 0.04:.4f}, {sill_z + 0.03:.4f})))
{chrome_trim_code}
chrome_trim = _chrome_base
  | add(_sill_l)
  | add(_sill_r)
  | add(_wipers)
  | add(_exhaust)
{add_rh}  | smooth(32)
  | mat("chrome", color=(0.90, 0.92, 0.94), metallic=0.92, roughness=0.10)

# ---- 8. Flush Recessed Headlights & Taillights ----
{hl_code}
{tl_code}

# ---- 9. Front Amber Turn Signals ----
{front_signals_code}

# ---- 10. Chrome Bumpers (Front & Rear) ----
_bmp_plan = [
    ({-bmp_w:.4f}, -0.20),
    ({-bmp_w:.4f}, -0.02),
    ({-bmp_w + 0.05:.4f}, 0.044),
    ({bmp_w - 0.05:.4f}, 0.044),
    ({bmp_w:.4f}, -0.02),
    ({bmp_w:.4f}, -0.20),
    ({bmp_w - 0.042:.4f}, -0.20),
    ({bmp_w - 0.042:.4f}, -0.04),
    ({bmp_w - 0.082:.4f}, 0.0),
    ({-bmp_w + 0.082:.4f}, 0.0),
    ({-bmp_w + 0.042:.4f}, -0.04),
    ({-bmp_w + 0.042:.4f}, -0.20),
]
_bmp_proto = extrude2d(_bmp_plan | fillet2d(0.016, segs=3), -0.040, 0.040, plane="xy")
  | bevel(top_rim, 0.010, segs=1)
  | bevel(bottom_rim, 0.010, segs=1)
  | smooth(34)
  | mat("chrome", color=(0.90, 0.92, 0.94), metallic=0.92, roughness=0.10)

bumper_front = _bmp_proto | move(0, {front_y + 0.045:.4f}, {bmp_z:.4f})
bumper_rear = _bmp_proto | rot(0, 0, 180) | move(0, {rear_y - 0.045:.4f}, {bmp_z:.4f})

# ---- 11. Rubber Trim ----
_mudflap = box(0.16, 0.012, 0.17) | rot(8, 0, 0)
_plate_f = box(0.42, 0.016, 0.098, at=(0, {front_y + 0.094:.4f}, {bmp_z:.4f}))
_plate_r = box(0.42, 0.016, 0.098, at=(0, {rear_y - 0.012:.4f}, {bmp_z + 0.19:.4f}))
{rubber_trim_code}
rubber_trim = _rubber_base
  | add(_mudflap | move({-track_x:.4f}, {r_axle - tire_r - 0.05:.4f}, {sill_z + 0.01:.4f}))
  | add(_mudflap | move({track_x:.4f}, {r_axle - tire_r - 0.05:.4f}, {sill_z + 0.01:.4f}))
  | add(_plate_f)
  | add(_plate_r)
{door_black_pull_add}
  | smooth(28)
  | mat("rubber_black", color=(0.09, 0.09, 0.10), metallic=0.0, roughness=0.78)

# ---- 12. Fixed Glass Panes ----
_ws_glass = extrude2d([
    ({ws_bot_y + 0.04:.4f}, {belt_z + 0.025:.4f}),
    ({ws_top_y + 0.04:.4f}, {roof_z - 0.09:.4f}),
    ({ws_top_y + 0.02:.4f}, {roof_z - 0.09:.4f}),
    ({ws_bot_y + 0.02:.4f}, {belt_z + 0.025:.4f}),
], {-ws_hw + 0.005:.4f}, {ws_hw - 0.005:.4f}, plane="yz")
_rw_glass = extrude2d([
    ({rw_bot_y - 0.04:.4f}, {belt_z + 0.025:.4f}),
    ({rw_top_y - 0.04:.4f}, {roof_z - 0.09:.4f}),
    ({rw_top_y - 0.02:.4f}, {roof_z - 0.09:.4f}),
    ({rw_bot_y - 0.02:.4f}, {belt_z + 0.025:.4f}),
], {-ws_hw + 0.025:.4f}, {ws_hw - 0.025:.4f}, plane="yz")
_rsw_l = extrude2d([
    ({rwin_y0:.4f}, {belt_z + 0.03:.4f}),
    ({rwin_y1:.4f}, {belt_z + 0.03:.4f}),
    ({rwin_top_y1:.4f}, {roof_z - 0.10:.4f}),
    ({rwin_top_y0:.4f}, {roof_z - 0.10:.4f}),
], -0.006, 0.006, plane="yz")
  | move(0, 0, {-_gl_mid_z:.4f})
  | rot(0, {_tumble_deg:.2f}, 0)
  | move({-_gl_pivot_x:.4f}, 0, {_gl_mid_z:.4f})
_rsw_r = _rsw_l | mirror(x)

glass = _ws_glass
  | add(_rw_glass)
  | add(_rsw_l)
  | add(_rsw_r)
  | smooth(24)
  | mat("glass", color=(0.64, 0.80, 0.88), metallic=0.0, roughness=0.06, alpha=0.38, transmission=0.68)

# ---- 13. Placeholder Dash/Seats (for Sculta preview; replaced in Unity by bespoke Blender 5.3 FBX!) ----
dashboard = box({spec['W'] - 0.30:.4f}, 0.22, 0.15, at=(0, {ws_bot_y - 0.14:.4f}, {belt_z - 0.01:.4f}))
  | bevel(sharp, 0.015, segs=1)
  | smooth(24)
  | mat("dash_black", color=(0.12, 0.12, 0.13), metallic=0.04, roughness=0.68)

_seat_single = box(0.42, 0.42, 0.10, at=(0, 0, 0.06)) | bevel(sharp, 0.016, segs=2)
  | add(box(0.40, 0.09, 0.46) | bevel(sharp, 0.016, segs=2) | rot(14, 0, 0) | move(0, -0.19, 0.28))
_bench_rear = box({spec['W'] - 0.42:.4f}, 0.34, 0.11, at=(0, {_rear_bench_y:.4f}, {sill_z + 0.18:.4f})) | bevel(sharp, 0.018, segs=2)
  | add(box({spec['W'] - 0.42:.4f}, 0.09, 0.42, at=(0, {_rear_back_y:.4f}, {sill_z + 0.38:.4f})) | bevel(sharp, 0.018, segs=2))

seats = (_seat_single | move({-spec['W'] * 0.21:.4f}, {d_mid - 0.10:.4f}, {sill_z + 0.11:.4f}))
  | add(_seat_single | move({spec['W'] * 0.21:.4f}, {d_mid - 0.10:.4f}, {sill_z + 0.11:.4f}))
  | add(_bench_rear)
  | smooth(28)
  | mat("seat_vinyl", color=(0.48, 0.40, 0.32), metallic=0.02, roughness=0.66)

# ---- 14. Revolved Tire, Vented Steel Rim & Domed Hubcap ----
_tire_prof = [
    ({rim_r + 0.002:.4f}, {-_tw + 0.012:.4f}),
    ({0.5 * (rim_r + tire_r):.4f}, {-_tw - 0.004:.4f}),
    ({tire_r - 0.022:.4f}, {-_tw:.4f}),
    ({tire_r:.4f}, {-0.036:.4f}),
    ({tire_r - 0.004:.4f}, 0.0),
    ({tire_r:.4f}, {0.036:.4f}),
    ({tire_r - 0.022:.4f}, {_tw:.4f}),
    ({0.5 * (rim_r + tire_r):.4f}, {_tw + 0.004:.4f}),
    ({rim_r + 0.002:.4f}, {_tw - 0.012:.4f}),
    ({rim_r - 0.002:.4f}, 0.0),
    ({rim_r + 0.002:.4f}, {-_tw + 0.012:.4f}),
]
tire_proto = revolve(_tire_prof, segs=28) | rot(0, 90, 0) | smooth(36)
  | mat("rubber", color=(0.10, 0.11, 0.12), metallic=0.0, roughness=0.84)

_rim_prof = [
    (0.0, 0.012),
    ({rim_r * 0.62:.4f}, 0.012),
    ({rim_r * 0.72:.4f}, 0.044),
    ({rim_r * 0.92:.4f}, 0.052),
    ({rim_r:.4f}, 0.066),
    ({rim_r:.4f}, -0.062),
    ({rim_r * 0.85:.4f}, -0.046),
    ({rim_r * 0.62:.4f}, -0.014),
    (0.0, -0.014),
]
_vent = box(0.012, 0.028, 0.09)
rim_proto = revolve(_rim_prof, segs=28)
  | cut([_vent | move({rim_r * 0.82:.4f}, 0, 0) | rot(0, 0, i * 22.5) for i in range(16)])
  | rot(0, 90, 0)
  | smooth(32)
  | mat("rim", color={rim_col}, metallic=0.12 if "{cid}" == "ZAZ968" else 0.68, roughness=0.38 if "{cid}" == "ZAZ968" else 0.28)

_cap_prof = [
    (0.0, 0.080),
    ({_cap_r * 0.45:.4f}, 0.076),
    ({_cap_r * 0.78:.4f}, 0.062),
    ({_cap_r:.4f}, 0.040),
    ({_cap_r:.4f}, 0.018),
    (0.0, 0.018),
]
hubcap_proto = revolve(_cap_prof, segs=24) | rot(0, 90, 0) | smooth(38)
  | mat("chrome", color=(0.90, 0.92, 0.94), metallic=0.92, roughness=0.10)
{bays_code}
# Scene Preview Placement (for quad render inspection)
wheels_tire = inst(tire_proto, at=[
    ({-track_x:.4f}, front_axle_y, wheel_center_z),
    ({track_x:.4f}, front_axle_y, wheel_center_z),
    ({-track_x:.4f}, rear_axle_y, wheel_center_z),
    ({track_x:.4f}, rear_axle_y, wheel_center_z),
])
wheels_rim = inst(rim_proto, at=[
    ({-track_x:.4f}, front_axle_y, wheel_center_z),
    ({track_x:.4f}, front_axle_y, wheel_center_z),
    ({-track_x:.4f}, rear_axle_y, wheel_center_z),
    ({track_x:.4f}, rear_axle_y, wheel_center_z),
], rot=[(0, 0, 180), (0, 0, 0), (0, 0, 180), (0, 0, 0)])
wheels_hubcap = inst(hubcap_proto, at=[
    ({-track_x:.4f}, front_axle_y, wheel_center_z),
    ({track_x:.4f}, front_axle_y, wheel_center_z),
    ({-track_x:.4f}, rear_axle_y, wheel_center_z),
    ({track_x:.4f}, rear_axle_y, wheel_center_z),
], rot=[(0, 0, 180), (0, 0, 0), (0, 0, 180), (0, 0, 0)])
hl_preview = (hl_body | move({-hl_x:.4f}, {hl_y:.4f}, {hl_z:.4f})) | add(hl_lens | move({-hl_x:.4f}, {hl_y:.4f}, {hl_z:.4f})) | add(hl_body | move({hl_x:.4f}, {hl_y:.4f}, {hl_z:.4f})) | add(hl_lens | move({hl_x:.4f}, {hl_y:.4f}, {hl_z:.4f}))
tl_preview = (tl_body | move({-tl_x:.4f}, {tl_y:.4f}, {tl_z:.4f})) | add(tl_lens | move({-tl_x:.4f}, {tl_y:.4f}, {tl_z:.4f})) | add(tl_body | move({tl_x:.4f}, {tl_y:.4f}, {tl_z:.4f})) | add(tl_lens | move({tl_x:.4f}, {tl_y:.4f}, {tl_z:.4f}))
"""
    sculta_path = os.path.join(SCULTA_DIR, f"{cid.lower()}_assembly.sculta")
    with open(sculta_path, "w", encoding="utf-8", newline="\n") as f:
        f.write(code)
    return sculta_path


# ---------------------------------------------------------------------------
# 7 Bespoke Photo-Matched Car Specifications (real-life dimensions & shapes!)
# ---------------------------------------------------------------------------
CARS = [
    # 1. Lada 2101 / VAZ-2101 Zhiguli (1970) — 4.07 x 1.61 x 1.44m, WB 2.42m
    #    Classic upright boxy Fiat 124 flanks, horizontal chrome grille, tall bumper fangs.
    {
        "id": "Lada2101", "title": "1970 Lada 2101 Zhiguli",
        "W": 1.61, "front_y": 2.035, "rear_y": -2.035,
        "front_axle_y": 1.21, "rear_axle_y": -1.21, "wheel_z": -0.02, "tire_r": 0.295, "rim_r": 0.172, "track_x": 0.695,
        "sill_z": -0.14, "belt_z": 0.54, "roof_z": 1.12,
        "paint": (0.50, 0.62, 0.34),
        "side_pts": [
            (-1.88, -0.14), (-2.035, 0.04), (-2.035, 0.45), (-2.00, 0.51),
            (-1.14, 0.55), (0.76, 0.55), (1.94, 0.50), (2.035, 0.44),
            (2.02, 0.02), (1.89, -0.14),
        ],
        "cross_pts": [
            (-0.72, -0.16), (-0.79, 0.00), (-0.805, 0.24), (-0.805, 0.46),
            (-0.76, 0.54), (-0.63, 0.595), (0.63, 0.595), (0.76, 0.54),
            (0.805, 0.46), (0.805, 0.24), (0.79, 0.00), (0.72, -0.16),
        ],
        "plan_pts": [
            (-0.75, -2.035), (0.75, -2.035), (0.805, -1.62), (0.805, 1.56),
            (0.75, 2.035), (-0.75, 2.035), (-0.805, 1.56), (-0.805, -1.62),
        ],
        "gh_stations": [
            (0.49, 1.49, 1.94, -0.19, 0.095),
            (0.70, 1.38, 1.76, -0.195, 0.088),
            (0.91, 1.26, 1.56, -0.205, 0.082),
            (1.05, 1.17, 1.38, -0.21, 0.076),
            (1.10, 1.02, 1.20, -0.21, 0.068),
            (1.12, 0.76, 0.94, -0.21, 0.055),
        ],
        "door_y0": -0.02, "door_y1": 0.72, "door_top_y1": 0.44,
        "rwin_y0": -0.84, "rwin_top_y0": -0.71,
        "ws_bot_y": 0.74, "ws_top_y": 0.45, "rw_bot_y": -1.14, "rw_top_y": -0.87,
        "hood_y0": 0.76, "hood_z": 0.535, "trunk_y1": -1.15, "trunk_z": 0.53,
        "bmp_z": 0.055, "crease_z": 0.43,
        "hl_x": 0.56, "hl_y": 2.005, "hl_z": 0.31,
        "tl_x": 0.56, "tl_y": -2.015, "tl_z": 0.28,
        "hl_pocket_code": """_hl_pockets = cyl(0.098, 0.14, segs=22, axis=y, at=(-0.56, 2.005, 0.31))
  | add(cyl(0.098, 0.14, segs=22, axis=y, at=(0.56, 2.005, 0.31)))""",
        "tl_pocket_code": """_tl_pockets = box(0.28, 0.09, 0.095, at=(-0.56, -2.025, 0.28))
  | add(box(0.28, 0.09, 0.095, at=(0.56, -2.025, 0.28)))""",
        "grille_black_code": """grille_black = box(1.36, 0.055, 0.19, at=(0, 1.98, 0.31))
  | smooth(20) | mat("grille_black", color=(0.06, 0.06, 0.07), metallic=0.1, roughness=0.7)""",
        "chrome_trim_code": """_g_slat = box(0.92, 0.024, 0.008)
_g_frame = box(0.94, 0.028, 0.185, at=(0, 2.033, 0.31)) | cut(box(0.91, 0.05, 0.16, at=(0, 2.033, 0.31)))
_hl_ring = cyl(0.106, 0.036, segs=24, axis=y) | cut(cyl(0.084, 0.06, segs=24, axis=y))
_badge = box(0.048, 0.022, 0.078, at=(0, 2.041, 0.31))
_chrome_base = _g_frame
  | add(_g_slat, at=[(0, 2.037, 0.238 + i * 0.018) for i in range(9)])
  | add(_hl_ring, at=[(-0.56, 2.030, 0.31), (0.56, 2.030, 0.31)])
  | add(_badge)
  | add(box(0.22, 0.018, 0.02, at=(0, -2.040, 0.44)))""",
        "rubber_trim_code": """_ov = box(0.062, 0.095, 0.225) | bevel(sharp, 0.014, segs=2)
_rubber_base = (_ov | move(-0.38, 2.10, 0.08)) | add(_ov | move(0.38, 2.10, 0.08))
  | add(_ov | move(-0.38, -2.10, 0.08)) | add(_ov | move(0.38, -2.10, 0.08))""",
        "front_signals_code": """_fs = box(0.135, 0.036, 0.048) | bevel(sharp, 0.006, segs=1)
front_signals = (_fs | move(-0.56, 2.035, 0.175)) | add(_fs | move(0.56, 2.035, 0.175))
  | smooth(24) | mat("amber", color=(0.95, 0.46, 0.05), metallic=0.04, roughness=0.18)""",
        "hl_code": """hl_body = cyl(0.092, 0.058, segs=22, axis=y) | cut(cyl(0.080, 0.04, segs=22, axis=y, at=(0, 0.02, 0)))
  | smooth(30) | mat("chrome", color=(0.90, 0.92, 0.94), metallic=0.92, roughness=0.10)
hl_lens = cyl(0.078, 0.018, segs=22, axis=y, at=(0, 0.022, 0))
  | smooth(30) | mat("headlight", color=(1.0, 0.97, 0.86), metallic=0.08, roughness=0.08)""",
        "tl_code": """tl_body = box(0.26, 0.042, 0.088) | cut(box(0.24, 0.03, 0.072, at=(0, -0.016, 0)))
  | smooth(24) | mat("chrome", color=(0.90, 0.92, 0.94), metallic=0.92, roughness=0.10)
tl_lens = box(0.236, 0.018, 0.068, at=(0, -0.018, 0))
  | smooth(24) | mat("taillight_red", color=(0.86, 0.09, 0.08), metallic=0.05, roughness=0.18)""",
    },

    # 2. Polski Fiat 125p (1972) — 4.23 x 1.63 x 1.44m, WB 2.50m
    #    Longer sharper flatter hood & trunk, razor shoulder crest, QUAD round headlights,
    #    tall vertical corner amber lamps, full-length side rub strip, C-pillar louvers.
    {
        "id": "PolskiFiat125p", "title": "1972 Polski Fiat 125p",
        "W": 1.63, "front_y": 2.115, "rear_y": -2.115,
        "front_axle_y": 1.25, "rear_axle_y": -1.25, "wheel_z": -0.02, "tire_r": 0.305, "rim_r": 0.175, "track_x": 0.71,
        "sill_z": -0.14, "belt_z": 0.54, "roof_z": 1.12,
        "paint": (0.90, 0.89, 0.85),
        "side_pts": [
            (-1.96, -0.14), (-2.115, 0.03), (-2.115, 0.45), (-2.09, 0.51),
            (-1.20, 0.545), (0.78, 0.545), (2.04, 0.505), (2.115, 0.44),
            (2.10, 0.02), (1.96, -0.14),
        ],
        "cross_pts": [
            (-0.74, -0.16), (-0.805, 0.02), (-0.815, 0.28), (-0.815, 0.48),
            (-0.79, 0.535), (-0.68, 0.575), (0.68, 0.575), (0.79, 0.535),
            (0.815, 0.48), (0.815, 0.28), (0.805, 0.02), (0.74, -0.16),
        ],
        "plan_pts": [
            (-0.79, -2.115), (0.79, -2.115), (0.824, -1.70), (0.824, 1.72),
            (0.79, 2.115), (-0.79, 2.115), (-0.824, 1.72), (-0.824, -1.70),
        ],
        "gh_stations": [
            (0.49, 1.52, 2.02, -0.20, 0.085),
            (0.70, 1.40, 1.84, -0.205, 0.078),
            (0.91, 1.29, 1.64, -0.215, 0.072),
            (1.05, 1.21, 1.46, -0.22, 0.066),
            (1.10, 1.06, 1.28, -0.22, 0.058),
            (1.12, 0.80, 1.02, -0.22, 0.048),
        ],
        "door_y0": -0.02, "door_y1": 0.74, "door_top_y1": 0.45,
        "rwin_y0": -0.88, "rwin_top_y0": -0.75,
        "ws_bot_y": 0.76, "ws_top_y": 0.46, "rw_bot_y": -1.18, "rw_top_y": -0.90,
        "hood_y0": 0.78, "hood_z": 0.53, "trunk_y1": -1.19, "trunk_z": 0.53,
        "bmp_z": 0.055, "crease_z": 0.47,
        "hl_x": 0.51, "hl_y": 2.085, "hl_z": 0.31,
        "tl_x": 0.56, "tl_y": -2.095, "tl_z": 0.29,
        "hl_pocket_code": """_hl_pockets = box(0.36, 0.14, 0.18, at=(-0.51, 2.085, 0.31))
  | add(box(0.36, 0.14, 0.18, at=(0.51, 2.085, 0.31)))""",
        "tl_pocket_code": """_tl_pockets = box(0.32, 0.09, 0.095, at=(-0.56, -2.105, 0.29))
  | add(box(0.32, 0.09, 0.095, at=(0.56, -2.105, 0.29)))""",
        "grille_black_code": """grille_black = box(1.44, 0.055, 0.20, at=(0, 2.053, 0.31))
  | smooth(20) | mat("grille_black", color=(0.06, 0.06, 0.07), metallic=0.1, roughness=0.7)""",
        "chrome_trim_code": """_g_slat = box(0.66, 0.022, 0.008)
_q_ring = cyl(0.082, 0.036, segs=22, axis=y) | cut(cyl(0.066, 0.06, segs=22, axis=y))
_side_mold = box(0.018, 3.88, 0.020)
_badge = box(0.052, 0.024, 0.076, at=(0, 2.119, 0.31))
_chrome_base = _badge
  | add(_g_slat, at=[(0, 2.115, 0.240 + i * 0.019) for i in range(8)])
  | add(_q_ring, at=[(-0.60, 2.110, 0.31), (-0.42, 2.110, 0.31), (0.42, 2.110, 0.31), (0.60, 2.110, 0.31)])
  | add(_side_mold | move(-0.818, 0, 0.24))
  | add(_side_mold | move(0.818, 0, 0.24))
  | add(box(0.24, 0.018, 0.02, at=(0, -2.120, 0.45)))""",
        "rubber_trim_code": """_ov = box(0.062, 0.105, 0.205) | bevel(sharp, 0.014, segs=2)
_cp_louver = box(0.018, 0.09, 0.16)
_rubber_base = (_ov | move(-0.42, 2.175, 0.075)) | add(_ov | move(0.42, 2.175, 0.075))
  | add(_ov | move(-0.42, -2.175, 0.075)) | add(_ov | move(0.42, -2.175, 0.075))
  | add(_cp_louver | rot(0, -14, 0) | move(-0.625, -0.94, 0.82))
  | add(_cp_louver | rot(0, 14, 0) | move(0.625, -0.94, 0.82))""",
        "front_signals_code": """_fs = box(0.056, 0.055, 0.155) | bevel(sharp, 0.006, segs=1)
front_signals = (_fs | move(-0.76, 2.095, 0.31)) | add(_fs | move(0.76, 2.095, 0.31))
  | smooth(24) | mat("amber", color=(0.95, 0.46, 0.05), metallic=0.04, roughness=0.18)""",
        "hl_code": """_hl_b = cyl(0.072, 0.056, segs=20, axis=y) | cut(cyl(0.060, 0.04, segs=20, axis=y, at=(0, 0.018, 0)))
hl_body = (_hl_b | move(-0.09, 0, 0)) | add(_hl_b | move(0.09, 0, 0))
  | smooth(30) | mat("chrome", color=(0.90, 0.92, 0.94), metallic=0.92, roughness=0.10)
_hl_l = cyl(0.058, 0.022, segs=20, axis=y, at=(0, 0.030, 0))
hl_lens = (_hl_l | move(-0.09, 0, 0)) | add(_hl_l | move(0.09, 0, 0))
  | smooth(30) | mat("headlight", color=(1.0, 0.98, 0.92), metallic=0.08, roughness=0.08)""",
        "tl_code": """_tl_b = box(0.145, 0.042, 0.088) | cut(box(0.125, 0.03, 0.072, at=(0, -0.016, 0)))
tl_body = (_tl_b | move(-0.08, 0, 0)) | add(_tl_b | move(0.08, 0, 0))
  | smooth(24) | mat("chrome", color=(0.90, 0.92, 0.94), metallic=0.92, roughness=0.10)
_tl_l = box(0.122, 0.018, 0.068, at=(0, -0.018, 0))
tl_lens = (_tl_l | move(-0.08, 0, 0)) | add(_tl_l | move(0.08, 0, 0))
  | smooth(24) | mat("taillight_red", color=(0.92, 0.09, 0.08), metallic=0.05, roughness=0.18)""",
    },

    # 3. Dacia 1300 (1972 / Renault 12) — 4.34 x 1.64 x 1.43m, WB 2.44m
    #    Unmistakable Renault 12 WEDGE / ARROW profile: steeply diving nose, raked windshield,
    #    fastback C-pillar, steeply dropping tail deck, wide matte-black grille + trapezoid shield!
    {
        "id": "Dacia1300", "title": "1972 Dacia 1300",
        "W": 1.64, "front_y": 2.17, "rear_y": -2.17,
        "front_axle_y": 1.24, "rear_axle_y": -1.20, "wheel_z": -0.02, "tire_r": 0.295, "rim_r": 0.172, "track_x": 0.71,
        "sill_z": -0.13, "belt_z": 0.52, "roof_z": 1.11,
        "paint": (0.16, 0.49, 0.54),
        "side_pts": [
            (-2.00, -0.10), (-2.17, 0.08), (-2.16, 0.27), (-1.22, 0.565),
            (-0.10, 0.56), (0.76, 0.545), (2.11, 0.35), (2.17, 0.28),
            (2.11, -0.01), (1.96, -0.13),
        ],
        "cross_pts": [
            (-0.71, -0.15), (-0.79, 0.04), (-0.82, 0.23), (-0.79, 0.40),
            (-0.74, 0.52), (-0.61, 0.59), (0.61, 0.59), (0.74, 0.52),
            (0.79, 0.40), (0.82, 0.23), (0.79, 0.04), (0.71, -0.15),
        ],
        "plan_pts": [
            (-0.70, -2.17), (0.70, -2.17), (0.82, -1.62), (0.82, 1.54),
            (0.73, 2.17), (-0.73, 2.17), (-0.82, 1.54), (-0.82, -1.62),
        ],
        "gh_stations": [
            (0.47, 1.49, 2.02, -0.24, 0.095),
            (0.68, 1.37, 1.72, -0.21, 0.088),
            (0.90, 1.24, 1.40, -0.17, 0.080),
            (1.04, 1.15, 1.16, -0.14, 0.072),
            (1.09, 0.99, 0.96, -0.13, 0.064),
            (1.11, 0.74, 0.72, -0.13, 0.052),
        ],
        "door_y0": -0.04, "door_y1": 0.70, "door_top_y1": 0.36,
        "rwin_y0": -0.84, "rwin_top_y0": -0.66,
        "ws_bot_y": 0.72, "ws_top_y": 0.36, "rw_bot_y": -1.20, "rw_top_y": -0.78,
        "hood_y0": 0.74, "hood_z": 0.47, "hood_tilt": -8.2,
        "trunk_y1": -1.18, "trunk_z": 0.42, "trunk_tilt": 16.0,
        "bmp_z": 0.06, "crease_z": 0.32,
        "hl_x": 0.58, "hl_y": 2.125, "hl_z": 0.25,
        "tl_x": 0.54, "tl_y": -2.145, "tl_z": 0.22,
        "hl_pocket_code": """_hl_pockets = box(0.28, 0.14, 0.15, at=(-0.58, 2.125, 0.25))
  | add(box(0.28, 0.14, 0.15, at=(0.58, 2.125, 0.25)))""",
        "tl_pocket_code": """_tl_pockets = box(0.38, 0.09, 0.095, at=(-0.54, -2.155, 0.22))
  | add(box(0.38, 0.09, 0.095, at=(0.54, -2.155, 0.22)))""",
        "grille_black_code": """grille_black = box(1.42, 0.065, 0.165, at=(0, 2.135, 0.25))
  | add(box(0.018, 0.08, 0.008), at=[(0, 2.172, 0.19 + i * 0.028) for i in range(5)])
  | smooth(20) | mat("grille_black", color=(0.055, 0.055, 0.065), metallic=0.08, roughness=0.72)""",
        "chrome_trim_code": """_hl_bez = box(0.275, 0.032, 0.145) | cut(box(0.235, 0.06, 0.112, at=(0,0,0)))
_shield = extrude2d([(-0.065, 0.06), (0.065, 0.06), (0.042, -0.06), (-0.042, -0.06)], -0.018, 0.018, plane="xz")
_chrome_base = (_hl_bez | move(-0.58, 2.165, 0.25))
  | add(_hl_bez | move(0.58, 2.165, 0.25))
  | add(_shield | move(0, 2.172, 0.25))
  | add(box(0.016, 0.08, 0.17) | rot(0, -18, 0) | move(-0.625, -0.82, 0.78))
  | add(box(0.016, 0.08, 0.17) | rot(0, 18, 0) | move(0.625, -0.82, 0.78))""",
        "rubber_trim_code": """_ov = box(0.086, 0.130, 0.245) | bevel(sharp, 0.016, segs=2)
_rubber_base = (_ov | move(-0.34, 2.23, 0.08)) | add(_ov | move(0.34, 2.23, 0.08))
  | add(_ov | move(-0.36, -2.23, 0.08)) | add(_ov | move(0.36, -2.23, 0.08))""",
        "front_signals_code": """_fs = box(0.145, 0.038, 0.052) | bevel(sharp, 0.006, segs=1)
front_signals = (_fs | move(-0.58, 2.165, 0.145)) | add(_fs | move(0.58, 2.165, 0.145))
  | smooth(24) | mat("amber", color=(0.95, 0.46, 0.05), metallic=0.04, roughness=0.18)""",
        "hl_code": """hl_body = box(0.24, 0.056, 0.118) | cut(box(0.21, 0.04, 0.094, at=(0, 0.018, 0)))
  | smooth(26) | mat("chrome", color=(0.90, 0.92, 0.94), metallic=0.92, roughness=0.10)
hl_lens = box(0.206, 0.024, 0.090, at=(0, 0.034, 0))
  | smooth(26) | mat("headlight", color=(1.0, 0.96, 0.86), metallic=0.08, roughness=0.08)""",
        "tl_code": """tl_body = box(0.34, 0.042, 0.084) | cut(box(0.31, 0.03, 0.068, at=(0, -0.016, 0)))
  | smooth(24) | mat("chrome", color=(0.90, 0.92, 0.94), metallic=0.92, roughness=0.10)
tl_lens = box(0.306, 0.018, 0.064, at=(0, -0.018, 0))
  | smooth(24) | mat("taillight_red", color=(0.90, 0.09, 0.08), metallic=0.05, roughness=0.18)""",
    },

    # 4. Moskvitch 412 (1972) — 4.12 x 1.55 x 1.48m, WB 2.40m
    #    Narrowest & tallest! Curved 1960s barrel flanks, domed hood with raised center crest,
    #    sweeping rear fender tailfins ending in vertical taillight pods, smooth wrap bumper.
    {
        "id": "Moskvitch412", "title": "1972 Moskvitch 412",
        "W": 1.55, "front_y": 2.06, "rear_y": -2.06,
        "front_axle_y": 1.20, "rear_axle_y": -1.20, "wheel_z": -0.02, "tire_r": 0.31, "rim_r": 0.175, "track_x": 0.67,
        "sill_z": -0.14, "belt_z": 0.57, "roof_z": 1.18,
        "paint": (0.74, 0.86, 0.83),
        "side_pts": [
            (-1.90, -0.12), (-2.06, 0.08), (-2.06, 0.56), (-1.94, 0.63),
            (-1.14, 0.58), (0.76, 0.58), (1.96, 0.54), (2.06, 0.46),
            (2.03, 0.02), (1.88, -0.14),
        ],
        "cross_pts": [
            (-0.67, -0.16), (-0.75, 0.03), (-0.775, 0.25), (-0.765, 0.45),
            (-0.71, 0.56), (-0.54, 0.635), (0.54, 0.635), (0.71, 0.56),
            (0.765, 0.45), (0.775, 0.25), (0.75, 0.03), (0.67, -0.16),
        ],
        "plan_pts": [
            (-0.68, -2.06), (0.68, -2.06), (0.775, -1.55), (0.775, 1.52),
            (0.70, 2.06), (-0.70, 2.06), (-0.775, 1.52), (-0.775, -1.55),
        ],
        "gh_stations": [
            (0.51, 1.41, 1.90, -0.18, 0.115),
            (0.74, 1.31, 1.72, -0.185, 0.105),
            (0.97, 1.20, 1.52, -0.19, 0.095),
            (1.11, 1.11, 1.34, -0.195, 0.085),
            (1.16, 0.96, 1.16, -0.195, 0.075),
            (1.18, 0.72, 0.90, -0.195, 0.062),
        ],
        "door_y0": -0.02, "door_y1": 0.72, "door_top_y1": 0.43,
        "rwin_y0": -0.80, "rwin_top_y0": -0.68,
        "ws_bot_y": 0.72, "ws_top_y": 0.43, "rw_bot_y": -1.10, "rw_top_y": -0.82,
        "hood_y0": 0.76, "hood_z": 0.56, "trunk_y1": -1.13, "trunk_z": 0.55,
        "bmp_z": 0.065, "crease_z": 0.45,
        "hl_x": 0.53, "hl_y": 2.025, "hl_z": 0.34,
        "tl_x": 0.65, "tl_y": -2.04, "tl_z": 0.39,
        "body_extra": """# Sweeping 1960s rear fender tailfins + raised domed hood crest!
_fin_l = extrude2d([(-2.05, 0.52), (-2.05, 0.64), (-1.22, 0.57), (-1.22, 0.48)], -0.74, -0.62, plane="yz") | bevel(sharp, 0.020, segs=2)
_fin_r = _fin_l | mirror(x)
_hood_crest = box(0.24, 1.12, 0.042, at=(0, 1.38, 0.595)) | bevel(sharp, 0.018, segs=2) | rot(-2.5, 0, 0)
_master_body = _master_body | add(_fin_l) | add(_fin_r) | add(_hood_crest)""",
        "hl_pocket_code": """_hl_pockets = box(0.24, 0.14, 0.16, at=(-0.53, 2.025, 0.34))
  | add(box(0.24, 0.14, 0.16, at=(0.53, 2.025, 0.34)))""",
        "tl_pocket_code": """_tl_pockets = box(0.12, 0.10, 0.25, at=(-0.65, -2.05, 0.39))
  | add(box(0.12, 0.10, 0.25, at=(0.65, -2.05, 0.39)))""",
        "grille_black_code": """grille_black = box(1.30, 0.055, 0.22, at=(0, 1.995, 0.34))
  | smooth(20) | mat("grille_black", color=(0.06, 0.06, 0.07), metallic=0.1, roughness=0.7)""",
        "chrome_trim_code": """_g_slat = box(0.82, 0.024, 0.008)
_hl_bez = box(0.255, 0.036, 0.175) | cut(box(0.205, 0.06, 0.13, at=(0,0,0)))
_badge = box(0.056, 0.024, 0.088, at=(0, 2.062, 0.34))
_chrome_base = _badge
  | add(_g_slat, at=[(0, 2.055, 0.26 + i * 0.022) for i in range(8)])
  | add(_hl_bez | move(-0.53, 2.052, 0.34))
  | add(_hl_bez | move(0.53, 2.052, 0.34))
  | add(box(0.22, 0.018, 0.02, at=(0, -2.065, 0.44)))""",
        "rubber_trim_code": """_rubber_base = box(0.04, 0.06, 0.05, at=(0, 2.11, 0.065))""",
        "front_signals_code": """_fs = box(0.145, 0.04, 0.055) | bevel(sharp, 0.006, segs=1)
front_signals = (_fs | move(-0.55, 2.052, 0.195)) | add(_fs | move(0.55, 2.052, 0.195))
  | smooth(24) | mat("amber", color=(0.95, 0.46, 0.05), metallic=0.04, roughness=0.18)""",
        "hl_code": """hl_body = box(0.215, 0.058, 0.14) | cut(box(0.185, 0.04, 0.112, at=(0, 0.018, 0)))
  | smooth(26) | mat("chrome", color=(0.90, 0.92, 0.94), metallic=0.92, roughness=0.10)
hl_lens = box(0.182, 0.024, 0.108, at=(0, 0.032, 0))
  | smooth(26) | mat("headlight", color=(0.95, 0.98, 1.00), metallic=0.08, roughness=0.08)""",
        "tl_code": """tl_body = box(0.105, 0.045, 0.23) | cut(box(0.082, 0.032, 0.195, at=(0, -0.016, 0)))
  | smooth(24) | mat("chrome", color=(0.90, 0.92, 0.94), metallic=0.92, roughness=0.10)
tl_lens = box(0.078, 0.020, 0.190, at=(0, -0.018, 0))
  | smooth(24) | mat("taillight_red", color=(0.92, 0.09, 0.08), metallic=0.05, roughness=0.18)""",
    },

    # 5. Skoda 100 (1971) — 4.16 x 1.62 x 1.40m, WB 2.40m, REAR-ENGINE
    #    Low smoothly rounded grille-less nose, sculpted teardrop headlamp pods + chrome spear bar,
    #    rear-quarter horizontal engine cooling louvers, front-right fender fuel flap!
    {
        "id": "Skoda100", "title": "1971 Skoda 100",
        "W": 1.62, "front_y": 2.08, "rear_y": -2.08,
        "front_axle_y": 1.20, "rear_axle_y": -1.20, "wheel_z": -0.02, "tire_r": 0.295, "rim_r": 0.172, "track_x": 0.69,
        "sill_z": -0.14, "belt_z": 0.50, "roof_z": 1.09,
        "paint": (0.36, 0.68, 0.56), "is_rear_engine": True,
        "side_pts": [
            (-1.90, -0.12), (-2.08, 0.06), (-2.08, 0.42), (-1.94, 0.51),
            (-1.14, 0.53), (0.76, 0.53), (1.92, 0.46), (2.08, 0.36),
            (2.02, 0.02), (1.88, -0.14),
        ],
        "cross_pts": [
            (-0.70, -0.16), (-0.79, 0.02), (-0.81, 0.25), (-0.78, 0.43),
            (-0.72, 0.515), (-0.54, 0.575), (0.54, 0.575), (0.72, 0.515),
            (0.78, 0.43), (0.81, 0.25), (0.79, 0.02), (0.70, -0.16),
        ],
        "plan_pts": [
            (-0.68, -2.08), (0.68, -2.08), (0.81, -1.52), (0.81, 1.50),
            (0.68, 2.08), (-0.68, 2.08), (-0.81, 1.50), (-0.81, -1.52),
        ],
        "gh_stations": [
            (0.45, 1.48, 1.92, -0.17, 0.125),
            (0.66, 1.36, 1.72, -0.18, 0.115),
            (0.88, 1.24, 1.50, -0.19, 0.105),
            (1.02, 1.14, 1.32, -0.20, 0.095),
            (1.07, 0.98, 1.14, -0.20, 0.085),
            (1.09, 0.72, 0.88, -0.20, 0.068),
        ],
        "door_y0": -0.02, "door_y1": 0.72, "door_top_y1": 0.42,
        "rwin_y0": -0.78, "rwin_top_y0": -0.66,
        "ws_bot_y": 0.72, "ws_top_y": 0.42, "rw_bot_y": -1.08, "rw_top_y": -0.80,
        "hood_y0": 0.76, "hood_z": 0.49, "hood_tilt": -4.5, "trunk_y1": -1.10, "trunk_z": 0.49,
        "bmp_z": 0.055, "crease_z": 0.36,
        "hl_x": 0.56, "hl_y": 2.035, "hl_z": 0.29,
        "tl_x": 0.64, "tl_y": -2.055, "tl_z": 0.29,
        "body_extra": """# Sculpted Skoda 100 teardrop headlamp pods + subtle front-right fender fuel flap!
_pod_l = cyl(0.118, 0.24, segs=22, axis=y, at=(-0.56, 1.94, 0.29)) | bevel(sharp, 0.022, segs=2)
_pod_r = _pod_l | mirror(x)
_master_body = _master_body | add(_pod_l) | add(_pod_r)""",
        "chassis_extra_cuts": """  | cut(box(0.028, 0.14, 0.14, at=(0.806, 1.56, 0.34)))""",
        "hl_pocket_code": """_hl_pockets = cyl(0.104, 0.16, segs=22, axis=y, at=(-0.56, 2.035, 0.29))
  | add(cyl(0.104, 0.16, segs=22, axis=y, at=(0.56, 2.035, 0.29)))""",
        "tl_pocket_code": """_tl_pockets = cyl(0.082, 0.10, segs=18, axis=y, at=(-0.64, -2.065, 0.29))
  | add(cyl(0.082, 0.10, segs=18, axis=y, at=(0.64, -2.065, 0.29)))""",
        "grille_black_code": """_lv = box(0.025, 0.38, 0.014)
grille_black = (_lv | move(-0.798, -1.46, 0.32))
  | add(_lv, at=[(-0.798, -1.46, 0.24 + i * 0.032) for i in range(6)])
  | add(_lv, at=[(0.798, -1.46, 0.24 + i * 0.032) for i in range(6)])
  | smooth(20) | mat("grille_black", color=(0.06, 0.06, 0.07), metallic=0.1, roughness=0.7)""",
        "chrome_trim_code": """_hl_ring = cyl(0.112, 0.038, segs=24, axis=y) | cut(cyl(0.088, 0.06, segs=24, axis=y))
_chrome_base = box(0.84, 0.022, 0.022, at=(0, 2.078, 0.29))
  | add(box(0.18, 0.032, 0.050, at=(0, 2.084, 0.29)))
  | add(_hl_ring, at=[(-0.56, 2.062, 0.29), (0.56, 2.062, 0.29)])""",
        "rubber_trim_code": """_ov = box(0.064, 0.095, 0.16) | bevel(sharp, 0.014, segs=2)
_rubber_base = (_ov | move(-0.44, 2.135, 0.065)) | add(_ov | move(0.44, 2.135, 0.065))
  | add(_ov | move(-0.44, -2.135, 0.065)) | add(_ov | move(0.44, -2.135, 0.065))""",
        "front_signals_code": """_fs = box(0.115, 0.036, 0.045) | bevel(sharp, 0.006, segs=1)
front_signals = (_fs | move(-0.56, 2.125, 0.065)) | add(_fs | move(0.56, 2.125, 0.065))
  | smooth(24) | mat("amber", color=(0.95, 0.46, 0.05), metallic=0.04, roughness=0.18)""",
        "hl_code": """hl_body = cyl(0.098, 0.062, segs=22, axis=y) | cut(cyl(0.084, 0.04, segs=22, axis=y, at=(0, 0.02, 0)))
  | smooth(30) | mat("chrome", color=(0.90, 0.92, 0.94), metallic=0.92, roughness=0.10)
hl_lens = cyl(0.082, 0.018, segs=22, axis=y, at=(0, 0.022, 0))
  | smooth(30) | mat("headlight", color=(1.0, 0.92, 0.72), metallic=0.08, roughness=0.08)""",
        "tl_code": """tl_body = cyl(0.072, 0.048, segs=18, axis=y) | cut(cyl(0.058, 0.034, segs=18, axis=y, at=(0, -0.016, 0)))
  | smooth(24) | mat("chrome", color=(0.90, 0.92, 0.94), metallic=0.92, roughness=0.10)
tl_lens = cyl(0.056, 0.018, segs=18, axis=y, at=(0, -0.018, 0))
  | smooth(24) | mat("taillight_red", color=(0.88, 0.11, 0.06), metallic=0.05, roughness=0.18)""",
    },

    # 6. ZAZ-968 Zaporozhets (1972) — 3.73 x 1.57 x 1.37m, WB 2.16m, 2-DOOR REAR-ENGINE
    #    Short low Corvair/Prinz stance, FULL 360° bathtub waist ridge, hooded protruding round lamps,
    #    AERODYNAMIC tapered teardrop side air-intake "ears" (NOT square boxes!), white steel rims!
    {
        "id": "ZAZ968", "title": "1972 ZAZ-968 Zaporozhets",
        "W": 1.57, "front_y": 1.865, "rear_y": -1.865,
        "front_axle_y": 1.08, "rear_axle_y": -1.08, "wheel_z": -0.02, "tire_r": 0.285, "rim_r": 0.165, "track_x": 0.65,
        "sill_z": -0.14, "belt_z": 0.49, "roof_z": 1.04,
        "paint": (0.78, 0.13, 0.12), "rim_col": (0.93, 0.93, 0.91), "is_2door": True, "is_rear_engine": True,
        "side_pts": [
            (-1.74, -0.12), (-1.865, 0.06), (-1.865, 0.42), (-1.78, 0.49),
            (-1.04, 0.51), (0.64, 0.51), (1.76, 0.45), (1.865, 0.37),
            (1.82, 0.02), (1.68, -0.14),
        ],
        "cross_pts": [
            (-0.68, -0.15), (-0.75, 0.04), (-0.77, 0.26), (-0.785, 0.43),
            (-0.74, 0.49), (-0.58, 0.535), (0.58, 0.535), (0.74, 0.49),
            (0.785, 0.43), (0.77, 0.26), (0.75, 0.04), (0.68, -0.15),
        ],
        "plan_pts": [
            (-0.69, -1.865), (0.69, -1.865), (0.785, -1.42), (0.785, 1.40),
            (0.70, 1.865), (-0.70, 1.865), (-0.785, 1.40), (-0.785, -1.42),
        ],
        "gh_stations": [
            (0.44, 1.43, 1.66, -0.18, 0.095),
            (0.64, 1.32, 1.48, -0.19, 0.088),
            (0.84, 1.21, 1.28, -0.20, 0.080),
            (0.97, 1.13, 1.12, -0.205, 0.072),
            (1.02, 0.99, 0.96, -0.205, 0.064),
            (1.04, 0.76, 0.72, -0.205, 0.052),
        ],
        "door_y0": -0.26, "door_y1": 0.62, "door_top_y1": 0.34,
        "rwin_y0": -0.84, "rwin_top_y0": -0.72,
        "ws_bot_y": 0.62, "ws_top_y": 0.34, "rw_bot_y": -0.98, "rw_top_y": -0.72,
        "hood_y0": 0.64, "hood_z": 0.48, "trunk_y1": -0.98, "trunk_z": 0.48,
        "bmp_z": 0.055,
        "hl_x": 0.57, "hl_y": 1.845, "hl_z": 0.28,
        "tl_x": 0.58, "tl_y": -1.845, "tl_z": 0.27,
        "body_extra": """# Iconic ZAZ-968 360-degree bathtub waist ridge + aerodynamic tapered teardrop air-intake EARS!
_waist_l = box(0.036, 3.60, 0.042, at=(-0.785, 0, 0.44)) | bevel(sharp, 0.014, segs=2)
_waist_r = _waist_l | mirror(x)
_waist_f = box(1.42, 0.042, 0.042, at=(0, 1.855, 0.44)) | bevel(sharp, 0.014, segs=2)
_ear_l = loft([
    (0.00, rect2d(0.05, 0.13, at=(0.02, 0.0), r=0.018, segs=4)),
    (0.22, rect2d(0.15, 0.21, at=(-0.02, 0.0), r=0.050, segs=4)),
    (0.42, rect2d(0.16, 0.19, at=(-0.025, 0.0), r=0.046, segs=4)),
]) | rot(-90, 0, 0) | move(-0.745, -1.44, 0.376)
_ear_r = _ear_l | mirror(x)
_hood_pod_l = cyl(0.106, 0.16, segs=22, axis=y, at=(-0.57, 1.79, 0.28))
_hood_pod_r = _hood_pod_l | mirror(x)
_master_body = _master_body | add(_waist_l) | add(_waist_r) | add(_waist_f) | add(_ear_l) | add(_ear_r) | add(_hood_pod_l) | add(_hood_pod_r)""",
        "chassis_extra_cuts": """  | cut(box(0.11, 0.14, 0.14, at=(-0.80, -1.00, 0.376)))
  | cut(box(0.11, 0.14, 0.14, at=(0.80, -1.00, 0.376)))""",
        "hl_pocket_code": """_hl_pockets = cyl(0.095, 0.16, segs=20, axis=y, at=(-0.57, 1.845, 0.28))
  | add(cyl(0.095, 0.16, segs=20, axis=y, at=(0.57, 1.845, 0.28)))""",
        "tl_pocket_code": """_tl_pockets = cyl(0.072, 0.10, segs=18, axis=y, at=(-0.58, -1.855, 0.27))
  | add(cyl(0.072, 0.10, segs=18, axis=y, at=(0.58, -1.855, 0.27)))""",
        "grille_black_code": """grille_black = box(0.095, 0.08, 0.13, at=(-0.80, -1.00, 0.365))
  | add(box(0.095, 0.08, 0.13, at=(0.80, -1.00, 0.365)))
  | smooth(16) | mat("grille_black", color=(0.06, 0.06, 0.07), metallic=0.1, roughness=0.72)""",
        "chrome_trim_code": """_hl_ring = cyl(0.104, 0.042, segs=22, axis=y) | cut(cyl(0.080, 0.07, segs=22, axis=y))
_chrome_base = box(0.76, 0.022, 0.020, at=(0, 1.872, 0.27))
  | add(box(0.14, 0.03, 0.056, at=(0, 1.878, 0.27)))
  | add(_hl_ring, at=[(-0.57, 1.868, 0.28), (0.57, 1.868, 0.28)])""",
        "rubber_trim_code": """_ov = box(0.056, 0.082, 0.125) | bevel(sharp, 0.012, segs=2)
_rubber_base = (_ov | move(-0.42, 1.925, 0.06)) | add(_ov | move(0.42, 1.925, 0.06))""",
        "front_signals_code": """_fs = cyl(0.034, 0.036, segs=14, axis=y)
front_signals = (_fs | move(-0.51, 1.868, 0.165)) | add(_fs | move(0.51, 1.868, 0.165))
  | smooth(24) | mat("amber", color=(0.95, 0.46, 0.05), metallic=0.04, roughness=0.18)""",
        "hl_code": """hl_body = cyl(0.088, 0.066, segs=20, axis=y) | cut(cyl(0.076, 0.04, segs=20, axis=y, at=(0, 0.022, 0)))
  | smooth(30) | mat("chrome", color=(0.90, 0.92, 0.94), metallic=0.92, roughness=0.10)
hl_lens = cyl(0.074, 0.022, segs=20, axis=y, at=(0, 0.026, 0))
  | smooth(30) | mat("headlight", color=(1.0, 0.86, 0.56), metallic=0.08, roughness=0.08)""",
        "tl_code": """tl_body = cyl(0.064, 0.046, segs=18, axis=y) | cut(cyl(0.052, 0.032, segs=18, axis=y, at=(0, -0.016, 0)))
  | smooth(24) | mat("chrome", color=(0.90, 0.92, 0.94), metallic=0.92, roughness=0.10)
tl_lens = cyl(0.050, 0.020, segs=18, axis=y, at=(0, -0.026, 0))
  | smooth(24) | mat("taillight_red", color=(0.86, 0.12, 0.05), metallic=0.05, roughness=0.18)""",
    },

    # 7. Polski Fiat 126p Maluch (1973) — 3.05 x 1.38 x 1.34m, WB 1.84m, 2-DOOR REAR-ENGINE
    #    Dramatically tiny boxy wedge microcar! Super-short steeply slanted front hood (~0.68m),
    #    tall airy 2-door cabin stretching right to the flat steep rear hatch, indented lower groove,
    #    recessed black rectangular door handles, tiny 12" wheels (R=0.255m)!
    {
        "id": "PolskiFiat126p", "title": "1973 Polski Fiat 126p Maluch",
        "W": 1.38, "front_y": 1.525, "rear_y": -1.525,
        "front_axle_y": 0.92, "rear_axle_y": -0.92, "wheel_z": -0.02, "tire_r": 0.255, "rim_r": 0.148, "track_x": 0.58,
        "sill_z": -0.11, "belt_z": 0.46, "roof_z": 1.06,
        "paint": (0.91, 0.91, 0.89), "is_2door": True, "is_rear_engine": True, "recessed_handles": True,
        "side_pts": [
            (-1.46, -0.10), (-1.525, 0.08), (-1.50, 0.46), (-1.05, 0.50),
            (0.68, 0.49), (1.45, 0.41), (1.525, 0.34), (1.50, 0.02), (1.38, -0.11),
        ],
        "cross_pts": [
            (-0.62, -0.13), (-0.675, 0.04), (-0.69, 0.24), (-0.685, 0.42),
            (-0.64, 0.48), (-0.54, 0.515), (0.54, 0.515), (0.64, 0.48),
            (0.685, 0.42), (0.69, 0.24), (0.675, 0.04), (0.62, -0.13),
        ],
        "plan_pts": [
            (-0.64, -1.525), (0.64, -1.525), (0.69, -1.18), (0.69, 1.18),
            (0.64, 1.525), (-0.64, 1.525), (-0.69, 1.18), (-0.69, -1.18),
        ],
        "gh_stations": [
            (0.42, 1.30, 2.08, -0.38, 0.075),
            (0.62, 1.22, 1.94, -0.38, 0.070),
            (0.84, 1.14, 1.78, -0.40, 0.064),
            (0.99, 1.07, 1.62, -0.42, 0.058),
            (1.04, 0.94, 1.46, -0.42, 0.052),
            (1.06, 0.72, 1.22, -0.42, 0.042),
        ],
        "door_y0": -0.26, "door_y1": 0.58, "door_top_y1": 0.34,
        "rwin_y0": -1.12, "rwin_top_y0": -0.96,
        "ws_bot_y": 0.60, "ws_top_y": 0.34, "rw_bot_y": -1.36, "rw_top_y": -1.16,
        "hood_y0": 0.64, "hood_z": 0.45, "hood_tilt": -5.8, "trunk_y1": -1.28, "trunk_z": 0.40, "trunk_tilt": 16.0,
        "bmp_z": 0.055,
        "hl_x": 0.47, "hl_y": 1.505, "hl_z": 0.27,
        "tl_x": 0.52, "tl_y": -1.515, "tl_z": 0.25,
        "hl_pocket_code": """_hl_pockets = box(0.18, 0.12, 0.14, at=(-0.47, 1.505, 0.27))
  | add(box(0.18, 0.12, 0.14, at=(0.47, 1.505, 0.27)))""",
        "tl_pocket_code": """_tl_pockets = box(0.13, 0.09, 0.18, at=(-0.52, -1.525, 0.25))
  | add(box(0.13, 0.09, 0.18, at=(0.52, -1.525, 0.25)))""",
        "grille_black_code": """_lv = box(0.02, 0.16, 0.012)
grille_black = (_lv | move(-0.668, -1.18, 0.36))
  | add(_lv, at=[(-0.668, -1.18, 0.30 + i * 0.024) for i in range(4)])
  | add(_lv, at=[(0.668, -1.18, 0.30 + i * 0.024) for i in range(4)])
  | smooth(16) | mat("grille_black", color=(0.06, 0.06, 0.07), metallic=0.1, roughness=0.72)""",
        "chrome_trim_code": """_hl_bez = box(0.185, 0.028, 0.145) | cut(box(0.145, 0.06, 0.108, at=(0,0,0)))
_chrome_base = box(0.15, 0.02, 0.044, at=(0, 1.529, 0.29))
  | add(_hl_bez | move(-0.47, 1.523, 0.27))
  | add(_hl_bez | move(0.47, 1.523, 0.27))""",
        "rubber_trim_code": """_rubber_base = box(0.04, 0.08, 0.04, at=(0, 1.57, 0.06))""",
        "front_signals_code": """_fs = box(0.115, 0.032, 0.044) | bevel(sharp, 0.005, segs=1)
front_signals = (_fs | move(-0.47, 1.523, 0.165)) | add(_fs | move(0.47, 1.523, 0.165))
  | smooth(24) | mat("amber", color=(0.95, 0.46, 0.05), metallic=0.04, roughness=0.18)""",
        "hl_code": """hl_body = box(0.155, 0.048, 0.115) | cut(box(0.128, 0.034, 0.092, at=(0, 0.015, 0)))
  | smooth(24) | mat("chrome", color=(0.90, 0.92, 0.94), metallic=0.92, roughness=0.10)
hl_lens = box(0.124, 0.016, 0.088, at=(0, 0.018, 0))
  | smooth(24) | mat("headlight", color=(1.0, 0.84, 0.52), metallic=0.08, roughness=0.08)""",
        "tl_code": """tl_body = box(0.115, 0.038, 0.165) | cut(box(0.092, 0.028, 0.138, at=(0, -0.014, 0)))
  | smooth(24) | mat("chrome", color=(0.90, 0.92, 0.94), metallic=0.92, roughness=0.10)
tl_lens = box(0.088, 0.018, 0.134, at=(0, -0.016, 0))
  | smooth(24) | mat("taillight_red", color=(0.86, 0.12, 0.05), metallic=0.05, roughness=0.18)""",
    },
]


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--render", action="store_true")
    parser.add_argument("--export", action="store_true")
    parser.add_argument("--cars", nargs="*", help="Filter car IDs")
    args = parser.parse_args()

    os.makedirs(RENDER_DIR, exist_ok=True)
    selected = [c for c in CARS if not args.cars or c["id"] in args.cars]

    all_ok = True
    for spec in selected:
        cid = spec["id"]
        sculta_path = generate_car_sculta(spec)
        print(f"[SCULTA] Wrote {sculta_path}")

        if args.render:
            png_path = os.path.join(RENDER_DIR, f"{cid}_quad.png")
            if not render_preview(sculta_path, png_path, view="quad", size=1024):
                all_ok = False
            f_png = os.path.join(RENDER_DIR, f"{cid}_back.png")
            render_preview(sculta_path, f_png, view="back", size=768)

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
                ("dashboard",          os.path.join(out_dir, f"{cid}_Dashboard.obj")),
                ("seats",              os.path.join(out_dir, f"{cid}_Seats.obj")),
                ("tire_proto",         os.path.join(out_dir, f"{cid}_WheelTire.obj")),
                ("rim_proto",          os.path.join(out_dir, f"{cid}_WheelRim.obj")),
                ("hubcap_proto",       os.path.join(out_dir, f"{cid}_WheelHubcap.obj")),
                ("engine_bay",         os.path.join(out_dir, f"{cid}_EngineBay.obj")),
                ("engine_bay_details", os.path.join(out_dir, f"{cid}_EngineBayDetails.obj")),
                ("trunk_bay",          os.path.join(out_dir, f"{cid}_TrunkBay.obj")),
                ("spare_wheel",        os.path.join(out_dir, f"{cid}_SpareWheel.obj")),
                ("hl_body",            os.path.join(LIGHTS_MODELS_ROOT, f"Headlight_{cid}.obj")),
                ("hl_lens",            os.path.join(LIGHTS_MODELS_ROOT, f"Headlight_Lens_{cid}.obj")),
                ("tl_body",            os.path.join(LIGHTS_MODELS_ROOT, f"Taillight_{cid}.obj")),
                ("tl_lens",            os.path.join(LIGHTS_MODELS_ROOT, f"Taillight_Lens_{cid}.obj")),
            ]
            for expr, dst in exports:
                if not export_part(src, expr, dst):
                    all_ok = False

    sys.exit(0 if all_ok else 1)


if __name__ == "__main__":
    main()
