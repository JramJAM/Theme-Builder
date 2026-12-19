# Themes Builder

## Overview

Themes Builder lets you create and preview color themes offline. Each theme lives in its own JSON file. **Save** updates those files. **Export** combines them into one JSON collection for other apps.

## System Requirements

- Windows 11 on an x64 PC
- Microsoft .NET **Desktop Runtime 10** for Windows x64
- A writable folder for your collection

## Installation

1. Copy the prepared **Themes Builder** folder to a location you can write to, such as Documents.
2. Keep **Themes Builder.exe** and the **app** folder together.
3. Double-click **Themes Builder.exe**.

If you have the source files, see `docs/development.md` in the source folder to create the application folder.

## Getting Started

1. Open the app. It reads the individual JSON files directly inside `app/themes/`. A fresh copy comes with 22 themes. A missing or empty folder opens as an empty library.
2. Select a theme to see its colors in the gallery example. Hover over the folder name at the top to see the full path.
3. Use **Open folder** to work in another folder for this session. Choose **Reload** after adding, changing or removing files outside the app.
4. Choose **Export** and save the combined file outside the themes folder. Point compatible apps to that file. Export again when you want to update it.

If you used an earlier version, keep your old `app/modern-color-schemes.json`. Use **Import** to bring its themes into the library. To keep exactly the themes in that file, open an empty folder first, then import and save.

![Theme list, gallery preview and five editable colors](docs/screenshots/collection.png)

## How to Use

### Create, edit or remove a theme

1. Select a theme to use as a starting point and choose **Create**. To change the selected theme itself, choose **Edit**.
2. In **Details**, enter a name and unique ID. You can change the description, light or dark appearance, and source order. The list loads in source order, with filenames breaking ties. Use positive whole numbers. **Collection version** applies to the combined export.
3. Change colors and settings as described below. **Apply** keeps this edit in the collection and unlocks the list. **Cancel** drops this edit.
4. Choose **Save** to apply the current edit and write all changes. An asterisk in the window title marks unsaved work.

To delete a theme, choose **Remove** and confirm. **Save** deletes its file. Existing files keep their names when you change a theme's ID. If the list is empty, **Create** uses Windows colors to start a new theme.

To back up or move your library, copy the whole folder. Include the optional `.themes-builder.metadata` file, which stores custom collection details.

### Choose colors

You can edit the five colors directly on the **Colors** tab. Type a value such as `#3366CC` or select a color rectangle. In the picker, drag across the square or use the sliders. Compare the original and new colors, then choose **Use color** or **Cancel**.

![Color picker with a saturation and brightness square, sliders and hex entry](docs/screenshots/picker.png)

### Assign colors to controls

Each color has a short label from **s1** through **s5**. In **Color roles**, choose the label for each of the 40 uses, such as text, buttons or backgrounds. Changing a color updates all roles assigned to it. The gallery previews a selection of roles. Hover over or press its sample Save button to see the button colors. Only the top toolbar saves files.

![Color role assignments and a dark theme in the gallery preview](docs/screenshots/roles.png)

**Treatments** holds the names of the effects for hover, pressed, selected, focus and disabled states. Keep the supplied names unless your other app supports different ones. Scrim opacity controls how much a dialog overlay dims the background. Enter a number between 0 and 1, such as `0.48`.

### Import and export

- **Import** merges a collection or a single theme into your library. Matching IDs ignore capitalization. Choose **Yes** to replace all matching themes, **No** to skip matches and add new ones, or **Cancel** to stop. Save when ready.
- **Export** includes all themes and applies your current edit. It leaves your library changes unsaved until you choose **Save**.
- **Export one** writes an individual theme. In the file dialog you can also choose **One-theme collection** to include collection details.
- Check extra information in your files before sharing. Imports into an existing library keep its collection version. If other collection details conflict, import into a separate empty folder.

Keyboard shortcuts include **Ctrl+N** for Create, **Ctrl+O** for Open folder, **Ctrl+Enter** for Apply, **Ctrl+S** for Save and **Ctrl+Shift+S** for Export.

## Troubleshooting

- **The application won't start.** Check that the x64 .NET 10 Desktop Runtime is installed.
- **My changes are missing.** Use Open folder to return to the folder you saved in. Normal launches always use `app/themes/`.
- **The library is read-only.** Choose View problems. Back up the folder. Move damaged files, combined collections or duplicate IDs elsewhere and reload. Import combined collections separately. The app expects UTF-8 JSON files with schema version 2, unique keys and a maximum size of 16 MiB each.
- **I can't change themes.** Apply or cancel the current edit first. Check that every color has six hex digits after the # and that the ID is unique.
- **Files changed or saving failed.** Export to a new filename outside the folder to keep your edits before reloading. Compare the files before replacing either copy.
- **A save was interrupted.** Close other copies of the app and back up the entire folder. A folder starting with `.themes-save-` may contain earlier files ending in `.before` or pending changes ending in `.after`. Compare them against the library before restoring any files. Move the recovery folder somewhere safe, then reload.
