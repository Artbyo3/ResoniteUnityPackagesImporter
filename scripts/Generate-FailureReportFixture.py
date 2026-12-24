#!/usr/bin/env python3
import argparse
import gzip
import io
import tarfile
from pathlib import Path

GUID = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"
PREFAB_YAML = "--- !u!1001 &1\nPrefabInstance: [\n"
PREFAB_META = "fileFormatVersion: 2\nguid: " + GUID + "\nPrefabImporter: {}\n"
PATHNAME = "Assets/Broken.prefab\n"


def add_bytes(archive, name, payload):
    data = payload.encode("utf-8")
    info = tarfile.TarInfo(name)
    info.size = len(data)
    info.mtime = 0
    info.mode = 0o644
    archive.addfile(info, io.BytesIO(data))


def write_package(destination):
    destination = Path(destination)
    destination.parent.mkdir(parents=True, exist_ok=True)
    buffer = io.BytesIO()
    with tarfile.open(fileobj=buffer, mode="w", format=tarfile.USTAR_FORMAT) as archive:
        add_bytes(archive, GUID + "/pathname", PATHNAME)
        add_bytes(archive, GUID + "/asset", PREFAB_YAML)
        add_bytes(archive, GUID + "/asset.meta", PREFAB_META)
    destination.write_bytes(gzip.compress(buffer.getvalue(), mtime=0))
    return destination


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("destination")
    args = parser.parse_args()
    path = write_package(args.destination)
    print(path)


if __name__ == "__main__":
    main()
