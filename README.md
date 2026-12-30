# JAM Theme Builder

## Overview

Design five-color themes for compatible apps on Windows and Linux. Try them in a sample photo gallery, check readability and share JSON collections. You can work offline.

## Getting Started

1. [Install Theme Builder](#installation) and open the launcher. The editor reopens your last collection, even an empty one. On first use it shows an editable copy of **JAM Themes**.
2. Select **Apple** and choose **Create** to make a variation. Give it a new name on **Details**.
3. On **Colors**, select the third swatch and adjust the accent. Watch the gallery’s Save button change.
4. Choose **Apply** to keep the variation in memory. Choose **Save as** to save the entire collection in a personal folder.

![Windows editor showing Apple in dark mode above five color swatches](docs/screenshots/collection.png)

## How to Use

### Edit a collection

**Open** switches files. **Import** adds themes from one or more files. Save first. If IDs match, you can keep the first copies, replace them with the last imported copies or cancel. Replacement can discard unsaved changes.

Use **Find a theme** to search both versions of a linked theme. Choose **Edit** to make changes, **Apply** to keep them or **Cancel** to discard them. **Remove** takes a theme out of the working collection after confirmation. **Save collection** writes the entire file, including the current edit. An asterisk marks unsaved work.

On **Details**, set the name, description and light or dark appearance. The appearance label leaves the colors unchanged. Keep the unique ID so updates still match. Choose an available opposite version to link two themes, or **Unlinked** to separate them. Apply and save. Linked versions share one alphabetical row. Its sun or moon switches versions without changing the editor’s appearance.

### Pick colors and test the gallery

Select a swatch. Drag in the inline color field, adjust hue, saturation and brightness or enter a code such as `#3366CC`. Compare Original and New color. The preview keeps the last complete color while you type. **Hide picker** frees up space.

![Linux editor with Apple selected, the inline color field and original and new colors](docs/screenshots/details.png)

The mountain album preview shows navigation, an album name field and sample buttons. The gallery’s Save button only previews your design. Compare **Normal**, **Hover**, **Pressed**, **Focus** and **Disabled**. Check the contrast readings for body text, the Save label and selections. Choose **Pop out** to move the preview to another window and dock it again when convenient.

### Assign colors to controls

Open **Color roles**. Search for a role or filter by color. Select a column from 1 to 5 to assign a swatch. Changing a swatch affects every role that uses it. The gallery previews some of the 40 roles. **Dialog background dimming** ranges from 0 for transparent to 1 for opaque.

![Windows Color roles grid showing Apple’s surfaces, text and focus colors](docs/screenshots/roles.png)

### Change Theme Builder’s appearance

Open **Color themes** with the palette button. **System Default** follows the desktop. Use a card’s sun or moon to preview its other version, then select the card to apply it. The toolbar sun or moon switches the active pair or changes light and dark mode. Right-click or Shift-click it to restore System Default. High contrast takes priority.

![Dark Color themes picker with System Default and miniature gallery previews](docs/screenshots/picker.png)

The picker reads two independent files at startup and every time it opens.

- **JAM Themes.json** in `app/assets/` supplies installed defaults. Replacing it replaces all defaults, including names and colors, and can restore removed defaults.
- **User Themes.json** in your personal settings folder is created on the first successful personal addition. Choose **Add/remove themes → Add themes** to import. Existing personal IDs and unchanged defaults are skipped. A different personal version with the same ID takes priority. Names can repeat. The old combined `color-themes.json` stays untouched and is ignored.

**Remove** in this manager immediately changes the file named in the confirmation, including the installed file. Removing a personal override reveals the underlying default. Removing the active theme restores System Default. Clearing a file leaves a valid empty collection.

Choose **Apply to Theme Builder** from a row’s context menu or the editor’s **…** menu to try a design. This selects an unchanged default directly or saves a personal copy of a new or edited theme. Reapply after further edits. Save your working collection separately.

### Share themes

In the editor, **Export → Selected theme** keeps linked versions together. The row menu also offers separate files. **Whole collection** keeps the original file order. Hold Ctrl to select individual rows or Shift for a range, then choose **Export selected themes** and pick an empty folder.

![Apple and Banana selected for export as two files on Windows](docs/screenshots/multiple.png)

In **Add/remove themes**, use **Export** beside a variant for one theme, a linked pair together or two separate files. **Export collection** saves the combined list. Choose new filenames. Check extra information in exported files before sharing.

Open **Shortcuts** for keyboard help. Use Ctrl+N to create, Ctrl+F to search, Ctrl+O to open, Ctrl+Enter to apply, Ctrl+S to save and Ctrl+Shift+S to save a copy and switch to it.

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

1. Back up changes to `app/assets/JAM Themes.json` before upgrading. Personal themes stay in your settings folder. In the old editor, use **Save as** to put a copy of your collection outside the application folder. On older Windows copies, check `app/modern-color-schemes.json` for your work.
2. Close the old editor and extract the new download into a fresh folder.
3. Launch the new copy. Check the filename and your themes. If needed, choose **Open** and select the copy you saved. Keep the old folder until you’ve verified your work.

## Troubleshooting

### The editor won’t start

Check the [requirements](#system-requirements) and extract the whole archive again. On Linux, open a terminal in the launcher’s folder. If you see “Permission denied,” run `chmod +x "JAM Theme Builder"` and try `./"JAM Theme Builder"` again.

### My themes are missing or a file won’t open

If your last file is missing, the editor shows JAM Themes and remembers the old location. Use **Open** to locate a saved collection or backup. For a standalone theme, use **Import**. On Linux, select the actual file if you’ve chosen a symbolic link.

If the file still won’t open, keep the original. Check that it’s a UTF-8 JSON file with a themes array, with no duplicate keys and a size of at most 16 MiB. If two collections have conflicting extra details, open each separately.

### My appearance themes are missing

Reopen Color themes after replacing or repairing a file. Missing defaults are never recreated automatically. Personal themes and imports still work if the installed file is missing or damaged. With neither file available, use System Default or the light and dark controls. Check write permissions and reopen the picker if another window changed the file.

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
