import importlib.util
from pathlib import Path
import unittest

spec = importlib.util.spec_from_file_location("preflight", Path(__file__).with_name("release-preflight.py"))
preflight = importlib.util.module_from_spec(spec)
spec.loader.exec_module(preflight)


class ReleasePreflightTests(unittest.TestCase):
    def test_empty_version_uses_source(self):
        preflight.validate("", "0.10.15", None, None, "head")

    def test_existing_tag_without_release_at_same_commit_is_allowed(self):
        preflight.validate("0.10.15", "0.10.15", None, "head", "head")

    def test_existing_tag_at_different_commit_is_not_moved(self):
        with self.assertRaisesRegex(ValueError, "without moving"):
            preflight.validate("", "0.10.15", None, "old", "head")

    def test_published_release_is_not_overwritten(self):
        with self.assertRaisesRegex(ValueError, "published release"):
            preflight.validate("", "0.10.15", {"draft": False}, "head", "head")

    def test_draft_release_is_not_overwritten(self):
        with self.assertRaisesRegex(ValueError, "draft release"):
            preflight.validate("", "0.10.15", {"draft": True}, None, "head")

    def test_wrong_version_fails(self):
        with self.assertRaisesRegex(ValueError, "must match"):
            preflight.validate("0.10.14", "0.10.15", None, None, "head")


if __name__ == "__main__":
    unittest.main()
