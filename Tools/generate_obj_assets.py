#!/usr/bin/env python3
"""Generate a dependency-free OBJ/MTL Antananarivo-style blockout with TGA textures."""

import argparse
import math
import random
import struct
from pathlib import Path


WORLD_SIZE = 900.0
LAKE_CENTER = (110.0, -150.0)
MATERIALS = {
    "Laterite": ((0.38, 0.25, 0.15), 0.02, 0.12, True),
    "Asphalt": ((0.105, 0.12, 0.12), 0.02, 0.06, True),
    "Water": ((0.22, 0.34, 0.37), 0.78, 0.92, False),
    "Basalt": ((0.23, 0.22, 0.20), 0.04, 0.15, True),
    "Bark": ((0.22, 0.12, 0.065), 0.0, 0.12, True),
    "Leaves": ((0.12, 0.25, 0.105), 0.0, 0.18, False),
    "OchrePlaster": ((0.67, 0.39, 0.21), 0.0, 0.10, False),
    "Limewash": ((0.72, 0.64, 0.48), 0.0, 0.10, False),
    "RedPlaster": ((0.48, 0.22, 0.16), 0.0, 0.10, False),
    "Terracotta": ((0.33, 0.13, 0.075), 0.0, 0.16, False),
}


def _hash_grid(x, z, seed):
    value = (x * 0x1F123BB5) ^ (z * 0x5F356495) ^ (seed * 0x6C8E9CF5)
    value &= 0xFFFFFFFF
    value ^= value >> 16
    value = (value * 0x7FEB352D) & 0xFFFFFFFF
    value ^= value >> 15
    value = (value * 0x846CA68B) & 0xFFFFFFFF
    value ^= value >> 16
    return value / 0xFFFFFFFF


def noise(x, z, seed):
    ix, iz = math.floor(x), math.floor(z)
    fx, fz = x - ix, z - iz
    fx, fz = fx * fx * (3 - 2 * fx), fz * fz * (3 - 2 * fz)
    a = _hash_grid(ix, iz, seed)
    b = _hash_grid(ix + 1, iz, seed)
    c = _hash_grid(ix, iz + 1, seed)
    d = _hash_grid(ix + 1, iz + 1, seed)
    return (a * (1 - fx) + b * fx) * (1 - fz) + (c * (1 - fx) + d * fx) * fz


def height_at(x, z, seed, terrain_height=32.0):
    broad = noise((x + seed * 1.7) / WORLD_SIZE * 2.8, (z - seed * 2.1) / WORLD_SIZE * 2.8, seed)
    hills = noise((x - seed) / WORLD_SIZE * 10, (z + seed) / WORLD_SIZE * 10, seed + 1)
    rocks = noise((x + 73) / WORLD_SIZE * 42, (z - 41) / WORLD_SIZE * 42, seed + 2)
    bumps = noise((x - 19) / WORLD_SIZE * 115, (z + 11) / WORLD_SIZE * 115, seed + 3)
    dx = (x - LAKE_CENTER[0]) / 170.0
    dz = (z - LAKE_CENTER[1]) / 110.0
    distance = math.sqrt(dx * dx + dz * dz)
    t = min(1.0, max(0.0, (distance - 0.68) / (1.05 - 0.68)))
    smooth = t * t * (3 - 2 * t)
    basin = 1.0 - smooth
    return terrain_height * (broad * 0.62 + hills * 0.23 + rocks * 0.10 + bumps * 0.05) - basin * 6.0


