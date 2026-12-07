"""Emit the native release matrix, optionally omitting unavailable macOS ARM64 runners."""
import json
import os


def matrix(skip_arm64=False):
    entries = [
        {"os": "windows-latest", "rid": "win-x64", "tfm": "net10.0-windows10.0.19041.0"},
        {"os": "windows-11-arm", "rid": "win-arm64", "tfm": "net10.0-windows10.0.19041.0"},
        {"os": "ubuntu-latest", "rid": "linux-x64", "tfm": "net10.0"},
        {"os": "ubuntu-24.04-arm", "rid": "linux-arm64", "tfm": "net10.0"},
        {"os": "macos-15-intel", "rid": "osx-x64", "tfm": "net10.0"},
    ]
    if not skip_arm64:
        entries.append({"os": "macos-15", "rid": "osx-arm64", "tfm": "net10.0"})
    return {"include": entries}


if __name__ == "__main__":
    print("value=" + json.dumps(matrix(os.environ.get("SKIP_MACOS_ARM64", "false").lower() == "true"), separators=(",", ":")))
