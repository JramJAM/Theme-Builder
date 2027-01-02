# JAM Theme Builder development

Both targets compile the same C# sources from `src/Core/`. These handle the document schema, validation, editing, color conversions, merging, file protection, imports, exports and remembered paths. Both editors bind to `ThemeDraft` for field values, role colors and dialog background dimming. The WPF and GTK front ends supply desktop colors, widgets and dialogs. The storage, session and transfer tests run against both builds using synthetic themes.

## Theme JSON for app integration

Save, Save As and Export write a UTF-8 JSON object with a `themes` array. Each exported file preserves the collection metadata. A linked theme has two entries, light first and dark second. Unlinked themes and separately exported variants have one entry per file. Open expects a collection. Import also accepts a standalone theme object with `swatches` and no `themes` key.

Theme Builder automatically writes the case-sensitive `Source` field once per file. It links to the JramJAM GitHub profile. An empty collection looks like this.

```json
{
  "Source": "https://github.com/JramJAM",
  "themes": []
}
```

Accept files with or without `Source`. Ignore this top-level field when merging collections. Theme Builder sets it on every save and export, even when the input came from another editor. It is independent of theme IDs and has no editing control. Preserve unrelated metadata, including nested fields with the same name.

Readers should validate the contents even when there are no version fields. Use [ThemeFile.Validate](../src/Core/ThemeFile.cs) as the reference for required fields and the complete list of role names. Field names are case-sensitive. Reject duplicate properties and files larger than 16 MiB.

| Theme field | Value |
|---|---|
| `id` | Required nonblank string without surrounding whitespace, unique within the collection ignoring case |
| `pairedThemeId` | Optional ID of the opposite light or dark variant. Use a nonblank string without surrounding whitespace. |
| `name` | Required nonblank display name |
| `description` | Optional string. Treat a missing value as empty. Omit empty strings on write and preserve all other text, including whitespace. |
| `appearance` | Required string, either `light` or `dark` |
| `swatches` | Required object containing `s1` through `s5`, each a `#RRGGBB` string |
| `roles` | Required object mapping all 40 roles to swatch keys. For example, resolve `roles.primaryText` through `swatches` to get its color. |
| `scrimOpacity` | Optional JSON number from 0 to 1 inclusive. Default to 0.48 when missing. Zero means transparent and 1 means opaque. |

Preserve array order when displaying and exporting a whole collection. Generate a fresh UUID for each new theme and variation. Accept older IDs as opaque strings, including IDs that are unrelated to the name. Preserve the original spelling on edits, renames and matching imports. Match IDs case-insensitively for conflicts. Replacement keeps the existing position. Append new themes in import order.

To link a pair, set each theme's `pairedThemeId` to the other theme's `id`. Resolve these IDs case-insensitively in the installed library. Switch only when both links agree and the appearances differ. Keep the link in a single-theme export so the two files can be installed separately. A new variation starts without a link. A selector can resolve links across the two files after matching IDs.

Use the `modalScrim` role for the color behind a dialog and the theme's `scrimOpacity` for its opacity. Only a missing value implies the default. Omit 0.48 on write and keep zero and other customized values. Render hover, pressed, selected, focus and disabled states with the platform's usual visual cues and the corresponding color roles. Always provide a visible keyboard focus indicator.

### Reading older themes

- Accept a legacy positive integer `sourceOrder` but ignore it for ordering and omit it on write.
- A legacy `treatments` object may contain nonblank `hover`, `pressed`, `selected`, `focus` and `disabled` strings. Discard only those state settings and migrate `treatments.scrimOpacity` to the theme itself. If both opacity values exist, validate both and use the direct value.
- Keep unrelated metadata in place, including unknown properties inside `treatments`. Omit the object if it becomes empty.

For older files, accept an optional integer `schemaVersion` of 2 independently on the collection and each theme. Reject any other explicit value, including null or a string. A legacy `collectionVersion` on the collection must be a nonblank string when present. Neither key is written on the collection or individual themes. Preserve other metadata, including identically named keys inside unrelated nested objects.

Opening or importing a legacy file leaves its bytes untouched. Saving over it replaces it with the current format. Use Save As to keep the original for older readers that require version fields. When integrating an older app, update its reader before switching its writer and test both formats with the same theme data.