class ObjWriter:
    def __init__(self):
        self.vertices = []
        self.uvs = []
        self.normals = []
        self.faces = []

    def mesh(self, name, material, vertices, uvs, normals, faces):
        base = len(self.vertices)
        self.vertices.extend(vertices)
        self.uvs.extend(uvs)
        self.normals.extend(normals)
        self.faces.append((name, material, [
            "f " + " ".join(
                f"{base + index + 1}/{base + index + 1}/{base + index + 1}"
                for index in face
            )
            for face in faces
        ]))

    def box(self, name, material, center, size, rotation=0.0):
        cx, cy, cz = center
        sx, sy, sz = (v * 0.5 for v in size)
        cosine, sine = math.cos(rotation), math.sin(rotation)
        vertices, uvs, normals, faces = [], [], [], []
        face_data = [
            ((0, 0, -1), [(-1, -1, -1), (1, -1, -1), (1, 1, -1), (-1, 1, -1)]),
            ((0, 0, 1), [(1, -1, 1), (-1, -1, 1), (-1, 1, 1), (1, 1, 1)]),
            ((-1, 0, 0), [(-1, -1, 1), (-1, -1, -1), (-1, 1, -1), (-1, 1, 1)]),
            ((1, 0, 0), [(1, -1, -1), (1, -1, 1), (1, 1, 1), (1, 1, -1)]),
            ((0, 1, 0), [(-1, 1, -1), (1, 1, -1), (1, 1, 1), (-1, 1, 1)]),
            ((0, -1, 0), [(-1, -1, 1), (1, -1, 1), (1, -1, -1), (-1, -1, -1)]),
        ]
        face_uv = [(0, 0), (1, 0), (1, 1), (0, 1)]
        for normal, corners in face_data:
            first = len(vertices)
            for index, (x, y, z) in enumerate(corners):
                px, pz = x * sx, z * sz
                vertices.append((cx + px * cosine + pz * sine, cy + y * sy, cz - px * sine + pz * cosine))
                uvs.append(face_uv[index])
                nx, nz = normal[0] * cosine + normal[2] * sine, -normal[0] * sine + normal[2] * cosine
                normals.append((nx, normal[1], nz))
            faces.append((first, first + 3, first + 2, first + 1))
        self.mesh(name, material, vertices, uvs, normals, faces)

    def octahedron(self, name, material, center, scale):
        cx, cy, cz = center
        sx, sy, sz = scale
        directions = [(1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1)]
        faces = [(2, 0, 4), (2, 4, 1), (2, 1, 5), (2, 5, 0), (3, 4, 0), (3, 1, 4), (3, 5, 1), (3, 0, 5)]
        vertices, uvs, normals, triangles = [], [], [], []
        for face in faces:
            order = list(face)
            points = [(directions[i][0] * sx, directions[i][1] * sy, directions[i][2] * sz) for i in order]
            edge_a = tuple(points[1][i] - points[0][i] for i in range(3))
            edge_b = tuple(points[2][i] - points[0][i] for i in range(3))
            cross = (edge_a[1] * edge_b[2] - edge_a[2] * edge_b[1],
                     edge_a[2] * edge_b[0] - edge_a[0] * edge_b[2],
                     edge_a[0] * edge_b[1] - edge_a[1] * edge_b[0])
            centroid = tuple(sum(point[i] for point in points) / 3 for i in range(3))
            if sum(cross[i] * centroid[i] for i in range(3)) < 0:
                order.reverse()
            tri = []
            for idx in order:
                dx, dy, dz = directions[idx]
                p = (cx + dx * sx, cy + dy * sy, cz + dz * sz)
                n = (dx / sx, dy / sy, dz / sz)
                length = math.sqrt(sum(v * v for v in n))
                vertices.append(p)
                normals.append(tuple(v / length for v in n))
                uvs.append(((dx + 1) * 0.5, (dz + 1) * 0.5))
                tri.append(len(vertices) - 1)
            triangles.append(tuple(tri))
        self.mesh(name, material, vertices, uvs, normals, triangles)

    def cylinder(self, name, material, center, radius, height, sides=8):
        cx, cy, cz = center
        vertices, uvs, normals, faces = [], [], [], []
        for i in range(sides):
            angle = 2 * math.pi * i / sides
            nx, nz = math.cos(angle), math.sin(angle)
            for y in (-0.5, 0.5):
                vertices.append((cx + nx * radius, cy + y * height, cz + nz * radius))
                uvs.append((i / sides, y + 0.5))
                normals.append((nx, 0, nz))
        for i in range(sides):
            a, b = 2 * i, 2 * ((i + 1) % sides)
            faces.append((a, a + 1, b + 1, b))
        self.mesh(name, material, vertices, uvs, normals, faces)

    def terrain(self, resolution, seed, terrain_height):
        side = resolution + 1
        step = WORLD_SIZE / resolution
        vertices, uvs, normals, faces = [], [], [], []
        for z in range(side):
            pz = -WORLD_SIZE * 0.5 + z * step
            for x in range(side):
                px = -WORLD_SIZE * 0.5 + x * step
                y = height_at(px, pz, seed, terrain_height)
                delta = step * 0.5
                dx = (height_at(px + delta, pz, seed, terrain_height) - height_at(px - delta, pz, seed, terrain_height)) / step
                dz = (height_at(px, pz + delta, seed, terrain_height) - height_at(px, pz - delta, seed, terrain_height)) / step
                normal = (-dx, 1.0, -dz)
                length = math.sqrt(sum(v * v for v in normal))
                vertices.append((px, y, pz))
                uvs.append((x / resolution * 18, z / resolution * 18))
                normals.append(tuple(v / length for v in normal))
        for z in range(resolution):
            for x in range(resolution):
                i = z * side + x
                faces.extend(((i, i + side, i + 1), (i + 1, i + side, i + side + 1)))
        self.mesh("Uneven multi-scale laterite terrain", "Laterite", vertices, uvs, normals, faces)

    def road(self, seed, terrain_height, segments=180):
        width = 12.0
        roads = (
            ("Independence avenue", True, 0.0),
            ("Upper town road", True, 220.0),
            ("Anosy south road", True, -300.0),
            ("West district road", False, -220.0),
            ("East district road", False, 320.0),
        )
        for road_name, horizontal, offset in roads:
            vertices, uvs, normals, faces = [], [], [], []
            side = (0, 0, 1) if horizontal else (-1, 0, 0)
            for i in range(segments + 1):
                along = -WORLD_SIZE * 0.5 + WORLD_SIZE * i / segments
                x, z = (along, offset) if horizontal else (offset, along)
                if horizontal:
                    z += 0.015 * math.sin(i * 0.33) + 0.01 * math.sin(i * 0.08)
                else:
                    x += 0.015 * math.sin(i * 0.33) + 0.01 * math.sin(i * 0.08)
                y = height_at(x, z, seed, terrain_height) + 0.18
                vertices.extend((
                    (x - side[0] * width * 0.5, y, z - side[2] * width * 0.5),
                    (x + side[0] * width * 0.5, y, z + side[2] * width * 0.5),
                ))
                uvs.extend(((i * 0.7, 0), (i * 0.7, 1)))
                normals.extend(((0, 1, 0), (0, 1, 0)))
                if i < segments:
                    v = i * 2
                    faces.append((v, v + 1, v + 2))
                    faces.append((v + 1, v + 3, v + 2))
            self.mesh(road_name, "Asphalt", vertices, uvs, normals, faces)

    def save(self, output):
        output.mkdir(parents=True, exist_ok=True)
        with (output / "AntananarivoProceduralMap.obj").open("w", encoding="utf-8", newline="\n") as file:
            file.write("# Procedural blockout; generated by Tools/generate_obj_assets.py\n")
            file.write("mtllib AntananarivoProceduralMap.mtl\n")
            for x, y, z in self.vertices:
                file.write(f"v {x:.4f} {y:.4f} {z:.4f}\n")
            for u, v in self.uvs:
                file.write(f"vt {u:.5f} {v:.5f}\n")
            for x, y, z in self.normals:
                file.write(f"vn {x:.6f} {y:.6f} {z:.6f}\n")
            for name, material, faces in self.faces:
                file.write(f"g {name.replace(' ', '_')}\nusemtl {material}\n")
                file.write("\n".join(faces))
                file.write("\n")


