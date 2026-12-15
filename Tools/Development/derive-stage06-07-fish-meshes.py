"""Rebuild the Stage06/07 OBJ inputs using Python 3.11+ and NumPy.

Inputs: <sources>/Stage06 or Stage07/<role>/<exact filename>.
A fresh output directory is required. All FBX, JPEG and output hashes are checked.
"""
import argparse
import json
from pathlib import Path
import runpy

import numpy as np


HERE = Path(__file__).resolve().parent
MANIFEST = HERE.parents[1] / "Docs/Development/STAGE06_07_FISH_ASSETS.json"
# A private copy of the Stage05 module shares its position clustering, UV-corner
# preservation, normal reconstruction and FBX reader without invoking its CLI.
mesher = runpy.run_path(str(HERE / "derive-stage05-mackerel-meshes.py"))
sha = mesher["sha"]


def derive(source, target, spec):
    """Configure only this isolated module instance. Do not touch older OBJ inputs."""
    result = {}
    key = f"{target.parent.name}_{target.stem}"
    mesher["SPECS"][key] = (spec["voxelResolution"], spec["lengthMetres"],
                            spec["axes"], spec["thicknessFit"])

    def convert(vertices, poly, uv, ids, bounds):
        if result:
            raise ValueError(f"Multiple FBX geometries in {source.name}")
        # Supplied pieces use independent framing. Align the diagonal Lower strip
        # around the source Z axis before clustering, then fit broad parts to
        # their host. Neither operation changes triangle winding or corner UVs.
        slope = spec.get("alignSlope", 0)
        width = spec.get("widthFit", 1)
        if slope or width != 1:
            points = np.asarray(vertices).reshape(-1, 3).copy()
            if slope:
                x, y = points[:, 0].copy(), points[:, 1].copy()
                divisor = np.sqrt(1 + slope ** 2)
                points[:, 0] = (x - slope * y) / divisor
                points[:, 1] = (y + slope * x) / divisor
            if width <= 0:
                raise ValueError(f"Invalid width for {target}")
            points[:, abs(spec["axes"][0]) - 1] *= width
            vertices = points.reshape(-1)
        if spec.get("reverseWinding"):
            # The zero-thickness-looking dorsal peel is a closed shell whose
            # source faces point inward. Reverse both position and UV references.
            poly = np.asarray(poly).reshape(-1, 3)[:, [1, 0, 2]].reshape(-1)
            ids = np.asarray(ids).reshape(-1, 3)[:, [1, 0, 2]].reshape(-1)
        result.update(mesher["simplify"](vertices, poly, uv, ids, bounds, key, target))

    mesher["inspect"](source, convert)
    # Use this stage's object name and header, retaining all serialized geometry.
    _, _, geometry = target.read_bytes().split(b"\n", 2)
    target.write_bytes(f"# {target.parent.name} original UV corners, dimensions in metres\no {target.stem}\n"
                       .encode("ascii") + geometry)
    result.update(sha256=sha(target), bytes=target.stat().st_size)
    return result


def triangulate_rim(edges):
    """Triangulate the fixed cut's concave outline, including small voids.

    Several cross-sections touch at single vertices. Connect visible vertices
    inside the even-odd contour first, then enumerate bounded triangular faces.
    """
    from math import atan2

    corners = {}
    def key(point):
        xy = tuple(int(round(x * 1e7)) for x in point[:2])
        corners[xy] = np.concatenate((point[:5], [0., 0., 1.]))
        return xy

    rim = [(key(a), key(b)) for a, b in edges]
    links = {tuple(sorted(edge)) for edge in rim}
    points = sorted(corners)

    def area(a, b, c):
        return (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])

    def inside(x, y):
        crossings = 0
        for a, b in rim:
            if (a[1] > y) != (b[1] > y) and (area(a, b, (x, y)) > 0) == (b[1] > a[1]):
                crossings += 1
        return crossings % 2

    def crosses(a, b, c, d):
        return (area(a, b, c) * area(a, b, d) < 0 and
                area(c, d, a) * area(c, d, b) < 0)

    candidates = (((a[0] - b[0]) ** 2 + (a[1] - b[1]) ** 2, a, b)
                  for i, a in enumerate(points) for b in points[:i])
    for _, a, b in sorted(candidates):
        if (b, a) in links or not inside((a[0] + b[0]) / 2, (a[1] + b[1]) / 2):
            continue
        if any(b < c < a and area(a, b, c) == 0 for c in points):
            continue
        if not any(crosses(a, b, c, d) for c, d in links):
            links.add((b, a))

    for a in points:
        adjacent = [v if u == a else u for u, v in links if u == a or v == a]
        adjacent.sort(key=lambda p: atan2(p[1] - a[1], p[0] - a[0]))
        for b, c in zip(adjacent, adjacent[1:] + adjacent[:1]):
            if a >= min(b, c) or area(a, b, c) <= 0 or tuple(sorted((b, c))) not in links:
                continue
            if inside((a[0] + b[0] + c[0]) / 3, (a[1] + b[1] + c[1]) / 3):
                yield corners[a], corners[b], corners[c]


