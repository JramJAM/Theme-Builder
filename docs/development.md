# Windows development

Use Windows 11 x64 with PowerShell and the x64 .NET 10 SDK, including the WPF targeting pack. The tested SDK is 10.0.405. The application uses only .NET and WPF. No service, account, separate library or live collection is required.

From a clean checkout, run these commands in the repository root.

```powershell
dotnet build src -c Release
dotnet run --project tests -c Release
.\scripts\build.ps1
& '.\dist\windows\JAM Theme Builder\JAM Theme Builder.exe'
```

The build script publishes a framework-dependent single executable and adds the manual and screenshots under `app/`. No theme collection ships with the app. For another build, supply a fresh path with `-Destination`. Preserve existing collections, including files in an older build's `app/` folder.

Run the tests in an interactive Windows session. They exercise file operations in temporary folders, drive WPF controls directly and simulate save prompt choices and light and dark appearances. To capture the sample windows, create a disposable directory and pass its path after `--` to the test command. Review captures and metadata before replacing screenshots.

### Distribution and source code

Publish the entire fresh output folder. Check that the ZIP contains `app/LICENSE` and both files from `licenses/dotnet/` under `app/licenses/dotnet/`, byte for byte. The notices come from Microsoft.NETCore.App.Host.win-x64 10.0.16 ([host source](https://github.com/dotnet/dotnet/tree/70751fcf866e05a69b085a8d9e233b5da81aef80)). When changing SDKs, verify the published host template against the matching NuGet pack and refresh both notices and the source link as needed. The .NET Desktop Runtime is installed separately.

JAM Theme Builder is source-available under **MIT + Commons Clause**. The source headers use `LicenseRef-MIT-Plus-Commons-Clause-1.0` for the combined terms in [LICENSE](../LICENSE). Keep both parts together in all distributions. For project releases, verify that the source archive matches the build commit.

### Testing and upgrades

If the current profile has no saved path, the application checks the previous Themes Builder profile. With neither selection, it starts with an empty in-memory collection. Verify that Create and Import work before the first save and that Open still accepts older collections. Test migration with an isolated profile. The previous setting and collection must remain untouched.

For a portable check, copy the entire built folder to another location. Set LOCALAPPDATA for the test process only to an isolated temporary profile. Run the executable alone, then pass the full path to a separate test collection as its first argument. Restart without arguments and verify it reopens that file. Check missing and invalid inputs, close each clean window and confirm the input bytes are unchanged. Package only a freshly built folder without working data.

An empty collection contains `{"collectionVersion":"2.0.0","schemaVersion":2,"themes":[]}`. Schema version 2 is fixed at both collection and theme levels. Unknown metadata is kept as JSON values. The single theme export uses the collection envelope and includes collection metadata. The previous path is private to the Windows profile in `%LOCALAPPDATA%\JAM Theme Builder\last-collection.txt`. Keep it and any recovery copies out of Git and distributions. No themes are compiled into the executable.
