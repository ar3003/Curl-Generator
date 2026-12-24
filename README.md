# cUrlGenerator

[![Build](https://github.com/ar3003/Curl-Generator/actions/workflows/build.yml/badge.svg)](https://github.com/ar3003/Curl-Generator/actions/workflows/build.yml)
[![NuGet](https://img.shields.io/nuget/v/HttpRequestMessage.ToCurl.svg)](https://www.nuget.org/packages/HttpRequestMessage.ToCurl)
[![Downloads](https://img.shields.io/nuget/dt/HttpRequestMessage.ToCurl.svg)](https://www.nuget.org/packages/HttpRequestMessage.ToCurl)
[![MIT](https://img.shields.io/badge/license-MIT-blue.svg)](https://github.com/ar3003/Curl-Generator/blob/main/LICENSE)

Turn an HTTP request into a Bash curl command with one line of C#. Inspect it in the debugger before sending the request. No third-party runtime packages or IDE extensions are required.

```csharp
var curl = await request.ToCurlAsync();
```

## Install

```sh
dotnet add package HttpRequestMessage.ToCurl
```

Supports .NET Framework 4.6.2 through 4.8.1 and .NET 5+ via .NET Standard 2.1.
For single-file use, copy [CurlGenerator.cs](https://github.com/ar3003/Curl-Generator/blob/main/src/CurlGenerator.cs) instead of installing the package. On .NET Framework, reference System.Net.Http.

## Example

```csharp
using cUrlGenerator;
using System.Net.Http;
using System.Text;
```

Inside an async method, inspect `curl` in the debugger before sending the request with your existing HttpClient.

```csharp
using (var request = new HttpRequestMessage(HttpMethod.Post, "https://example.org/items"))
{
    request.Content = new StringContent("{\"id\":42}", Encoding.UTF8, "application/json");
    var curl = await request.ToCurlAsync();
    // Set a breakpoint here and copy the string value.
    using (var response = await client.SendAsync(request))
        response.EnsureSuccessStatusCode();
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

## Editor extensions

Open the Visual Studio VSIX for Visual Studio 2022 or 2026 x64. In VS Code use **Extensions → Install from VSIX** with the VS Code package.

At a breakpoint, select the request variable in the C# editor and right-click **cUrlGenerator → Copy as cURL**. No library installation is required for debugger commands. Use **Without Body** for non-StringContent requests. See the [extension guide](https://github.com/ar3003/Curl-Generator/blob/main/extensions/README.md) for limitations.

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