def derive_tail(source, target):
    """Cut the tail from the supplied headless sole. Retain each outer UV seam."""
    positions, textures, normals, triangles = [], [], [], []
    with source.open(encoding="ascii") as obj:
        for line in obj:
            kind, *data = line.split()
            if kind in ("v", "vt", "vn"):
                table = {"v": positions, "vt": textures, "vn": normals}[kind]
                table.append(np.array(data, dtype=float))
            elif kind == "f":
                triangles.append([[int(i) - 1 for i in ref.split("/")] for ref in data])

    # The source is centred, 0.540 m long. Preserve 0.110 m from the tail end.
    plane = -.160
    facets, contour = [], []
    for tri in triangles:
        if all(positions[p][2] > plane for p, _, _ in tri):
            continue
        corners = [np.concatenate((positions[p], textures[t], normals[n])) for p, t, n in tri]
        polygon = []
        for a, b in zip(corners, corners[1:] + corners[:1]):
            if a[2] <= plane:
                polygon.append(a)
            if (a[2] <= plane) != (b[2] <= plane):
                c = a + (b - a) * ((plane - a[2]) / (b[2] - a[2]))
                c[2] = plane
                c[5:] /= max(1e-12, np.linalg.norm(c[5:]))
                polygon.append(c)
        if len(polygon) >= 3:
            facets.extend((polygon[0], polygon[i], polygon[i + 1]) for i in range(1, len(polygon) - 1))
            for a, b in zip(polygon, polygon[1:] + polygon[:1]):
                if a[2] == plane and b[2] == plane:
                    contour.append((b, a))  # cap winding opposes the exterior

    cap = list(triangulate_rim(contour))
    facets.extend(cap)

    data = np.array(facets).reshape(-1, 8)
    xyz = data[:, :3]
    offset = (xyz.min(axis=0) + xyz.max(axis=0)) / 2
    xyz -= offset
    vertices, indices = np.unique(np.round(data, 7), axis=0, return_inverse=True)
    faces = indices.reshape(-1, 3) + 1
    with target.open("w", encoding="ascii", newline="\n") as f:
        f.write("# Stage07 derived from Headless.obj, z <= -0.160 metres\no Tail\n")
        np.savetxt(f, vertices[:, :3], fmt="v %.7f %.7f %.7f")
        np.savetxt(f, vertices[:, 3:5], fmt="vt %.7f %.7f")
        np.savetxt(f, vertices[:, 5:], fmt="vn %.7f %.7f %.7f")
        for face in faces:
            f.write("f " + " ".join(f"{v}/{v}/{v}" for v in face) + "\n")
    _, welded = np.unique(vertices[:, :3], axis=0, return_inverse=True)
    tris = welded.reshape(-1)[faces - 1]
    edges = np.vstack([tris[:, (a, b)] for a, b in ((0, 1), (1, 2), (2, 0))])
    _, counts = np.unique(np.sort(edges, axis=1), axis=0, return_counts=True)
    if np.any(counts == 1) or not np.isclose(np.ptp(xyz[:, 2]), .110):
        raise ValueError("The sole tail must be closed and .110 m long.")
    return {
        "obj": target.name, "sha256": sha(target), "bytes": target.stat().st_size,
        "source": source.name, "sourceSha256": sha(source), "textureRole": "Headless",
        "cutZMetres": plane, "offsetInHeadlessMetres": offset.round(7).tolist(),
        "boundsMetres": [{"min": float(x.min()), "max": float(x.max())} for x in vertices[:, :3].T],
        "vertices": len(vertices), "triangles": len(faces), "capTriangles": len(cap),
        "openEdges": int((counts == 1).sum()), "nonManifoldEdges": int((counts > 2).sum()),
    }


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("sources", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    args.output.mkdir(parents=True, exist_ok=False)
    manifest = json.loads(MANIFEST.read_text(encoding="utf-8"))
    for spec in manifest["models"]:
        stage, role = f"Stage{spec['stage']:02d}", spec["role"]
        dest = args.output / stage
        dest.mkdir(exist_ok=True)
        target = dest / spec["obj"]
        if stage == "Stage07" and role == "Tail":
            result = derive_tail(dest / "Headless.obj", target)
        else:
            directory = args.sources / stage / role
            for key in ("source", "texture"):
                path = directory / spec[key]
                if path.name not in {p.name for p in directory.iterdir()} or sha(path) != spec[key + "Sha256"]:
                    raise ValueError(f"Wrong source filename or bytes for {path}")
            result = derive(directory / spec["source"], target, spec)
        if result["sha256"] != spec["sha256"]:
            raise ValueError(f"Derived bytes changed for {stage}/{role}")
        print(stage, role, result["triangles"], result["sha256"], flush=True)


if __name__ == "__main__":
    main()
