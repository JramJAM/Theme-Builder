#!/bin/sh
# SPDX-FileCopyrightText: 2026 JramJAM
# SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
set -eu
root=$(CDPATH='' cd -- "$(dirname -- "$0")/.." && pwd)
dest=${1:-"$root/dist/linux/JAM Theme Builder"}
if [ -e "$dest" ] || [ -L "$dest" ]; then
    echo 'Choose a fresh destination to protect existing collections.' >&2
    exit 1
fi

dotnet restore "$root/src/linux" --locked-mode
mkdir -p -- "$(dirname -- "$dest")"
mkdir -- "$dest"
dotnet publish "$root/src/linux" -c Release --no-restore -o "$dest/app"
chmod 644 "$dest/app/"*.dll
install -Dm644 "$root/LICENSE" "$dest/app/LICENSE"
install -Dm644 "$root/licenses/gircore/LICENSE.txt" "$dest/app/licenses/gircore/LICENSE.txt"
install -Dm644 "$root/README.md" "$dest/app/README.md"
for image in collection details picker roles multiple; do
    install -Dm644 "$root/docs/screenshots/$image.png" "$dest/app/docs/screenshots/$image.png"
done
install -m755 "$root/scripts/launch-linux.sh" "$dest/JAM Theme Builder"
printf 'Built %s\n' "$dest"
