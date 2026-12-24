import gzip
import io
import subprocess
import sys
import tarfile
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SCRIPT = ROOT / "Tests" / "GenerateMissingStaticMeshFixture.py"
FIXTURE = ROOT / "Tests" / "Fixtures" / "missing-static-mesh-renderer.unitypackage"
MESH_GUID = "22222222222222222222222222222222"
MISSING_MESH_FILE_ID = "4399999"
PRESENT_MESH_FILE_ID = "4300000"


def package_members(package_bytes):
    raw = gzip.decompress(package_bytes)
    with tarfile.open(fileobj=io.BytesIO(raw), mode="r:") as archive:
        members = {}
        for member in archive.getmembers():
            extracted = archive.extractfile(member)
            members[member.name] = extracted.read() if extracted is not None else b""
        return members


class MissingStaticMeshFixtureTests(unittest.TestCase):
    def test_generator_writes_class_23_renderer_with_absent_mesh_subasset(self):
        with tempfile.TemporaryDirectory() as tmp:
            output = Path(tmp) / "missing-static-mesh-renderer.unitypackage"
            subprocess.run([sys.executable, "-B", str(SCRIPT), str(output)], check=True, cwd=ROOT)
            members = package_members(output.read_bytes())
        pathnames = {
            members[name].decode("utf-8").strip(): name.split("/", 1)[0]
            for name in members
            if name.endswith("/pathname")
        }
        self.assertIn("Assets/MissingStaticMesh.prefab", pathnames)
        self.assertIn("Assets/PresentTriangle.asset", pathnames)
        prefab = members[pathnames["Assets/MissingStaticMesh.prefab"] + "/asset"].decode("utf-8")
        mesh = members[pathnames["Assets/PresentTriangle.asset"] + "/asset"].decode("utf-8")
        self.assertIn("--- !u!23 &23000", prefab)
        self.assertIn("MeshRenderer:", prefab)
        self.assertIn(f"fileID: {MISSING_MESH_FILE_ID}, guid: {MESH_GUID}", prefab)
        self.assertIn(f"--- !u!43 &{PRESENT_MESH_FILE_ID}", mesh)
        self.assertNotIn(f"--- !u!43 &{MISSING_MESH_FILE_ID}", mesh)

    def test_checked_in_fixture_matches_generator_output(self):
        with tempfile.TemporaryDirectory() as tmp:
            regenerated = Path(tmp) / "regenerated.unitypackage"
            subprocess.run([sys.executable, "-B", str(SCRIPT), str(regenerated)], check=True, cwd=ROOT)
            self.assertEqual(regenerated.read_bytes(), FIXTURE.read_bytes())
