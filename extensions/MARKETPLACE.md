# Marketplace release

Publisher ID: **ar3003** · Version: **1.1.0** · Price: **Free** · License: **MIT**

Use Windows, Visual Studio 2022 with the extension development workload, .NET SDK 10 or later, Node.js 22+ and PowerShell 7. From the repository root run `./extensions/Build.ps1`. Both packages use the version in extensions/vscode/package.json. The library version is independent.

## Verify

- Run `./extensions/test/VisualStudio.ps1` to check the packaged formatter with the Visual Studio 2022 debugger and a .NET Framework 4.8 fixture.
- Run `dotnet build extensions/test/Fixture.csproj`. In VS Code with the Microsoft C# extension installed, use `code --extensionDevelopmentPath="$PWD/extensions/vscode/obj/package" --extensionTestsPath="$PWD/extensions/test/host.js"` to check shell output, preview, paste and forms against a paused .NET 10 process using a substitute clipboard.
- Before submission, install each VSIX in a test IDE. Debug extensions/test/Program.cs, select request in the editor and try each context menu entry. Review pasted output in a text editor. Verify the four snippet completions. Capture a screenshot using only the sample data.

## Submit separately

Use [Manage publishers](https://marketplace.visualstudio.com/manage) under ar3003. Keep the existing VSIX IDs on updates.

- **Visual Studio**: upload artifacts/cUrlGenerator-VisualStudio.vsix, choose the debugging category, use extensions/README.md for the overview and assets/icon.png for the logo. Select Free. Review the draft before Make Public. Target: Visual Studio 2022 and 2026 x64.
- **Visual Studio Code**: upload artifacts/cUrlGenerator-VSCode.vsix. The README, license, icon and metadata are embedded. Target: VS Code 1.100+ with the Microsoft C# debugger.
- Verify both Marketplace pages and install from each listing after validation. The NuGet release workflow does not publish these extensions.
