#!/usr/bin/env python3
import gzip
import io
import struct
import sys
import tarfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
DEFAULT_OUTPUT = ROOT / "Tests" / "Fixtures" / "missing-static-mesh-renderer.unitypackage"
PREFAB_GUID = "11111111111111111111111111111111"
MESH_GUID = "22222222222222222222222222222222"
PRESENT_MESH_FILE_ID = 4300000
MISSING_MESH_FILE_ID = 4399999
RENDERER_FILE_ID = 23000
FILTER_FILE_ID = 33000
GAMEOBJECT_FILE_ID = 1000
TRANSFORM_FILE_ID = 4000


def mesh_vertex_bytes():
    payload = bytearray()
    for position in ((0.0, 0.0, 0.0), (1.0, 0.0, 0.0), (0.0, 1.0, 0.0)):
        for value in (position[0], position[1], position[2], 0.0, 0.0, 1.0, position[0], position[1]):
            payload.extend(struct.pack("<f", value))
    return bytes(payload)


def mesh_yaml():
    return (
        "%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n"
        f"--- !u!43 &{PRESENT_MESH_FILE_ID}\n"
        "Mesh:\n"
        "  m_Name: PresentTriangle\n"
        "  m_MeshCompression: 0\n"
        "  m_BindPose: []\n"
        "  m_IndexFormat: 0\n"
        "  m_IndexBuffer: 000001000200\n"
        "  m_SubMeshes:\n"
        "  - firstByte: 0\n"
        "    indexCount: 3\n"
        "    topology: 0\n"
        "    baseVertex: 0\n"
        "  m_VertexData:\n"
        "    m_VertexCount: 3\n"
        "    m_Channels:\n"
        "    - {stream: 0, offset: 0, format: 0, dimension: 3}\n"
        "    - {stream: 0, offset: 12, format: 0, dimension: 3}\n"
        "    - {stream: 0, offset: 0, format: 0, dimension: 0}\n"
        "    - {stream: 0, offset: 0, format: 0, dimension: 0}\n"
        "    - {stream: 0, offset: 24, format: 0, dimension: 2}\n"
        "    m_DataSize: 96\n"
        "    _typelessdata: " + mesh_vertex_bytes().hex() + "\n"
    )


def prefab_yaml():
    return (
        "%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n"
        f"--- !u!1 &{GAMEOBJECT_FILE_ID}\n"
        "GameObject:\n"
        "  m_Name: MissingStaticMesh\n"
        "  m_IsActive: 1\n"
        "  m_Component:\n"
        f"  - component: {{fileID: {TRANSFORM_FILE_ID}}}\n"
        f"  - component: {{fileID: {FILTER_FILE_ID}}}\n"
        f"  - component: {{fileID: {RENDERER_FILE_ID}}}\n"
        f"--- !u!4 &{TRANSFORM_FILE_ID}\n"
        "Transform:\n"
        f"  m_GameObject: {{fileID: {GAMEOBJECT_FILE_ID}}}\n"
        "  m_Father: {fileID: 0}\n"
        "  m_Children: []\n"
        f"--- !u!33 &{FILTER_FILE_ID}\n"
        "MeshFilter:\n"
        f"  m_GameObject: {{fileID: {GAMEOBJECT_FILE_ID}}}\n"
        f"  m_Mesh: {{fileID: {MISSING_MESH_FILE_ID}, guid: {MESH_GUID}, type: 2}}\n"
        f"--- !u!23 &{RENDERER_FILE_ID}\n"
        "MeshRenderer:\n"
        f"  m_GameObject: {{fileID: {GAMEOBJECT_FILE_ID}}}\n"
        "  m_Enabled: 1\n"
        "  m_Materials: []\n"
    )


def meta_text(guid, main_file_id):
    return (
        "fileFormatVersion: 2\n"
        f"guid: {guid}\n"
        "NativeFormatImporter:\n"
        "  externalObjects: {}\n"
        f"  mainObjectFileID: {main_file_id}\n"
        "  userData: \n"
        "  assetBundleName: \n"
        "  assetBundleVariant: \n"
    )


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


def add_asset(archive, guid, pathname, asset_text, main_file_id):
    add_bytes(archive, f"{guid}/pathname", (pathname + "\n").encode("utf-8"))
    add_bytes(archive, f"{guid}/asset", asset_text.encode("utf-8"))
    add_bytes(archive, f"{guid}/asset.meta", meta_text(guid, main_file_id).encode("utf-8"))


def write_package(path):
    path = Path(path)
    path.parent.mkdir(parents=True, exist_ok=True)
    raw = io.BytesIO()
    with tarfile.open(fileobj=raw, mode="w", format=tarfile.USTAR_FORMAT) as archive:
        add_asset(archive, MESH_GUID, "Assets/PresentTriangle.asset", mesh_yaml(), PRESENT_MESH_FILE_ID)
        add_asset(archive, PREFAB_GUID, "Assets/MissingStaticMesh.prefab", prefab_yaml(), GAMEOBJECT_FILE_ID)
    path.write_bytes(gzip.compress(raw.getvalue(), mtime=0))
    return path


if __name__ == "__main__":
    write_package(sys.argv[1] if len(sys.argv) > 1 else DEFAULT_OUTPUT)
