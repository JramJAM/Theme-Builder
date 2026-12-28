# SPDX-FileCopyrightText: 2026 JramJAM
# SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
"""Stage and verify releases without Actions artifact storage."""
from datetime import datetime
import hashlib
import json
import os
from pathlib import Path
import re
import subprocess
import sys

REPO = "JramJAM/Theme-Builder"
API = f"repos/{REPO}"


def run(*args):
    return subprocess.check_output(args)


def api(path="", *args):
    return json.loads(run("gh", "api", API + path, *args))


def output(key, value):
    with open(os.environ["GITHUB_OUTPUT"], "a", encoding="utf-8") as stream:
        print(f"{key}={value}", file=stream)


def verify_ref(tag):
    if not re.fullmatch("[0-9]{8}", tag):
        raise ValueError("Expected YYYYMMDD")
    datetime.strptime(tag, "%Y%m%d")
    if api()["visibility"] != "public" or api(f"/commits/{tag}")["sha"] != os.environ["GITHUB_SHA"]:
        raise ValueError("Visibility or revision changed")


def assets(tag):
    return {"Linux": f"JAM Theme Builder-Linux-{tag}.tar.gz",
            "Windows": f"JAM Theme Builder-Windows-{tag}.zip"}


def check_downloads(release, tag, hashes):
    expected = {name.replace(" ", "."): (name, hashes[platform])
                for platform, name in assets(tag).items()}
    if len(release["assets"]) != 2 or {a["name"] for a in release["assets"]} != expected.keys():
        raise ValueError("Expected exactly the two platform archives")
    for asset in release["assets"]:
        label, digest = expected[asset["name"]]
        if asset["label"] != label or asset["state"] != "uploaded":
            raise ValueError("Incomplete or mislabeled upload")
        data = run("gh", "api", f"{API}/releases/assets/{asset['id']}",
                   "-H", "Accept: application/octet-stream")
        if hashlib.sha256(data).hexdigest() != digest:
            raise ValueError("Download checksum mismatch")


def main(mode):
    tag = os.environ["GITHUB_REF_NAME"]
    verify_ref(tag)
    if mode == "prepare":
        run("git", "merge-base", "--is-ancestor", "HEAD", "origin/main")
        existing = run("gh", "api", "--paginate", f"{API}/releases",
                       "--jq", ".[].tag_name").decode().splitlines()
        if tag in existing:
            raise ValueError("Release already exists. Inspect it before updating.")
        draft = api("/releases", "-f", f"tag_name={tag}", "-f", f"name={tag}",
                    "-f", "target_commitish=" + os.environ["GITHUB_SHA"], "-F", "draft=true")
        output("draft", draft["id"])
        return

    endpoint = "/releases/" + str(int(os.environ["DRAFT"]))
    draft = api(endpoint)
    if not draft["draft"] or draft["tag_name"] != tag or draft["name"] != tag:
        raise ValueError("Release draft changed")
    if mode == "upload":
        platform = os.environ["RUNNER_OS"]
        name = assets(tag)[platform]
        archive = Path("dist/packages") / name
        digest = hashlib.sha256(archive.read_bytes()).hexdigest()
        run("gh", "release", "upload", tag, f"{archive}#{name}", "--repo", REPO)
        output(platform, digest)
    elif mode == "publish":
        hashes = {p: os.environ[p.upper() + "_SHA"] for p in assets(tag)}
        check_downloads(draft, tag, hashes)
        lines = [f"{hashes[p]}  {name.replace(' ', '.')}" for p, name in assets(tag).items()]
        body = "Built from " + os.environ["GITHUB_SHA"] + "\n\nSHA-256\n\n" + "\n".join(
            "    " + line for line in lines)
        verify_ref(tag)
        api(endpoint, "-X", "PATCH", "-f", "body=" + body, "-F", "draft=false")
        check_downloads(api(f"/releases/tags/{tag}"), tag, hashes)
    else:
        raise ValueError("Unknown release operation")


if __name__ == "__main__":
    main(sys.argv[1])
