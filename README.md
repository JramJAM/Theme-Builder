# JAM Theme Builder

## Overview

Create color themes for compatible apps and see how they look in a sample photo gallery. You can edit a whole collection in one JSON file, share individual themes and move your collection between Windows and Linux. Once installed, the editor works offline.

## System Requirements

- **Windows** — Windows 11 x64 and the [Microsoft .NET 10 Desktop Runtime for Windows x64](https://dotnet.microsoft.com/en-us/download/dotnet/10.0).
- **Linux** — A graphical desktop with Wayland or X11, GTK 4.10 or later, and the .NET 10 runtime. On Ubuntu 26.04 the packages are `libgtk-4-1`, `adwaita-icon-theme` and `dotnet-runtime-10.0`.
- **Both** — A folder where you can save your collection.

## Installation

**Upgrading from Windows?** Save your edits first. If your collection is in the old application folder, use **Save as** to copy it to Documents or another folder you plan to keep. Older copies may contain your work in `app/modern-color-schemes.json`. Keep the old folder until you have checked the new copy.

1. Open the [latest JAM Theme Builder release](https://github.com/JramJAM/Theme-Builder/releases/latest).
2. Under **Assets**, choose the **JAM Theme Builder Windows ZIP** or the **JAM Theme Builder Linux tar.gz**. The source code archives are for developers.
3. Extract the entire archive to a new folder. On Windows, right-click the ZIP and choose **Extract All**. On Linux, use your archive manager and extract to a Linux filesystem such as your home folder.
4. Open the extracted **JAM Theme Builder** folder. Keep the **app** folder beside the launcher.
   - **Windows** — Double-click **JAM Theme Builder.exe**.
   - **Linux** — Run **JAM Theme Builder**. If your file manager opens it as text, open a terminal in that folder and run `./"JAM Theme Builder"`.

You can read this manual offline in `app/README.md`.

## Getting Started

1. The editor reopens your last collection. With no previous selection, the list starts empty. The themes shown in these examples are sample data.
2. Choose **Open** for an existing collection, **Import** to add one or more themes, or **Create** to start with desktop colors.
3. Choose **Save as** to give your collection a name ending in `.json`. Hover over the filename at the top to check its location. **Save** updates that file.
4. To move to another computer, copy the JSON file and choose **Open** there. Each user profile remembers its own choice. **Import** and **Export** leave the working file selection alone.

![Windows editor showing a sample collection, gallery preview and five colors](docs/screenshots/collection.png)

## How to Use

### Create, edit or remove a theme

1. Select a theme and choose **Create** to copy its colors and settings into a new theme. Choose **Edit** to change the selected theme itself.
2. In **Details**, enter a name and a unique ID. You can also change the description, light or dark appearance, and source order. Source order is a positive whole number stored in the file. The sidebar follows file order. **Collection version** applies to the entire file.
3. Choose **Apply** to keep the edit in the collection and unlock the list, or **Cancel** to drop the current edit.
4. Choose **Save** to apply your current edit and write all changes to disk. An asterisk in the title marks unsaved work.

Choose **Remove** and confirm to take a theme out of the collection. Save to make the removal permanent.

![Linux editor showing the Details tab for a sample theme](docs/screenshots/details.png)

The sun or moon button beside the app name switches the editor between light and dark for this session. It leaves your collection and desktop preferences unchanged. A desktop contrast theme can disable this button.

### Choose colors

On **Colors**, type a value such as `#3366CC` or select a color rectangle. Drag in the color field or adjust hue, saturation and brightness. Compare the original and new colors, then choose **Use color** or **Cancel**.

![Linux color picker showing the original color, new color, sliders and hex entry](docs/screenshots/picker.png)

### Assign colors to controls

Each color has a label from **s1** through **s5**. In **Color roles**, choose a label for each of the 40 uses, such as text, buttons and backgrounds. Changing one color updates every role that uses it.

The gallery previews a selection of roles. Hover over or press the sample **Save** button to see how its colors change. To save the collection, use **Save** in the top toolbar.

![Windows editor in dark mode with color assignments for the sample gallery](docs/screenshots/roles.png)

**Treatments** stores effect names for hover, pressed, selected, focus and disabled states. Keep the existing names unless your other app supports different ones. **Scrim opacity** controls how much a dialog overlay dims the background. Enter a number from 0 to 1, such as `0.48`.

### Import themes

1. Choose **Import** and select one or more JSON files. Each can contain a single theme or a collection.
2. If IDs match, the app asks how to handle all matches. Capitalization does not affect matching.
   - **Replace** on Linux or **Yes** on Windows uses the last imported copy, including for themes with unsaved edits.
   - **Keep** on Linux or **No** on Windows keeps the existing or first copy and adds new themes.
   - **Cancel** stops the entire import.
3. Review the result and choose **Save**. The collection keeps its current version. If other collection details conflict, open the incoming file separately.

### Export copies

- **One theme** — Select it and choose **Export** → **Selected theme**. The result is a collection containing just that theme.
- **Several themes** — Hold **Ctrl** to select individual themes or **Shift** to select a range. Choose **Export selected themes** and pick a folder. Each theme gets a separate JSON file named after the theme.
- **Everything** — Choose **Export** → **Whole collection**.

Exports include extra metadata. Check it before sharing. Exporting leaves the current file and its unsaved changes alone.

![Two themes selected for export to separate files on Windows](docs/screenshots/multiple.png)

### Keyboard shortcuts

| Action | Shortcut |
| --- | --- |
| Create | Ctrl+N |
| Open | Ctrl+O |
| Apply | Ctrl+Enter |
| Save | Ctrl+S |
| Save as | Ctrl+Shift+S |
| Cancel an active transfer while cancellation is available | Escape |

## Troubleshooting

- **The app won't start.** Check the requirements above and extract the entire archive again. On Linux, check that the launcher is allowed to run as a program. From its folder, use `chmod +x "JAM Theme Builder"` if needed.
- **My list is empty.** New installations include no preset themes. Choose **Open** to locate your previous collection or a backup. A missing or damaged file is never recreated automatically.
- **A file won't open.** Use a UTF-8 JSON collection with schema version 2, no duplicate keys and a size of at most 16 MiB. Use **Import** for a standalone theme. On Linux, choose the actual file if the selected file is a symbolic link.
- **I can't switch themes.** Apply or cancel the current edit first. Check that each color has six hex digits after the # and the ID is unique.
- **Export stopped.** Choose an empty folder and check that the theme names are unique and valid filenames. For a single theme you can choose a different filename. Check any files already exported before retrying.
- **The file changed or saving failed.** Use **Save as** with a fresh filename in a writable folder. Compare the copies before replacing either one.

## Third-party notices

The Windows package includes the .NET host license and notices under `app/licenses/dotnet/`. The Linux package includes the GirCore license under `app/licenses/gircore/`. The program license does not change the terms of themes you open or create.

## License

This software is source-available under the [MIT License with Commons Clause v1.0](LICENSE).
