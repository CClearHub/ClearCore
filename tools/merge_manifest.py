#!/usr/bin/env python3
"""Validate and merge `data/custom_manifest.yaml` into `data/manifest.yaml`."""

from __future__ import annotations

import argparse
from pathlib import Path
import sys
from typing import Any

import yaml

KNOWN_SECTIONS = {"files", "registry", "installDir", "cloud", "steam", "launch", "id"}
FORBIDDEN_TOKEN = "GameLiftAccessKeyId"


def unquote_top_key(line: str) -> str:
    key = line[:-1].strip()
    if len(key) >= 2 and ((key[0] == '"' and key[-1] == '"') or (key[0] == "'" and key[-1] == "'")):
        return key[1:-1]
    return key


def parse_manifest_blocks(manifest_path: Path) -> tuple[list[str], list[tuple[str, str]]]:
    """Stream-parse top-level game blocks without loading the whole YAML AST."""
    header_lines: list[str] = []
    blocks: list[tuple[str, str]] = []
    current_name: str | None = None
    current_lines: list[str] = []

    with manifest_path.open("r", encoding="utf-8") as fh:
        for raw_line in fh:
            line = raw_line.rstrip("\r\n")
            if current_name is None and (line == "---" or line.startswith("#") or not line.strip()):
                header_lines.append(line)
                continue

            if line and not line[0].isspace() and not line.startswith("#") and line != "---" and line.endswith(":"):
                if current_name is not None:
                    blocks.append((current_name, "\n".join(current_lines)))
                current_name = unquote_top_key(line)
                current_lines = [line]
            elif current_name is not None:
                current_lines.append(line)

    if current_name is not None:
        blocks.append((current_name, "\n".join(current_lines)))

    if not header_lines or header_lines[0] != "---":
        header_lines.insert(0, "---")
    return header_lines, blocks


def validate_manifest_file(manifest_path: Path) -> None:
    if not manifest_path.exists():
        raise ValueError(f"Manifest not found: {manifest_path}")
    size = manifest_path.stat().st_size
    if size < 1024:
        raise ValueError(f"Manifest too small ({size} bytes): {manifest_path}")

    head_chunks: list[str] = []
    has_markers = {"files:": False, "registry:": False, "steam:": False, "installdir:": False}
    with manifest_path.open("r", encoding="utf-8") as fh:
        for idx, line in enumerate(fh):
            if idx < 80:
                head_chunks.append(line)
            if FORBIDDEN_TOKEN in line:
                raise ValueError(f"Forbidden token '{FORBIDDEN_TOKEN}' found at line {idx + 1}")
            low = line.lower()
            for marker in has_markers:
                if not has_markers[marker] and marker in low:
                    has_markers[marker] = True

    head = "".join(head_chunks)
    head_low = head.lower()
    if "<html" in head_low or "<!doctype" in head_low:
        raise ValueError("Manifest contains HTML instead of YAML")
    if not head.lstrip().startswith("---"):
        raise ValueError("Manifest does not start with '---'")
    missing = [k for k, v in has_markers.items() if not v]
    if missing:
        raise ValueError(f"Manifest missing required markers: {', '.join(missing)}")


def load_custom_manifest(custom_path: Path) -> dict[str, dict[str, Any]]:
    if not custom_path.exists():
        return {}
    raw_text = custom_path.read_text(encoding="utf-8")
    if FORBIDDEN_TOKEN in raw_text:
        raise ValueError(f"Forbidden token '{FORBIDDEN_TOKEN}' found in {custom_path}")
    data = yaml.safe_load(raw_text)
    if data is None:
        return {}
    if not isinstance(data, dict):
        raise ValueError(f"{custom_path} must be a YAML mapping of game names to objects")

    validated: dict[str, dict[str, Any]] = {}
    for game_name, entry in data.items():
        if not isinstance(game_name, str) or not game_name.strip():
            raise ValueError(f"Invalid game key in {custom_path}: {game_name!r}")
        if not isinstance(entry, dict):
            raise ValueError(f"Entry for '{game_name}' must be a mapping")
        unknown = set(entry.keys()) - KNOWN_SECTIONS
        if unknown:
            raise ValueError(
                f"Entry '{game_name}' has unknown sections: {', '.join(sorted(unknown))}"
            )
        validated[game_name] = entry
    return validated


