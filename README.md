# JAM Theme Builder

## Overview

JAM Theme Builder lets you design a color theme for a compatible app. Pick five colors and try them on the text, buttons and backgrounds of a sample photo gallery. Press the sample Save button to check that its label stays easy to read.

A **collection** is one JSON file that holds your themes. You can work offline, open the same file on Windows and Linux, or export just the themes you want to share.

New here? [Check the requirements](#system-requirements) and [install Theme Builder](#installation) first. The screenshots use sample themes. A new collection starts empty.

## Getting Started

The editor reopens your last collection. To work with a different file, choose **Open**. To make your first theme, follow these steps.

1. Open **JAM Theme Builder.exe** on Windows or run `./"JAM Theme Builder"` in the extracted folder on Linux.
2. Choose **Create**. In an empty collection, your first theme starts with desktop colors.
3. On **Details**, give your theme a name such as `Glacier`. You can keep the **Unique ID** the editor suggests.
4. Open **Colors** and select the third rectangle, **s3**. Pick a new accent color, choose **Use color** and check the **Save** button in the gallery preview.
5. Choose **Apply** to add the theme to your collection. Then choose **Save as** at the top of the window and save the file as `Seasons.json` in Documents or another folder you’ll keep.

![Glacier selected in Seasons.json on Windows with the gallery preview above the five colors](docs/screenshots/collection.png)

**Apply** lets you switch themes while you work. **Save** in the top toolbar writes the entire collection to disk, including the current edit. The **Save** button inside the gallery is only a preview.

## How to Use

### Make a variation or edit the original

Select one theme in the list. Choose **Create** to start a new theme with the same colors and settings, or **Edit** to change the selected theme. Give each variation a distinct name so you can tell them apart when you export them.

![The Linux Details tab shows the name Fjord, its unique ID and the light appearance setting](docs/screenshots/details.png)

- **Unique ID** tells Theme Builder which themes match during import. Renaming a theme leaves its ID unchanged.
- **Appearance** marks the theme as light or dark. Use **Colors** to change the actual shades.
- **Source order** is a positive whole number saved with the theme. The list follows the order in the file. **Collection version** applies to the entire file. You can leave both as they are.

Choose **Apply** to keep the edit or **Cancel** to discard it. To delete a theme, select it, choose **Remove** and confirm. Save the collection to make the removal permanent.

To change the editor itself, select the **sun or moon** beside the app name. The change lasts for this session and leaves your desktop and theme colors alone. A desktop contrast theme can disable this control.

### Pick a color

On **Colors**, type a six-digit color code such as `#3366CC` below a rectangle, or select the rectangle to open the picker.

While you type, the preview keeps the last complete color for that rectangle. For example, if you’re changing **s3** and have only typed `#33`, a button assigned to **s3** still shows its previous shade. Finish all six digits to see the new color.

![The Linux color picker compares the original orange with the new blue, #3366CC](docs/screenshots/picker.png)

1. Move **Hue** to pick a color family. Drag in the large color field or adjust **Saturation** and **Brightness** to refine it.
2. Compare **Original** with **New color**. For the exact blue shown above, enter `3366CC` in **Hex**.
3. Choose **Use color** to keep the new shade. **Cancel** restores the previous preview and leaves whatever you typed in **Colors** intact.

### Decide where each color appears

The five colors are labeled **s1** through **s5**. Each of the 40 **Color roles** assigns one of those colors to part of the interface. Changing a color affects every role that uses it.

![Windows Color roles for Night harbor with App background set to s5 and Primary text set to s1](docs/screenshots/roles.png)

In the **Night harbor** example, **App background** and **Alternate surface** both use **s5**. To change just the background, open **Color roles** and pick a different label beside **App background**. Check that the text is still easy to read.

The gallery previews some of the roles. Hover over the sample **Save** button, then press and hold it to check the hover and pressed colors.

**Treatments** holds the names of effects for hover, press, selection, keyboard focus and disabled controls. Keep the existing names unless your app supports others. **Scrim opacity** sets how much a dialog overlay dims the background. Enter a number from 0 to 1, such as `0.48`.

### Add themes from other files

**Open** switches to another collection. **Import** adds themes to the collection you’re working on.

1. Save any changes you want to keep. Select **Import** and choose one or more JSON files. Each file can hold a single theme or a collection.
2. If any IDs match, choose how to handle all matches. For example, `harbor` and `Harbor` count as the same ID.

| What you want to do | Windows | Linux |
| --- | --- | --- |
| Keep the existing or first copy and add new themes | **No** | **Keep** |
| Use the last imported copy, replacing even unsaved edits to matching themes | **Yes** | **Replace** |
| Stop the entire import | **Cancel** | **Cancel** |

After importing, review the list and choose **Save**. The collection keeps its current version.

### Share themes or move a collection

- **One theme** — Select it and choose **Export → Selected theme**. You’ll get a collection file containing just that theme.
- **Several themes** — Hold **Ctrl** while selecting individual themes or use **Shift** to select a range. Choose **Export selected themes** and pick an empty folder.
- **All themes in one file** — Choose **Export → Whole collection**.

![Glacier and Orchard selected on Windows with the Export selected themes button](docs/screenshots/multiple.png)

The selection above creates two files, `Glacier.json` and `Orchard.json`. Exports include extra information stored in the collection, so check the files before sharing.

**Export** leaves your working file and any unsaved changes alone. **Save as** switches to the new file. Hover over the filename at the top to check where it’s stored.

To move your work to another computer, save the collection, copy the JSON file and choose **Open** there. Each computer remembers the last collection you opened or saved.

### Keyboard shortcuts

| Action | Shortcut |
| --- | --- |
| Create a theme | Ctrl+N |
| Open a collection | Ctrl+O |
| Apply an edit | Ctrl+Enter |
| Save the collection | Ctrl+S |
| Save as a new working file | Ctrl+Shift+S |
| Cancel a transfer while cancellation is available | Esc |

## System Requirements

- **Windows** — 64-bit Windows 11 and the [.NET 10 Desktop Runtime for Windows x64](https://dotnet.microsoft.com/en-us/download/dotnet/10.0).
- **Linux** — A Wayland or X11 desktop, GTK 4.10 or later and the .NET 10 runtime.

On either system, choose a folder where you have permission to save files.

## Installation

Open the [latest JAM Theme Builder release](https://github.com/JramJAM/Theme-Builder/releases/latest). Under **Assets**, choose the download for your system. Skip the source code archives.

**Upgrading?** [Save a copy of your collection](#upgrade-safely) before replacing an older download.

### Windows

1. Install the Desktop Runtime listed under [System Requirements](#system-requirements) if it’s missing.
2. Download the **JAM Theme Builder Windows ZIP**.
3. Right-click the ZIP, choose **Extract All** and select a new folder.
4. Open the extracted **JAM Theme Builder** folder and double-click **JAM Theme Builder.exe**.

### Linux

1. Download the **JAM Theme Builder Linux TAR.GZ**.
2. Install any missing requirements. On Ubuntu 26.04, run the following command in a terminal.

   ```sh
   sudo apt install libgtk-4-1 adwaita-icon-theme dotnet-runtime-10.0
   ```

3. Extract the entire archive into your home folder. Open a terminal in the extracted **JAM Theme Builder** folder and run the launcher.

   ```sh
   ./"JAM Theme Builder"
   ```

On either system, keep the **app** folder beside the launcher. You can read the included manual offline at `app/README.md`. Once the editor opens, follow [Getting Started](#getting-started).

### Upgrade safely

1. In the old editor, use **Save as** to put a copy of your collection outside the application folder. On older Windows copies, check `app/modern-color-schemes.json` for your work.
2. Close the old editor and extract the new download into a fresh folder.
3. Launch the new copy. Check the filename and your themes. If needed, choose **Open** and select the copy you saved. Keep the old folder until you’ve verified your work.

## Troubleshooting

### The editor won’t start

Check the [requirements](#system-requirements) and extract the whole archive again. On Linux, open a terminal in the launcher’s folder. If you see “Permission denied,” run `chmod +x "JAM Theme Builder"` and try `./"JAM Theme Builder"` again.

### My themes are missing or a file won’t open

A fresh installation has no starter themes. Use **Open** to locate a saved collection or backup. For a standalone theme, use **Import**. On Linux, select the actual file if you’ve chosen a symbolic link.

If the file still won’t open, keep the original. Check that it’s a UTF-8 JSON file in Theme Builder’s schema version 2 format, with no duplicate keys and a size of at most 16 MiB. If two collections have conflicting extra details, open each separately.

### I can’t switch themes or apply an edit

Choose **Apply** or **Cancel** to unlock the list. If the message at the bottom names a color such as **s3**, open **Colors** and finish its code or use the picker. Each code needs `#` followed by six digits or letters from A to F, such as `#3366CC`.

If the editor still rejects a change, check that the name and ID are filled in and that the ID is unique with no spaces at either end. If several themes are selected, select just one to edit it.

### My file changed or won’t save

Choose **Save as** and use a fresh filename in a folder you can write to. Compare both copies before replacing either one. An asterisk in the title means you’re editing or have unsaved changes.

### Export stopped

Check which files were already written. For a batch export, use an empty folder and make sure each theme has a distinct name that works as a filename. You can also export one theme at a time and choose each filename yourself.

---

The Windows package includes .NET host notices in `app/licenses/dotnet/`. The Linux package includes the GirCore license in `app/licenses/gircore/`.

This software is source-available under the [MIT License with Commons Clause v1.0](LICENSE). The license doesn’t change the terms of your themes.
