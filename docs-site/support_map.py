import copy
import html
import json
import os
import re
from collections import Counter
from pathlib import Path
from urllib.parse import quote

from release_baseline import load_release_baseline
from local_support_snapshot import local_support_snapshot

HERE = Path(__file__).resolve().parent
LABELS = {
    "en": {"supported": "Supported", "limited": "Partial support", "missing": "Not supported", "re-evaluation": "Needs re-evaluation", "not-applicable": "Not applicable", "legacy": "Legacy"},
    "ja": {"supported": "対応", "limited": "一部対応", "missing": "非対応", "re-evaluation": "再評価中", "not-applicable": "対象外", "legacy": "レガシー"},
}
WORK = {
    "en": {"unplanned": "Not scheduled", "planned": "Planned", "in-progress": "In progress", "blocked": "Blocked"},
    "ja": {"unplanned": "未予定", "planned": "予定", "in-progress": "対応中", "blocked": "ブロック中"},
}


def load_capabilities(path=HERE / "capabilities.json"):
    data = json.loads(path.read_text(encoding="utf-8"))
    seen = set()
    for entry in data["entries"]:
        if entry["id"] in seen:
            raise ValueError("Duplicate capability: " + entry["id"])
        seen.add(entry["id"])
        if entry["framework"] not in {"ma", "vrcfury", "vrchat"} or entry["status"] not in LABELS["en"] or entry["work"] not in WORK["en"]:
            raise ValueError("Invalid capability state: " + entry["id"])
        if not all(entry.get(key) for key in ["name", "type", "outcome", "reason"]):
            raise ValueError("Incomplete capability: " + entry["id"])
        if entry["status"] in {"supported", "limited"} and (len(entry["evidence"]) < 2 or not entry.get("summary")):
            raise ValueError("Support requires implementation and test evidence")
        for evidence in entry["evidence"]:
            resolved = (HERE.parent / evidence).resolve()
            if not resolved.is_relative_to(HERE.parent.resolve()) or not resolved.is_file():
                raise ValueError("Missing evidence: " + evidence)
        source = entry["source"]
        repositories = {"vrchat-community/creator-docs"} if entry["framework"] == "vrchat" else {"bdunderscore/modular-avatar", "VRCFury/VRCFury"}
        if source["repo"] not in repositories or not re.fullmatch(r"[0-9a-f]{40}", source["revision"]):
            raise ValueError("Source must use a pinned upstream revision")
        extensions = (".md", ".mdx") if entry["framework"] == "vrchat" else (".cs",)
        if not source["path"].endswith(extensions) or ".." in Path(source["path"]).parts:
            raise ValueError("Invalid upstream path")
        issue = entry.get("issue")
        if issue and not re.fullmatch(r"https://github\.com/[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+/issues/[1-9][0-9]*", issue):
            raise ValueError("Invalid issue link")
        if entry["work"] != "unplanned" and (not issue or entry["status"] in {"legacy", "not-applicable", "re-evaluation"}):
            raise ValueError("Scheduled work requires a relevant capability and real tracking issue")
    return data


def load_capabilities_translations(path=HERE / "capabilities-ja.json"):
    data = json.loads(path.read_text(encoding="utf-8"))
    for key in ["capabilities", "vrchat", "local"]:
        if not isinstance(data.get("scopes", {}).get(key), str) or not data["scopes"][key].strip():
            raise ValueError("Missing Japanese capability scope: " + key)
    for key in ["excluded_reason", "local_action_outcome"]:
        if not isinstance(data.get(key), str) or not data[key].strip():
            raise ValueError("Missing Japanese capability field: " + key)
    for group in ["local_audit_concerns", "local_actions", "local_reasons", "entries"]:
        if not isinstance(data.get(group), dict):
            raise ValueError("Invalid Japanese capability group: " + group)
    for identifier, entry in data["entries"].items():
        if not all(isinstance(entry.get(key), str) and entry[key].strip() for key in ["outcome", "reason"]):
            raise ValueError("Incomplete Japanese capability entry: " + identifier)
    return data


def localize_capabilities(data, scope, local):
    translations = load_capabilities_translations()
    result = copy.deepcopy(data)
    if not local:
        result["scope"] = translations["scopes"]["vrchat" if scope == "vrchat" else "capabilities"]
        for entry in result["entries"]:
            translated = translations["entries"].get(entry["id"])
            if not translated:
                raise ValueError("Missing Japanese translation for " + entry["id"])
            entry["outcome"] = translated["outcome"]
            entry["reason"] = translated["reason"]
            if entry.get("summary"):
                if not translated.get("summary"):
                    raise ValueError("Missing Japanese summary for " + entry["id"])
                entry["summary"] = translated["summary"]
    for item in result.get("excluded", []):
        item["reason"] = translations["excluded_reason"]
    return result


