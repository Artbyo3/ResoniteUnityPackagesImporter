import tarfile
import tempfile
import unittest
from pathlib import Path

from generate_blocked_scene_160 import FAILED_GAMEOBJECT_IDS, scene_yaml, write_package


class BlockedSceneFixtureTests(unittest.TestCase):
    def test_generator_writes_scene_only_package_with_failed_objects(self):
        yaml = scene_yaml()
        self.assertEqual(yaml.count("m_CorrespondingSourceObject:"), 3)
        self.assertEqual(yaml.count("--- !u!114 &"), 6)
        self.assertEqual(len(FAILED_GAMEOBJECT_IDS), 3)
        self.assertNotIn(".prefab", yaml)
        with tempfile.TemporaryDirectory() as root:
            package = write_package(Path(root) / "blocked-scene-160.unitypackage")
            self.assertTrue(package.is_file())
            self.assertGreater(package.stat().st_size, 0)
            with tarfile.open(package, "r:gz") as archive:
                names = set(archive.getnames())
            self.assertEqual(
                names,
                {
                    "16016016016016016016016016016016/asset",
                    "16016016016016016016016016016016/asset.meta",
                    "16016016016016016016016016016016/pathname",
                },
            )
