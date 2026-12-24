import gzip
import io
import tarfile
import tempfile
import unittest
from pathlib import Path
import importlib.util

ROOT = Path(__file__).resolve().parents[1]
FIXTURE = ROOT / "Tests" / "Fixtures" / "multiline-pathname.unitypackage"
SCRIPT = ROOT / "scripts" / "Generate-MultilinePathnameFixture.py"


def load_generator():
    spec = importlib.util.spec_from_file_location("generate_multiline_pathname_fixture", SCRIPT)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


class MultilinePathnameFixtureTests(unittest.TestCase):
    def test_checked_in_fixture_matches_generator_and_has_second_pathname_line(self):
        generator = load_generator()
        generated = generator.build_package_bytes()
        self.assertTrue(FIXTURE.is_file())
        self.assertEqual(FIXTURE.read_bytes(), generated)
        with tempfile.TemporaryDirectory() as tmp:
            package = Path(tmp) / "multiline-pathname.unitypackage"
            package.write_bytes(generated)
            with gzip.open(package, "rb") as stream:
                with tarfile.open(fileobj=io.BytesIO(stream.read()), mode="r:") as archive:
                    names = set(archive.getnames())
                    self.assertEqual(
                        names,
                        {
                            generator.GUID + "/asset",
                            generator.GUID + "/asset.meta",
                            generator.GUID + "/pathname",
                        },
                    )
                    pathname = archive.extractfile(generator.GUID + "/pathname").read().decode("utf-8")
                    self.assertEqual(pathname, "Assets/Foo.prefab\n00")
                    self.assertEqual(pathname.splitlines()[0], "Assets/Foo.prefab")
                    self.assertEqual(pathname.splitlines()[1], "00")
