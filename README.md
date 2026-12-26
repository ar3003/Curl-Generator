# cUrlGenerator

[![Build](https://github.com/ar3003/Curl-Generator/actions/workflows/build.yml/badge.svg)](https://github.com/ar3003/Curl-Generator/actions/workflows/build.yml)
[![NuGet](https://img.shields.io/nuget/v/HttpRequestMessage.ToCurl.svg)](https://www.nuget.org/packages/HttpRequestMessage.ToCurl)
[![Downloads](https://img.shields.io/nuget/dt/HttpRequestMessage.ToCurl.svg)](https://www.nuget.org/packages/HttpRequestMessage.ToCurl)
[![MIT](https://img.shields.io/badge/license-MIT-blue.svg)](https://github.com/ar3003/Curl-Generator/blob/main/LICENSE)

Turn a C# `HttpRequestMessage` into a Bash curl command. Copy it at a breakpoint or generate it in your application. Neither method sends the request.

![C# request.ToCurlAsync() and the equivalent GET command in Bash, shown on one line](https://raw.githubusercontent.com/ar3003/Curl-Generator/main/assets/request-to-curl.png)

The default output spans multiple lines. Use `await request.ToCurlAsync(pretty: false)` for the compact form shown above.

## Choose your installation

| What you want to do | Install | Where to find it |
| --- | --- | --- |
| Copy from Visual Studio 2022 or 2026 x64 | [Visual Studio extension](https://marketplace.visualstudio.com/items?itemName=ar3003.CurlGeneratorVS) | **Extensions → Manage Extensions** · Search for `cUrlGenerator` |
| Copy from VS Code | [VS Code extension](https://marketplace.visualstudio.com/items?itemName=ar3003.curlgenerator) | **Extensions** (`Ctrl+Shift+X`) · Search for `@id:ar3003.curlgenerator` |
| Generate curl in C# code | [HttpRequestMessage.ToCurl on NuGet](https://www.nuget.org/packages/HttpRequestMessage.ToCurl) | Right-click the project → **Manage NuGet Packages → Browse** · Select `nuget.org` and search for `HttpRequestMessage.ToCurl` |

## Copy as cURL while debugging

The extensions work without adding a package or changing your application. In VS Code, use the Microsoft C# extension in a trusted workspace.

1. Pause at a breakpoint after creating the request. Select the stack frame that contains it.
2. Select the variable name in your C# editor, for example `request` or `this.request`.
3. Right-click and choose **cUrlGenerator → Copy as cURL**. Paste into a text editor to review the command before running it in Bash.

Choose **Single Line** for compact output, **Without Body** for streams, forms or binary data, or **Hide Credentials** to mask common authentication headers. Body capture supports standard UTF-8 `StringContent`. See the [extension guide](https://github.com/ar3003/Curl-Generator/blob/main/extensions/README.md) for debugger requirements and limits.

**Before sharing** review the URL, headers and body. The default command includes credentials, and masking only covers selected headers.

## Generate curl in C# with NuGet

Search NuGet for `cUrlGenerator` and select **HttpRequestMessage.ToCurl** by **ar3003**. The C# namespace is `cUrlGenerator`. The separate package named `CurlGenerator` belongs to another publisher.

From the project directory, install the library with the .NET CLI.

```sh
dotnet add package HttpRequestMessage.ToCurl
```

Supports .NET Framework 4.6.2 through 4.8.1 and .NET 5+ via .NET Standard 2.1.
For single-file use, copy [CurlGenerator.cs](https://github.com/ar3003/Curl-Generator/blob/main/src/CurlGenerator.cs) instead of installing the package. On .NET Framework, reference System.Net.Http.

### Example

```csharp
using cUrlGenerator;
using System.Net.Http;
using System.Text;
```

Inside an async method, generate a command without making a network call.

```csharp
using (var request = new HttpRequestMessage(HttpMethod.Post, "https://example.org/items"))
{
    request.Content = new StringContent("{\"id\":42}", Encoding.UTF8, "application/json");
    var curl = await request.ToCurlAsync();
    System.Console.WriteLine(curl);
}
```

```bash
curl --globoff -X 'POST' \
  --url 'https://example.org/items' \
  -H 'Content-Type: application/json; charset=utf-8' \
  --data-raw '{"id":42}'
```

- `request.ToCurl()` generates the same formatted command synchronously. Prefer async for streams. The synchronous version omits unreadable bodies. The async version propagates read errors.
- `request.ToCurl(pretty: false)` produces one line.
- `await request.ToCurlAsync(includeBody: false)` skips content headers and body.
- `request.ToCurl(redactHeaders: true)` masks Authorization, Proxy-Authorization, Cookie, X-Api-Key and Api-Key. This is opt-in. Check the URL, other headers and body separately.
- `request.ToCurlWithLog(Console.WriteLine)` logs the command. Authorization, cookies, query parameters and body values may contain secrets. Review them before sharing.
- `CurlGenerator.ToCurl(request)` also works.

Use absolute URLs and Bash (including Git Bash). Only headers already present on the message are visible. Client defaults, cookies and changes made later by handlers are outside this snapshot. curl computes Content-Length. Reading the body can buffer it in memory. Use UTF-8 text and skip binary or large uploads.

## C# snippets in both extensions

In an empty C# file, expand `curlclass` once if you need the standalone source. Skip this step if you installed the NuGet package. Inside a method use `curlgen`, `curlasync` or `curlcompact`. Replace `request` with your variable. Use Tab twice in Visual Studio or select the completion in VS Code. Snippets insert code. The application generates the command at runtime.

## Build and test

On Windows with PowerShell 7, the .NET 10 SDK, Node.js 22+ and the Visual Studio 2022 extension development workload, run the following from the repository root.

```powershell
./build.ps1
dotnet run --project samples/Example.csproj
```

The build produces the NuGet package, standalone source and both VSIX files under artifacts/. The smoke tests allow major runtime roll-forward when the target runtime is unavailable.

## License

[MIT](https://github.com/ar3003/Curl-Generator/blob/main/LICENSE) © 2026 A-Rahmati
