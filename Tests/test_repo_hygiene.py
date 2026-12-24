import ast
import hashlib
import io
import json
import re
import subprocess
import tempfile
import tokenize
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]

PERSONAL_PATH_RE = re.compile(
    r"(?:[A-Za-z]:[/\\]Users[/\\][A-Za-z0-9._-]+|/(?:Users|home)/[A-Za-z0-9._-]+)",
    re.IGNORECASE,
)
EMAIL_RE = re.compile(r"[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}")
MARKDOWN_LINK_RE = re.compile(r"!\[[^\]]*\]\(([^)]+)\)|\[[^\]]+\]\(([^)]+)\)")
AGENTS_PATH_RE = re.compile(r"(?:docs|docs-site|scripts|Tests)/[A-Za-z0-9_./-]+\.(?:md|json|py|ps1|csproj)")

PERSONAL_PATH_ALLOWLIST = {
    "Tests/ImportFailureReportTests.cs",
    "Tests/ImportResultTests.cs",
    "Tests/StructuredImportReportTests.cs",
    "Tests/AnonymousReportDiagnosticsTests.cs",
    "Tests/FailureReportDiagnosabilityTests.cs",
    "Tests/UITemplateAudit.cs",
    "Tests/RepoHygieneTests.cs",
    "Tests/test_repo_hygiene.py",
    "docs-site/tests/test_local_stage.py",
}

EMAIL_ALLOWLIST = {
    "Artbyo3@users.noreply.github.com",
    "sample@example.invalid",
    "help@example.com",
}

EMAIL_FILE_ALLOWLIST = {
    "LICENSE",
    "THIRD_PARTY_NOTICES.md",
    "UnityPackageImporter/XXHash.cs",
    "UnityPackageImporter/Materials/Resources/LICENSE.Poiyomi.txt",
}

TEXT_EXTENSIONS = {
    ".cs", ".csproj", ".py", ".ps1", ".md", ".txt", ".json", ".toml",
    ".yml", ".yaml", ".html", ".css", ".js", ".config", ".gitattributes", ".gitignore",
}


def tracked_files():
    result = subprocess.run(
        ["git", "ls-files"],
        cwd=ROOT,
        capture_output=True,
        text=True,
        check=False,
    )
    if result.returncode == 0:
        return [line.strip() for line in result.stdout.splitlines() if line.strip()]
    found = []
    for p in ROOT.rglob("*"):
        if not p.is_file():
            continue
        rel = p.relative_to(ROOT).as_posix()
        if any(seg in {".git", ".agents", ".resoloop", "bin", "obj", "scratch"} for seg in Path(rel).parts):
            continue
        found.append(rel)
    return sorted(found)


def check_python_no_comments_or_docstrings(rel_path, source):
    errors = []
    for tok in tokenize.generate_tokens(io.StringIO(source).readline):
        if tok.type == tokenize.COMMENT:
            line_no = tok.start[0]
            if line_no == 1 and tok.string.startswith("#!"):
                continue
            if line_no <= 2 and "coding" in tok.string:
                continue
            errors.append(f"{rel_path}:{line_no}: disallowed Python comment")
    tree = ast.parse(source, filename=rel_path)
    for node in ast.walk(tree):
        if isinstance(node, (ast.Module, ast.ClassDef, ast.FunctionDef, ast.AsyncFunctionDef)):
            if node.body and isinstance(node.body[0], ast.Expr):
                val = node.body[0].value
                if isinstance(val, ast.Constant) and isinstance(val.value, str):
                    errors.append(f"{rel_path}:{node.body[0].lineno}: disallowed docstring")
    return errors


def check_powershell_no_comments(rel_path, source):
    errors = []
    i = 0
    n = len(source)
    line = 1
    in_single = False
    in_double = False
    while i < n:
        ch = source[i]
        if ch == "\n":
            line += 1
            i += 1
            continue
        if in_single:
            if ch == "'":
                if i + 1 < n and source[i + 1] == "'":
                    i += 2
                    continue
                in_single = False
            i += 1
            continue
        if in_double:
            if ch == "`" and i + 1 < n:
                i += 2
                continue
            if ch == '"':
                in_double = False
            i += 1
            continue
        if ch == "'":
            in_single = True
            i += 1
            continue
        if ch == '"':
            in_double = True
            i += 1
            continue
        if ch == "<" and i + 1 < n and source[i + 1] == "#":
            errors.append(f"{rel_path}:{line}: disallowed PowerShell block comment")
            end = source.find("#>", i + 2)
            if end < 0:
                break
            line += source[i:end + 2].count("\n")
            i = end + 2
            continue
        if ch == "#":
            errors.append(f"{rel_path}:{line}: disallowed PowerShell comment")
            nl = source.find("\n", i)
            if nl < 0:
                break
            i = nl
            continue
        i += 1
    return errors


def check_readme_links_and_disclosure(root):
    readme = root / "README.md"
    if not readme.exists():
        return ["README.md is missing"]
    text = readme.read_text(encoding="utf-8")
    errors = []
    expected_badge = "![AI-generated content disclosure](docs/images/ai-disclosure.png)"
    if expected_badge not in text:
        errors.append("README.md is missing the required AI disclosure image")
    badge_file = root / "docs/images/ai-disclosure.png"
    if not badge_file.is_file() or badge_file.stat().st_size == 0:
        errors.append("docs/images/ai-disclosure.png is missing or empty")
    for match in MARKDOWN_LINK_RE.finditer(text):
        target = (match.group(1) or match.group(2) or "").strip()
        if not target or target.startswith(("http://", "https://", "mailto:", "#")):
            continue
        rel_target = target.split("#", 1)[0]
        if rel_target and not (root / rel_target).exists():
            errors.append(f"README.md broken relative link: {target}")
    return errors


