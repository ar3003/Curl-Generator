# cUrlGenerator • Copy as cURL

Copy a live C# `HttpRequestMessage` as curl for Bash, PowerShell or CMD from a paused .NET debugger. No project reference, NuGet install or source changes are required.

## Quick start

1. Start a C# debugging session. In VS Code use the Microsoft C# extension in a trusted workspace.
2. Pause on a breakpoint after creating the request. Select the stack frame that contains it.
3. Select the variable name in the C# source editor, for example `request`. Right-click and open **cUrlGenerator**. Dotted members such as `this.request` can be selected explicitly.
4. Choose a command and paste the result into a text editor to review it before running it in the matching shell.

| Command | Result |
| --- | --- |
| Copy as cURL | Multiline command with text content |
| PowerShell | Windows curl.exe with PowerShell 7.3+ native argument passing |
| CMD | Windows Command Prompt with delayed expansion off |
| Preview Request | Inspect and edit the Bash command before copying |
| Paste cURL as C# | Insert C# statements at the cursor, even outside a debug session |
| Single Line | Compact Bash command |
| Without Body | Skip content and its headers without reading the stream |
| Hide Credentials | Mask Authorization, Proxy-Authorization, Cookie, X-Api-Key and Api-Key |

```bash
curl --globoff -X 'POST' \
  --url 'https://example.org/items' \
  -H 'Content-Type: application/json; charset=utf-8' \
  --data-raw '{"id":42}'
```

**Privacy:** The default command includes credentials. Even masked output can contain secrets in the URL, other headers or body. Clipboard history and sync may retain copies. The extension does not send the HTTP request.

## Paste a request

Copy `curl https://example.org/items -d 'id=42'`, open a C# method and choose **cUrlGenerator → Paste cURL as C#**. Review the generated `request` variable before use. The converter accepts one Bash curl command with literal arguments. It never invokes a shell. File input and shell expansion are unsupported. Redirect and compression flags are ignored. Credentials in the command become source text.

## Forms and files

Use UTF-8 StringContent, FormUrlEncodedContent or MultipartFormDataContent with text fields and named files. The debugger reads up to 64 parts and leaves `REPLACE_WITH_FILE_PATH` for each file. Supply a trusted path before running curl. File contents are never inspected. CMD rejects percent signs, exclamation marks and multiline values. Use Bash for those values and smart quotes.

## Requirements and limits

Use an absolute HTTP(S) URL. The debugger must allow C# function evaluation. Evaluating properties runs code in the paused process, including any property getters in a selected path. Use trusted code. The Visual Studio extension reads the in-memory ByteArrayContent buffer. If the runtime changes its internal layout, use Without Body. Use Without Body for unsupported streams or binary content. Long values can exceed debugger display limits. If evaluation fails, the extension leaves the clipboard unchanged. Only headers already set on the request are visible.

## Snippets

Use `curlclass` in an empty C# file to insert the standalone helper, or install [cUrlGenerator on NuGet](https://www.nuget.org/packages/HttpRequestMessage.ToCurl) using the package ID `HttpRequestMessage.ToCurl` by `ar3003`. Then use `curlgen`, `curlasync` or `curlcompact` in a method. These snippets are independent of debugger commands.

[Source](https://github.com/ar3003/Curl-Generator) · [Report an issue](https://github.com/ar3003/Curl-Generator/issues) · MIT · A-Rahmati
