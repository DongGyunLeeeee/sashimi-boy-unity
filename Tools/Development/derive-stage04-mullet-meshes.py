"""Recreate the four compact Stage4 OBJ inputs from the exact owner-provided FBXs.

Run with Python 3.11 or newer. Input contents are verified before parsing. The
command writes only to a fresh output directory and does not edit Unity assets.
"""
from __future__ import annotations

import argparse
import array
import hashlib
import json
import math
import mmap
import pathlib
import struct
import zlib

MANIFEST = pathlib.Path(__file__).resolve().parents[2] / "Docs/Development/STAGE04_MULLET_ASSETS.json"

MAGIC = b"Kaydara FBX Binary  \x00\x1a\x00"
ARRAY_TYPES = {"d": "d", "f": "f", "i": "i", "l": "q", "b": "b"}
SCALARS = {"Y": "<h", "C": "<?", "I": "<i", "F": "<f", "D": "<d", "L": "<q"}


def inspect(path: pathlib.Path, consume=None):
    with path.open("rb") as stream, mmap.mmap(stream.fileno(), 0, access=mmap.ACCESS_READ) as buf:
        if buf[:23] != MAGIC:
            raise ValueError("Unsupported FBX input")
        version, = struct.unpack_from("<I", buf, 23)
        record = struct.Struct("<QQQB" if version >= 7500 else "<IIIB")

        def children(start, stop):
            offset = start
            while offset + record.size <= stop:
                end, count, length, namesize = record.unpack_from(buf, offset)
                if end == 0:
                    break
                prop_start = offset + record.size + namesize
                child_start = prop_start + length
                if not offset < prop_start <= child_start <= end <= stop:
                    raise ValueError("Invalid FBX element bounds")
                name = buf[offset + record.size:prop_start].decode("ascii")
                yield name, prop_start, child_start, end, count
                offset = end

        def props(node, arrays=False):
            _, p, end, _, count = node
            values = []
            for _ in range(count):
                t = chr(buf[p])
                p += 1
                if t in SCALARS:
                    fmt = SCALARS[t]
                    values.append(struct.unpack_from(fmt, buf, p)[0])
                    p += struct.calcsize(fmt)
                elif t in {"S", "R"}:
                    n, = struct.unpack_from("<I", buf, p)
                    p += 4
                    endtext = p + n
                    values.append(buf[p:endtext].decode("utf-8", "replace") if t == "S" else None)
                    p = endtext
                elif t in ARRAY_TYPES:
                    cnt, compression, n = struct.unpack_from("<III", buf, p)
                    p += 12
                    if cnt > 40_000_000 or compression not in (0, 1) or p + n > end:
                        raise ValueError("Invalid FBX array shape")
                    if arrays:
                        data = array.array(ARRAY_TYPES[t])
                        required = cnt * data.itemsize
                        chunk = buf[p:p+n]
                        decoded = zlib.decompressobj().decompress(chunk, required + 1) if compression else chunk
                        if len(decoded) != required:
                            raise ValueError("Invalid FBX payload length")
                        data.frombytes(decoded)
                        values.append(data)
                    else:
                        values.append({"count": cnt})
                    p += n
                else:
                    raise ValueError(f"Unexpected FBX property {t!r}")
            if p != end:
                raise ValueError("FBX property length disagrees with header")
            return values

        def nested(node):
            return list(children(node[2], node[3]))

        top = {x[0]: x for x in children(27, len(buf))}
        globals_ = {}
        if "GlobalSettings" in top:
            for prop_set in nested(top["GlobalSettings"]):
                if prop_set[0] == "Properties70":
                    for element in nested(prop_set):
                        p = props(element)
                        if p and p[0] in {"UpAxis", "UpAxisSign", "FrontAxis", "FrontAxisSign", "CoordAxis", "CoordAxisSign", "UnitScaleFactor"}:
                            globals_[p[0]] = p[4:]
        meshes = []
        models = []
        for node in nested(top["Objects"]):
            if node[0] == "Model":
                model = {"name": props(node)[1], "transform": {}}
                for pset in nested(node):
                    if pset[0] != "Properties70":
                        continue
                    for element in nested(pset):
                        p = props(element)
                        if p and p[0] in {"Lcl Translation", "Lcl Rotation", "Lcl Scaling"}:
                            model["transform"][p[0]] = p[4:]
                models.append(model)
            if node[0] != "Geometry":
                continue
            geom = {child[0]: child for child in nested(node)}
            if "Vertices" not in geom or "PolygonVertexIndex" not in geom:
                continue
            vertices = props(geom["Vertices"], arrays=True)[0]
            if len(vertices) % 3:
                raise ValueError("Partial geometry vertex")
            bounds = []
            for dim in range(3):
                axis = vertices[dim::3]
                lo, hi = min(axis), max(axis)
                bounds.append({"Min": lo, "Max": hi, "Size": hi-lo})
                del axis
            source_vertices = len(vertices) // 3

            indices = props(geom["PolygonVertexIndex"], arrays=True)[0]
            polygons, triangles, size = 0, 0, 0
            for idx in indices:
                if (idx if idx >= 0 else ~idx) >= source_vertices:
                    raise ValueError("Polygon references missing vertex")
                size += 1
                if idx < 0:
                    if size < 3:
                        raise ValueError("Malformed polygon")
                    paragraphs = size - 2
                    triangles += paragraphs
                    polygons += 1
                    size = 0
            if size:
                raise ValueError("Unterminated polygon")

            mesh = {"Vertices": source_vertices, "Polygons": polygons, "Triangles": triangles, "Bounds": bounds}
            uv = geom.get("LayerElementUV")
            if uv:
                mesh["UV"] = {child[0]: props(child) for child in nested(uv) if child[0] in ("MappingInformationType","ReferenceInformationType","UV","UVIndex")}
            if consume is not None:
                uv_children = {c[0]: c for c in nested(uv)}
                if props(uv_children["MappingInformationType"])[0] != "ByPolygonVertex" or props(uv_children["ReferenceInformationType"])[0] != "IndexToDirect":
                    raise ValueError("Indexed polygon-corner UVs required")
                consume(vertices, indices, props(uv_children["UV"], arrays=True)[0], props(uv_children["UVIndex"], arrays=True)[0], bounds)
            meshes.append(mesh)
        if not meshes:
            raise ValueError("No valid polygon meshes")
        return {"File": path.name, "Bytes": path.stat().st_size, "FbxVersion": version, "Axis": globals_, "Meshes": meshes, "Models": models}


