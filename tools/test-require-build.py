import importlib.util
from pathlib import Path
import unittest
from unittest.mock import patch
import os

spec = importlib.util.spec_from_file_location("require_build", Path(__file__).with_name("require-build.py"))
gate = importlib.util.module_from_spec(spec)
spec.loader.exec_module(gate)
REPO = "Muluo126/phonebox"
SHA = "a" * 40


def run(id=1, **changes):
    return dict(id=id, head_sha=SHA, workflow_id=123, event="push", head_repository={"full_name": REPO},
                status="completed", conclusion="success", html_url=f"https://github.com/{REPO}/actions/runs/{id}") | changes


class BuildGateTests(unittest.TestCase):
    def test_success_for_exact_commit_is_accepted(self):
        selected = gate.select_run([run()], REPO, SHA, 123)
        self.assertEqual(gate.validate(selected, SHA, "workflow"), run()["html_url"])

    def test_untrusted_or_unrelated_runs_are_ignored(self):
        candidates = [run(head_sha="other"), run(workflow_id=999), run(event="pull_request"),
                      run(head_repository={"full_name": "other/fork"}), run(head_repository=None)]
        self.assertIsNone(gate.select_run(candidates, REPO, SHA, 123))

    def test_manual_build_can_satisfy_gate(self):
        self.assertIsNotNone(gate.select_run([run(event="workflow_dispatch")], REPO, SHA, 123))

    def test_missing_build_explains_next_action(self):
        with self.assertRaisesRegex(ValueError, "Run build on this commit first: workflow"):
            gate.validate(None, SHA, "workflow")

    def test_newer_non_success_blocks_older_success(self):
        for status, conclusion in [("queued", None), ("in_progress", None), ("completed", "failure"),
                                   ("completed", "cancelled"), ("completed", "skipped"), ("completed", None)]:
            with self.subTest(status=status, conclusion=conclusion):
                selected = gate.select_run([run(id=2, status=status, conclusion=conclusion), run()], REPO, SHA, 123)
                with self.assertRaisesRegex(ValueError, "NEW release run:.*runs/2"):
                    gate.validate(selected, SHA, "workflow")

    def test_successful_retry_is_accepted(self):
        selected = gate.select_run([run(run_attempt=2)], REPO, SHA, 123)
        self.assertEqual(gate.validate(selected, SHA, "workflow"), run()["html_url"])

    def test_api_pages_are_all_checked(self):
        calls = []
        def api(path, repository, token):
            calls.append(path)
            if path == "actions/workflows/build.yml":
                return {"id": 123, "html_url": "workflow"}
            if gate.urllib.parse.parse_qs(gate.urllib.parse.urlparse(path).query)["page"] == ["1"]:
                return {"workflow_runs": [run(id=i, head_sha="other") for i in range(100)]}
            return {"workflow_runs": [run(id=101)]}
        with patch.dict(os.environ, {"GITHUB_REPOSITORY": REPO, "GITHUB_SHA": SHA, "GH_TOKEN": "test", "GITHUB_STEP_SUMMARY": ""}), patch.object(gate, "api", side_effect=api):
            gate.main()
        self.assertEqual(len(calls), 3)
        self.assertIn("head_sha=" + SHA, calls[-1])

    def test_api_failure_never_passes_gate(self):
        with patch.dict(os.environ, {"GITHUB_REPOSITORY": REPO, "GITHUB_SHA": SHA, "GH_TOKEN": "test"}), patch.object(gate, "api", side_effect=gate.urllib.error.URLError("offline")):
            with self.assertRaises(gate.urllib.error.URLError):
                gate.main()


if __name__ == "__main__":
    unittest.main()