## Editor appearance and status

The editor starts in System Default. The toolbar sun indicates light mode and the moon indicates dark mode. Left-click to switch between linked variants, such as the light and dark versions of Sky. With no active pair, left-click switches to the opposite manual mode. Right-click or Shift-click to return to System Default and follow the desktop again. High contrast takes precedence. The choice lives in `appearance.dat` in the same private profile directory as the window layout. Never package it. Changing modes switches linked sidebar rows and color previews to the matching variants. It leaves unlinked themes, collection data and desktop preferences unchanged.

The toolbar, Color themes picker and **Apply to Theme Builder** use the same 200 ms fade when changing the app appearance. Returning to System Default also fades. High contrast and disabled desktop animations skip the effect. Previewing a card or editing a swatch leaves the app appearance alone. For screenshots, let the transition finish before capturing the window.

### Using Theme Builder files in an app selector

Both packages include [JAM Themes.json](../assets/JAM%20Themes.json) under `app/assets/`. The collection pairs light and dark variants of Strawberry, Apple, Orange, Pineapple, Chocolate, Vanilla, Grape, Blueberry, Passion Fruit, Kiwi, Dragonfruit, Banana and Sky. Both variants share one name. Use `appearance` for the mode and `id` for identity. Each linked pair shares one sidebar row and one default export file, such as `Sky.json`. For README captures, use an isolated profile and select a dark variant in Color themes.

The sidebar opens the requested file or the last saved collection, even if it is empty. When there is no saved path or the remembered file or folder is missing, the sidebar opens an editable copy of JAM Themes. The app keeps the last path so it can reopen the personal collection if the file returns. An explicitly requested missing file, malformed JSON or a permissions issue still shows an error. Saving that copy prompts for a personal file. Save and Export both protect the bundled file.

The sidebar shows the 26 variants in 13 rows. Linked rows follow the current app mode when opening a collection or importing new pairs. Each row can then be switched independently until the app changes mode. Automatic mode changes leave the active draft in place. Rows sort alphabetically by the displayed name, ignoring case. Ties keep their original collection order. Sorting leaves the saved JSON order unchanged. A linked pair shares one row when both IDs point to each other and the appearances differ. If a search or a variant switch changes the displayed name, the row moves to its new alphabetical position. Unlinked themes keep separate rows. The sun or moon beside a name shows the current variant. Click it to switch the editor, swatches and preview without changing the app appearance. Finish pending edits before choosing an unrelated row. Search checks both variants and shows the matching one.

The workstation opens with a single gallery. **Compare Light & Dark** shows a linked pair with light on the left and dark on the right. Select the reference preview or its Edit button to switch the inspector. Switching keeps both drafts, including incomplete color values. Turn comparison off to expand the active variant. Use **Resume light draft** or **Resume dark draft** to return to a hidden edit.

**Apply** and **Cancel** affect the active draft. **Save collection** validates both drafts before applying either, then writes the collection. Finish the other draft before changing the link or appearance. Paired exports from the draft menu include both edits without saving the collection.

**Selected theme** exports both linked versions in one JSON file. With several rows selected, choose a folder to write one file per row. **Whole collection** includes every variant in the original order. Removing a variant leaves its former partner selected and unlinked.

Right-click a linked row or open the editor's **…** menu to choose how to export it.

- **Export light and dark together…** suggests the displayed name, such as `Sky.json`. If the versions have different names, the visible version supplies the filename. Both names stay intact inside the file.
- **Export light and dark separately…** writes two files to a folder. Versions with a shared name become `Sky Light.json` and `Sky Dark.json`. Different names keep their own filenames. Both retain their link IDs so importing both restores the pair. Choose another folder if a file already exists.
- Unlinked themes and themes with a missing, one-way or same-mode link offer **Export theme…**. Only the displayed theme goes into the file.

Under **Details**, choose **Linked dark theme** or **Linked light theme**. The list includes the current partner and available opposite-mode themes from the same collection. Choose **Unlinked** to separate the pair. **Apply** updates both records, **Cancel** discards the draft and **Save collection** writes the file. Changing appearance or removing a theme also breaks its link. A partner outside the collection appears as **Partner unavailable** and survives unrelated edits.

