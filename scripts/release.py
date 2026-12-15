#!/usr/bin/env python3
"""Release helper for the Random Card plugin.

Packages the plugin the way Jellyfin expects it from a plugin repository
(a zip holding the assembly and a meta.json) and maintains the repository
manifest (manifest.json), whose versions are listed from the newest to the
oldest.

Usage:
  release.py version <tag-or-version>
  release.py package --version V --dll PATH --out DIR [--changelog TEXT]
  release.py manifest --manifest PATH --version V --checksum MD5 --source-url URL
                      [--changelog TEXT] [--timestamp ISO] [--image-url URL]
"""

from __future__ import annotations

import argparse
import hashlib
import json
import re
import sys
import zipfile
from datetime import datetime, timezone
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
BUILD_YAML = ROOT / "build.yaml"
ZIP_PREFIX = "random-card"
_VERSION = re.compile(r"^v?(\d+)\.(\d+)\.(\d+)(?:\.(\d+))?$")


def normalize_version(value: str) -> str:
    """Turns 'v1.2.3' / '1.2.3' / '1.2.3.4' into the four-part version Jellyfin uses."""
    match = _VERSION.match(value.strip())
    if not match:
        raise ValueError(f"invalid version '{value}': expected [v]MAJOR.MINOR.PATCH[.REVISION]")
    return ".".join(part or "0" for part in match.groups())


def version_key(value: str) -> tuple[int, ...]:
    return tuple(int(part) for part in normalize_version(value).split("."))


def load_build_metadata(path: Path = BUILD_YAML) -> dict:
    import yaml  # PyYAML, only needed for this step

    with path.open(encoding="utf-8") as handle:
        data = yaml.safe_load(handle)
    for key in ("name", "guid", "targetAbi", "overview", "description", "category", "owner"):
        if not data.get(key):
            raise ValueError(f"build.yaml: missing '{key}'")
    data["description"] = " ".join(str(data["description"]).split())
    data["overview"] = " ".join(str(data["overview"]).split())
    return data


def utc_now() -> str:
    return datetime.now(timezone.utc).replace(microsecond=0).strftime("%Y-%m-%dT%H:%M:%SZ")


def md5_of(path: Path) -> str:
    digest = hashlib.md5()  # Jellyfin verifies repository packages with MD5.
    with path.open("rb") as handle:
        for chunk in iter(lambda: handle.read(1 << 16), b""):
            digest.update(chunk)
    return digest.hexdigest()


def package(version: str, dll: Path, out_dir: Path, changelog: str, meta: dict, timestamp: str) -> Path:
    """Builds random-card_<version>.zip with the assembly and its meta.json."""
    version = normalize_version(version)
    out_dir.mkdir(parents=True, exist_ok=True)
    archive = out_dir / f"{ZIP_PREFIX}_{version}.zip"
    plugin_meta = {
        "category": meta["category"],
        "changelog": changelog,
        "description": meta["description"],
        "guid": meta["guid"],
        "name": meta["name"],
        "overview": meta["overview"],
        "owner": meta["owner"],
        "targetAbi": meta["targetAbi"],
        "timestamp": timestamp,
        "version": version,
        "status": "Active",
        "autoUpdate": True,
        "imagePath": "",
        "assemblies": [],
    }
    with zipfile.ZipFile(archive, "w", zipfile.ZIP_DEFLATED) as zipped:
        zipped.write(dll, dll.name)
        zipped.writestr("meta.json", json.dumps(plugin_meta, ensure_ascii=False, indent=2) + "\n")
    return archive


def update_manifest(manifest: list, meta: dict, entry: dict, image_url: str | None = None) -> list:
    """Adds (or replaces) a version of the plugin; versions end up sorted newest first."""
    plugin = next((p for p in manifest if p.get("guid", "").lower() == meta["guid"].lower()), None)
    if plugin is None:
        plugin = {"guid": meta["guid"], "versions": []}
        manifest.append(plugin)
    # Plugin details always follow build.yaml.
    plugin.update({
        "name": meta["name"],
        "description": meta["description"],
        "overview": meta["overview"],
        "owner": meta["owner"],
        "category": meta["category"],
        "guid": meta["guid"],
    })
    if image_url:
        plugin["imageUrl"] = image_url
    entry = dict(entry, version=normalize_version(entry["version"]))
    versions = [v for v in plugin.get("versions", []) if normalize_version(v["version"]) != entry["version"]]
    versions.append(entry)
    versions.sort(key=lambda v: version_key(v["version"]), reverse=True)
    plugin["versions"] = versions
    # Keep a stable key order (Jellyfin does not care, humans reading diffs do).
    order = ["guid", "name", "description", "overview", "owner", "category", "imageUrl", "versions"]
    manifest[manifest.index(plugin)] = {k: plugin[k] for k in order if k in plugin} | {
        k: v for k, v in plugin.items() if k not in order}
    return manifest


def read_manifest(path: Path) -> list:
    if not path.exists() or not path.read_text(encoding="utf-8").strip():
        return []
    data = json.loads(path.read_text(encoding="utf-8"))
    if not isinstance(data, list):
        raise ValueError(f"{path}: a Jellyfin repository manifest must be a JSON array")
    return data


def write_manifest(path: Path, manifest: list) -> None:
    path.write_text(json.dumps(manifest, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = parser.add_subparsers(dest="command", required=True)

    p_version = sub.add_parser("version", help="print the normalized four-part version")
    p_version.add_argument("value")

    p_package = sub.add_parser("package", help="build the plugin zip and print its path and MD5")
    p_package.add_argument("--version", required=True)
    p_package.add_argument("--dll", required=True, type=Path)
    p_package.add_argument("--out", required=True, type=Path)
    p_package.add_argument("--changelog", default="")
    p_package.add_argument("--timestamp", default=None)

    p_manifest = sub.add_parser("manifest", help="add a version to the repository manifest")
    p_manifest.add_argument("--manifest", required=True, type=Path)
    p_manifest.add_argument("--version", required=True)
    p_manifest.add_argument("--checksum", required=True)
    p_manifest.add_argument("--source-url", required=True)
    p_manifest.add_argument("--changelog", default="")
    p_manifest.add_argument("--timestamp", default=None)
    p_manifest.add_argument("--image-url", default=None)

    for sub_parser in (p_package, p_manifest):
        sub_parser.add_argument("--build-yaml", type=Path, default=BUILD_YAML,
                                help="plugin metadata (default: build.yaml of this checkout)")

    args = parser.parse_args(argv)
    if args.command == "version":
        print(normalize_version(args.value))
        return 0

    meta = load_build_metadata(args.build_yaml)
    if args.command == "package":
        archive = package(args.version, args.dll, args.out, args.changelog, meta, args.timestamp or utc_now())
        print(f"{archive}\t{md5_of(archive)}")
        return 0

    if not re.fullmatch(r"[0-9a-f]{32}", args.checksum):
        parser.error("--checksum must be an MD5 hex digest")
    entry = {
        "version": args.version,
        "changelog": args.changelog,
        "targetAbi": meta["targetAbi"],
        "sourceUrl": args.source_url,
        "checksum": args.checksum,
        "timestamp": args.timestamp or utc_now(),
    }
    manifest = update_manifest(read_manifest(args.manifest), meta, entry, args.image_url)
    write_manifest(args.manifest, manifest)
    return 0


if __name__ == "__main__":
    sys.exit(main())
