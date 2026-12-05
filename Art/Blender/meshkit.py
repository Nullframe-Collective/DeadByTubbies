"""Small mesh builders for the Dead By Tubbies asset sources. Blender Z is up."""

import math
from pathlib import Path

import bpy
from mathutils import Vector

OLIVE, IRON, STEEL, CONCRETE, WOOD, OCHRE, RED, STAIN = range(8)
CHITIN, PLUSH, CERAMIC, SCALES, CLOTH, TEAL, BONE, LEATHER = range(8, 16)
AMBER, RED_LIGHT, BLUE, SCREEN = range(16, 20)
ROOT = Path(__file__).resolve().parents[1]


def materials():
    mat = bpy.data.materials.new("DBT_PBR")
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    link = mat.node_tree.links.new
    shader = nodes["Principled BSDF"]
    shader.inputs["Emission Strength"].default_value = 1.2

    def image(key, color_space, x, y):
        node = nodes.new("ShaderNodeTexImage")
        node.label = key
        node.image = bpy.data.images.load(str(ROOT / "Textures" / ("DBT_" + key + ".png")), check_existing=True)
        node.image.colorspace_settings.name = color_space
        node.location = (x, y)
        node.extension = 'EXTEND'
        return node.outputs["Color"]

    link(image("Albedo", "sRGB", -680, 420), shader.inputs["Base Color"])
    link(image("Roughness", "Non-Color", -680, 100), shader.inputs["Roughness"])
    link(image("Metallic", "Non-Color", -680, -220), shader.inputs["Metallic"])
    link(image("Emission", "sRGB", -680, -540), shader.inputs["Emission Color"])
    bump = nodes.new("ShaderNodeNormalMap")
    bump.inputs["Strength"].default_value = 0.68
    bump.location = (-230, -220)
    link(image("Normal", "Non-Color", -680, -860), bump.inputs["Color"])
    link(bump.outputs["Normal"], shader.inputs["Normal"])
    return mat


