# Windows development

Use Windows 11 x64 with PowerShell and the x64 .NET 10 SDK, including the WPF targeting pack. The tested SDK is 10.0.405. The application uses only .NET and WPF. No service, account, separate library or live collection is required.

From a clean checkout, run these commands in the repository root.

```powershell
dotnet build src -c Release
dotnet run --project tests -c Release
.\scripts\build.ps1
& '.\dist\windows\JAM Theme Builder\JAM Theme Builder.exe'
```

The build script publishes a framework-dependent single executable and assembles the portable folder with a writable copy of the initial collection, the manual and its screenshots. For another build, supply a fresh path with `-Destination`. Keep any existing collection separately and open it from the new build. Do not copy the initial collection over user data.

Run the tests in an interactive Windows session. They exercise file operations in temporary folders, drive WPF controls directly and simulate save prompt choices and light and dark appearances. To capture the sample windows, create a disposable directory and pass its path after `--` to the test command. Review captures and metadata before replacing screenshots.

For distribution include the .NET host pack's LICENSE.TXT and THIRD-PARTY-NOTICES.TXT under `app/licenses/dotnet/`. Use the matching Microsoft.NETCore.App.Host.win-x64 NuGet package and verify the host template matches the installed SDK pack. The .NET Desktop Runtime is installed separately.

If the current profile has no saved path, the application checks the previous Themes Builder profile. Verify migration with an isolated profile. The previous setting and collection must remain untouched.

For a portable check, copy the entire built folder to another location. Set LOCALAPPDATA for the test process only to an isolated temporary profile. Run the executable alone, then pass the full path to a separate test collection as its first argument. Restart without arguments and verify it reopens that file. Check missing and invalid inputs, close each clean window and confirm the input bytes are unchanged. Package only a freshly built folder with starter data, never a working copy.

The JSON format follows the external starter file. Schema version 2 is fixed at both levels. Unknown metadata is kept as JSON values. The single theme export uses the collection envelope and includes collection metadata. The previous path is private to the Windows profile in `%LOCALAPPDATA%\JAM Theme Builder\last-collection.txt`. Keep it and any recovery copies out of Git and distributions. No themes are compiled into the executable.
