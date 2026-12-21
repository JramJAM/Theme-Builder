# JAM Theme Builder

## Overview

JAM Theme Builder lets you create and preview color themes for apps that read the same JSON format. Your entire collection travels in one file. You can work offline and start with 22 ready-made themes.

## System Requirements

- Windows 11 on an x64 PC
- Microsoft [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) for Windows x64
- A writable folder for your collection

## Installation

1. Open the [latest JAM Theme Builder release](https://github.com/JramJAM/Theme-Builder/releases/latest).
2. Under **Assets**, download the **JAM Theme Builder** ZIP for Windows. The source code archives are for developers.
3. Right-click the ZIP, choose **Extract All** and use a new folder you can write to, such as a folder in Documents.
4. Open the extracted **JAM Theme Builder** folder and double-click **JAM Theme Builder.exe**. Keep the **app** folder beside it.

If you used the earlier Themes Builder, save your edits and keep the old folder until you verify the collection. JAM Theme Builder can reopen the previous JSON in its original location. Use **Save as** to keep a copy outside the old folder before removing it.

If you have the source files, see `docs/development.md` in the source folder to create the application folder.

## Getting Started

1. If you have no previously saved selection, JAM Theme Builder reads the 22 themes in `app/modern-color-schemes.json`. Select a theme to see its colors in the gallery example.
2. Choose **Save as** to start a personal copy anywhere you like, or work directly on `app/modern-color-schemes.json`. Point compatible apps to that single JSON file.
3. Hover over the filename at the top to check its location. **Save** updates that file. **Save as** switches to the new file.
4. The next time you start the app, it reopens your last working collection. **Open**, **Save as** and dropping a collection onto the executable in File Explorer change which file it remembers. **Import** and **Export** leave that choice alone.

The app remembers the path in your Windows user profile. It stays on that computer when you copy the application folder elsewhere.

![Theme list, gallery preview and five editable colors](docs/screenshots/collection.png)

## How to Use

### Create, edit or remove a theme

1. Select a theme to use as a starting point and choose **Create**. To change the selected theme itself, choose **Edit**.
2. In **Details**, enter a name and unique ID. You can change the description, light or dark appearance, and source order. Source order is a positive whole number recorded in the file. The list follows file order. **Collection version** applies to the entire file.
3. Change colors and settings as described below. **Apply** keeps this edit in the collection and unlocks the list. **Cancel** drops this edit.
4. Choose **Save** to apply the current edit and write all changes. An asterisk in the window title marks unsaved work.

To delete a theme, choose **Remove** and confirm. Save the collection to make the removal permanent. If the list is empty, **Create** starts with Windows colors.

### Choose colors

You can edit the five colors directly on the **Colors** tab. Type a value such as `#3366CC` or select a color rectangle. In the picker, drag across the square or use the sliders. Compare the original and new colors, then choose **Use color** or **Cancel**.

![Color picker with a saturation and brightness square, sliders and hex entry](docs/screenshots/picker.png)

### Assign colors to controls

Each color has a short label from **s1** through **s5**. In **Color roles**, choose the label for each of the 40 uses, such as text, buttons or backgrounds. Changing a color updates all roles assigned to it. The gallery previews a selection of roles. Hover over or press its sample Save button to see the button colors. Only the top toolbar saves files.

![Color role assignments and a dark theme in the gallery preview](docs/screenshots/roles.png)

**Treatments** holds the names of the effects for hover, pressed, selected, focus and disabled states. Keep the supplied names unless your other app supports different ones. Scrim opacity controls how much a dialog overlay dims the background. Enter a number between 0 and 1, such as `0.48`.

### Import and export

- **Open** switches to another collection. **Import** merges a collection or a single theme into yours. Matching IDs ignore capitalization. Choose **Yes** to replace all matching themes, **No** to skip matches and add new ones, or **Cancel** to stop. Save when ready.
- **Export** writes a separate copy of the selected theme or the whole collection. A single theme is saved as a collection of one so the same apps can read it. Export keeps your current file and its unsaved status.
- Extra metadata travels with exported data. Check it before sharing. Imports keep the working collection version. If other collection details conflict, open the incoming file separately.

Keyboard shortcuts include **Ctrl+N** for Create, **Ctrl+O** for Open, **Ctrl+Enter** for Apply, **Ctrl+S** for Save and **Ctrl+Shift+S** for Save as.

## Troubleshooting

- **The application won't start.** Check that the x64 .NET 10 Desktop Runtime is installed.
- **My collection is missing or damaged.** The app shows an empty list and explains the problem. Choose **Open** to locate the moved file or a valid backup. To return to the supplied file, open `app/modern-color-schemes.json` if it is still available. The app never recreates a missing collection.
- **A file won't open.** Use a UTF-8 JSON collection with schema version 2, no duplicate keys and a size of at most 16 MiB. For a standalone theme, use Import. Keep a copy of a damaged file before repairing it.
- **I can't change themes.** Apply or cancel the current edit first. Check that every color has six hex digits after the # and that the ID is unique.
- **The file changed or saving failed.** Use Save as with a fresh filename in a writable folder to keep your edits. Compare the files before replacing either copy.

## License

Copyright (C) 2026 JramJAM.

JAM Theme Builder is source-available under **MIT + Commons Clause**. The MIT License is subject to the Commons Clause v1.0. Read the [full terms](LICENSE) or open `app/LICENSE` in builds distributed under these terms.

You can use the app personally or internally at work, study and modify the code, and share original or modified copies and forks for free. Include the copyright notice, MIT License and Commons Clause with copies or substantial portions.

The license excludes the right to sell the software as defined in the Commons Clause. This includes offering third parties a product or service for payment or other consideration when its value comes entirely or substantially from the software's functionality.

Earlier copies retain the rights granted under their original licenses.

For the matching source code, open [Releases](https://github.com/JramJAM/Theme-Builder/releases), find the **same release** as your download and choose **Source code (zip)** under **Assets**. The archive includes build instructions in `docs/development.md`.

Third-party components retain their own licenses. See [the .NET host license](licenses/dotnet/LICENSE.TXT) and [third-party notices](licenses/dotnet/THIRD-PARTY-NOTICES.TXT). The program license does not change the terms of themes you open or create.
