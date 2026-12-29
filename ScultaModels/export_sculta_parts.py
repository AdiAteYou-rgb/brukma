#!/usr/bin/env python3
"""Export named Sculta parts to Unity-convention OBJ files ((-x, z, y) transform).

Determinant of (x, y, z) -> (-x, z, y) is +1, preserving winding.
Unity's OBJ importer flips X back, yielding (X_sculta, Z_sculta, Y_sculta) = (Right, Up, Forward).
"""
import argparse
import os
import subprocess
import sys
import tempfile


def transform_obj_to_unity(src_path: str, dst_path: str, planar_uv_xy: bool = False) -> tuple[int, int]:
    os.makedirs(os.path.dirname(dst_path), exist_ok=True)
    verts = []
    normals = []
    faces = []
    other_lines = []
    with open(src_path, "r", encoding="utf-8") as f:
        for line in f:
            if line.startswith("v "):
                parts = line.split()
                if len(parts) >= 4:
                    x, y, z = float(parts[1]), float(parts[2]), float(parts[3])
                    verts.append((-x, z, y))
                    continue
            elif line.startswith("vn "):
                parts = line.split()
                if len(parts) >= 4:
                    nx, ny, nz = float(parts[1]), float(parts[2]), float(parts[3])
                    normals.append((-nx, nz, ny))
                    continue
            elif line.startswith("f "):
                faces.append(line.split()[1:])
                continue
            elif line.startswith("vt "):
                if not planar_uv_xy:
                    other_lines.append(line)
                continue
            other_lines.append(line)

    out_lines = list(other_lines)
    for vx, vy, vz in verts:
        out_lines.append(f"v {vx:.6f} {vy:.6f} {vz:.6f}\n")

    if planar_uv_xy and verts:
        xs = [v[0] for v in verts]
        ys = [v[1] for v in verts]
        min_x, max_x = min(xs), max(xs)
        min_y, max_y = min(ys), max(ys)
        span_x = max(max_x - min_x, 1e-6)
        span_y = max(max_y - min_y, 1e-6)
        for vx, vy, _ in verts:
            # Unity flips X back (-x_obj -> x_unity). Using (vx - min_x)/span_x yields
            # u=1 on viewer's left and u=0 on viewer's right (true horizontal mirror flip!).
            u = (vx - min_x) / span_x
            v = (vy - min_y) / span_y
            out_lines.append(f"vt {u:.6f} {v:.6f}\n")

    for nx, ny, nz in normals:
        out_lines.append(f"vn {nx:.6f} {ny:.6f} {nz:.6f}\n")

    for tokens in faces:
        if planar_uv_xy:
            new_toks = []
            for tok in tokens:
                segs = tok.split("/")
                vi = segs[0]
                if len(segs) >= 3 and segs[2]:
                    new_toks.append(f"{vi}/{vi}/{segs[2]}")
                else:
                    new_toks.append(f"{vi}/{vi}")
            out_lines.append("f " + " ".join(new_toks) + "\n")
        else:
            out_lines.append("f " + " ".join(tokens) + "\n")

    with open(dst_path, "w", encoding="utf-8", newline="\n") as f:
        f.writelines(out_lines)
    return len(verts), len(faces)


def export_part(base_source: str, part_expr: str, dst_path: str, sculta_cmd: str = "sculta", planar_uv_xy: bool = False) -> bool:
    script = f"{base_source}\n\nexport_target = {part_expr}\n"
    with tempfile.NamedTemporaryFile(suffix=".obj", delete=False) as tmp:
        tmp_path = tmp.name
    try:
        proc = subprocess.run(
            [sculta_cmd, "eval", "--strict", "--out", tmp_path, "-"],
            input=script,
            text=True,
            capture_output=True,
            encoding="utf-8",
            shell=(os.name == "nt"),
        )
        if proc.returncode != 0:
            print(f"FAIL [{os.path.basename(dst_path)}] (exit {proc.returncode}):")
            if proc.stdout.strip():
                print("  STDOUT:", proc.stdout.strip()[:600])
            if proc.stderr.strip():
                print("  STDERR:", proc.stderr.strip()[:600])
            return False
        v, fc = transform_obj_to_unity(tmp_path, dst_path, planar_uv_xy=planar_uv_xy)
        uv_tag = " [planar_uv_xy]" if planar_uv_xy else ""
        print(f"OK   [{os.path.basename(dst_path)}] V={v} F={fc}{uv_tag}")
        return True
    finally:
        if os.path.exists(tmp_path):
            try:
                os.remove(tmp_path)
            except OSError:
                pass


def render_preview(sculta_file: str, out_png: str, view: str = "quad", size: int = 1024, sculta_cmd: str = "sculta") -> bool:
    os.makedirs(os.path.dirname(out_png), exist_ok=True)
    proc = subprocess.run(
        [sculta_cmd, "render", "--scene", "--view", view, "--size", str(size), "--out", out_png, sculta_file],
        text=True,
        capture_output=True,
        encoding="utf-8",
        shell=(os.name == "nt"),
    )
    if proc.returncode != 0:
        print(f"FAIL RENDER [{out_png}]: {proc.stderr.strip()[:600]}")
        return False
    print(f"RENDER OK [{out_png}]")
    return True


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("sculta_file")
    parser.add_argument("--manifest", help="Lines of 'part_expr=output_obj_path'")
    parser.add_argument("--preview", help="Output PNG path for quad preview")
    parser.add_argument("--size", type=int, default=1024)
    parser.add_argument("--view", default="quad")
    args = parser.parse_args()

    with open(args.sculta_file, "r", encoding="utf-8") as f:
        base_source = f.read()

    ok = True
    if args.manifest:
        with open(args.manifest, "r", encoding="utf-8") as f:
            for raw in f:
                line = raw.strip()
                if not line or line.startswith("#"):
                    continue
                expr, dst = line.split("=", 1)
                dst = dst.strip()
                planar = False
                if dst.endswith(":planar_uv_xy"):
                    planar = True
                    dst = dst[: -len(":planar_uv_xy")].strip()
                if not export_part(base_source, expr.strip(), dst, planar_uv_xy=planar):
                    ok = False

    if args.preview:
        if not render_preview(args.sculta_file, args.preview, view=args.view, size=args.size):
            ok = False

    sys.exit(0 if ok else 1)


if __name__ == "__main__":
    main()
