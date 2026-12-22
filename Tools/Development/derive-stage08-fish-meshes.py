"""Rebuild Stage08/role.obj from the Drive FBX and base colour pairs.

Run with Python 3.11+ and NumPy, a source root containing Stage08/<role>/,
and a new empty output path. No Unity installation is required.
"""
import argparse
import io
import json
from pathlib import Path
import runpy

import numpy as np


HERE = Path(__file__).resolve().parent
MANIFEST = HERE.parents[1] / "Docs/Development/STAGE08_FISH_ASSETS.json"
# Keep the binary decoder, clustering and UV corner rules identical to Stage05.
mesher = runpy.run_path(str(HERE / "derive-stage05-mackerel-meshes.py"))
sha = mesher["sha"]


def derive(source, target, spec):
    result = {}
    role = spec["role"]
    axes = spec["axes"]
    mesher["SPECS"][role] = (spec["voxelResolution"], spec["lengthMetres"],
                            axes, spec["thicknessFit"])

    def process(vertices, poly, uv, ids, bounds):
        if result:
            raise ValueError(f"Multiple FBX geometries in {source.name}")
        points = np.asarray(vertices).reshape(-1, 3).copy()
        # The scaler is pitched in the FBX. Rotate the handle onto its local +Z
        # axis, with the serrated working side facing the board (-Y).
        if role == "Scaler":
            slope = spec["handleSlopeXZ"]
            x, z = points[:, 0].copy(), points[:, 2].copy()
            norm = np.sqrt(1 + slope * slope)
            points[:, 0] = (x + slope * z) / norm
            points[:, 2] = (z - slope * x) / norm
        # Each original part is independently framed. Fit the matching contact
        # edges before clustering so the normals use the actual geometry.
        points[:, abs(axes[0]) - 1] *= spec["widthFit"]
        result.update(mesher["simplify"](points, poly, uv, ids, bounds, role, target))

    mesher["inspect"](source, process)
    if not result:
        raise ValueError(f"No mesh in {source.name}")
    _, _, geometry = target.read_bytes().split(b"\n", 2)
    if role == "Seojin":
        # The shared simplifier centres every model. Place the employee's pivot
        # at the soles and set stature via uniform scaling, retaining normals.
        rows, other = geometry.split(b"\nvt ", 1)
        xyz = np.loadtxt(io.BytesIO(rows), usecols=(1, 2, 3))
        xyz[:, 1] -= xyz[:, 1].min()
        xyz = np.round(xyz * (spec["heightMetres"] / xyz[:, 1].max()), 7)
        out = io.BytesIO()
        np.savetxt(out, xyz, fmt="v %.7f %.7f %.7f")
        geometry = out.getvalue() + b"vt " + other
        result["boundsMetres"] = [{"min": float(c.min()), "max": float(c.max())} for c in xyz.T]
    header = f"# Stage08 original UV corners, dimensions in metres\no {role}\n"
    target.write_bytes(header.encode("ascii") + geometry)
    result.update(sha256=sha(target), bytes=target.stat().st_size)
    return result


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("sources", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    dest = args.output / "Stage08"
    args.output.mkdir(parents=True, exist_ok=False)
    dest.mkdir()
    for spec in json.loads(MANIFEST.read_text(encoding="utf-8"))["models"]:
        role = spec["role"]
        directory = args.sources / "Stage08" / role
        for key in ("source", "texture"):
            path = directory / spec[key]
            if path.name not in {p.name for p in directory.iterdir()} or sha(path) != spec[key + "Sha256"]:
                raise ValueError(f"Wrong source filename or bytes for {path}")
        result = derive(directory / spec["source"], dest / spec["obj"], spec)
        if result["sha256"] != spec["sha256"]:
            raise ValueError(f"Derived bytes changed for Stage08/{role}")
        print(role, result["triangles"], result["sha256"], flush=True)


if __name__ == "__main__":
    main()