def sample_uv(tile, u, v):
    # The padded inset prevents cross-tile filtering at full resolution.
    return ((204 * (tile % 5) + 8 + 188 * u) / 1024,
            1 - (256 * (tile // 5) + 8 + 240 * (1 - v)) / 1024)


class Part:
    def __init__(self, asset, name, pivot):
        self.asset = asset
        self.name = name
        self.pivot = Vector(pivot)
        self.points = []
        self.weights = []
        self.polygons = []
        self.uvs = []
        self.smooth = []

    def vertex(self, p, weight=None):
        self.points.append(Vector(p) - self.pivot)
        self.weights.append(weight)
        return len(self.points) - 1

    def polygon(self, verts, tile, uv, smooth=False):
        self.polygons.append(tuple(verts))
        self.uvs.append([sample_uv(tile, *p) for p in uv])
        self.smooth.append(smooth)

    def rings(self, rows, tile, cap=True, smooth=True, weights=None, flat_caps=False, reverse=False, v_positions=None):
        segments = len(rows[0])
        weights = weights or [None] * len(rows)
        indices = [[self.vertex(p, weight(p) if callable(weight) else weight) for p in row]
                   for row, weight in zip(rows, weights)]
        v_positions = v_positions or [j / (len(rows) - 1) for j in range(len(rows))]
        for r, (a, b) in enumerate(zip(indices, indices[1:])):
            v0, v1 = v_positions[r:r+2]
            for i in range(segments):
                j = (i + 1) % segments
                if flat_caps:
                    uv = [(0.12, v0), (0.88, v0), (0.88, v1), (0.12, v1)]
                else:
                    uv = [(i / segments, v0), ((i + 1) / segments, v0), ((i + 1) / segments, v1), (i / segments, v1)]
                face = [a[i], a[j], b[j], b[i]]
                self.polygon(face[::-1] if reverse else face, tile, uv[::-1] if reverse else uv, smooth)
        if cap:
            if flat_caps:
                x0, x1 = min(p[0] for p in rows[0]), max(p[0] for p in rows[0])
                axis = max((1, 2), key=lambda a: max(p[a] for p in rows[0]) - min(p[a] for p in rows[0]))
                y0, y1 = min(p[axis] for p in rows[0]), max(p[axis] for p in rows[0])
                uv = [((p[0] - x0) / max(x1 - x0, 0.00001), (p[axis] - y0) / max(y1 - y0, 0.00001)) for p in rows[0]]
            else:
                uv = [(0.5 + 0.48 * math.cos(i * math.tau / segments), 0.5 + 0.48 * math.sin(i * math.tau / segments))
                      for i in range(segments)]
            self.polygon(indices[0] if reverse else indices[0][::-1], tile, uv if reverse else uv[::-1])
            self.polygon(indices[-1][::-1] if reverse else indices[-1], tile, uv[::-1] if reverse else uv)

    def box(self, center, size, tile, bevel=0.0, tilt=0.0, weight=None):
        cx, cy, cz = center
        x, y, z = (s / 2 for s in size)
        b = min(bevel, x * 0.39, y * 0.39, z * 0.39)
        if b:
            xy = [(-x+b, -y), (x-b, -y), (x, -y+b), (x, y-b), (x-b, y), (-x+b, y), (-x, y-b), (-x, -y+b)]
        else:
            xy = [(-x, -y), (x, -y), (x, y), (-x, y)]
        levels = [(-z, 0.91), (-z+b, 1), (z-b, 1), (z, 0.91)] if b else [(-z, 1), (z, 1)]
        c, s = math.cos(tilt), math.sin(tilt)
        rows = [[(cx + u*scale*c - dz*s, cy + v*scale, cz + u*scale*s + dz*c) for u, v in xy]
                for dz, scale in levels]
        self.rings(rows, tile, smooth=False, weights=[weight] * len(rows), flat_caps=True,
                   v_positions=[(dz+z)/(2*z) for dz,_ in levels])

    def plate(self, outline, y, depth, tile, weight=None, bevel=0):
        n = len(outline)
        cx = sum(p[0] for p in outline) / n
        cz = sum(p[1] for p in outline) / n
        levels = [(y + depth / 2, 1), (y - depth / 2, 1)]
        if bevel:
            b = min(depth * 0.4, bevel)
            levels = [(y + depth / 2, 0.94), (y + depth / 2 - b, 1), (y - depth / 2 + b, 1), (y - depth / 2, 0.94)]
        rows = [[(cx + (x-cx)*scale, yy, cz + (z-cz)*scale) for x, z in outline] for yy, scale in levels]
        orientation = sum(outline[i][0] * outline[(i+1)%n][1] - outline[(i+1)%n][0]*outline[i][1] for i in range(n))
        self.rings(rows, tile, smooth=False, weights=[weight] * len(rows), flat_caps=True, reverse=orientation < 0)

    def tube(self, coords, radius, tile, sides=8, weights=None, aspect=1, cap=True, smooth=True, guide=None):
        p = [Vector(item) for item in coords]
        r = [radius] * len(p) if isinstance(radius, (float, int)) else radius
        rows = []
        if guide is None:
            axis = (p[-1] - p[0]).normalized()
            guide = (1, 0, 0) if abs(axis.x) < 0.75 else (0, 1, 0)
        u = Vector(guide)
        for i, center in enumerate(p):
            axis = (p[min(i+1, len(p)-1)] - p[max(i-1, 0)]).normalized()
            u = u - axis * axis.dot(u)
            if u.length < 0.00001:
                u = axis.orthogonal()
            u.normalize()
            v = axis.cross(u)
            rows.append([center + r[i] * (u * math.cos(j * math.tau / sides) + v * math.sin(j * math.tau / sides) * aspect)
                         for j in range(sides)])
        self.rings(rows, tile, cap=cap, smooth=smooth, weights=weights)

    def ring(self, center, radius, wire, tile, direction=(0, 0, 1), sides=16, cross=5, squash=1.0, weight=None):
        c, n = Vector(center), Vector(direction).normalized()
        u = n.orthogonal().normalized()
        v = n.cross(u)
        points = [c + radius * (u * math.cos(i * math.tau / sides) + v * math.sin(i * math.tau / sides) * squash)
                  for i in range(sides)]
        self.tube(points + [points[0]], wire, tile, sides=cross, weights=[weight] * (sides + 1), cap=False, guide=n)

    def ellipsoid(self, center, radii, tile, sides=12, rings=7, weight=None, pear=0):
        cx, cy, cz = center
        rx, ry, rz = radii
        rows = []
        for j in range(rings):
            a = math.pi * (j + 0.5) / rings
            height = -math.cos(a)
            radius = math.sin(a) * (1 + pear * height)
            rows.append([(cx + rx*radius*math.cos(i*math.tau/sides), cy + ry*radius*math.sin(i*math.tau/sides),
                          cz + rz * height) for i in range(sides)])
        self.rings(rows, tile, weights=[weight] * len(rows))

    def bolt(self, x, y, z, radius=0.025, tile=STEEL, depth=0.018, weight=None):
        self.tube([(x, y, z), (x, y - depth, z)], radius, tile, sides=6, weights=[weight] * 2, smooth=False)

    def finish(self, mat, root):
        mesh = bpy.data.meshes.new(self.name)
        mesh.from_pydata(self.points, [], self.polygons)
        mesh.update()
        uv = mesh.uv_layers.new(name="UVMap")
        for poly, coords, smooth in zip(mesh.polygons, self.uvs, self.smooth):
            poly.use_smooth = smooth
            for index, tex in zip(poly.loop_indices, coords):
                uv.data[index].uv = tex
        obj = bpy.data.objects.new(self.name, mesh)
        bpy.context.collection.objects.link(obj)
        obj.parent = root
        obj.location = self.pivot
        mesh.materials.append(mat)
        mesh.calc_loop_triangles()
        if any(poly.area < 1e-10 for poly in mesh.polygons):
            raise ValueError(self.asset.key + "/" + self.name + " contains a degenerate face")
        return obj


class Asset:
    def __init__(self, key):
        self.key = key
        self.parts = []
        self.sockets = {}
        self.rig = None

    def part(self, name="Body", pivot=(0, 0, 0)):
        value = Part(self, name, pivot)
        self.parts.append(value)
        return value

    def marker(self, name, position):
        self.sockets[name] = position

    def bounds(self):
        points = [v + part.pivot for part in self.parts for v in part.points]
        return tuple(min(v[i] for v in points) for i in range(3)), tuple(max(v[i] for v in points) for i in range(3))
