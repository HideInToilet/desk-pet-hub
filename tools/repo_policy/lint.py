"""Executable lint rules enforcing DeskPetHub sprite/avatar completeness, privacy notice, and hygiene."""

from __future__ import annotations

import ast
import re
import struct
import subprocess
import xml.etree.ElementTree as ET
from dataclasses import dataclass
from pathlib import Path
from typing import Iterable

from .policy import POLICY, DeskPetRepoPolicy

PNG_SIG = b"\x89PNG\r\n\x1a\n"
MD_LINK_RE = re.compile(r"!?\[[^\]]*\]\(([^)]+)\)")
CODE_FENCE_RE = re.compile(r"```.*?```", re.DOTALL)
INLINE_CODE_RE = re.compile(r"`[^`]*`")
SEMVER_RE = re.compile(r"^\d+\.\d+\.\d+$")
SECRET_PATTERNS = (
    ("private-key", re.compile(r"-----BEGIN (?:RSA |OPENSSH |EC |DSA )?PRIVATE KEY-----")),
    ("github-pat", re.compile(r"\b(?:ghp_[A-Za-z0-9]{36}|github_pat_[A-Za-z0-9_]{20,})\b")),
    ("aws-key", re.compile(r"\bAKIA[0-9A-Z]{16}\b")),
)


@dataclass(frozen=True)
class Violation:
    rule: str
    path: str
    message: str

    def format(self) -> str:
        return f"[{self.rule}] {self.path}: {self.message}"


def _git_tracked_files(repo_root: Path) -> list[str]:
    proc = subprocess.run(
        ["git", "ls-files"],
        cwd=str(repo_root),
        capture_output=True,
        text=True,
        encoding="utf-8",
        errors="replace",
    )
    if proc.returncode == 0 and proc.stdout.strip():
        return [line.strip().replace("\\", "/") for line in proc.stdout.splitlines() if line.strip()]
    results: list[str] = []
    for item in repo_root.rglob("*"):
        if item.is_file() and ".git" not in item.parts:
            results.append(item.relative_to(repo_root).as_posix())
    return sorted(results)


def _read_png_ihdr(path: Path) -> tuple[int, int, int] | None:
    raw = path.read_bytes()
    if len(raw) < 26 or not raw.startswith(PNG_SIG):
        return None
    w, h, _depth, color_type = struct.unpack(">IIBB", raw[16:26])
    return (w, h, color_type)


def _expected_assets_from_spritebank(spritebank_text: str) -> tuple[list[str], list[str]]:
    tj_prefixes = re.findall(r'\(PetCharacter\.\w+,\s*"(tj_\w+)"\)', spritebank_text)
    tj_poses = re.findall(r'\(CharacterPose\.\w+,\s*"(\w+)"\)', spritebank_text)
    chibi_prefixes = re.findall(r'\(PetCharacter\.\w+,\s*"((?:fr|hp)_\w+)"\)', spritebank_text)
    chibi_suffixes = ["mouse_idle", "mouse_tap", "kb_left", "special", "sleep"]

    sprites = [f"Assets/Sprites/{p}_{s}.png" for p in tj_prefixes for s in tj_poses]
    sprites.extend(f"Assets/Sprites/{p}_{s}.png" for p in chibi_prefixes for s in chibi_suffixes)

    avatar_block = re.search(r"string\[\]\s+avatarKeys\s*=\s*\{(.*?)\};", spritebank_text, re.DOTALL)
    avatar_keys = re.findall(r'"([a-z0-9_]+)"', avatar_block.group(1)) if avatar_block else []
    avatars = [f"Assets/Avatars/{k}.png" for k in avatar_keys]
    return sprites, avatars


def check_assets_and_spritebank(repo_root: Path, policy: DeskPetRepoPolicy = POLICY) -> list[Violation]:
    """LINT-01: Verify every sprite & avatar referenced by SpriteBank.cs exists with valid RGBA PNG IHDR."""
    violations: list[Violation] = []
    sb_path = repo_root / "Rendering/SpriteBank.cs"
    if not sb_path.is_file():
        return [Violation("LINT-01", "Rendering/SpriteBank.cs", "missing SpriteBank.cs")]

    sprites, avatars = _expected_assets_from_spritebank(sb_path.read_text(encoding="utf-8-sig"))
    if len(sprites) != policy.expected_sprite_count:
        violations.append(
            Violation("LINT-01", "Rendering/SpriteBank.cs", f"parsed {len(sprites)} sprites != {policy.expected_sprite_count}")
        )
    if len(avatars) != policy.expected_avatar_count:
        violations.append(
            Violation("LINT-01", "Rendering/SpriteBank.cs", f"parsed {len(avatars)} avatars != {policy.expected_avatar_count}")
        )

    for rel in sprites:
        p = repo_root / rel
        if not p.is_file():
            violations.append(Violation("LINT-01", rel, "missing sprite PNG referenced by SpriteBank.cs"))
            continue
        ihdr = _read_png_ihdr(p)
        if ihdr != policy.sprite_dim:
            violations.append(Violation("LINT-01", rel, f"PNG spec {ihdr} != expected {policy.sprite_dim}"))

    for rel in avatars:
        p = repo_root / rel
        if not p.is_file():
            violations.append(Violation("LINT-01", rel, "missing avatar PNG referenced by SpriteBank.cs"))
            continue
        ihdr = _read_png_ihdr(p)
        if ihdr != policy.avatar_dim:
            violations.append(Violation("LINT-01", rel, f"PNG spec {ihdr} != expected {policy.avatar_dim}"))

    for extra in ("Assets/app.ico", "Assets/app_icon.png"):
        if not (repo_root / extra).is_file():
            violations.append(Violation("LINT-01", extra, "missing required application icon"))
    return violations