def check_agents_references(root):
    agents = root / "AGENTS.md"
    if not agents.exists():
        return ["AGENTS.md is missing"]
    text = agents.read_text(encoding="utf-8")
    errors = []
    for rel in sorted(set(AGENTS_PATH_RE.findall(text))):
        if not (root / rel).exists():
            errors.append(f"AGENTS.md references missing path: {rel}")
    return errors


def check_template_manifest_hashes(root):
    templates_dir = root / "UnityPackageImporter/UI/Templates"
    manifest_path = templates_dir / "manifest.json"
    manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
    errors = []
    for name, entry in manifest.get("templates", {}).items():
        pkg_path = templates_dir / f"{name}.ResonitePackage"
        cfg_path = templates_dir / f"{name}.bindings.json"
        if not pkg_path.is_file() or not cfg_path.is_file():
            errors.append(f"Missing template files for {name}")
            continue
        pkg_sha = hashlib.sha256(pkg_path.read_bytes()).hexdigest()
        cfg_sha = hashlib.sha256(cfg_path.read_bytes().replace(b"\r\n", b"\n")).hexdigest()
        if pkg_sha != entry.get("packageSha256"):
            errors.append(f"{name}.ResonitePackage SHA-256 mismatch with manifest.json")
        if cfg_sha != entry.get("contractSha256"):
            errors.append(f"{name}.bindings.json SHA-256 mismatch with manifest.json")
    return errors


class RepoHygienePythonTests(unittest.TestCase):
    def test_python_files_have_no_comments_or_docstrings(self):
        errors = []
        for rel in tracked_files():
            if rel.endswith(".py"):
                errors.extend(check_python_no_comments_or_docstrings(rel, (ROOT / rel).read_text(encoding="utf-8")))
        self.assertEqual(errors, [])

    def test_powershell_scripts_have_no_comments(self):
        errors = []
        for rel in tracked_files():
            if rel.endswith(".ps1"):
                errors.extend(check_powershell_no_comments(rel, (ROOT / rel).read_text(encoding="utf-8")))
        self.assertEqual(errors, [])

    def test_readme_keeps_ai_disclosure_and_valid_links(self):
        self.assertEqual(check_readme_links_and_disclosure(ROOT), [])

    def test_tracked_files_contain_no_personal_paths_emails_or_co_authored_trailers(self):
        errors = []
        for rel in tracked_files():
            p = ROOT / rel
            if not p.is_file() or p.suffix.lower() not in TEXT_EXTENSIONS:
                continue
            text = p.read_text(encoding="utf-8", errors="ignore")
            if "Co-Authored-By:" in text and rel not in {"AGENTS.md", "Tests/test_repo_hygiene.py"}:
                errors.append(f"{rel}: contains Co-Authored-By")
            if rel not in PERSONAL_PATH_ALLOWLIST:
                m = PERSONAL_PATH_RE.search(text)
                if m:
                    errors.append(f"{rel}: personal path '{m.group(0)}'")
            if rel not in EMAIL_FILE_ALLOWLIST:
                for email in EMAIL_RE.findall(text):
                    if email not in EMAIL_ALLOWLIST:
                        errors.append(f"{rel}: unexpected email '{email}'")
        self.assertEqual(errors, [])

    def test_ui_template_manifest_matches_on_disk_sha256(self):
        self.assertEqual(check_template_manifest_hashes(ROOT), [])

    def test_agents_references_exist(self):
        self.assertEqual(check_agents_references(ROOT), [])

    def test_self_tests_reject_violations(self):
        self.assertEqual(check_python_no_comments_or_docstrings("ok.py", "#!/usr/bin/env python3\nx = '# not comment'\n"), [])
        self.assertTrue(check_python_no_comments_or_docstrings("bad.py", "x = 1 # comment\n"))
        self.assertTrue(check_python_no_comments_or_docstrings("bad.py", 'def f():\n    """doc"""\n    return 1\n'))
        self.assertEqual(check_powershell_no_comments("ok.ps1", '$s = "# string"\n'), [])
        self.assertTrue(check_powershell_no_comments("bad.ps1", "# comment\nWrite-Host 1\n"))
        self.assertTrue(check_powershell_no_comments("bad.ps1", "<# block #>\nWrite-Host 1\n"))
        with tempfile.TemporaryDirectory() as tmp:
            tmp_root = Path(tmp)
            (tmp_root / "docs/images").mkdir(parents=True)
            (tmp_root / "docs/images/ai-disclosure.png").write_bytes(b"png")
            (tmp_root / "README.md").write_text("# No badge\n[broken](missing.md)\n", encoding="utf-8")
            errs = check_readme_links_and_disclosure(tmp_root)
            self.assertEqual(len(errs), 2)
            (tmp_root / "AGENTS.md").write_text("See docs/MISSING_DOC.md\n", encoding="utf-8")
            self.assertTrue(check_agents_references(tmp_root))
