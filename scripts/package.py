# SPDX-FileCopyrightText: 2026 JramJAM
# SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
"""Verify the fresh build, archive it, then exercise the extracted launcher."""
import hashlib
import os
from pathlib import Path
import shutil
import subprocess
import tempfile
import time

APP = "JAM Theme Builder"
WINDOWS = os.name == "nt"
PLATFORM = "Windows" if WINDOWS else "Linux"
LAUNCHER = APP + (".exe" if WINDOWS else "")
ROOT = Path(__file__).resolve().parents[1]


def manifest(folder):
    expected = {LAUNCHER}
    resources = {"LICENSE", "README.md", "assets/Default Themes.json"}
    resources.update(f"docs/screenshots/{name}.png" for name in
                     ("collection", "details", "multiple", "picker", "roles"))
    if WINDOWS:
        resources.update({"licenses/dotnet/LICENSE.TXT", "licenses/dotnet/THIRD-PARTY-NOTICES.TXT"})
    else:
        resources.add("licenses/gircore/LICENSE.txt")
        expected.update(f"app/{APP}.{suffix}" for suffix in ("dll", "deps.json", "runtimeconfig.json"))
        expected.update(f"app/{name}.dll" for name in (
            "GLib-2.0", "GObject-2.0", "Gdk-4.0", "GdkPixbuf-2.0", "Gio-2.0",
            "Graphene-1.0", "Gsk-4.0", "Gtk-4.0", "HarfBuzz-0.0", "Pango-1.0",
            "PangoCairo-1.0", "cairo-1.0", "freetype2-2.0"))
    expected.update("app/" + name for name in resources)
    files = {}
    for path in folder.rglob("*"):
        name = path.relative_to(folder).as_posix()
        if path.is_symlink() or getattr(path, "is_junction", lambda: False)():
            raise ValueError("Linked package entry")
        if path.is_dir() and any(item.startswith(name + "/") for item in expected):
            continue
        if name not in expected or not path.is_file() or not path.stat().st_size:
            raise ValueError("Unexpected or empty package entry")
        files[name] = hashlib.sha256(path.read_bytes()).hexdigest()
    if expected != files.keys():
        raise ValueError(f"Missing files: {expected - files.keys()}")
    for name in resources:
        if (folder / "app" / name).read_bytes() != (ROOT / name).read_bytes():
            raise ValueError(f"Resource mismatch: {name}")
    if not WINDOWS and not os.access(folder / LAUNCHER, os.X_OK):
        raise ValueError("Launcher lost executable permission")
    return files


def smoke(folder, work):
    profile = work / "profile"
    profile.mkdir()
    env = dict(os.environ, LOCALAPPDATA=str(profile), XDG_CONFIG_HOME=str(profile),
               GSETTINGS_BACKEND="memory")
    setting = profile / (APP if WINDOWS else "jam-theme-builder") / "last-collection.txt"
    sample = folder / "app" / "Upgrade example.json"
    original = b'{"collectionVersion":"2.0.0","schemaVersion":2,"themes":[]}'

    def remembered():
        return setting.is_file() and Path(setting.read_text(encoding="utf-8-sig")) == sample

    def start(*args):
        proc = subprocess.Popen([folder / LAUNCHER, *args], cwd=work, env=env)
        try:
            for _ in range(300):
                if proc.poll() is not None:
                    raise RuntimeError("Launcher exited during startup")
                if args and remembered():
                    break
                time.sleep(0.1)
                if not args and _ >= 29:
                    break
            else:
                if WINDOWS:
                    subprocess.run(["powershell.exe", "-NoProfile", "-Command",
                                    f"Get-Process -Id {proc.pid} | Select-Object MainWindowTitle,Responding"])
                raise RuntimeError(f"Sample not remembered (setting exists: {setting.exists()})")
        finally:
            proc.terminate()
            proc.wait(timeout=10)

    start()
    if setting.exists():
        raise RuntimeError("New profile unexpectedly selected a collection")
    sample.write_bytes(original)
    start(sample)
    start()
    if sample.read_bytes() != original or not remembered():
        raise RuntimeError("Collection or saved path changed")


def main():
    base = ROOT / "dist" / PLATFORM.lower()
    expected = manifest(base / APP)
    version = os.environ["GITHUB_REF_NAME"] if os.getenv("GITHUB_REF_TYPE") == "tag" else "dev"
    out = ROOT / "dist" / "packages"
    out.mkdir(exist_ok=False)
    archive = Path(shutil.make_archive(str(out / f"{APP}-{PLATFORM}-{version}"),
                                       "zip" if WINDOWS else "gztar", base, APP))
    with tempfile.TemporaryDirectory(dir=os.getenv("RUNNER_TEMP")) as tmp:
        work = Path(tmp)
        shutil.unpack_archive(archive, work)
        if manifest(work / APP) != expected:
            raise ValueError("Package round trip failed")
        smoke(work / APP, work)
    digest = hashlib.sha256(archive.read_bytes()).hexdigest()
    print(digest, archive.name)
    if "GITHUB_STEP_SUMMARY" in os.environ:
        with open(os.environ["GITHUB_STEP_SUMMARY"], "a", encoding="utf-8") as summary:
            print(f"Verified {archive.name} SHA-256: {digest}", file=summary)
    if "GITHUB_OUTPUT" in os.environ:
        with open(os.environ["GITHUB_OUTPUT"], "a", encoding="utf-8") as output:
            print(f"sha256={digest}", file=output)


if __name__ == "__main__":
    main()
