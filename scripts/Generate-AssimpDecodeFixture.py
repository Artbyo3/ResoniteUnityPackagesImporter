#!/usr/bin/env python3
import gzip
import io
import os
import struct
import subprocess
import sys
import tarfile
import tempfile

BAD_GUID = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"
GOOD_GUID = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb"
BAD_PATH = "Assets/Broken/truncated-7400.fbx"
GOOD_PATH = "Assets/Good/triangle.fbx"


def truncated_fbx_7400():
    return b"Kaydara FBX Binary  \x00\x1a\x00" + struct.pack("<I", 7400) + (b"\x00" * 16)


def write_meta(guid):
    return ("fileFormatVersion: 2\nguid: " + guid + "\n").encode("ascii")


def add_bytes(tar, name, data):
    info = tarfile.TarInfo(name)
    info.size = len(data)
    tar.addfile(info, io.BytesIO(data))


def export_triangle_fbx(destination):
    with tempfile.TemporaryDirectory() as tmp:
        obj = os.path.join(tmp, "triangle.obj")
        with open(obj, "w", encoding="ascii") as handle:
            handle.write("v 0 0 0\nv 1 0 0\nv 0 1 0\nf 1 2 3\n")
        result = subprocess.run(
            ["assimp", "export", obj, destination],
            capture_output=True,
            text=True,
            check=False,
        )
        return result.returncode == 0 and os.path.isfile(destination)


def generate(output_dir):
    os.makedirs(output_dir, exist_ok=True)
    bad_fbx = truncated_fbx_7400()
    bad_path = os.path.join(output_dir, "truncated-7400.fbx")
    with open(bad_path, "wb") as handle:
        handle.write(bad_fbx)
    good_path = os.path.join(output_dir, "triangle.fbx")
    has_good = export_triangle_fbx(good_path)
    package_path = os.path.join(output_dir, "issue-161-decode.unitypackage")
    with gzip.open(package_path, "wb") as gzip_handle:
        with tarfile.open(fileobj=gzip_handle, mode="w") as tar:
            add_bytes(tar, BAD_GUID + "/pathname", (BAD_PATH + "\n\0").encode("utf-8"))
            add_bytes(tar, BAD_GUID + "/asset", bad_fbx)
            add_bytes(tar, BAD_GUID + "/asset.meta", write_meta(BAD_GUID))
            if has_good:
                with open(good_path, "rb") as handle:
                    good_fbx = handle.read()
                add_bytes(tar, GOOD_GUID + "/pathname", (GOOD_PATH + "\n\0").encode("utf-8"))
                add_bytes(tar, GOOD_GUID + "/asset", good_fbx)
                add_bytes(tar, GOOD_GUID + "/asset.meta", write_meta(GOOD_GUID))
    return package_path


def main(argv):
    if len(argv) != 2:
        sys.stderr.write("Usage: Generate-AssimpDecodeFixture.py <output-directory>\n")
        return 2
    generate(argv[1])
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
