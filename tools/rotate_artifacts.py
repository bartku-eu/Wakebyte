#!/usr/bin/env python3
"""Keep only the newest standard builds in ``artifacts/``.

A standard build is a complete ``build-<BuildID>/`` directory containing a
runnable win-x64 publish output. Loose logs, manifests and unrelated files are
not build artifacts; the build script keeps them outside this directory.

Usage:
    python3 tools/rotate_artifacts.py [--root PATH] [--keep 3] [--dry-run]
"""

from __future__ import annotations

import argparse
import re
import shutil
import sys
from pathlib import Path

DEFAULT_KEEP = 3
BUILD_DIR = re.compile(r"^build-(\d{9})$")


def find_builds(artifacts: Path) -> dict[str, Path]:
    builds: dict[str, Path] = {}
    if not artifacts.is_dir():
        return builds
    for entry in artifacts.iterdir():
        if not entry.is_dir() or entry.is_symlink():
            continue
        match = BUILD_DIR.match(entry.name)
        if match:
            builds[match.group(1)] = entry
    return builds


def rotate(root: Path, keep: int, dry_run: bool) -> tuple[list[str], list[Path]]:
    builds = find_builds(root / "artifacts")
    ids = sorted(builds, reverse=True)
    remove_ids = ids[keep:]
    removed: list[Path] = []
    for build_id in remove_ids:
        path = builds[build_id]
        removed.append(path)
        if not dry_run:
            shutil.rmtree(path)
    return remove_ids, removed


def parse_args(argv: list[str]) -> argparse.Namespace:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--root", default=str(Path(__file__).resolve().parent.parent),
                        help="project root containing artifacts/ (default: repository root)")
    parser.add_argument("--keep", type=int, default=DEFAULT_KEEP,
                        help="number of newest standard builds to keep (default: 3)")
    parser.add_argument("--dry-run", action="store_true",
                        help="list builds that would be removed without deleting")
    return parser.parse_args(argv)


def main(argv: list[str]) -> int:
    args = parse_args(argv)
    if args.keep < 1:
        print("rotate_artifacts: --keep must be at least 1", file=sys.stderr)
        return 2
    root = Path(args.root).resolve()
    entries_before = find_builds(root / "artifacts")
    ids = sorted(entries_before, reverse=True)
    remove_ids, removed = rotate(root, args.keep, args.dry_run)
    kept_ids = ids[:args.keep]
    if not remove_ids:
        print(f"artifacts: {len(kept_ids)} standard build(s), nothing to remove")
        return 0

    verb = "would remove" if args.dry_run else "removed"
    print(f"artifacts: {verb} {len(remove_ids)} old standard build(s); kept newest {len(kept_ids)}: "
          + ", ".join(kept_ids))
    for path in removed:
        print(f"  {verb}: {path.relative_to(root)}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main(sys.argv[1:]))
