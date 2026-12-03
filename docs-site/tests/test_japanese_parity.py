import json
import sys
import tempfile
import tomllib
import unittest
from html.parser import HTMLParser
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from docs_navigation import is_section_link
from docs_workspace import load_workspace, prepare_workspace, render_answer, topic_content
from release_baseline import load_release_baseline
from support_map import load_capabilities, load_capabilities_translations, render_support_map
from visual_guides import load_visual_guides

HERE = Path(__file__).resolve().parents[1]


class LinkParser(HTMLParser):
    def __init__(self, body):
        super().__init__()
        self.links = []
        self.feed(body)

    def handle_starttag(self, tag, attributes):
        if tag == "a":
            self.links.append(dict(attributes).get("href", ""))


class JapaneseParityTests(unittest.TestCase):
    def test_zensical_ja_matches_english_structure_and_assets(self):
        en = tomllib.loads((HERE / "zensical.toml").read_text(encoding="utf-8"))["project"]
        ja = tomllib.loads((HERE / "zensical.ja.toml").read_text(encoding="utf-8"))["project"]
        self.assertEqual(len(ja["nav"]), 6)
        self.assertEqual(ja["nav"][0], {"何をインポートできる？": "reference/compatibility/index.md"})
        self.assertNotIn("navigation.sections", ja["theme"]["features"])
        self.assertEqual(ja["theme"]["language"], "ja")
        self.assertEqual([item.removeprefix("../") for item in ja["extra_css"]], en["extra_css"])
        self.assertEqual([item.removeprefix("../") for item in ja["extra_javascript"]], en["extra_javascript"])

    def test_workspace_ja_mirrors_english_topics_and_sidebar_order(self):
        en = load_workspace(HERE / "workspace.toml")
        ja = load_workspace(HERE / "workspace.ja.toml")
        self.assertEqual([g["id"] for g in ja["groups"]], [g["id"] for g in en["groups"]])
        self.assertEqual([g["default"] for g in ja["groups"]], [g["default"] for g in en["groups"]])
        fields = ["id", "group", "page", "route", "anchor", "capabilities"]
        self.assertEqual([{k: t.get(k) for k in fields} for t in ja["topics"]],
                         [{k: t.get(k) for k in fields} for t in en["topics"]])

        config = tomllib.loads((HERE / "zensical.ja.toml").read_text(encoding="utf-8"))
        def destinations(value):
            if isinstance(value, str):
                return [value]
            if isinstance(value, list):
                return [target for item in value for target in destinations(item)]
            return [target for item in value.values() for target in destinations(item)]
        sidebar = destinations(config["project"]["nav"])
        expected = [
            topic["route"] + "#" + topic["anchor"] if topic.get("anchor") else topic["page"]
            for topic in ja["topics"]
        ]
        self.assertTrue(set(expected).issubset(sidebar))
        for page in {topic["page"] for topic in ja["topics"]}:
            route = next(topic["route"] for topic in ja["topics"] if topic["page"] == page)
            positions = [sidebar.index(target) for target in expected if target.split("#", 1)[0] in {page, route}]
            self.assertEqual(positions, sorted(positions))

    def test_every_japanese_answer_resolves_without_cross_links(self):
        root = HERE / "pages/ja"
        ja = load_workspace(HERE / "workspace.ja.toml")
        guides = load_visual_guides(HERE / "visual-guides.ja.json")
        for topic in ja["topics"]:
            with self.subTest(topic=topic["id"]):
                content = topic_content(root, topic, root / topic["page"], language="ja")
                self.assertGreater(len(content), 80)
                self.assertNotIn("<docs-inline", content)
                body = render_answer(root, topic, root / topic["page"], language="ja", guides=guides)
                self.assertEqual([link for link in LinkParser(body).links if is_section_link(link)], [])
                self.assertNotIn("????", body)
                self.assertNotIn("\ufffd", body)
                if topic["id"] in {"license", "notices"}:
                    self.assertNotIn("visual-reference", body)
                else:
                    self.assertIn('<details class="visual-reference"', body)

    def test_visual_guides_ja_matches_english_structure_and_release(self):
        en_guides = load_visual_guides(HERE / "visual-guides.json")
        ja_guides = load_visual_guides(HERE / "visual-guides.ja.json")
        self.assertEqual(set(ja_guides), set(en_guides))
        self.assertEqual({k for k, v in ja_guides.items() if v.get("capture")},
                         {k for k, v in en_guides.items() if v.get("capture")})
        self.assertEqual({k for k, v in ja_guides.items() if v.get("composition")},
                         {"avatars", "compatibility", "missing-materials"})
        release = load_release_baseline()
        url = "https://github.com/" + release["repository"] + "/releases/download/" + release["version"] + "/" + release["archive"]
        self.assertEqual(ja_guides["install"]["actions"][0]["target"], url)
        instructions = (HERE / "pages/ja/getting-started/installation.md").read_text(encoding="utf-8")
        self.assertIn(url, instructions)
        self.assertNotIn("releases/latest", instructions)
        self.assertIn("SHA256SUMS.txt", instructions)
        landing = (HERE / "pages/ja/index.md").read_text(encoding="utf-8")
        self.assertIn(url, landing)
        self.assertNotIn("releases/latest", landing)
        self.assertNotIn("testing-build", landing)

    def test_capabilities_ja_covers_all_entries_and_local_snapshot(self):
        translations = load_capabilities_translations()
        ma_vrcf = load_capabilities(HERE / "capabilities.json")["entries"]
        vrchat = load_capabilities(HERE / "vrchat-capabilities.json")["entries"]
        all_entries = ma_vrcf + vrchat
        self.assertEqual(set(translations["entries"]), {entry["id"] for entry in all_entries})
        for entry in all_entries:
            if entry.get("summary"):
                self.assertTrue(translations["entries"][entry["id"]].get("summary"))
            coverage_name = "PipelineManager" if entry["type"] == "VRCPipelineManager" else entry["type"]
            self.assertTrue(translations["local_reasons"].get(coverage_name))

        release = load_release_baseline()
        prefix = "https://github.com/" + release["repository"] + "/blob/"
        for scope, expected_heading in [("vrchat", "VRChat SDK コンポーネント"), ("ma", ""), ("vrcfury", "")]:
            with self.subTest(scope=scope):
                rel_body = render_support_map(scope, local=False, language="ja")
                self.assertIn(release["version"], rel_body)
                self.assertIn("一部対応", rel_body)
                if expected_heading:
                    self.assertIn(expected_heading, rel_body)
                loc_body = render_support_map(scope, local=True, language="ja")
                self.assertIn("ローカル作業ツリー（未公開）", loc_body)
                self.assertNotIn(prefix, loc_body)

    def test_japanese_documentation_and_project_status_pages(self):
        doc = (HERE / "pages/ja/documentation/index.md").read_text(encoding="utf-8")
        status = (HERE / "pages/ja/project-status/index.md").read_text(encoding="utf-8")
        self.assertIn("data-project-pulse", doc)
        self.assertIn("<!-- local-mod-stage -->", doc)
        self.assertIn("label%3Aproject-status", doc)
        self.assertIn("data-project-activity", status)
        self.assertIn("<!-- local-mod-stage -->", status)
        self.assertIn("label%3Aproject-status", status)
        for text in [doc, status]:
            self.assertNotIn("Sample data", text)
            self.assertNotIn("sample items", text)

    def test_prepare_workspace_ja_renders_localized_shell(self):
        with tempfile.TemporaryDirectory() as temporary:
            destination = Path(temporary) / "pages"
            prepare_workspace(HERE / "pages/ja", destination, language="ja")
            generated = (destination / "getting-started/index.md").read_text(encoding="utf-8")
            self.assertIn('data-doc-lang="ja"', generated)
            self.assertIn("回答を検索", generated)
            self.assertIn('aria-label="検索結果"', generated)


if __name__ == "__main__":
    unittest.main()
