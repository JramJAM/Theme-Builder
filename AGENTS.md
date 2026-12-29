# JAM Theme Builder

Windows WPF and Linux GTK 4 application. Sync main to https://github.com/JramJAM/Theme-Builder.git
via origin. Verify owner, branch, visibility and both URLs before sync. Fetch and
fast-forward safely before edits. Test and review all outgoing changes for private
data before pushing only main, then check GitHub's tip. Preserve visibility.
See docs/development.md for build and verification. The project launchers are
`dist/windows/JAM Theme Builder/JAM Theme Builder.exe` and
`dist/linux/JAM Theme Builder/JAM Theme Builder`. Preserve collections in either
`app/` folder during upgrades. Use isolated data for all tests. Keep the shared
collection and color logic in `src/Core/` and run the shared tests on both targets.

Open the requested or remembered collection, including an empty one.
With neither, show an editable copy of `assets/Default Themes.json` in the
sidebar. Ship only this reviewed collection on both platforms. Protect the
bundled file, keep its IDs and reciprocal links stable and use these themes
for README examples. Do not commit working JSON files, local paths,
generated builds or logs.
