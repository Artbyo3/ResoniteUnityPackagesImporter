import html
import os
from pathlib import Path

KINDS = {"avatar", "compatibility", "diagnostic"}


def validate_composition(composition):
    if composition.get("kind") not in KINDS:
        raise ValueError("Unknown documentation composition")
    for field in ["kicker", "headline", "description", "image", "alt", "caption", "verdict"]:
        if not composition.get(field):
            raise ValueError("Incomplete documentation composition: " + field)
    if not all(composition["verdict"].get(field) for field in ["title", "text"]):
        raise ValueError("Composition requires an explicit boundary")
    if composition["kind"] == "avatar" and not composition.get("workflow"):
        raise ValueError("Avatar composition requires workflow")
    if composition["kind"] == "compatibility" and not composition.get("outcomes"):
        raise ValueError("Compatibility composition requires outcomes")
    if composition["kind"] == "diagnostic" and len(composition.get("cases", [])) != 2:
        raise ValueError("Diagnostic composition requires two distinct causes")
    for outcome in composition.get("outcomes", []):
        if outcome.get("state") not in {"yes", "partial", "no"}:
            raise ValueError("Invalid composition outcome state")


def render_composition(root, topic, host, technical, guide, language="en"):
    content = guide["composition"]
    escape = html.escape
    kind = content["kind"]
    ja = language == "ja"

    def asset(value):
        return escape(Path(os.path.relpath(root / value, host.parent)).as_posix(), quote=True)

    def image(filename, alternative, extra=""):
        return '<img src="' + asset("images/" + filename) + '" alt="' + escape(alternative, quote=True) + '" decoding="async" ' + extra + '>'

    heading = escape(content["headline"]).replace("\n", "<br>")
    parts = ['<div class="visual-guide field-guide field-guide--' + kind + '" data-visual-guide markdown="0">']
    parts.append('<div class="field-stage"><div class="field-copy">')
    parts.append('<h1 id="answer-title-' + topic["id"] + '" tabindex="-1">' + heading + '</h1>')
    parts.append('<p class="visual-lead field-description">' + escape(content["description"]) + '</p>')
    if kind == "compatibility":
        parts.append('<dl class="field-outcomes">')
        for outcome in content["outcomes"]:
            parts.append('<div class="field-outcome--' + outcome["state"] + '"><dt>' + escape(outcome["label"]) + '</dt><dd>' + escape(outcome["value"]) + '</dd></div>')
        parts.append('</dl>')
    if kind == "avatar":
        watch_label = "インポート動画を見る" if ja else "Watch the import"
        parts.append('<a class="field-primary" href="#demo-' + topic["id"] + '">' + watch_label + ' <span aria-hidden="true">&#8599;</span></a>')
    parts.append('</div><figure class="field-art">')
    if kind == "compatibility":
        parts.append('<div class="field-comparison" data-field-comparison style="--field-position:50%"><div class="field-comparison__images">')
        source_alt = "同じアバターの元の VRChat での外観。" if ja else "Original VRChat appearance of the same avatar."
        result_alt = "サンプルアバターの Resonite 変換結果。" if ja else "Resonite conversion of the example avatar."
        parts.append(image("avatar-vrchat.png", source_alt, 'class="field-comparison__source"'))
        parts.append(image("avatar-resonite.png", result_alt, 'class="field-comparison__result"'))
        range_label = "変換元と Resonite での外観を比較" if ja else "Compare source and Resonite appearance"
        range_text = "変換元の外観を 50% 表示" if ja else "50 percent source appearance"
        source_label = "VRChat オリジナル" if ja else "VRChat original"
        result_label = "Resonite 変換後" if ja else "Resonite conversion"
        parts.append('<span class="field-comparison__seam" aria-hidden="true"></span><input type="range" min="0" max="100" value="50" aria-label="' + range_label + '" aria-valuetext="' + range_text + '" hidden></div><div class="field-comparison__labels"><span>' + source_label + '</span><span>' + result_label + '</span></div></div>')
    else:
        parts.append(image(content["image"], content["alt"], 'class="field-art__image"'))
    parts.append('<figcaption>' + escape(content["caption"]) + '</figcaption></figure></div>')
    verdict = content["verdict"]
    if kind == "compatibility":
        parts.append('<p class="field-boundary"><strong>' + escape(verdict["title"]) + '</strong> ' + escape(verdict["text"]) + '</p>')
    else:
        parts.append('<div class="field-verdict"><strong>' + escape(verdict["title"]) + '</strong><p>' + escape(verdict["text"]) + '</p></div>')
    if kind == "avatar":
        kicker_text = "ステーション内での確認" if ja else "In the station"
        process_heading = "まずプレビュー。<br>準備ができたら生成。" if ja else "Preview first.<br>Create when ready."
        parts.append('<div class="field-process"><div class="field-process__intro"><p class="field-kicker">' + kicker_text + '</p><h2>' + process_heading + '</h2><p>' + escape(content["detail"]["text"]) + '</p></div><ol class="field-workflow">')
        for step in content["workflow"]:
            parts.append('<li><strong>' + escape(step["title"]) + '</strong><p>' + escape(step["text"]) + '</p></li>')
        parts.append('</ol></div>')
        poster = Path(os.path.relpath(root / "images/landing-poster.jpg", root / topic["route"])).as_posix()
        demo_kicker = "実際のデモ映像" if ja else "Actual demo footage"
        demo_heading = "ステーションの操作を見る。" if ja else "See the station in use."
        demo_note = "実際のインポート録画の一例であり、完全な互換性を保証するものではありません。" if ja else "One recorded import, not a promise of full compatibility."
        video_fallback = "お使いのブラウザは動画再生に対応していません。" if ja else "Your browser does not support video."
        parts.append('<div class="field-film" id="demo-' + topic["id"] + '"><div><p class="field-kicker">' + demo_kicker + '</p><h2>' + demo_heading + '</h2><p>' + demo_note + '</p></div><video controls playsinline preload="none" poster="' + escape(poster, quote=True) + '"><source src="' + asset("assets/landing-background.webm") + '" type="video/webm"><source src="' + asset("assets/landing-background.mp4") + '" type="video/mp4">' + video_fallback + '</video></div>')
    if kind == "diagnostic":
        parts.append('<div class="field-cases">')
        for case in content["cases"]:
            parts.append('<div><p class="field-kicker">' + escape(case["label"]) + '</p><h2>' + escape(case["title"]) + '</h2><p>' + escape(case["text"]) + '</p></div>')
        parts.append('</div>')
    if guide.get("notice"):
        parts.append('<p class="visual-notice">' + escape(guide["notice"]) + '</p>')
    parts.append('</div>')
    primary = '\n'.join(parts).replace('><', '>\n<')
    default_reference = "技術リファレンス" if ja else "Technical reference"
    reference = '<details class="visual-reference" id="reference-' + topic["id"] + '" markdown="1">\n<summary>' + escape(guide.get("reference", default_reference)) + '</summary>\n\n' + technical + '\n\n</details>'
    return primary + '\n\n' + reference
