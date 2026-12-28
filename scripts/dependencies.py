# SPDX-FileCopyrightText: 2026 JramJAM
# SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
"""Report available updates without granting a bot repository write access."""
import json
import os
from pathlib import Path
import re
import subprocess
import urllib.request


def read_json(*args):
    return json.loads(subprocess.check_output(args))


def updates():
    files = [*Path(".github/workflows").glob("*.yml"), Path(".github/actions/native/action.yml")]
    text = "\n".join(path.read_text() for path in files)
    pins = set(re.findall(r"uses: ([\w-]+/[\w-]+)(?:/\w+)?@([a-f0-9]{40})", text))
    for repo, pin in sorted(pins):
        base = f"repos/{repo}"
        if repo == "github/codeql-action":
            releases = read_json("gh", "api", base + "/releases")
            tag = next(r["tag_name"] for r in releases if not r["prerelease"]
                       and re.fullmatch(r"v\d+\.\d+\.\d+", r["tag_name"]))
        else:
            tag = read_json("gh", "api", base + "/releases/latest")["tag_name"]
        sha = read_json("gh", "api", base + "/commits/" + tag)["sha"]
        if sha != pin:
            yield f"{repo} {tag} ({sha})"
    lint = read_json("gh", "api", "repos/rhysd/actionlint/releases/latest")["tag_name"]
    if f"actionlint/releases/download/{lint}/" not in text:
        yield f"actionlint {lint} (refresh the download digest)"
    url = "https://dotnetcli.blob.core.windows.net/dotnet/release-metadata/10.0/releases.json"
    with urllib.request.urlopen(url, timeout=30) as response:
        sdk = json.load(response)["latest-sdk"]
    if f"dotnet-version: '{sdk}'" not in text:
        yield f".NET SDK {sdk} (check host notices)"
    for project in ("src/linux", "tests/linux"):
        subprocess.run(["dotnet", "restore", project, "--locked-mode"], check=True)
        report = read_json("dotnet", "package", "list", "--project", project,
                           "--outdated", "--no-restore", "--format", "json")
        for item in report["projects"]:
            for framework in item.get("frameworks", []):
                for package in framework.get("topLevelPackages", []):
                    yield f"{project} {package['id']} {package['latestVersion']}"


if __name__ == "__main__":
    pending = list(updates())
    message = "\n".join("- " + item for item in pending) or "Dependencies are current."
    print(message)
    with open(os.environ["GITHUB_STEP_SUMMARY"], "a", encoding="utf-8") as summary:
        print(message, file=summary)
    if pending:
        raise SystemExit("Review available dependency updates.")