def _material_text():
    lines = ["# Procedural PBR-ish materials; TGA maps are generated alongside this file."]
    for name, (color, metallic, smoothness, has_normal) in MATERIALS.items():
        lines += [
            f"\nnewmtl {name}",
            f"Kd {color[0]:.4f} {color[1]:.4f} {color[2]:.4f}",
            f"Ka {color[0] * 0.25:.4f} {color[1] * 0.25:.4f} {color[2] * 0.25:.4f}",
            f"Ks {max(0.04, smoothness):.4f} {max(0.04, smoothness):.4f} {max(0.04, smoothness):.4f}",
            f"Ns {max(8.0, smoothness * 256):.1f}",
            f"d {0.88 if name == 'Water' else 1.0:.3f}",
            f"Pm {metallic:.3f}",
            f"Pr {1.0 - smoothness:.3f}",
            f"map_Kd textures/{name}_Albedo.tga",
        ]
        if has_normal:
            lines.append(f"map_Bump -bm 0.35 textures/{name}_Normal.tga")
    return "\n".join(lines) + "\n"


def in_road_corridor(x, z, margin):
    return (abs(z) < margin or abs(z - 220) < margin or abs(z + 300) < margin or
            abs(x + 220) < margin or abs(x - 320) < margin)


def in_lake_area(x, z):
    return -65 < x < 285 and -265 < z < -35


