#!/bin/sh
# SPDX-FileCopyrightText: 2026 JramJAM
# SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
set -eu
here=$(dirname -- "$(readlink -f -- "$0")")
if ! command -v dotnet >/dev/null 2>&1; then
    echo 'JAM Theme Builder needs the .NET 10 runtime and GTK 4.10 or newer.' >&2
    exit 1
fi
exec dotnet "$here/app/JAM Theme Builder.dll" "$@"
