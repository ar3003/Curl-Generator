# Changelog

## 1.1.0 (2026-12-29)

- Add PowerShell and CMD output while preserving the original Bash methods.
- Convert literal Bash curl commands to C# locally with CurlParser.ToCSharp.
- Generate multipart fields and named file placeholders without consuming file streams.
- Add request preview, paste, shell selection and form support to both editor extensions.

## 1.0.2 (2026-12-26)

- Set the NuGet title to cUrlGenerator and clarify the package description and installation instructions.
- Keep the package ID `HttpRequestMessage.ToCurl`, C# namespace, API and dependencies unchanged.

## 1.0.1 (2026-12-26)

- Add a visual example, installation links and debugger instructions to the package README.
- Add the cUrlGenerator search tag. Library code and dependencies are unchanged.

## 1.0.0 (2026-12-23)

- Generate multiline or compact Bash curl commands from HttpRequestMessage.
- Support synchronous and asynchronous conversion, optional logging and body omission.
- Include standalone C# source and optional Visual Studio and VS Code snippets.
