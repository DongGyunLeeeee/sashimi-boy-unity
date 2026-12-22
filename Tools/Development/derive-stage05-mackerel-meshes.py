"""Rebuild the Stage05 editable OBJ inputs from the original, hash-pinned binary FBX models.

Python >=3.11 with NumPy. Run with the SourceOriginals directory followed by a new output directory.
The accompanying manifest specifies the exact FBX and JPEG files within each role folder.
"""
import argparse
import hashlib
import json
from pathlib import Path
import runpy

import numpy as np

# Share the original, read-only binary array decoder. No Stage04 command or asset is invoked.
HERE = Path(__file__).resolve().parent
MANIFEST = HERE.parents[1] / "Docs/Development/STAGE05_MACKEREL_ASSETS.json"
inspect = runpy.run_path(str(HERE / "derive-stage04-mullet-meshes.py"))["inspect"]

# Voxel resolution, longitudinal length in metres, oriented X/Y/Z axes, positive thickness fit.
# X spans the board, Y faces the player, Z points toward the head. Rows encode proper rotations.
# A side of the whole (source +Y) faces up. The separated fillet shows the opposite, flesh side.
# All components are independently normalized by the source exporter. The body left after both
# cuts is .70 - .17 - .12 = .41 m long and ~.094 m thick. Two ~.039 m sides and ~.016 m of
# bone fill that thickness. The fits are baked before computing normals, never on scene transforms.
SIDE = (3, 2, -1)
SPECS = {
    "Whole":       (130, .700, SIDE,         1.00),
    "Head":        ( 68, .170, SIDE,         1.00),
    "Headless":    (108, .530, SIDE,         1.00),
    "Tail":        ( 62, .120, SIDE,         1.00),
    "WithoutTail": (105, .410, SIDE,         1.00),
    "Guts":        ( 42, .090, (1, 2, 3),    1.00),
    "Fillet":      (112, .410, (-3, -2, -1), .42),
    "Bone":        (112, .410, (2, 3, 1),    .25),
    "Slice":       ( 44, .065, (1, 2, 3),    1.00),
}


def sha(path):
    with path.open("rb") as f:
        return hashlib.file_digest(f, "sha256").hexdigest()