def check_readme_and_csproj(repo_root: Path, policy: DeskPetRepoPolicy = POLICY) -> list[Violation]:
    """LINT-02: Verify privacy notice, README relative links, and DeskPetHub.csproj version."""
    violations: list[Violation] = []
    readme_path = repo_root / "README.md"
    if not readme_path.is_file():
        violations.append(Violation("LINT-02", "README.md", "missing README.md"))
    else:
        text = readme_path.read_text(encoding="utf-8-sig")
        for marker in policy.required_privacy_markers:
            if marker not in text:
                violations.append(Violation("LINT-02", "README.md", f"missing required privacy marker '{marker}'"))
        cleaned = CODE_FENCE_RE.sub("", text)
        cleaned = INLINE_CODE_RE.sub("", cleaned)
        for match in MD_LINK_RE.finditer(cleaned):
            raw_target = match.group(1).strip().strip("<>")
            if not raw_target or raw_target.startswith(("#", "http://", "https://", "mailto:", "file://")):
                continue
            target_no_anchor = raw_target.split("#", 1)[0].split("?", 1)[0]
            if target_no_anchor and not (readme_path.parent / target_no_anchor).resolve().exists():
                violations.append(Violation("LINT-02", "README.md", f"broken relative link '{raw_target}'"))

    csproj_path = repo_root / "DeskPetHub.csproj"
    if not csproj_path.is_file():
        violations.append(Violation("LINT-02", "DeskPetHub.csproj", "missing DeskPetHub.csproj"))
    else:
        root = ET.fromstring(csproj_path.read_text(encoding="utf-8-sig"))
        ver = None
        for elem in root.iter():
            if (elem.tag == "Version" or elem.tag.endswith("}Version")) and elem.text:
                ver = elem.text.strip()
                break
        if not ver or not SEMVER_RE.match(ver):
            violations.append(Violation("LINT-02", "DeskPetHub.csproj", f"invalid or missing <Version>: {ver!r}"))
    return violations


def check_hygiene_and_python_syntax(
    repo_root: Path, tracked_files: Iterable[str], policy: DeskPetRepoPolicy = POLICY
) -> list[Violation]:
    """LINT-03 & LINT-04: Ban build artifacts, secrets, deprecated GitHub owners, and syntax errors."""
    violations: list[Violation] = []
    forbidden_dirs = set(policy.forbidden_tracked_dirs)
    banned_owner_re = re.compile(
        r"github\.com[:/](?:" + "|".join(re.escape(o) for o in policy.banned_owners) + r")/",
        re.IGNORECASE,
    )

    for rel in tracked_files:
        parts = rel.split("/")
        if parts[0] in forbidden_dirs:
            violations.append(Violation("LINT-03", rel, f"build/export directory '{parts[0]}/' must not be tracked"))
            continue
        lower = rel.lower()
        if any(lower.endswith(sfx) for sfx in policy.forbidden_tracked_suffixes):
            violations.append(Violation("LINT-03", rel, "binary build output or secret file must not be tracked"))
            continue
        full = repo_root / rel
        if not full.is_file():
            continue
        if rel.endswith(".py"):
            try:
                ast.parse(full.read_text(encoding="utf-8-sig"), filename=rel)
            except SyntaxError as exc:
                violations.append(Violation("LINT-04", rel, f"Python syntax error at line {exc.lineno}: {exc.msg}"))
        if full.suffix.lower() in {".md", ".py", ".cs", ".xaml", ".csproj", ".json", ".yml", ".yaml", ".txt"}:
            text = full.read_text(encoding="utf-8-sig", errors="replace")
            if banned_owner_re.search(text):
                violations.append(Violation("LINT-03", rel, "contains deprecated GitHub owner URL (use HideInToilet)"))
            if not rel.startswith("tests/"):
                for label, pat in SECRET_PATTERNS:
                    if pat.search(text):
                        violations.append(Violation("LINT-03", rel, f"potential secret detected ({label})"))
    return violations


def check_agents_md(repo_root: Path, strict_docs: bool, policy: DeskPetRepoPolicy = POLICY) -> list[Violation]:
    """LINT-05: Keep root AGENTS.md present and concise."""
    agents_path = repo_root / "AGENTS.md"
    if not agents_path.is_file():
        return [Violation("LINT-05", "AGENTS.md", "missing minimal root AGENTS.md")]
    size = agents_path.stat().st_size
    if strict_docs and size > policy.max_agents_md_bytes:
        return [
            Violation(
                "LINT-05",
                "AGENTS.md",
                f"AGENTS.md is {size} bytes (cap {policy.max_agents_md_bytes} bytes); move rules into lints/tests",
            )
        ]
    return []


def run_all_checks(
    repo_root: Path,
    *,
    strict_docs: bool = False,
    policy: DeskPetRepoPolicy = POLICY,
) -> list[Violation]:
    tracked = _git_tracked_files(repo_root)
    violations: list[Violation] = []
    violations.extend(check_assets_and_spritebank(repo_root, policy))
    violations.extend(check_readme_and_csproj(repo_root, policy))
    violations.extend(check_hygiene_and_python_syntax(repo_root, tracked, policy))
    violations.extend(check_agents_md(repo_root, strict_docs, policy))
    return violations
