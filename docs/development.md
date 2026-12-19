# Windows development

Use Windows 11 x64 with PowerShell and the x64 .NET 10 SDK, including the WPF targeting pack. The tested SDK is 10.0.405. The application uses only .NET and WPF. No service, account, separate library or live collection is required.

From a clean checkout, run these commands in the repository root.

```powershell
dotnet build src -c Release
dotnet run --project tests -c Release
.\scripts\build.ps1
& '.\dist\windows\Themes Builder\Themes Builder.exe'
```

The script publishes a framework-dependent executable, the manual, screenshots and byte-for-byte copies of the 22 files from `assets/themes/` into `app/themes/`. It refuses existing output paths. No theme data is compiled into the app.

For an upgrade, stage the program separately.

```powershell
.\scripts\build.ps1 -Destination '.\build\upgrade\Themes Builder' -WithoutThemes
```

Verify the staged launcher in isolation before replacing only the executable, manual and matching screenshots in a closed app. Preserve the entire existing library, even when missing or empty. Leave legacy collections and any other files untouched. Check an isolated upgrade with user changes and deletions before updating the project build.

Run the tests in an interactive Windows session. They exercise file operations in temporary folders, drive WPF controls directly and simulate save prompt choices and light and dark appearances. To capture the sample windows, create a disposable directory and pass its path after `--` to the test command. Review captures and metadata before replacing screenshots.

For a portable check, copy the entire built folder to another location. Run the executable alone, then pass the full path to a separate test library folder as its first argument. A JSON file argument initiates import instead. Verify the folder name, close each clean window, check the manual images and confirm the input bytes are unchanged. Package only a freshly built folder with starter data, never a working copy.

The JSON format follows the bundled files. Schema version 2 is fixed at both levels. Only standalone theme objects belong in the library's top-level JSON files. The optional `.themes-builder.metadata` stores the collection header without themes. Library saves compare the original bytes, stage updates and retain rollback files until verification. A leftover `.themes-save-*` directory blocks saving pending manual recovery. Export writes a separate collection. Individual export also supports a standalone object.
