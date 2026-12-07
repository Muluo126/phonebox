"""Read-only release checks. Never move a tag or overwrite a published release."""
import argparse
import json
import os
from pathlib import Path
import re
import sys
import urllib.error
import urllib.request


def validate(requested, source, release, tag_commit, head):
    if requested and requested != source:
        raise ValueError(f"requested version {requested} must match the source version ({source}); leave version blank to use the source")
    if release is not None:
        kind = "draft release" if release.get("draft") else "published release"
        raise ValueError(f"v{source} already has a {kind}; finish that release or bump the source version")
    if tag_commit is not None and tag_commit != head:
        raise ValueError(f"v{source} points to {tag_commit}, not this source commit {head}; bump the version or run from that tag, without moving it")


def api(repository, path, token):
    request = urllib.request.Request(
        f"https://api.github.com/repos/{repository}/{path}",
        headers={"Authorization": f"Bearer {token}", "Accept": "application/vnd.github+json", "User-Agent": "PhoneBox-release"},
    )
    try:
        with urllib.request.urlopen(request, timeout=30) as response:
            return json.load(response)
    except urllib.error.HTTPError as error:
        if error.code == 404:
            return None
        raise


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--version", default="")
    args = parser.parse_args()
    root = Path(__file__).resolve().parents[1]
    source = re.search(r"<Version>([^<]+)</Version>", (root / "agent/PhoneBox.Agent/PhoneBox.Agent.csproj").read_text(encoding="utf-8"))[1]
    android = (root / "android/app/build.gradle.kts").read_text(encoding="utf-8")
    if f'versionName = "{source}"' not in android:
        raise ValueError("Android and agent versions do not match")
    # Fail before any network call when the input is wrong.
    validate(args.version.strip(), source, None, None, None)
    repository = os.environ["GITHUB_REPOSITORY"]
    token = os.environ["GH_TOKEN"]
    head = os.environ["GITHUB_SHA"]
    release = api(repository, f"releases/tags/v{source}", token)
    # A draft release may not be returned by the tag endpoint. Never silently replace it.
    page = 1
    while release is None:
        batch = api(repository, f"releases?per_page=100&page={page}", token)
        if not isinstance(batch, list):
            raise ValueError("GitHub did not return a release list")
        release = next((item for item in batch if item["tag_name"] == f"v{source}"), None)
        if release or len(batch) < 100:
            break
        page += 1
    ref = api(repository, f"git/ref/tags/v{source}", token)
    obj = ref["object"] if ref else None
    for _ in range(10):
        if obj is None or obj["type"] == "commit":
            break
        if obj["type"] != "tag":
            raise ValueError("release tag does not resolve to a commit")
        obj = api(repository, f"git/tags/{obj['sha']}", token)["object"]
    if obj is not None and obj["type"] != "commit":
        raise ValueError("release tag nesting is too deep")
    validate(args.version.strip(), source, release, obj["sha"] if obj else None, head)
    print(f"version={source}")


if __name__ == "__main__":
    try:
        main()
    except (ValueError, KeyError, urllib.error.URLError) as error:
        print(f"::error::{error}", file=sys.stderr)
        sys.exit(1)