The Color themes picker reads two independent collections at startup and every time it opens. The installed `app/assets/JAM Themes.json` supplies the defaults. The first successful personal addition creates `User Themes.json` beside `appearance.dat`. The obsolete combined library is ignored. Replacing the installed file replaces the defaults, including previous removals. Missing files stay missing. A damaged file produces a warning while the other remains usable.

The palette button opens **Color themes**. The picker pins System Default at the top. It uses the same pairing rules as the sidebar and sorts cards alphabetically by the displayed name, ignoring case. Switching to a differently named variant moves the card to its new position. Its sun or moon shows the displayed mode. Use that button to preview the other version without changing the applied theme or the editor. Select the card to apply the displayed version. The footer identifies the active selection, and the check mark appears only when that version is visible. Each time the picker opens, all linked cards start in the current app mode. A manual preview stays in place until the next mode change or until the picker closes. Unlinked themes have a fixed mode label. **Add/remove themes** still manages each variant separately. Removing the selected theme restores System Default.

Use Tab to reach preview buttons, Space to switch a preview and Escape to close the picker. With a card focused, the arrow keys, Home and End select cards. Enter or Space applies the displayed version.

A sidebar row's **Apply to Theme Builder** and export commands target that row even when other themes are selected. Use the active draft for its own row. The editor's **…** menu also works for a new theme or variation before it has a row. A variation's parent row continues to represent the original. These commands validate a detached snapshot and leave the working file and pending edits intact. Applying a theme that changes the app mode also updates the linked previews.

**Apply to Theme Builder** selects an unchanged default directly. New or edited versions go into the personal file, including any changed partner. Reapplying updates personal copies. Later edits or cancellation in the editor leave the applied copies alone.

Use [PaletteLibrary](../src/Core/PaletteLibrary.cs) as a reference for importing editor exports into another app.

1. Read the entire source with `ThemeFile.Read(path, out _, allowSingle: true)`. The same validation and normalization cover single exports, collections, standalone themes and older files. Reject an invalid file before adding anything.
2. Compare IDs ignoring case. Skip existing personal IDs and identical defaults on import. A different personal version overrides the matching default. Equal names with different IDs are allowed. Store only the added theme records and their extension data in the personal file. Remove from the file named in the confirmation, even for installed defaults. Check for concurrent changes before writing. The final removal leaves a valid empty collection.
3. Give each app its own private library and preference. Here, `User Themes.json` lives alongside `appearance.dat`. The preference holds `System`, `Light`, `Dark` or `theme:` followed by the exact ID. These are private settings. Do not distribute them, write the selection into a theme or depend on another app's profile. A missing selection falls back to System Default. Leave an unreadable library untouched and show a warning.
4. Resolve colors through the role mappings. Use the theme's light or dark base and its dialog dimming, honor high contrast, and provide readable fallback colors for interface text and focus. Keep the authored colors intact in the data and live sample. Use fixed sample content in the cards, independent of any open file or draft.

The manager exports one variant, a pair together, a pair in separate files, or the visible collection. Single files retain the owning collection metadata. Combined exports use personal values for conflicting metadata. Choose fresh destinations outside both library files. See [PaletteExports](../src/Core/PaletteExports.cs).

For an integration check, export one theme and a collection, then add both files in the manager. The shared tests in [PaletteLibraryTests.cs](../tests/PaletteLibraryTests.cs) cover this round trip, duplicate IDs and file protection. Test a pending edit with a detached preview, change appearance, restart, then remove the active card. Check that the pending draft keeps its original variant and colors, that the other linked rows follow the app mode and that the source bytes stay unchanged.

### Toolbar and preview checks

Use a disposable profile to check the toolbar at compact and wide sizes. Hover over Save collection for the working file path. Check the preview header at narrow widths, at 880 pixels and on a wide display. Check the compare switch, the five states and the docking control above the sample. Verify three contrast readings below each visible gallery. Verify F1, the keyboard shortcuts and the live preview in both docked and detached layouts. Entering Edit alone should leave the status empty. Change a field, enter an invalid value and correct it. Check the unsaved indicator and title asterisk, then save and verify that the confirmation clears after three seconds. Test Cancel and Escape during a transfer. A cancellation lasts three seconds and a completed import or export lasts five. Existing issues take priority and pending edits remain visible after the temporary message expires.