def simplify(vertices, poly, tex, tex_ids, bounds, role, target):
    cells, length, axes, thickness = SPECS[role]
    rotation = np.eye(3, dtype=int)[np.abs(axes) - 1] * np.sign(axes)[:, None]
    if round(np.linalg.det(rotation)) != 1:
        raise ValueError("Unexpected mirror transform")
    raw = np.asarray(vertices).reshape(-1, 3)
    uv = np.asarray(tex).reshape(-1, 2)
    face_ids = np.asarray(poly).reshape(-1, 3)
    uv_ids = np.asarray(tex_ids).reshape(-1, 3)
    if (len(face_ids) != len(uv_ids) or face_ids[:, :2].min() < 0 or face_ids[:, 2].max() >= 0
            or uv_ids.min() < 0 or uv_ids.max() >= len(uv) or not np.isfinite(uv).all()
            or not np.isfinite(raw).all()):
        raise ValueError(f"Invalid triangulation or texture coordinates in {role}")

    # Quantize spatial positions only. Each retained triangle keeps all three original FBX UVs.
    low, high = raw.min(axis=0), raw.max(axis=0)
    extent = (high - low).max()
    xyz = raw - .5 * (low + high)
    grid = np.floor(xyz * (cells / extent)).astype(np.int32)
    stride = cells + 3
    packed = (grid[:, 0] * stride + grid[:, 1]) * stride + grid[:, 2]
    _, cluster, counts = np.unique(packed, return_inverse=True, return_counts=True)
    cluster = cluster.reshape(-1).astype(np.int32)
    points = np.column_stack([np.bincount(cluster, weights=axis) / counts for axis in xyz.T])
    points = points[:, np.abs(axes) - 1] * np.sign(axes)
    points[:, 1] *= thickness
    ids = np.column_stack((cluster[face_ids[:, 0]], cluster[face_ids[:, 1]], cluster[~face_ids[:, 2]]))
    i, j, k = ids.T
    good = (i != j) & (j != k) & (k != i)

    # Collapsed tiny folds can leave coincident opposite triangles. Cancel opposite windings.
    grouped = {}
    for f in np.nonzero(good)[0]:
        a, b, c = (int(n) for n in ids[f])
        key = tuple(sorted((a, b, c)))
        positive = ((a > b) + (a > c) + (b > c)) % 2 == 0
        entry = grouped.setdefault(key, [0, None, None])
        entry[0] += 1 if positive else -1
        entry[1 if positive else 2] = f
    keep = [pos if count > 0 else neg for count, pos, neg in grouped.values() if count]
    if len(keep) < 100 or len(keep) >= len(face_ids):
        raise ValueError(f"Insufficient simplification or empty model in {role}")
    used, indices = np.unique(ids[keep], return_inverse=True)
    used_uv, corners = np.unique(uv_ids[keep], return_inverse=True)
    faces = indices.reshape(-1, 3)
    corners = corners.reshape(-1, 3)
    points = points[used]
    points -= .5 * (points.min(axis=0) + points.max(axis=0))
    points *= length / np.ptp(points[:, 2])
    points = np.round(points, 7)
    a, b, c = points[faces].transpose(1, 0, 2)
    face_normals = np.cross(b - a, c - a)
    normals = np.zeros_like(points)
    for corner in faces.T:
        np.add.at(normals, corner, face_normals)
    sizes = np.sqrt((normals * normals).sum(axis=1))
    normals[sizes == 0] = [0., 1., 0.]
    normals /= np.where(sizes == 0, 1., sizes)[:, None]
    with target.open("w", encoding="utf-8", newline="\n") as f:
        f.write(f"# Stage05 original UV corners, dimensions in metres\no {role}\n")
        np.savetxt(f, points, fmt="v %.7f %.7f %.7f")
        np.savetxt(f, uv[used_uv], fmt="vt %.7f %.7f")
        np.savetxt(f, normals, fmt="vn %.7f %.7f %.7f")
        f.write("s 1\n")
        for indices, texels in zip(faces + 1, corners + 1):
            f.write("f " + " ".join(f"{i}/{j}/{i}" for i, j in zip(indices, texels)) + "\n")
    edges = np.vstack([faces[:, [a,b]] for a,b in ((0,1),(1,2),(2,0))])
    _, incidence = np.unique(np.sort(edges, axis=1), axis=0, return_counts=True)
    return {
        "obj": target.name, "sha256": sha(target), "bytes": target.stat().st_size,
        "sourceTriangles": len(face_ids), "vertices": len(points), "triangles": len(faces),
        "axes": axes, "thicknessFit": thickness, "voxelResolution": cells,
        "boundsMetres": [{"min": float(i.min()), "max": float(i.max())} for i in points.T],
        "uvCornerReferences": int(faces.size), "openEdges": int((incidence == 1).sum()),
        "nonManifoldEdges": int((incidence > 2).sum())
    }


def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("sources", type=Path)
    ap.add_argument("output", type=Path)
    args = ap.parse_args()
    args.output.mkdir(parents=True, exist_ok=False)
    sources = json.loads(MANIFEST.read_text("utf-8"))["derivedMeshes"]
    results = {}
    for role in SPECS:
        original = sources[role]
        source = args.sources / role / original["source"]
        image = args.sources / role / original["texture"]
        if sha(source) != original["sourceSha256"] or sha(image) != original["textureSha256"]:
            raise ValueError(f"Check the original FBX and texture for {role}")

        def consume(v, i, uv, t, bounds):
            if role in results:
                raise ValueError(f"Multiple meshes found for {role}")
            result = simplify(v, i, uv, t, bounds, role, args.output / (role + ".obj"))
            if result["sha256"] != original["sha256"]:
                raise ValueError(f"Derived OBJ checksum mismatch for {role}")
            result.update({k: v for k, v in original.items() if k.startswith(("source", "texture"))})
            results[role] = result
        inspect(source, consume)
        r = results[role]
        print(role, r["sha256"], r["triangles"], r["openEdges"], r["nonManifoldEdges"], flush=True)
    (args.output / "mesh-inputs.json").write_text(json.dumps(results, indent=2) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()
