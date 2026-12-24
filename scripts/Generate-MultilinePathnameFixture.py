#!/usr/bin/env python3
import gzip
import io
import tarfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
OUTPUT = ROOT / "Tests" / "Fixtures" / "multiline-pathname.unitypackage"
GUID = "0123456789abcdef0123456789abcdef"
PREFAB = (
    "%YAML 1.1\n"
    "%TAG !u! tag:unity3d.com,2011:\n"
    "--- !u!1 &1\n"
    "GameObject:\n"
    "  m_Name: Foo\n"
    "  m_IsActive: 1\n"
    "  m_Component:\n"
    "  - component: {fileID: 4}\n"
    "--- !u!4 &4\n"
    "Transform:\n"
    "  m_GameObject: {fileID: 1}\n"
    "  m_Father: {fileID: 0}\n"
    "  m_Children: []\n"
)
META = "fileFormatVersion: 2\nguid: 0123456789abcdef0123456789abcdef\n"
PATHNAME = "Assets/Foo.prefab\n00"


def add_bytes(archive, name, data):
    info = tarfile.TarInfo(name)
    info.size = len(data)
    info.mtime = 0
    info.mode = 0o644
    info.uid = 0
    info.gid = 0
    info.uname = ""
    info.gname = ""
    archive.addfile(info, io.BytesIO(data))


def build_package_bytes():
    buffer = io.BytesIO()
    with tarfile.open(fileobj=buffer, mode="w", format=tarfile.USTAR_FORMAT) as archive:
        add_bytes(archive, GUID + "/asset", PREFAB.encode("utf-8"))
        add_bytes(archive, GUID + "/asset.meta", META.encode("utf-8"))
        add_bytes(archive, GUID + "/pathname", PATHNAME.encode("utf-8"))
    return gzip.compress(buffer.getvalue(), compresslevel=9, mtime=0)


def main():
    OUTPUT.parent.mkdir(parents=True, exist_ok=True)
    OUTPUT.write_bytes(build_package_bytes())


if __name__ == "__main__":
    main()
