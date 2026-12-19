# Themes Builder

Windows WPF application. Sync main to https://github.com/JramJAM/Themes-Builder.git
via origin. Verify owner, branch, visibility and both URLs before sync. Fetch and
fast-forward safely before edits. Test and review all outgoing changes for private
data before pushing only main, then check GitHub's tip. Preserve visibility.
See docs/development.md for build and verification. The project launcher is
`dist/windows/Themes Builder/Themes Builder.exe`. Use isolated data for all tests.

Only fresh builds include the 22 supplied files in assets/themes/. For routine
updates stage with -WithoutThemes and replace only the launcher, manual and
documented screenshots. Preserve app/themes/ exactly, including metadata, empty
or missing folders and files the user has removed. Preserve any legacy
app/modern-color-schemes.json. Never embed theme data or restore files at startup.
Do not commit working JSON files, local paths, generated builds or logs.
