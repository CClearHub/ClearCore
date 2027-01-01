#!/usr/bin/env python3
"""Parse a ClearCore game-submission Issue body and merge it into custom_manifest.yaml + manifest.yaml."""

from __future__ import annotations

import argparse
import os
from pathlib import Path
import re
import sys
from typing import Any

import yaml

SCRIPT_DIR = Path(__file__).resolve().parent
if str(SCRIPT_DIR) not in sys.path:
    sys.path.insert(0, str(SCRIPT_DIR))

from merge_manifest import FORBIDDEN_TOKEN, KNOWN_SECTIONS, load_custom_manifest, merge_manifests

YAML_BLOCK_RE = re.compile(r"```ya?ml\s*\n(.*?)\n```", re.IGNORECASE | re.DOTALL)

ALLOWED_PATH_PREFIXES = (
    "<home>/",
    "<winDocuments>/",
    "<winSavedGames>/",
    "<winAppData>/",
    "<winLocalAppData>/",
    "<winLocalAppDataLow>/",
    "<winProgramData>/",
    "<winPublic>/",
    "<base>/",
    "<root>/userdata/<storeUserId>/",
)


def extract_yaml_block(issue_body: str) -> str:
    match = YAML_BLOCK_RE.search(issue_body)
    if not match:
        raise ValueError("No ```yaml ... ``` block found in issue body")
    return match.group(1)


def validate_submission_entry(raw_yaml: str) -> tuple[str, dict[str, Any]]:
    if FORBIDDEN_TOKEN in raw_yaml:
        raise ValueError(f"Forbidden token '{FORBIDDEN_TOKEN}' found")
    parsed = yaml.safe_load(raw_yaml)
    if not isinstance(parsed, dict) or len(parsed) != 1:
        raise ValueError("Submission YAML must contain exactly one top-level game entry")

    game_name, entry = next(iter(parsed.items()))
    if not isinstance(game_name, str) or not game_name.strip():
        raise ValueError("Invalid game name")
    if not isinstance(entry, dict):
        raise ValueError("Game entry must be a mapping")

    unknown = set(entry.keys()) - KNOWN_SECTIONS
    if unknown:
        raise ValueError(f"Unknown sections: {', '.join(sorted(unknown))}")

    files = entry.get("files")
    if files is not None:
        if not isinstance(files, dict):
            raise ValueError("'files' must be a mapping")
        for path_key in files:
            if not isinstance(path_key, str):
                raise ValueError("All file keys must be strings")
            norm = path_key.replace("\\", "/")
            if ".." in norm or ":" in norm:
                raise ValueError(f"Unsafe path in submission: {path_key}")
            if not any(norm.startswith(pfx) for pfx in ALLOWED_PATH_PREFIXES):
                raise ValueError(f"Path must use an allowed portable token: {path_key}")

    return game_name.strip(), entry


def update_custom_manifest(custom_path: Path, game_name: str, entry: dict[str, Any]) -> None:
    existing = load_custom_manifest(custom_path)
    existing[game_name] = entry

    header_comments: list[str] = []
    if custom_path.exists():
        for line in custom_path.read_text(encoding="utf-8").splitlines():
            if line.startswith("#") or not line.strip():
                header_comments.append(line)
            else:
                break

    dumped = yaml.safe_dump(
        existing,
        sort_keys=True,
        allow_unicode=True,
        width=10000,
        default_flow_style=False,
    )
    tmp_path = custom_path.with_suffix(custom_path.suffix + ".tmp")
    with tmp_path.open("w", encoding="utf-8", newline="\n") as fh:
        if header_comments:
            fh.write("\n".join(header_comments).rstrip("\n") + "\n")
        fh.write(dumped)
    tmp_path.replace(custom_path)


def main() -> int:
    parser = argparse.ArgumentParser(description="Apply a game-submission Issue to ClearCore manifests.")
    parser.add_argument("--body-file", type=Path, default=None, help="Path to file with issue body")
    parser.add_argument("--manifest", type=Path, default=Path("data/manifest.yaml"))
    parser.add_argument("--custom", type=Path, default=Path("data/custom_manifest.yaml"))
    parser.add_argument("--output", type=Path, default=None)
    args = parser.parse_args()

    if args.body_file is not None:
        issue_body = args.body_file.read_text(encoding="utf-8")
    else:
        issue_body = os.environ.get("ISSUE_BODY", "")

    if not issue_body.strip():
        print("ERROR: Empty issue body", file=sys.stderr)
        return 1

    try:
        raw_yaml = extract_yaml_block(issue_body)
        game_name, entry = validate_submission_entry(raw_yaml)
        update_custom_manifest(args.custom, game_name, entry)
        total, added, updated = merge_manifests(
            manifest_path=args.manifest,
            custom_path=args.custom,
            output_path=args.output,
            check_only=False,
        )
    except Exception as exc:
        print(f"ERROR: {exc}", file=sys.stderr)
        return 1

    print(f"APPLIED '{game_name}': total_games={total}, added={added}, updated={updated}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
