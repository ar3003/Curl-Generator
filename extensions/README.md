# cUrlGenerator • Copy as cURL

Copy a live C# `HttpRequestMessage` as a Bash command from a paused .NET debugger. No project reference, NuGet install or source changes are required.

## Quick start

1. Start a C# debugging session. In VS Code use the Microsoft C# extension in a trusted workspace.
2. Pause on a breakpoint after creating the request. Select the stack frame that contains it.
3. Select the variable name in the C# source editor, for example `request`. Right-click and open **cUrlGenerator**. Dotted members such as `this.request` can be selected explicitly.
4. Choose a command and paste the result into a text editor to review it before running in Bash.

| Command | Clipboard output |
| --- | --- |
| Copy as cURL | Multiline command with text content |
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

## Requirements and limits

Use an absolute HTTP(S) URL. The debugger must allow C# function evaluation. Evaluating properties runs code in the paused process, including any property getters in a selected path. Use trusted code. Body capture supports standard UTF-8 StringContent only. The Visual Studio extension reads the in-memory ByteArrayContent buffer. If the runtime changes its internal layout, use Without Body. Use Without Body for streams, forms, multipart or binary content. Long values can exceed debugger display limits. If evaluation fails, the extension leaves the clipboard unchanged. Only headers already set on the request are visible.

## Snippets

Use `curlclass` in an empty C# file to insert the standalone helper, or install [cUrlGenerator on NuGet](https://www.nuget.org/packages/HttpRequestMessage.ToCurl) using the package ID `HttpRequestMessage.ToCurl` by `ar3003`. Then use `curlgen`, `curlasync` or `curlcompact` in a method. These snippets are independent of debugger commands.

[Source](https://github.com/ar3003/Curl-Generator) · [Report an issue](https://github.com/ar3003/Curl-Generator/issues) · MIT · A-Rahmati
