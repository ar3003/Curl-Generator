# Release and recovery guide

## Project identity

| Component | Identifier | Where to check |
| --- | --- | --- |
| Repository | ar3003/Curl-Generator | [main](https://github.com/ar3003/Curl-Generator) |
| NuGet package | HttpRequestMessage.ToCurl | [Versions](https://www.nuget.org/packages/HttpRequestMessage.ToCurl#versions-body-tab) |
| Package title and C# namespace | cUrlGenerator | [Project metadata](src/cUrlGenerator.csproj) |
| Visual Studio | ar3003.CurlGeneratorVS | [Marketplace](https://marketplace.visualstudio.com/items?itemName=ar3003.CurlGeneratorVS) |
| VS Code | ar3003.curlgenerator | [Marketplace](https://marketplace.visualstudio.com/items?itemName=ar3003.curlgenerator) |

Version 1.0.2 sets the NuGet title. Some clients show the package ID. NuGet IDs are case-insensitive and another publisher owns CurlGenerator. Keep HttpRequestMessage.ToCurl in install commands, badges, package references and the publish workflow. The title change requires no migration. The 1.1.0 release updates the library and both editor extensions.

## Resume an interrupted release

1. Run `git fetch origin --tags` and `git status -sb`. Read the version from the project and check [the changelog](CHANGELOG.md).
2. Compare the matching [GitHub release](https://github.com/ar3003/Curl-Generator/releases) and [workflow history](https://github.com/ar3003/Curl-Generator/actions) with the [NuGet version index](https://api.nuget.org/v3-flatcontainer/httprequestmessage.tocurl/index.json). Check the commit SHA before resuming.
3. If the version is already on NuGet, skip publication and verify it below. If Publish NuGet succeeded but search still shows the previous version, allow time for indexing. If a job failed before upload, inspect the log and retry the failed job after resolving the cause. Never move a published tag or reuse a published version.

## Build and publish

1. Update Version in src/cUrlGenerator.csproj, the changelog and README as needed. Run `./build.ps1` in PowerShell 7 on Windows. See [build requirements](README.md#build-and-test).
2. Inspect the artifact under artifacts/ as a ZIP. Check the nuspec ID, title, version, both target frameworks, README and icon. Push the reviewed commit to main and check the Build workflow.
3. Publish a stable GitHub release at that commit using a tag matching the version, for example `v1.1.0`. This triggers [Publish NuGet](.github/workflows/publish-nuget.yml). A normal push only runs Build.
4. The nuget environment allows release tags matching `v*`. The ar3003 NuGet Trusted Publishing policy uses ar3003/Curl-Generator, publish-nuget.yml and the nuget environment. Keep credentials out of Git.
5. The extensions have separate Marketplace releases. A NuGet release does not update either extension.

## Verify the public package

Run the following in a fresh console project. Substitute the current release version if needed.

```powershell
dotnet package search cUrlGenerator --source https://api.nuget.org/v3/index.json
dotnet add package HttpRequestMessage.ToCurl --version 1.1.0 --source https://api.nuget.org/v3/index.json
```

Check the owner ar3003, inspect the published nuspec title and run [the example](samples/Program.cs) in the new project. Confirm the formatted POST command, README image and both Marketplace links. See [NuGet Trusted Publishing](https://learn.microsoft.com/en-us/nuget/nuget-org/trusted-publishing) for policy details.
