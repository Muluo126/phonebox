import importlib.util
from pathlib import Path
import unittest

spec = importlib.util.spec_from_file_location("publish", Path(__file__).with_name("publish-after-build.py"))
publish = importlib.util.module_from_spec(spec)
spec.loader.exec_module(publish)
REPO = "owner/phonebox"
SHA = "a" * 40


def run(**changes):
    return dict(id=123, workflow_id=9, status="completed", conclusion="success", event="workflow_dispatch",
                head_branch="main", head_sha=SHA, head_repository={"full_name": REPO},
                head_commit={"message": "Merge upstream [auto-release] [skip ci]"}) | changes


class PublishAfterBuildTests(unittest.TestCase):
    def test_only_trusted_current_successful_opted_in_builds_are_eligible(self):
        self.assertTrue(publish.eligible(run(), REPO, 9, SHA))
        self.assertTrue(publish.eligible(run(event="push"), REPO, 9, SHA))
        for changes in [dict(event="pull_request"), dict(conclusion="failure"), dict(status="in_progress"),
                        dict(head_branch="feature"), dict(head_sha="old"), dict(workflow_id=10),
                        dict(head_commit=None), dict(head_repository={"full_name": "other/phonebox"})]:
            with self.subTest(changes=changes):
                self.assertFalse(publish.eligible(run(**changes), REPO, 9, SHA))

    def api(self, existing=False, main=SHA):
        calls = []
        def api(path, method="GET", body=None):
            calls.append((path, method, body))
            if path == "actions/workflows/build.yml": return {"id": 9}
            if path == "git/ref/heads/main": return {"object": {"sha": main}}
            if path.startswith("releases/tags/"): return {"id": 1} if existing else None
            if method == "POST": return None
            raise AssertionError(path)
        return api, calls

    def test_dispatches_public_release_only_after_success(self):
        api, calls = self.api()
        self.assertTrue(publish.dispatch(run(), REPO, "0.11.0", api))
        self.assertEqual(calls[-1], ("actions/workflows/release.yml/dispatches", "POST", {
            "ref": "main", "inputs": {"version": "0.11.0", "draft": "false", "skip_macos_arm64": "true"}}))

    def test_existing_release_is_not_overwritten(self):
        api, calls = self.api(existing=True)
        self.assertFalse(publish.dispatch(run(), REPO, "0.11.0", api))
        self.assertFalse(any(method == "POST" for _, method, _ in calls))

    def test_main_advancing_prevents_dispatch_of_stale_build(self):
        api, calls = self.api(main="newer")
        self.assertFalse(publish.dispatch(run(), REPO, "0.11.0", api))
        self.assertFalse(any(method == "POST" for _, method, _ in calls))

    def test_api_failure_does_not_dispatch(self):
        def api(*args): raise OSError("offline")
        with self.assertRaises(OSError): publish.dispatch(run(), REPO, "0.11.0", api)


if __name__ == "__main__":
    unittest.main()