SPECS = {
    # Proper rotations. Working axes: X width, Y up, Z longitudinal.
    "Whole": (126, .70, ((1, 1), (2, 1), (0, 1))),
    "Head": (72, .22, ((1, 1), (2, 1), (0, 1))),
    "Fillet": (120, .47, ((1, 1), (2, 1), (0, 1))),
    "Slice": (32, .065, ((2, 1), (0, 1), (1, 1))),
}


def file_sha(path):
    with open(path, "rb") as src:
        return hashlib.file_digest(src, "sha256").hexdigest()


def reduce_geometry(vertices, polygon_indices, uv, uv_indices, bounds, role, output):
    cells, length, axes = SPECS[role]
    if len(uv) % 2 or len(polygon_indices) != len(uv_indices) or len(polygon_indices) % 3:
        raise ValueError(f"Unexpected corner data: {role}")
    original_triangles = len(polygon_indices) // 3
    origin = [(b["Min"] + b["Max"])*.5 for b in bounds]
    span = max(b["Size"] for b in bounds)
    grid = cells / span
    scale = length / bounds[axes[2][0]]["Size"]

    mapping = array.array("I")
    clusters = {}
    sums = []
    for i in range(0, len(vertices), 3):
        a, b, c = (vertices[i+j] - origin[j] for j in range(3))
        cell = (math.floor(a*grid), math.floor(b*grid), math.floor(c*grid))
        index = clusters.get(cell)
        if index is None:
            index = len(sums)
            clusters[cell] = index
            sums.append([a, b, c, 1])
        else:
            s = sums[index]
            s[0] += a
            s[1] += b
            s[2] += c
            s[3] += 1
        mapping.append(index)
    points = [tuple(q[axis]*sign*scale/q[3] for axis,sign in axes) for q in sums]

    faces = []
    seen = set()
    for i in range(0, len(polygon_indices), 3):
        p, q, r = polygon_indices[i], polygon_indices[i+1], polygon_indices[i+2]
        if p < 0 or q < 0 or r >= 0:
            raise ValueError("Triangulated FBX expected")
        a, b, c = mapping[p], mapping[q], mapping[~r]
        if a == b or a == c or b == c:
            continue
        key = tuple(sorted((a,b,c)))
        if key in seen:
            continue
        seen.add(key)
        faces.append((a, b, c, uv_indices[i], uv_indices[i+1], uv_indices[i+2]))
    if len(faces) < 100 or len(faces) >= original_triangles:
        raise ValueError(f"Geometry reduction did not preserve a useful smaller mesh: {role}")

    used = sorted({p for f in faces for p in f[:3]})
    normal_sum = [[0.,0.,0.] for _ in points]
    edges = {}
    for a,b,c,_,_,_ in faces:
        for p,q in ((a,b),(b,c),(c,a)):
            edge = min(p,q),max(p,q)
            edges[edge]=edges.get(edge,0)+1
        u = [points[b][j]-points[a][j] for j in range(3)]
        v = [points[c][j]-points[a][j] for j in range(3)]
        n = u[1]*v[2]-u[2]*v[1], u[2]*v[0]-u[0]*v[2], u[0]*v[1]-u[1]*v[0]
        for p in a,b,c:
            for j in range(3):
                normal_sum[p][j]+=n[j]
    used_uvs = sorted({p for f in faces for p in f[3:]})
    if not used_uvs or used_uvs[0] < 0 or 2*used_uvs[-1]+1 >= len(uv):
        raise ValueError("Invalid indexed texture coordinate")
    vindex = {original: i+1 for i,original in enumerate(used)}
    tindex = {original: i+1 for i,original in enumerate(used_uvs)}
    with output.open("w", encoding="utf-8", newline="\n") as f:
        f.write(f"# Geometry derived from verified Stage4 original. Role {role}.\no {role}\n")
        for p in used:
            f.write("v {:.7f} {:.7f} {:.7f}\n".format(*points[p]))
        for p in used_uvs:
            f.write(f"vt {uv[p*2]:.7f} {uv[p*2+1]:.7f}\n")
        for p in used:
            n = normal_sum[p]
            norm = math.sqrt(sum(x*x for x in n))
            vals = tuple(x/norm for x in n) if norm else (0.,1.,0.)
            f.write("vn {:.7f} {:.7f} {:.7f}\n".format(*vals))
        f.write("s 1\n")
        for a,b,c,ta,tb,tc in faces:
            f.write("f "+" ".join(f"{vindex[p]}/{tindex[t]}/{vindex[p]}" for p,t in ((a,ta),(b,tb),(c,tc)))+"\n")
    result = {
        "obj": output.name, "bytes": output.stat().st_size,
        "sha256": file_sha(output), "vertices": len(used), "triangles": len(faces),
        "boundsMetres": [{"min": min(points[p][dim] for p in used), "max": max(points[p][dim] for p in used)} for dim in range(3)],
        "uvCornerReferences": 3*len(faces),
        "openEdges": sum(n==1 for n in edges.values()), "nonManifoldEdges": sum(n>2 for n in edges.values())
    }
    return result

