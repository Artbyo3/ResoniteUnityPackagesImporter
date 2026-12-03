import copy
import json
from pathlib import Path

HERE = Path(__file__).resolve().parent
CATALOG = HERE.parent / "docs/AVATAR_COMPONENT_COVERAGE.json"
TRANSLATIONS = HERE / "capabilities-ja.json"
AUDIT_CONCERNS = {
    "Modes": "Independent Boolean controls do not establish exclusive mode selection.",
    "Puppet": "Endpoint bindings do not establish authored stop, axis or continuous puppet semantics.",
    "Toes": "The synthetic Toes_Curl property is not a resolved native toe-bone adapter.",
    "FxFloatAction": "Shape-effect bindings do not establish Animator float-parameter behavior.",
    "MaterialPropertyAction": "Shape-effect bindings do not establish native material-property behavior.",
}
LOCAL_STATUSES = {
    "supported": "supported", "partial": "limited", "indexed": "missing",
    "missing": "missing", "excluded": "not-applicable",
}


def local_support_snapshot(data, catalog_path=CATALOG, language="en"):
    if language not in {"en", "ja"}:
        raise ValueError("Unsupported snapshot language")
    catalog = json.loads(catalog_path.read_text(encoding="utf-8"))
    if catalog["schemaVersion"] != 1:
        raise ValueError("Unsupported local component catalog schema")
    entries = [entry for group in catalog["groups"] for entry in group["entries"]]
    by_type = {entry["name"]: entry for entry in entries}
    if len(by_type) != len(entries):
        raise ValueError("Duplicate local component type")
    translations = json.loads(TRANSLATIONS.read_text(encoding="utf-8")) if language == "ja" else None
    result = copy.deepcopy(data)
    if any(entry["framework"] == "vrcfury" for entry in result["entries"]):
        actions = next(group for group in catalog["groups"] if group["id"] == "vrcf-actions")
        for entry in actions["entries"]:
            result["entries"].append({
                "id": "vrcfury-action-" + entry["name"].lower(),
                "name": entry["name"], "type": entry["name"], "framework": "vrcfury",
                "outcome": translations["local_action_outcome"] if translations else "Preserve the authored action outcome using faithful native behavior.",
                "legacy": False,
                "source": {"repo": "VRCFury/VRCFury", "revision": actions["revision"], "path": entry["source"]},
            })
    for entry in result["entries"]:
        name = {"VRCPipelineManager": "PipelineManager"}.get(entry["type"], entry["type"])
        if name not in by_type:
            raise ValueError("No local component evidence for " + entry["type"])
        local = by_type[name]
        entry["status"] = LOCAL_STATUSES[local["status"]]
        if translations:
            if entry["id"] in translations["entries"] and "outcome" in translations["entries"][entry["id"]]:
                entry["outcome"] = translations["entries"][entry["id"]]["outcome"]
            if name in translations["local_actions"]:
                reason_text = translations["local_actions"][name]
            elif name in translations["local_reasons"]:
                reason_text = translations["local_reasons"][name]
            else:
                raise ValueError("Missing Japanese local reason for " + name)
            entry["summary"] = reason_text
            entry["reason"] = reason_text
        else:
            entry["summary"] = local["reason"]
            entry["reason"] = local["reason"]
        entry["evidence"] = list(dict.fromkeys(local["evidence"] + local["tests"]))
        for evidence in entry["evidence"]:
            resolved = (HERE.parent / evidence).resolve()
            if not resolved.is_relative_to(HERE.parent.resolve()) or not resolved.is_file():
                raise ValueError("Missing local evidence: " + evidence)
        entry["work"] = "unplanned"
        entry["issue"] = None
        if translations:
            entry["runtime_note"] = (
                "ローカルカタログにネイティブアダプターが記録されています（実機挙動は未検証です）。"
                if local["runtime"] else "ローカルカタログでネイティブランタイム対応は評価されていません。"
            )
        else:
            entry["runtime_note"] = (
                "Native adapter recorded in the local catalog; live behavior is unverified."
                if local["runtime"] else "No native runtime support credited by the local catalog."
            )
        if name in AUDIT_CONCERNS:
            entry["status"] = "re-evaluation"
            if translations:
                concern = translations["local_audit_concerns"][name]
                entry["summary"] = "セマンティック監査保留中: " + concern
                entry["reason"] = entry["summary"] + " 既存のコードやテストでは忠実な挙動は保証されません。"
                entry["runtime_note"] = "セマンティックレビュー保留中のためネイティブ挙動の評価は保留されています。"
            else:
                entry["summary"] = "Semantic audit pending: " + AUDIT_CONCERNS[name]
                entry["reason"] = entry["summary"] + " Existing code/tests do not certify faithful behavior."
                entry["runtime_note"] = "Native behavior credit withheld pending semantic review."
        if local["status"] != "excluded":
            entry["legacy"] = False
    result["local_snapshot"] = True
    if translations:
        result["scope"] = translations["scopes"]["local"]
    else:
        result["scope"] = (
            "Local working-tree snapshot, including uncommitted changes; unreleased and not live-tested. "
            "Existing card IDs are retained. MA/VRCFury inventories add all 19 VRCFury action cards in local mode. "
            "Card counts differ from the concrete-type coverage catalog; semantic-audit concerns receive no support credit. "
            "Missing legacy built outcomes remain conversion targets. "
            "Whole-avatar fidelity, mixed-source composition and lifecycle acceptance remain unverified."
        )
    return result
