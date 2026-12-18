"""Generate the original low-poly Runity boat hull. Usage: python build_boat.py <output.obj>"""

import math
import pathlib
import sys


def build():
    vertices, normals, faces = [], [], []
    indices = {}

    def vertex(point):
        point = tuple(round(v, 6) for v in point)
        if point not in indices:
            indices[point] = len(vertices) + 1
            vertices.append(point)
        return indices[point]

    def normal(points):
        n = [0.0, 0.0, 0.0]
        for a, b in zip(points, points[1:] + points[:1]):
            n[0] += (a[1] - b[1]) * (a[2] + b[2])
            n[1] += (a[2] - b[2]) * (a[0] + b[0])
            n[2] += (a[0] - b[0]) * (a[1] + b[1])
        length = math.sqrt(sum(x * x for x in n))
        return tuple(x / length for x in n)

    def face(points, outward):
        n = normal(points)
        if sum(a * b for a, b in zip(n, outward)) < 0:
            points = list(reversed(points))
            n = tuple(-x for x in n)
        ids = [vertex(p) for p in points]
        normals.append(n)
        faces.append((ids, len(normals)))

    sections = [(-2.40, .75, .45, -.48), (-1.40, 1.05, .45, -.55),
                (.90, 1.00, .45, -.55), (2.00, .52, .52, -.38), (2.55, .05, .58, -.15)]
    outer = [[(-w, top, z), (-w * .8, -.10, z), (0, bottom, z),
              (w * .8, -.10, z), (w, top, z)] for z, w, top, bottom in sections]
    directions = [(-1, 0, 0), (-1, -1, 0), (1, -1, 0), (1, 0, 0)]
    for a, b in zip(outer, outer[1:]):
        for i, direction in enumerate(directions):
            face([a[i], a[i + 1], b[i + 1], b[i]], direction)
    face(outer[0], (0, 0, -1))
    face(outer[-1], (0, 0, 1))

    inner = []
    for z, w, top in [(-2.30, .65, .45), (-1.40, .94, .45), (.80, .89, .45)]:
        inner.append([(-w, top, z), (-w * .65, -.20, z),
                      (w * .65, -.20, z), (w, top, z)])
    for i, (a, b) in enumerate(zip(inner, inner[1:])):
        face([outer[i][0], outer[i + 1][0], b[0], a[0]], (0, 1, 0))
        face([outer[i][4], a[3], b[3], outer[i + 1][4]], (0, 1, 0))
        for j, direction in enumerate([(1, 0, 0), (0, 1, 0), (-1, 0, 0)]):
            face([a[j], a[j + 1], b[j + 1], b[j]], direction)
    face([outer[0][0], outer[0][4], inner[0][3], inner[0][0]], (0, 1, 0))
    face(inner[0], (0, 0, 1))
    face(inner[-1], (0, 0, -1))
    face([inner[-1][0], inner[-1][3], outer[2][4], outer[2][0]], (0, 1, 0))
    for a, b in zip(outer[2:], outer[3:]):
        face([a[0], b[0], b[4], a[4]], (0, 1, 0))

    def box(lo, hi):
        x, y, z = lo
        X, Y, Z = hi
        p = [(x,y,z), (X,y,z), (X,Y,z), (x,Y,z), (x,y,Z), (X,y,Z), (X,Y,Z), (x,Y,Z)]
        for corners, direction in [
            ([0,1,2,3], (0,0,-1)), ([4,5,6,7], (0,0,1)),
            ([0,4,7,3], (-1,0,0)), ([1,5,6,2], (1,0,0)),
            ([0,1,5,4], (0,-1,0)), ([3,2,6,7], (0,1,0))
        ]:
            face([p[i] for i in corners], direction)

    for z, width in [(-1.40, .88), (.05, .85)]:
        box((-width, .13, z - .17), (width, .25, z + .17))
        for x in [-width * .67, width * .67]:
            box((x - .045, -.20, z - .10), (x + .045, .13, z + .10))

    lines = ["# Runity original boat hull, metres", "o Корпус"]
    lines += ["v " + " ".join(f"{v:.6f}" for v in p) for p in vertices]
    lines += ["vn " + " ".join(f"{v:.7f}" for v in n) for n in normals]
    lines += ["f " + " ".join(f"{i}//{n}" for i in ids) for ids, n in faces]
    return "\n".join(lines) + "\n"


if __name__ == "__main__":
    if len(sys.argv) != 2:
        raise SystemExit(__doc__)
    pathlib.Path(sys.argv[1]).write_text(build(), encoding="utf-8", newline="\n")
