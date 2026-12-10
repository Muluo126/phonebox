"""Event-driven release dispatch after an opted-in main build; never poll or wait for a workflow."""
import json
import os
from pathlib import Path
import re
import urllib.request
import urllib.error
import xml.etree.ElementTree as ET


def eligible(run, repository, workflow_id, main_sha):
    return (run.get("conclusion") == "success" and run.get("status") == "completed"
            and run.get("event") in ("push", "workflow_dispatch") and run.get("head_branch") == "main"
            and (run.get("head_repository") or {}).get("full_name", "").casefold() == repository.casefold()
            and run.get("workflow_id") == workflow_id and run.get("head_sha") == main_sha
            and "[auto-release]" in (run.get("head_commit") or {}).get("message", ""))


def dispatch(run, repository, version, api):
    workflow = api("actions/workflows/build.yml")
    main = api("git/ref/heads/main")["object"]["sha"]
    if not eligible(run, repository, workflow["id"], main):
        print("No release dispatched: this is not the opted-in successful build of current main.")
        return False
    if not re.fullmatch(r"\d+\.\d+\.\d+", version):
        raise ValueError("Invalid source version")
    if api(f"releases/tags/v{version}") is not None:
        print(f"No release dispatched: v{version} already has a release.")
        return False
    api("actions/workflows/release.yml/dispatches", "POST", {
        "ref": "main", "inputs": {"version": version, "draft": "false", "skip_macos_arm64": "true"},
    })
    print(f"Public release v{version} dispatched after successful build {run['id']} ({main}).")
    return True


def main():
    repository, token = os.environ["GITHUB_REPOSITORY"], os.environ["GH_TOKEN"]
    event = json.loads(Path(os.environ["GITHUB_EVENT_PATH"]).read_text(encoding="utf-8"))
    version = ET.parse(Path(__file__).resolve().parents[1] / "agent/PhoneBox.Agent/PhoneBox.Agent.csproj").find(".//Version").text
    def api(path, method="GET", body=None):
        request = urllib.request.Request(f"https://api.github.com/repos/{repository}/{path}", method=method,
            data=json.dumps(body).encode() if body is not None else None,
            headers={"Authorization": f"Bearer {token}", "Accept": "application/vnd.github+json", "User-Agent": "PhoneBox-release"})
        try:
            with urllib.request.urlopen(request, timeout=30) as response:
                data = response.read()
                return json.loads(data) if data else None
        except urllib.error.HTTPError as error:
            if error.code == 404 and path.startswith("releases/tags/") and method == "GET":
                return None
            raise
    dispatch(event["workflow_run"], repository, version, api)


if __name__ == "__main__":
    main()