def _write_tga(path, size, pixel_function):
    header = struct.pack("<BBBHHBHHHHBB", 0, 0, 2, 0, 0, 0, 0, 0, size, size, 24, 0x20)
    pixels = bytearray()
    for y in range(size):
        for x in range(size):
            red, green, blue = pixel_function(x, y, size)
            pixels.extend((max(0, min(255, int(blue))), max(0, min(255, int(green))), max(0, min(255, int(red)))))
    path.write_bytes(header + pixels)


def _write_textures(output, size, seed):
    texture_dir = output / "textures"
    texture_dir.mkdir(parents=True, exist_ok=True)
    for material, (color, _metallic, _smoothness, has_normal) in MATERIALS.items():
        material_seed = seed + sum(ord(c) for c in material)

        def albedo(x, y, dim, base=color, s=material_seed):
            u, v = x / dim, y / dim
            variation = 0.78 + 0.22 * noise(u * 7, v * 7, s) + 0.12 * noise(u * 43, v * 43, s + 1)
            variation = min(1.0, variation)
            return tuple(component * variation * 255 for component in base)

        _write_tga(texture_dir / f"{material}_Albedo.tga", size, albedo)
        if has_normal:
            def normal(x, y, dim, s=material_seed):
                u, v = x / dim, y / dim
                eps = 1 / dim
                left, right = noise((u - eps) * 32, v * 32, s), noise((u + eps) * 32, v * 32, s)
                down, up = noise(u * 32, (v - eps) * 32, s), noise(u * 32, (v + eps) * 32, s)
                nx, ny, nz = (left - right) * 1.8, (down - up) * 1.8, 1.0
                length = math.sqrt(nx * nx + ny * ny + nz * nz)
                return ((nx / length * 0.5 + 0.5) * 255, (ny / length * 0.5 + 0.5) * 255,
                        (nz / length * 0.5 + 0.5) * 255)
            _write_tga(texture_dir / f"{material}_Normal.tga", size, normal)


