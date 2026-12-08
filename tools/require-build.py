"""Require the latest trusted build run for the release's exact commit; never start or wait for a build."""
import json
import os
from pathlib import Path
import sys
import urllib.parse
import urllib.error
import urllib.request


def select_run(runs, repository, sha, workflow_id):
    candidates = [run for run in runs if
                  run.get("head_sha") == sha
                  and run.get("workflow_id") == workflow_id
                  and run.get("event") in ("push", "workflow_dispatch")
                  and (run.get("head_repository") or {}).get("full_name", "").casefold() == repository.casefold()]
    # A newer pending/failed run supersedes an older success. Re-runs keep their run ID and expose their latest status.
    return max(candidates, key=lambda run: run["id"], default=None)


def validate(run, sha, workflow_url):
    if run is None:
        raise ValueError(f"No push/manual build exists for commit {sha}. Run build on this commit first: {workflow_url}")
    if run.get("status") != "completed" or run.get("conclusion") != "success":
        result = run.get("conclusion") or run.get("status") or "unknown"
        raise ValueError(f"Latest build for commit {sha} is {result}. Complete or fix that build, then start a NEW release run: {run['html_url']}")
    return run["html_url"]


def api(path, repository, token):
    request = urllib.request.Request(
        f"https://api.github.com/repos/{repository}/{path}",
        headers={"Authorization": f"Bearer {token}", "Accept": "application/vnd.github+json", "User-Agent": "PhoneBox-release"},
    )
    with urllib.request.urlopen(request, timeout=30) as response:
        return json.load(response)


def main():
    repository = os.environ["GITHUB_REPOSITORY"]
    sha = os.environ["GITHUB_SHA"]
    token = os.environ["GH_TOKEN"]
    workflow = api("actions/workflows/build.yml", repository, token)
    runs = []
    page = 1
    while True:
        query = urllib.parse.urlencode({"head_sha": sha, "per_page": 100, "page": page})
        data = api(f"actions/workflows/build.yml/runs?{query}", repository, token)
        batch = data["workflow_runs"]
        runs.extend(batch)
        if len(batch) < 100:
            break
        page += 1
    run = select_run(runs, repository, sha, workflow["id"])
    url = validate(run, sha, workflow["html_url"])
    message = f"Reused successful build for `{sha}`: {url}"
    print(message)
    if os.environ.get("GITHUB_STEP_SUMMARY"):
        with Path(os.environ["GITHUB_STEP_SUMMARY"]).open("a", encoding="utf-8") as summary:
            summary.write(message + "\n")


if __name__ == "__main__":
    try:
        main()
    except (ValueError, KeyError, urllib.error.URLError) as error:
        print(f"::error::{error}", file=sys.stderr)
        sys.exit(1)
