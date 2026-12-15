"""Tests of scripts/release.py (python3 -m unittest discover -s scripts)."""

import json
import subprocess
import sys
import tempfile
import unittest
import zipfile
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import release  # noqa: E402

SCRIPT = Path(release.__file__)


def entry(version, timestamp="2026-01-01T00:00:00Z"):
    return {"version": version, "changelog": f"v{version}", "targetAbi": "12.4.0.0",
            "sourceUrl": f"https://example.invalid/{version}.zip", "checksum": "0" * 32, "timestamp": timestamp}


class VersionTests(unittest.TestCase):
    def test_normalize(self):
        self.assertEqual(release.normalize_version("v1.2.3"), "1.2.3.0")
        self.assertEqual(release.normalize_version("1.2.3"), "1.2.3.0")
        self.assertEqual(release.normalize_version("1.2.3.4"), "1.2.3.4")

    def test_invalid(self):
        for bad in ("", "1.2", "v1.2.3-beta", "latest", "1.2.3.4.5"):
            with self.assertRaises(ValueError, msg=bad):
                release.normalize_version(bad)

    def test_numeric_ordering(self):
        self.assertGreater(release.version_key("1.10.0"), release.version_key("1.9.3"))


class ManifestTests(unittest.TestCase):
    def setUp(self):
        self.meta = release.load_build_metadata()

    def test_build_yaml_metadata(self):
        self.assertEqual(self.meta["guid"], "4b29818b-39e3-4ba4-828a-cc1e8075f8b4")
        self.assertEqual(self.meta["name"], "Random Card")
        self.assertNotIn("\n", self.meta["description"])

    def test_creates_plugin_entry(self):
        manifest = release.update_manifest([], self.meta, entry("1.0.0"))
        self.assertEqual(len(manifest), 1)
        plugin = manifest[0]
        for key in ("guid", "name", "description", "overview", "owner", "category", "versions"):
            self.assertIn(key, plugin)
        self.assertEqual(plugin["versions"][0]["version"], "1.0.0.0")

    def test_versions_newest_first_whatever_the_release_order(self):
        manifest = []
        for version in ("1.0.0", "1.10.0", "1.2.0", "2.0.0", "1.9.1"):
            manifest = release.update_manifest(manifest, self.meta, entry(version))
        versions = [v["version"] for v in manifest[0]["versions"]]
        self.assertEqual(versions, ["2.0.0.0", "1.10.0.0", "1.9.1.0", "1.2.0.0", "1.0.0.0"])

    def test_republishing_a_version_replaces_it(self):
        manifest = release.update_manifest([], self.meta, entry("1.0.0", "2026-01-01T00:00:00Z"))
        manifest = release.update_manifest(manifest, self.meta, entry("v1.0.0.0", "2026-02-01T00:00:00Z"))
        self.assertEqual(len(manifest[0]["versions"]), 1)
        self.assertEqual(manifest[0]["versions"][0]["timestamp"], "2026-02-01T00:00:00Z")

    def test_other_plugins_are_kept(self):
        other = {"guid": "00000000-0000-0000-0000-000000000001", "name": "Other", "versions": [entry("9.0.0")]}
        manifest = release.update_manifest([other], self.meta, entry("1.0.0"))
        self.assertEqual(len(manifest), 2)
        self.assertEqual(manifest[0], other)

    def test_committed_manifest_is_valid(self):
        manifest = release.read_manifest(release.ROOT / "manifest.json")
        plugin = next(p for p in manifest if p["guid"] == self.meta["guid"])
        keys = [release.version_key(v["version"]) for v in plugin["versions"]]
        self.assertEqual(keys, sorted(keys, reverse=True))
        for version in plugin["versions"]:
            self.assertEqual(set(version), {"version", "changelog", "targetAbi", "sourceUrl", "checksum", "timestamp"})


class CliTests(unittest.TestCase):
    def run_cli(self, *args):
        return subprocess.run([sys.executable, str(SCRIPT), *args], check=True, capture_output=True, text=True).stdout

    def test_package_and_manifest(self):
        with tempfile.TemporaryDirectory() as tmp:
            tmp = Path(tmp)
            dll = tmp / "Jellyfin.Plugin.RandomCard.dll"
            dll.write_bytes(b"not really an assembly")
            path, checksum = self.run_cli("package", "--version", "v1.4.2", "--dll", str(dll),
                                          "--out", str(tmp / "out"), "--changelog", "Nouveautés").strip().split("\t")
            self.assertTrue(path.endswith("random-card_1.4.2.0.zip"))
            self.assertEqual(checksum, release.md5_of(Path(path)))
            with zipfile.ZipFile(path) as zipped:
                self.assertEqual(sorted(zipped.namelist()), ["Jellyfin.Plugin.RandomCard.dll", "meta.json"])
                meta = json.loads(zipped.read("meta.json"))
            self.assertEqual(meta["version"], "1.4.2.0")
            self.assertEqual(meta["changelog"], "Nouveautés")
            self.assertEqual(meta["guid"], "4b29818b-39e3-4ba4-828a-cc1e8075f8b4")

            manifest_path = tmp / "manifest.json"
            for version in ("1.0.0", "1.4.2", "1.1.0"):
                self.run_cli("manifest", "--manifest", str(manifest_path), "--version", version,
                             "--checksum", checksum, "--source-url", f"https://example.invalid/{version}.zip")
            manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
            self.assertEqual([v["version"] for v in manifest[0]["versions"]], ["1.4.2.0", "1.1.0.0", "1.0.0.0"])

    def test_rejects_bad_checksum(self):
        with tempfile.TemporaryDirectory() as tmp:
            result = subprocess.run([sys.executable, str(SCRIPT), "manifest", "--manifest", f"{tmp}/m.json",
                                     "--version", "1.0.0", "--checksum", "nope", "--source-url", "x"],
                                    capture_output=True, text=True)
            self.assertNotEqual(result.returncode, 0)


if __name__ == "__main__":
    unittest.main()
