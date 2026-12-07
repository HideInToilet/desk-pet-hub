"""Typed single-source policy invariants for desk-pet-hub."""

from __future__ import annotations

from dataclasses import dataclass


@dataclass(frozen=True)
class DeskPetRepoPolicy:
    banned_owners: tuple[str, ...] = ("lylei5", "liylei666-hub")
    expected_sprite_count: int = 51
    expected_avatar_count: int = 12
    sprite_dim: tuple[int, int, int] = (512, 512, 6)  # width, height, RGBA color type
    avatar_dim: tuple[int, int, int] = (128, 128, 6)
    required_privacy_markers: tuple[str, ...] = ("私有自用项目", "Private")
    max_agents_md_bytes: int = 1500
    forbidden_tracked_dirs: tuple[str, ...] = (
        "bin",
        "obj",
        "dist",
        "dist-standalone",
        "exports",
        "art_raw",
    )
    forbidden_tracked_suffixes: tuple[str, ...] = (
        ".exe",
        ".dll",
        ".pdb",
        ".env",
        ".pem",
        ".key",
        ".secret",
    )


POLICY = DeskPetRepoPolicy()
