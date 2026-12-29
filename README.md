# cUrlGenerator

[![Build](https://github.com/ar3003/Curl-Generator/actions/workflows/build.yml/badge.svg)](https://github.com/ar3003/Curl-Generator/actions/workflows/build.yml)
[![NuGet](https://img.shields.io/nuget/v/HttpRequestMessage.ToCurl.svg)](https://www.nuget.org/packages/HttpRequestMessage.ToCurl)
[![Downloads](https://img.shields.io/nuget/dt/HttpRequestMessage.ToCurl.svg)](https://www.nuget.org/packages/HttpRequestMessage.ToCurl)
[![MIT](https://img.shields.io/badge/license-MIT-blue.svg)](https://github.com/ar3003/Curl-Generator/blob/main/LICENSE)

Convert a C# `HttpRequestMessage` to curl for Bash, PowerShell or CMD. Preview a request at a breakpoint or turn a copied Bash curl command into C# without sending a request.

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

Choose **Preview Request** to inspect and edit the Bash command before copying. Use **PowerShell** or **CMD** for Windows. The original **Single Line**, **Without Body** and **Hide Credentials** commands are still available. See the [extension guide](https://github.com/ar3003/Curl-Generator/blob/main/extensions/README.md) for supported content and debugger limitations.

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

Use absolute HTTP(S) URLs. Only headers already present on the message are visible. Client defaults, cookies and changes made later by handlers are outside this snapshot. curl computes Content-Length. Reading the body can buffer it in memory. Use UTF-8 text and skip binary or large uploads.

## Choose a shell

```csharp
var bash = request.ToCurl(); // Existing calls still work.
var powershell = await request.ToCurlAsync(CurlShell.PowerShell);
var cmd = request.ToCurl(CurlShell.Cmd, pretty: false);
```

The Windows formats target `curl.exe`. Use PowerShell 7.3+ with standard native argument passing. Use interactive CMD with delayed expansion off. CMD rejects values containing `%`, `!` or line breaks. PowerShell rejects typographic single quotes and multiline values in compact mode. Use Bash for these cases. Shell and OS command length limits apply.

## Paste cURL as C#

In either extension, copy a Bash curl command, place the cursor inside a C# method and choose **cUrlGenerator → Paste cURL as C#**. This command works outside a debug session. It replaces the selection with code that creates a variable named `request`. Review the code for credentials and dispose the request after use.

```csharp
var code = CurlParser.ToCSharp("curl https://example.org/items -H 'X-Test: demo' -d 'id=42'");
```

The converter parses a single literal HTTP(S) command locally. It supports quoted arguments, line continuations, `-X`, `-H`, `-b` with literal cookies, `-u user:password`, inline data and simple text form fields. It ignores transport flags such as `--compressed` and `-L`. File inputs, shell substitutions and unsupported options raise a format error. The converter never runs the command.

## Form bodies and file uploads

`FormUrlEncodedContent` produces encoded text. For `MultipartFormDataContent`, curl builds a new boundary. Text fields use `--form-string` so a leading `@` stays literal. Named file parts use a placeholder unless you supply a trusted local path.

```csharp
using (var upload = new HttpRequestMessage(HttpMethod.Post, "https://example.org/upload"))
{
    var file = new ByteArrayContent(new byte[] { 1, 2, 3 });
    upload.Content = new MultipartFormDataContent
    {
        { new StringContent("Quarterly report"), "title" },
        { file, "document", "report.bin" }
    };
    var command = await upload.ToCurlAsync(CurlShell.Bash,
        filePath: part => part == file ? "./report.bin" : null);
}
```

Generation never opens the file or reads a named file stream. Replace `REPLACE_WITH_FILE_PATH` before running curl. Use a matching local file. Text fields require `StringContent`. Nested multipart, custom part headers and byte-for-byte multipart reproduction are outside this format.

## C# snippets in both extensions

In an empty C# file, expand `curlclass` once if you need the standalone source. Skip this step if you installed the NuGet package. Inside a method use `curlgen`, `curlasync` or `curlcompact`. Replace `request` with your variable. Use Tab twice in Visual Studio or select the completion in VS Code. Snippets insert code. The application generates the command at runtime.

## Build and test

On Windows with PowerShell 7, the .NET 10 SDK, Node.js 22+ and the Visual Studio 2022 extension development workload, run the following from the repository root.

```powershell
./build.ps1
./tests/Paste.ps1
./tests/Shell.ps1
dotnet run --project samples/Example.csproj
```

The shell test requires Windows, PowerShell 7.3+, Git Bash and curl.exe. It checks synthetic requests against a loopback listener. The paste test compiles generated C# in a temporary project.

The build produces the NuGet package, standalone source and both VSIX files under artifacts/. The smoke tests allow major runtime roll-forward when the target runtime is unavailable.

## License

[MIT](https://github.com/ar3003/Curl-Generator/blob/main/LICENSE) © 2026 A-Rahmati