def render_support_map(scope="all", data=None, local=None, language="en"):
    if scope not in {"all", "ma", "vrcfury", "vrchat"}:
        raise ValueError("Unknown capability scope")
    if language not in {"en", "ja"}:
        raise ValueError("Unknown capability language")
    data = data or load_capabilities(HERE / ("vrchat-capabilities.json" if scope == "vrchat" else "capabilities.json"))
    if local is None:
        local = os.environ.get("IMPORTER_DOCS_LOCAL_SNAPSHOT") == "1"
    if local:
        data = local_support_snapshot(data, language=language)
    if language == "ja":
        data = localize_capabilities(data, scope, local)
    labels = LABELS[language]
    work_labels = WORK[language]
    entries = [entry for entry in data["entries"] if scope == "all" or entry["framework"] == scope]
    counts = Counter(entry["status"] for entry in entries if not entry["legacy"])
    escape = html.escape
    release = load_release_baseline()
    evidence_base = f"https://github.com/{release['repository']}/blob/{release['revision']}/"
    applicable = [entry for entry in entries if entry["status"] in {"supported", "limited", "missing"} and not entry["legacy"]]
    numbers = {entry["id"]: index for index, entry in enumerate(applicable, 1)}
    grouped_rows = {"collection": [], "re-evaluation": [], "not-applicable": [], "legacy": []}
    symbols = {
        "supported": '<path d="m5 8 2 2 4-4"/>',
        "limited": '<path d="M8 2a6 6 0 0 0 0 12Z" fill="currentColor" stroke="none"/>',
        "missing": '',
        "re-evaluation": '<path d="M8 4.5a3.5 3.5 0 1 0 0 7 3.5 3.5 0 0 0 0-7z" fill="currentColor" stroke="none"/>',
        "not-applicable": '<path d="m4 12 8-8"/>',
        "legacy": '<path d="M8 4v4l3 2"/>',
    }
    for entry in entries:
        source = entry["source"]
        url = "https://github.com/" + source["repo"] + "/blob/" + source["revision"] + "/" + source["path"]
        evidence = "".join(
            '<li><code>' + escape(item) + '</code></li>' if local else
            '<li><a href="' + evidence_base + quote(item, safe="/") + '"><code>' + escape(item) + "</code></a></li>"
            for item in entry["evidence"])
        if language == "ja":
            proof_label = "ローカル作業ツリーの実装および回帰テストの根拠（未公開・実機テスト未実施）：" if local else "リリース済みソースの実装および回帰テストの根拠（実機の視覚的保証ではありません）："
            tracking = '<a href="' + escape(entry["issue"], quote=True) + '">追跡 Issue</a>' if entry.get("issue") else '予定された提供計画や追跡 Issue はありません。'
            upstream_label = "アップストリームソース"
        else:
            proof_label = "Local working-tree implementation and regression evidence; unreleased, not live-tested:" if local else "Released-source implementation and regression evidence, not a live visual guarantee:"
            tracking = '<a href="' + escape(entry["issue"], quote=True) + '">Tracking issue</a>' if entry.get("issue") else 'No scheduled delivery or tracking issue.'
            upstream_label = "Upstream source"
        proof = '<p>' + proof_label + '</p><ul>' + evidence + '</ul>' if evidence else ''
        if local:
            proof += '<p>' + escape(entry["runtime_note"]) + '</p>'
        work_badge = '<span class="support-work">' + work_labels[entry["work"]] + "</span>" if entry["work"] != "unplanned" else ""
        boundary = '<span class="support-row__outcome">' + escape(entry["summary"]) + "</span>" if entry.get("summary") else ""
        framework = {"ma": "MA", "vrcfury": "VRCFury", "vrchat": "VRChat SDK"}[entry["framework"]]
        group = "collection" if entry["id"] in numbers else "re-evaluation" if entry["status"] == "re-evaluation" else "legacy" if entry["legacy"] or entry["status"] == "legacy" else "not-applicable"
        serial = '<span class="support-row__serial">' + str(numbers[entry["id"]]).zfill(2) + '</span>' if group == "collection" else ''
        symbol = '<svg class="support-row__symbol" width="16" height="16" viewBox="0 0 16 16" fill="none" stroke="currentColor" stroke-width="1.4" aria-hidden="true"><circle cx="8" cy="8" r="6"/>' + symbols[entry['status']] + '</svg>'
        framework_label = '<small>' + framework + '</small>' if scope == "all" else ''
        grouped_rows[group].append(f'''<details class="support-row" name="support-components-{scope}" data-support-row data-framework="{entry['framework']}" data-status="{entry['status']}" data-work="{entry['work']}">
<summary><span class="support-row__name">{serial}{framework_label}<strong>{escape(entry['name'])}</strong></span><span class="support-row__badges"><span class="support-state support-state--{entry['status']}">{symbol}{labels[entry['status']]}</span>{work_badge}</span>{boundary}</summary>
<div class="support-row__detail"><div class="support-row__explanation"><p>{escape(entry['outcome'])}</p><p>{escape(entry['reason'])}</p><p><strong>{work_labels[entry['work']]}</strong> &mdash; {tracking}</p></div><div class="support-row__evidence">{proof}<p><a href="{escape(url, quote=True)}">{upstream_label}</a> &middot; <code>{escape(entry['type'])}</code></p></div></div>
</details>''')
    segments = "".join(
        '<span data-support-segment data-framework="' + entry["framework"] + '" data-status="' + entry["status"] + '"></span>'
        for entry in applicable
    )
    if language == "ja":
        scope_control = '<label>フレームワーク<select data-support-framework><option value="all">MA + VRCFury</option><option value="ma">Modular Avatar</option><option value="vrcfury">VRCFury</option></select></label>' if scope == 'all' else ''
        snapshot = ('<div class="support-collection__score"><strong><span data-support-complete>' + str(counts["supported"]) + '</span> / <span data-support-total>' + str(len(applicable)) + '</span></strong> 対応'
                    '<span class="support-collection__partial">一部対応 <span data-support-partial>' + str(counts["limited"]) + '</span></span></div>'
                    '<div class="support-collection__slots" data-support-slots role="img" aria-label="' + f'対応 {counts["supported"]}、一部対応 {counts["limited"]}、非対応 {counts["missing"]}' + '" style="--support-slot-count:' + str(max(1, len(applicable))) + '">' + segments + '</div>')
        groups = '<div class="support-map__group" data-support-group="collection" role="group" aria-label="対象コンポーネント"><div class="support-map__rows">' + ''.join(grouped_rows["collection"]) + '</div></div>'
        group_defs = [
            ("re-evaluation", "再評価中（外観および挙動のレビュー）", "アバターの視覚的忠実度およびランタイム挙動について設計上のレビューを行っているコンポーネントです。切り捨てられたわけではなく、ネイティブ Resonite マッピングを検討中です。"),
            ("not-applicable", "Resonite では対象外", "VRChat アップロードパイプラインのメタデータ、ネットワークビットフィールドパッキング、Unity エディタのコンパイラ修正などであり、ランタイムのアバター外観には影響しません。"),
            ("legacy", "レガシーコンポーネント", "旧バージョンのアップストリームモデルです。現在のコレクションには含まれません。"),
        ]
        heading = "<h2>VRChat SDK コンポーネント</h2>" if scope == "vrchat" else "<h2>MA + VRCFury 対応状況</h2>" if scope == "all" else ""
        caution = "ローカル作業ツリー（未公開）。実機テスト待ち。初期外観はライブ動作ではなく、一部対応はアバター全体の忠実度を意味しません。" if local else escape(release["version"]) + " &middot; 初期外観はライブ動作ではありません。一部対応には制限があります。"
        provenance = (
            "未コミットの変更を含むビルド時点のローカルチェックアウトです。根拠のパスはリリース済みソースではなくローカルファイルを参照しています。"
            "以前にインストールされた Mod とこの作業ツリーは異なる場合があります。ドキュメントのビルドは Mod のビルドやインストールを行いません。"
            if local else escape(release['version']) + "（公開日 " + escape(release['published']) + "）。ソースレビュー日：" + escape(release['reviewed']) + "。"
        )
        boundary = (
            "非対応は実装予定を意味しません。セマンティック監査の懸念がある項目はそのまま表示され、サポート評価は与えられません。ユーザーによる実機インポートの成功は主張していません。"
            if local else "非対応は実装予定を意味しません。ステータスは新しいローカル変更や完了した Resonite 実機テストではなく、ドキュメント化されたリリースソースを説明しています。直接的な移植が不要な場合でも、ネイティブの代替機能には設計が必要な場合があります。"
        )
        exclusions = '<p>除外されたフレームワーク／補助型：' + escape(', '.join(item['type'] for item in data['excluded'])) + '。</p>' if data['excluded'] else ''
        map_aria = "コンポーネント対応マップ"
        progress_aria = "コンポーネント対応状況"
        search_label = "コンポーネントを検索"
        show_label = "表示するコンポーネント"
        options_html = '<option value="current">現行すべて</option><option value="supported">対応</option><option value="limited">一部対応</option><option value="missing">非対応</option><option value="re-evaluation">再評価中</option><option value="not-applicable">対象外</option><option value="scheduled">予定あり</option><option value="legacy">レガシーモデル</option><option value="all">すべて</option>'
        scope_summary = f'インベントリ範囲と{"ローカルスナップショット" if local else "リリース情報"}'
    else:
        scope_control = '<label>Framework<select data-support-framework><option value="all">MA + VRCFury</option><option value="ma">Modular Avatar</option><option value="vrcfury">VRCFury</option></select></label>' if scope == 'all' else ''
        snapshot = ('<div class="support-collection__score"><strong><span data-support-complete>' + str(counts["supported"]) + '</span> / <span data-support-total>' + str(len(applicable)) + '</span></strong> supported'
                    '<span class="support-collection__partial"><span data-support-partial>' + str(counts["limited"]) + '</span> partial</span></div>'
                    '<div class="support-collection__slots" data-support-slots role="img" aria-label="' + str(counts["supported"]) + ' supported, ' + str(counts["limited"]) + ' partial, ' + str(counts["missing"]) + ' not supported" style="--support-slot-count:' + str(max(1, len(applicable))) + '">' + segments + '</div>')
        groups = '<div class="support-map__group" data-support-group="collection" role="group" aria-label="Applicable components"><div class="support-map__rows">' + ''.join(grouped_rows["collection"]) + '</div></div>'
        group_defs = [
            ("re-evaluation", "Under re-evaluation (Appearance & Behavior Review)", "Components undergoing architectural review for avatar visual fidelity and runtime behavior. Not discarded, but being evaluated for native Resonite mapping."),
            ("not-applicable", "Not applicable in Resonite", "VRChat upload pipeline metadata, network bitfield packing, and Unity editor compiler fixes. These do not affect runtime avatar appearance."),
            ("legacy", "Legacy components", "Older upstream models. Not part of the current collection."),
        ]
        heading = "<h2>VRChat SDK components</h2>" if scope == "vrchat" else "<h2>MA + VRCFury support</h2>" if scope == "all" else ""
        caution = "Local working tree (unreleased). Live test pending. Initial appearance is not live behavior; partial support is not whole-avatar fidelity." if local else escape(release["version"]) + " &middot; Initial appearance is not live behavior. Partial support has limits."
        provenance = (
            "Local checkout at build time, including uncommitted changes. Evidence paths refer to local files, not the released source. "
            "The previously installed mod and this working tree may differ; building documentation does not build or install the mod."
            if local else escape(release['version']) + ", published " + escape(release['published']) + ". Source review: " + escape(release['reviewed']) + "."
        )
        boundary = (
            "Unsupported does not mean planned. Semantic-audit concerns remain visible and receive no support credit. No user live-import success is claimed."
            if local else "Unsupported does not mean planned. Statuses describe the documented release source, not newer local changes or a completed Resonite live test. Native alternatives may still need design, even where a direct port is unnecessary."
        )
        exclusions = '<p>Excluded framework/helper types: ' + escape(', '.join(item['type'] for item in data['excluded'])) + '.</p>' if data['excluded'] else ''
        map_aria = "Component support map"
        progress_aria = "Component collection progress"
        search_label = "Find a component"
        show_label = "Show components"
        options_html = '<option value="current">All current</option><option value="supported">Supported</option><option value="limited">Partial support</option><option value="missing">Not supported</option><option value="re-evaluation">Needs re-evaluation</option><option value="not-applicable">Not applicable</option><option value="scheduled">Scheduled work</option><option value="legacy">Legacy models</option><option value="all">Everything</option>'
        scope_summary = f'Inventory scope &amp; {"local snapshot" if local else "release"}'
    for group, title, description in group_defs:
        if grouped_rows[group]:
            groups += '<section class="support-map__group support-map__group--excluded" data-support-group="' + group + '"><h3>' + title + '</h3><p class="support-map__group-note">' + description + '</p><div class="support-map__rows">' + ''.join(grouped_rows[group]) + '</div></section>'
    return f'''<section class="support-map" id="component-support" data-support-map data-support-scope="{scope}" aria-label="{map_aria}">
{heading}

<div class="support-collection" aria-label="{progress_aria}">{snapshot}</div>
<p class="support-map__caution">{caution}</p>
<div class="support-map__tools" data-support-tools hidden>
<label class="support-map__search"><span class="support-sr-only">{search_label}</span><input type="search" data-support-search placeholder="{search_label}" autocomplete="off"></label>
{scope_control}
<label><span class="support-sr-only">{show_label}</span><select data-support-status>{options_html}</select></label>
</div>
<p class="support-map__count" data-support-count role="status" aria-live="polite"></p>
{groups}
<details class="support-map__scope"><summary>{scope_summary}</summary><p>{provenance} {escape(data['scope'])}</p><p>{boundary}</p>{exclusions}</details>
</section>'''.replace('><', '>\n<')