def main():
    arguments = argparse.ArgumentParser(description=__doc__)
    arguments.add_argument("--whole", type=pathlib.Path, required=True, help="Path to the original whole-fish FBX")
    arguments.add_argument("--parts", type=pathlib.Path, required=True, help="Folder containing Head, Fillet and Slice directories")
    arguments.add_argument("--output", type=pathlib.Path, required=True, help="New directory for OBJ inputs")
    args = arguments.parse_args()

    manifest = json.loads(MANIFEST.read_text(encoding="utf-8"))
    expected = manifest["derivedMeshes"]
    args.output.mkdir(parents=True, exist_ok=False)
    for role, spec in expected.items():
        source = args.whole if role == "Whole" else args.parts / role / spec["source"]
        if file_sha(source) != spec["sourceSha256"]:
            raise ValueError(f"Original {role} FBX does not match the recorded SHA-256: {source}")
        destination = args.output / spec["obj"]
        result = None

        def consume(vertices, indices, uv, uv_indices, bounds):
            nonlocal result
            if result is not None:
                raise ValueError(f"Expected one mesh for {role}")
            result = reduce_geometry(vertices, indices, uv, uv_indices, bounds, role, destination)

        inspect(source, consume)
        if result is None or result["sha256"] != spec["sha256"]:
            raise ValueError(f"Derived {role} OBJ does not match the checked-in SHA-256")
        print(f"{role}: {result['vertices']} vertices, {result['triangles']} triangles, SHA-256 verified", flush=True)


if __name__ == "__main__":
    main()
