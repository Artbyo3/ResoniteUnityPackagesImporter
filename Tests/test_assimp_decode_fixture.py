import shutil
import subprocess
import sys
import tarfile
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SCRIPT = ROOT / "scripts" / "Generate-AssimpDecodeFixture.py"


def run_assimp(model_path):
    assimp = shutil.which("assimp")
    if assimp is None:
        raise unittest.SkipTest("assimp CLI is not installed")
    result = subprocess.run(
        [assimp, "info", str(model_path)],
        capture_output=True,
        text=True,
        check=False,
    )
    return result.returncode, (result.stdout or "") + (result.stderr or "")


class AssimpDecodeFixtureTests(unittest.TestCase):
    def test_generated_unitypackage_reproduces_truncated_fbx_7400_decode_failure(self):
        with tempfile.TemporaryDirectory() as tmp:
            generated = Path(tmp) / "generated"
            generated.mkdir()
            subprocess.run(
                [sys.executable, str(SCRIPT), str(generated)],
                check=True,
            )
            package = generated / "issue-161-decode.unitypackage"
            self.assertTrue(package.is_file())
            extracted = Path(tmp) / "extracted"
            extracted.mkdir()
            with tarfile.open(package, "r:gz") as archive:
                archive.extractall(extracted, filter="data")
            models = Path(tmp) / "models"
            models.mkdir()
            pathnames = {}
            for path in extracted.glob("*/pathname"):
                relative = path.read_text(encoding="utf-8").strip("\0\n")
                destination = models / Path(relative).name
                destination.write_bytes((path.parent / "asset").read_bytes())
                pathnames[relative] = destination
            bad = pathnames["Assets/Broken/truncated-7400.fbx"]
            header = bad.read_bytes()[:27]
            self.assertEqual(header[:23], b"Kaydara FBX Binary  \x00\x1a\x00")
            self.assertEqual(int.from_bytes(header[23:27], "little"), 7400)
            code, output = run_assimp(bad)
            self.assertNotEqual(code, 0)
            self.assertTrue(
                "FBX-Parser" in output or "FBX-Tokenize" in output or "unexpected end of file" in output.lower(),
                output,
            )
            self.assertNotIn("expected L(ong)", output)
            good = pathnames.get("Assets/Good/triangle.fbx")
            if good is not None:
                good_code, good_output = run_assimp(good)
                self.assertEqual(good_code, 0, good_output)


if __name__ == "__main__":
    unittest.main()
