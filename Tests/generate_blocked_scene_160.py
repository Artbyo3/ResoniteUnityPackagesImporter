#!/usr/bin/env python3
import gzip
import io
import sys
import tarfile
from pathlib import Path

SCENE_GUID = "16016016016016016016016016016016"
MISSING_PREFAB_GUID = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"
SCRIPT_GUID = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb"
FAILED_GAMEOBJECT_IDS = (10, 11, 12)


def scene_yaml():
    parts = [
        "%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n",
        "--- !u!1 &1\nGameObject:\n  m_Name: SceneRoot\n  m_IsActive: 1\n  m_Component:\n  - component: {fileID: 2}\n",
        "--- !u!4 &2\nTransform:\n  m_GameObject: {fileID: 1}\n  m_Father: {fileID: 0}\n  m_Children: []\n",
    ]
    mono_id = 20
    for game_object_id in FAILED_GAMEOBJECT_IDS:
        parts.append(
            "--- !u!1 &"
            + str(game_object_id)
            + "\nGameObject:\n  m_CorrespondingSourceObject: {fileID: 100000, guid: "
            + MISSING_PREFAB_GUID
            + ", type: 3}\n  m_PrefabInstance: {fileID: 0}\n  m_PrefabAsset: {fileID: 0}\n"
        )
        for _ in range(2):
            parts.append(
                "--- !u!114 &"
                + str(mono_id)
                + "\nMonoBehaviour:\n  m_GameObject: {fileID: "
                + str(game_object_id)
                + "}\n  m_Enabled: 1\n  m_Script: {fileID: 11500000, guid: "
                + SCRIPT_GUID
                + ", type: 3}\n"
            )
            mono_id += 1
    return "".join(parts)


def add_bytes(archive, name, payload):
    info = tarfile.TarInfo(name)
    info.size = len(payload)
    archive.addfile(info, io.BytesIO(payload))


def write_package(path):
    destination = Path(path)
    destination.parent.mkdir(parents=True, exist_ok=True)
    yaml_bytes = scene_yaml().encode("utf-8")
    meta_bytes = ("fileFormatVersion: 2\nguid: " + SCENE_GUID + "\n").encode("utf-8")
    pathname_bytes = b"Assets/BlockedScene.unity\n\x00"
    with destination.open("wb") as raw:
        with gzip.GzipFile(filename="", mode="wb", fileobj=raw, mtime=0) as compressed:
            with tarfile.open(fileobj=compressed, mode="w") as archive:
                add_bytes(archive, SCENE_GUID + "/asset", yaml_bytes)
                add_bytes(archive, SCENE_GUID + "/asset.meta", meta_bytes)
                add_bytes(archive, SCENE_GUID + "/pathname", pathname_bytes)
    return destination


def main(argv):
    if len(argv) != 2:
        sys.stderr.write("usage: generate_blocked_scene_160.py <output.unitypackage>\n")
        return 2
    write_package(argv[1])
    return 0


if __name__ == "__main__":
    raise SystemExit(main(sys.argv))