## Windows

Use Windows 11 x64 with PowerShell and the x64 .NET 10 SDK, including the WPF targeting pack. The tested SDK is 10.0.405. The application uses only .NET and WPF. No service, account, separate library or live collection is required.

From a clean checkout, run these commands in the repository root.

```powershell
dotnet build src -c Release
dotnet run --project tests -c Release
.\scripts\build.ps1
& '.\dist\windows\JAM Theme Builder\JAM Theme Builder.exe'
```

The build script publishes a framework-dependent single executable and adds the default themes, manual and screenshots under `app/`. For another build, supply a fresh path with `-Destination`. Preserve existing collections, including files in an older build's `app/` folder.

Run the tests in an interactive Windows session. They exercise file operations in temporary folders, drive WPF controls directly and simulate save prompt choices and light and dark appearances. To capture the sample windows, create a disposable directory and pass its path after `--` to the test command. Review captures and metadata before replacing screenshots.

### Distribution and source code

Publish the entire fresh output folder. Check that the ZIP contains `app/LICENSE` and both files from `licenses/dotnet/` under `app/licenses/dotnet/`, byte for byte. The notices come from Microsoft.NETCore.App.Host.win-x64 10.0.16 ([host source](https://github.com/dotnet/dotnet/tree/70751fcf866e05a69b085a8d9e233b5da81aef80)). When changing SDKs, verify the published host template against the matching NuGet pack and refresh both notices and the source link as needed. The .NET Desktop Runtime is installed separately.

JAM Theme Builder is source-available under **MIT + Commons Clause**. The source headers use `LicenseRef-MIT-Plus-Commons-Clause-1.0` for the combined terms in [LICENSE](../LICENSE). Keep both parts together in all distributions. For project releases, verify that the source archive matches the build commit.

### Testing and upgrades

If the current profile has no saved path, the application checks the previous Themes Builder profile. With neither selection, verify that the sidebar shows all 13 default pairs and that Create and Import work before the first save. Test migration with an isolated profile. The previous setting and collection must remain untouched.

For a portable check, copy the entire built folder to another location. Set LOCALAPPDATA for the test process only to an isolated temporary profile. Run the executable alone, then pass the full path to a separate test collection as its first argument. Restart without arguments and verify it reopens that file. Check missing and invalid inputs, close each clean window and confirm the input bytes are unchanged. Package only a freshly built folder without working data.

The previous path is private to the Windows profile in `%LOCALAPPDATA%\JAM Theme Builder\last-collection.txt`. Keep it and any recovery copies out of Git and distributions. No themes are compiled into the executable.

## Linux

Use Linux with GTK 4.10 or later and a Wayland or X11 desktop. The build needs the .NET 10 SDK, a POSIX shell, GNU coreutils and access to NuGet for the initial restore. The launcher needs the .NET 10 runtime and GTK. Once those are installed the built app works offline. Development checks used Ubuntu 26.04 x64 under WSL 2 with WSLg, GTK 4.22 and SDK 10.0.116.

On Ubuntu 26.04 the development packages are `dotnet-sdk-10.0`, `libgtk-4-1` and `adwaita-icon-theme`. For running only, substitute `dotnet-runtime-10.0` for the SDK. Run the following commands in a clean checkout on a Linux filesystem.

```sh
dotnet restore tests/linux --locked-mode
dotnet run --project tests/linux -c Release --no-restore
./scripts/build-linux.sh
'./dist/linux/JAM Theme Builder/JAM Theme Builder'
```

The build script accepts a fresh destination as its first argument. It refuses to replace an existing directory. Move the entire output together and keep the launcher's executable bit. To make a local test archive from a fresh build, set `archive` to a new absolute file path outside the checkout and run `tar -C dist/linux -czf "$archive" 'JAM Theme Builder'`. Extract it on a Linux filesystem before testing. Check for one launcher and one lowercase `app/` folder. Include `app/LICENSE`, `app/licenses/gircore/LICENSE.txt`, the manual and its images, the application DLL, .NET runtime configuration, dependency manifest and all managed bindings. Keep working collections and settings outside packages.

The GTK bindings are [GirCore 0.8.1](https://github.com/gircore/gir.core/tree/abde56fad65ccc7f4a7fa40c480abd95f67d69c4). The two NuGet lock files record the exact packages and content hashes. Keep the MIT notice in `licenses/gircore/` with these assemblies. GTK and the .NET runtime are supplied by the system.

### Linux verification

GTK chooses the display backend at launch. To check native Wayland on a desktop or WSLg with a working Wayland socket, run the tests with X11 unavailable to the process. Check for the Wayland display name in the output. Run the X11 check separately on a desktop with an X server or under Xvfb.

```sh
env -u DISPLAY GDK_BACKEND=wayland dotnet run --project tests/linux -c Release --no-restore
GDK_BACKEND=x11 dotnet run --project tests/linux -c Release --no-restore
```

The editor uses GTK widget coordinates for pointer input and lets the compositor place dialogs. The automated tests check mapped windows, scrolling, modal ownership and focus. Also check the picker drag and native file dialogs interactively on the target desktop.

- Run the GTK tests with a display. They create a temporary profile, exercise the editor and color picker, check the appearance toggle and contrast behavior, and test transfers, save decisions and reopening. To inspect the test windows, pass a disposable output directory after `--`. For a software-rendered run set `GSK_RENDERER=cairo` for that command. Test high scaling with `GDK_SCALE=2`.
- Launch from a different working directory with a temporary `XDG_CONFIG_HOME`. Check that the sidebar shows all 13 default pairs, then pass an empty collection as the first argument. Reopen without arguments and verify the collection stays empty. Check malformed files and a deleted collection. Verify that the last good selection survives in `$XDG_CONFIG_HOME/jam-theme-builder/last-collection.txt` or `~/.config/jam-theme-builder/last-collection.txt` when the variable is unset or relative.
- Use separate test files when exchanging collections with Windows. The Linux build compares paths case-sensitively and creates private files. Choose the real file when a file path is a symbolic link. Batch exports use names that work on both systems. After a round trip check all five swatches, forty roles, IDs, array order, descriptions, dialog dimming and any extra metadata.
- Check that Ctrl+O, Ctrl+S, Ctrl+Shift+S, Ctrl+N and Ctrl+Enter work and that Escape cancels an active transfer. Verify the desktop appearance and contrast with a clean profile. Switch a linked pair in both directions, restart, and verify that right-click and Shift-click each restore System Default.

## GitHub automation

Check Theme Builder runs on pull requests to main, main pushes, a weekly schedule and manual dispatch. Use **Actions → Check Theme Builder → Run workflow** for a development build. Each runner builds and tests its own archive, writes the SHA-256 digest to the summary and discards the files. No Actions artifacts or caches are uploaded. Each job requires explicit public repository visibility before runner allocation.

The Windows and Linux jobs test both editors and the shared core. Linux uses Xvfb and headless Weston. The package check compares the contents with an allowlist and the original notices, manual and screenshots. It launches the extracted copy with an isolated profile and disposable collection. To repeat that check locally, run Python 3.12 or later on scripts/package.py immediately after a fresh platform build, with a display available and no existing dist/packages folder. The restart check verifies process survival and saved path integrity. The editor tests cover the actual reopen behavior.

CodeQL scans C#, Python and workflows. Weekly and manual checks report available Actions, actionlint, SDK and NuGet updates in the run summary. A failed dependency check calls attention to pending updates. Review both Linux lock files, the package allowlist and notices for binding updates. Keep the SDK in the native action aligned with the verified Windows host notices. This job uses the same public-only gate as the builds because GitHub-managed Dependabot runs cannot use that condition.

Only a newly pushed YYYYMMDD release tag on main history starts publication. Confirm the date, manual, screenshots, privacy, checks and tag target before intentionally pushing a release tag. The workflow stages native builds in a new draft and checks both downloaded archives against the runner hashes before publishing. It checks the public downloads again afterward. A failed run can leave a draft for inspection. Existing releases and moved tags are never overwritten. Handle authorized same-day replacements separately using the existing release.
