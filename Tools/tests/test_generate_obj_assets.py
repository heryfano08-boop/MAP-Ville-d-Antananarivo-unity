import tempfile
import unittest
from pathlib import Path

from generate_obj_assets import generate


class ObjAssetGeneratorTests(unittest.TestCase):
    def test_generates_linked_obj_mtl_and_textures(self):
        with tempfile.TemporaryDirectory() as temp_dir:
            output = generate(Path(temp_dir), seed=12, buildings=2, trees=2, resolution=8, texture_size=8)
            obj_path = output / "AntananarivoProceduralMap.obj"
            obj = obj_path.read_text(encoding="utf-8")
            mtl = (output / "AntananarivoProceduralMap.mtl").read_text(encoding="utf-8")

            self.assertIn("mtllib AntananarivoProceduralMap.mtl", obj)
            self.assertIn("usemtl Asphalt", obj)
            self.assertIn("newmtl Asphalt", mtl)
            self.assertTrue((output / "textures/Asphalt_Albedo.tga").is_file())
            self.assertTrue((output / "textures/Asphalt_Normal.tga").is_file())
            self.assertTrue((output / "textures/Limewash_Albedo.tga").is_file())
            for line in mtl.splitlines():
                if line.startswith(("map_Kd ", "map_Bump ")):
                    self.assertTrue((output / line.split()[-1]).is_file())
            header = (output / "textures/Asphalt_Albedo.tga").read_bytes()[:18]
            self.assertEqual(header[2], 2)
            self.assertEqual((int.from_bytes(header[12:14], "little"), int.from_bytes(header[14:16], "little")), (8, 8))

    def test_obj_face_indices_stay_within_emitted_vertex_arrays(self):
        with tempfile.TemporaryDirectory() as temp_dir:
            output = generate(Path(temp_dir), buildings=1, trees=1, resolution=6, texture_size=4)
            lines = (output / "AntananarivoProceduralMap.obj").read_text(encoding="utf-8").splitlines()
            counts = {"v": 0, "vt": 0, "vn": 0}
            faces = []
            for line in lines:
                if line.startswith("v "):
                    counts["v"] += 1
                elif line.startswith("vt "):
                    counts["vt"] += 1
                elif line.startswith("vn "):
                    counts["vn"] += 1
                elif line.startswith("f "):
                    faces.append(line.split()[1:])

            self.assertGreater(len(faces), 100)
            for face in faces:
                for corner in face:
                    vertex, uv, normal = (int(index) for index in corner.split("/"))
                    self.assertLessEqual(vertex, counts["v"])
                    self.assertLessEqual(uv, counts["vt"])
                    self.assertLessEqual(normal, counts["vn"])

    def test_generated_faces_wind_with_their_normals(self):
        with tempfile.TemporaryDirectory() as temp_dir:
            output = generate(Path(temp_dir), buildings=1, trees=2, resolution=8, texture_size=4)
            vertices, normals, faces = [], [], []
            for line in (output / "AntananarivoProceduralMap.obj").read_text(encoding="utf-8").splitlines():
                if line.startswith("v "):
                    vertices.append(tuple(float(value) for value in line.split()[1:]))
                elif line.startswith("vn "):
                    normals.append(tuple(float(value) for value in line.split()[1:]))
                elif line.startswith("f "):
                    faces.append([tuple(int(index) - 1 for index in corner.split("/")[::2]) for corner in line.split()[1:]])

            for face in faces:
                a, b, c = (vertices[face[i][0]] for i in range(3))
                edge_a = tuple(b[i] - a[i] for i in range(3))
                edge_b = tuple(c[i] - a[i] for i in range(3))
                geometric = (
                    edge_a[1] * edge_b[2] - edge_a[2] * edge_b[1],
                    edge_a[2] * edge_b[0] - edge_a[0] * edge_b[2],
                    edge_a[0] * edge_b[1] - edge_a[1] * edge_b[0],
                )
                average_normal = tuple(
                    sum(normals[face[j][1]][i] for j in range(len(face))) / len(face)
                    for i in range(3)
                )
                self.assertGreater(sum(geometric[i] * average_normal[i] for i in range(3)), 0)

    def test_seeded_generation_is_repeatable(self):
        with tempfile.TemporaryDirectory() as temp_dir:
            output = Path(temp_dir)
            generate(output, seed=45, buildings=1, trees=1, resolution=6, texture_size=4)
            first = (output / "AntananarivoProceduralMap.obj").read_bytes()
            generate(output, seed=45, buildings=1, trees=1, resolution=6, texture_size=4)
            second = (output / "AntananarivoProceduralMap.obj").read_bytes()
            self.assertEqual(first, second)


if __name__ == "__main__":
    unittest.main()