def deep_merge(base: dict[str, Any], override: dict[str, Any]) -> dict[str, Any]:
    merged = dict(base)
    for k, v in override.items():
        if isinstance(v, dict) and isinstance(merged.get(k), dict):
            merged[k] = deep_merge(merged[k], v)
        else:
            merged[k] = v
    return merged


def dump_single_block(game_name: str, entry: dict[str, Any]) -> str:
    dumped = yaml.safe_dump(
        {game_name: entry},
        sort_keys=True,
        allow_unicode=True,
        width=10000,
        default_flow_style=False,
    )
    return dumped.rstrip("\r\n")


def merge_manifests(
    manifest_path: Path,
    custom_path: Path,
    output_path: Path | None = None,
    check_only: bool = False,
) -> tuple[int, int, int]:
    validate_manifest_file(manifest_path)
    custom_entries = load_custom_manifest(custom_path)
    header_lines, blocks = parse_manifest_blocks(manifest_path)

    if check_only:
        return len(blocks), 0, 0

    index_by_lower = {name.lower(): idx for idx, (name, _) in enumerate(blocks)}
    added = 0
    updated = 0
    new_blocks: list[tuple[str, str]] = []

    for game_name, custom_entry in custom_entries.items():
        key_low = game_name.lower()
        if key_low in index_by_lower:
            idx = index_by_lower[key_low]
            orig_name, orig_raw = blocks[idx]
            parsed = yaml.safe_load(orig_raw)
            if not isinstance(parsed, dict) or orig_name not in parsed or not isinstance(parsed[orig_name], dict):
                raise ValueError(f"Failed to parse existing block for '{orig_name}'")
            merged_entry = deep_merge(parsed[orig_name], custom_entry)
            blocks[idx] = (orig_name, dump_single_block(orig_name, merged_entry))
            updated += 1
        else:
            new_blocks.append((game_name, dump_single_block(game_name, custom_entry)))
            added += 1

    if new_blocks:
        blocks.extend(new_blocks)
        blocks.sort(key=lambda item: item[0].lower())

    target = output_path or manifest_path
    if added > 0 or updated > 0 or output_path is not None:
        tmp_path = target.with_suffix(target.suffix + ".tmp")
        with tmp_path.open("w", encoding="utf-8", newline="\n") as fh:
            fh.write("\n".join(header_lines).rstrip("\n") + "\n")
            for _, block_text in blocks:
                fh.write(block_text.rstrip("\n") + "\n")
        tmp_path.replace(target)
        validate_manifest_file(target)

    return len(blocks), added, updated


def main() -> int:
    parser = argparse.ArgumentParser(description="Validate and merge ClearCore game save manifest.")
    parser.add_argument("--manifest", type=Path, default=Path("data/manifest.yaml"))
    parser.add_argument("--custom", type=Path, default=Path("data/custom_manifest.yaml"))
    parser.add_argument("--output", type=Path, default=None)
    parser.add_argument("--check", action="store_true", help="Validate only without modifying files")
    args = parser.parse_args()

    try:
        total, added, updated = merge_manifests(
            manifest_path=args.manifest,
            custom_path=args.custom,
            output_path=args.output,
            check_only=args.check,
        )
    except Exception as exc:
        print(f"ERROR: {exc}", file=sys.stderr)
        return 1

    mode = "CHECK OK" if args.check else "MERGE OK"
    print(f"{mode}: total_games={total}, added={added}, updated={updated}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
