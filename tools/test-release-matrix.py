import importlib.util
from pathlib import Path
import unittest

spec = importlib.util.spec_from_file_location("release_matrix", Path(__file__).with_name("release-matrix.py"))
release_matrix = importlib.util.module_from_spec(spec)
spec.loader.exec_module(release_matrix)


class MatrixTests(unittest.TestCase):
    def test_full_release_includes_native_arm64(self):
        entries = release_matrix.matrix()["include"]
        self.assertEqual(len(entries), 6)
        self.assertEqual(next(e["os"] for e in entries if e["rid"] == "osx-arm64"), "macos-15")

    def test_skip_removes_only_arm64_mac(self):
        full = release_matrix.matrix()["include"]
        reduced = release_matrix.matrix(True)["include"]
        self.assertEqual(reduced, [e for e in full if e["rid"] != "osx-arm64"])
        self.assertEqual(len(reduced), 5)


if __name__ == "__main__":
    unittest.main()