def generate(output, seed=1208, buildings=130, trees=145, resolution=96, texture_size=128, terrain_height=32.0):
    output = Path(output)
    rng = random.Random(seed)
    writer = ObjWriter()
    writer.terrain(resolution, seed, terrain_height)
    writer.road(seed, terrain_height)

    lake_y = height_at(*LAKE_CENTER, seed, terrain_height) + 1.3
    lake = [
        (LAKE_CENTER[0] - 170, lake_y, LAKE_CENTER[1] - 110),
        (LAKE_CENTER[0] - 170, lake_y, LAKE_CENTER[1] + 110),
        (LAKE_CENTER[0] + 170, lake_y, LAKE_CENTER[1] - 110),
        (LAKE_CENTER[0] + 170, lake_y, LAKE_CENTER[1] + 110),
    ]
    writer.mesh("Lake Anosy", "Water", lake, [(0, 0), (0, 1), (1, 0), (1, 1)],
                [(0, 1, 0)] * 4, [(0, 1, 2), (2, 1, 3)])

    house_materials = ("OchrePlaster", "Limewash", "RedPlaster")
    for index in range(buildings):
        x = rng.uniform(-WORLD_SIZE * 0.45, WORLD_SIZE * 0.45)
        z = rng.uniform(-WORLD_SIZE * 0.43, WORLD_SIZE * 0.43)
        if in_road_corridor(x, z, 14) or in_lake_area(x, z):
            continue
        y = height_at(x, z, seed, terrain_height)
        width, depth = rng.uniform(7, 17), rng.uniform(7, 15)
        height = rng.uniform(4, 19)
        rotation = math.radians(rng.uniform(-3, 3))
        writer.box(f"House_{index:03d}", rng.choice(house_materials), (x, y + height * 0.5, z),
                   (width, height, depth), rotation)
        writer.box(f"Roof_{index:03d}", "Terracotta", (x, y + height + 0.5, z),
                   (width + 1, 1, depth + 1), rotation)

    for index in range(trees):
        x = rng.uniform(-WORLD_SIZE * 0.46, WORLD_SIZE * 0.46)
        z = rng.uniform(-WORLD_SIZE * 0.46, WORLD_SIZE * 0.46)
        if in_road_corridor(x, z, 9) or in_lake_area(x, z):
            continue
        y = height_at(x, z, seed, terrain_height)
        size = rng.uniform(5, 11)
        writer.cylinder(f"TreeTrunk_{index:03d}", "Bark", (x, y + size * 0.35, z), 0.325, size * 0.7)
        writer.octahedron(f"TreeCanopy_{index:03d}", "Leaves", (x, y + size * 0.82, z),
                          (size * 0.36, size * 0.3, size * 0.36))

    for index in range(80):
        x = rng.uniform(-WORLD_SIZE * 0.48, WORLD_SIZE * 0.48)
        z = rng.uniform(-WORLD_SIZE * 0.48, WORLD_SIZE * 0.48)
        if in_road_corridor(x, z, 20) or in_lake_area(x, z):
            continue
        size = rng.uniform(0.7, 3.2)
        writer.octahedron(f"LateriteRock_{index:03d}", "Basalt",
                          (x, height_at(x, z, seed, terrain_height) + size * 0.35, z),
                          (size * 0.7, size * 0.35, size * 0.5))

    writer.save(output)
    (output / "AntananarivoProceduralMap.mtl").write_text(_material_text(), encoding="utf-8")
    _write_textures(output, texture_size, seed)
    return output


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, default=Path("Assets/Antananarivo/Models"))
    parser.add_argument("--seed", type=int, default=1208)
    parser.add_argument("--buildings", type=int, default=130)
    parser.add_argument("--trees", type=int, default=145)
    parser.add_argument("--resolution", type=int, default=96)
    parser.add_argument("--texture-size", type=int, default=128)
    parser.add_argument("--terrain-height", type=float, default=32.0)
    args = parser.parse_args()
    output = generate(args.output, args.seed, args.buildings, args.trees, args.resolution,
                      args.texture_size, args.terrain_height)
    print(f"Generated OBJ/MTL + TGA maps in {output}")


if __name__ == "__main__":
    main()
