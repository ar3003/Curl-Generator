#requires -Version 7.0
$ErrorActionPreference = 'Stop'
node --test "$PSScriptRoot/test/request.test.js"
if ($LASTEXITCODE) { throw 'Debugger request tests failed.' }
$root = Split-Path $PSScriptRoot
$out = Join-Path $root artifacts
New-Item -ItemType Directory -Force $out | Out-Null
$version = (Get-Content "$PSScriptRoot/vscode/package.json" -Raw | ConvertFrom-Json).version
$vsRoot = & "${env:ProgramFiles(x86)}/Microsoft Visual Studio/Installer/vswhere.exe" -version '[17.0,18.0)' -latest -products '*' -requires Microsoft.VisualStudio.Component.VSSDK -property installationPath
if (!$vsRoot) { throw 'Install Visual Studio 2022 with the Visual Studio extension development workload.' }
$tools = "$vsRoot/VSSDK/VisualStudioIntegration"
New-Item -ItemType Directory -Force "$PSScriptRoot/vs/obj" | Out-Null
& "$tools/Tools/Bin/vsct.exe" "$PSScriptRoot/vs/Menus.vsct" "$PSScriptRoot/vs/obj/Menus.ctmenu" "-I$tools/Common/Inc"
if ($LASTEXITCODE) { throw 'Command table compilation failed.' }
# The shell looks up the command table as a byte array inside VSPackage.resources.
$writer = [Resources.ResourceWriter]::new("$PSScriptRoot/vs/obj/VSPackage.resources")
try {
    $writer.AddResource('Menus.ctmenu', [IO.File]::ReadAllBytes("$PSScriptRoot/vs/obj/Menus.ctmenu"))
} finally { $writer.Dispose() }
dotnet build "$PSScriptRoot/vs/CurlDebugger.csproj" -c Release "-p:VSRoot=$vsRoot"
if ($LASTEXITCODE) { throw 'Visual Studio package compilation failed.' }
$source = (Get-Content "$root/src/CurlGenerator.cs" -Raw).Trim()
$items = [ordered]@{
    curlclass = $source
    curlgen = 'var curl = global::cUrlGenerator.CurlGenerator.ToCurl(request);'
    curlasync = 'var curl = await global::cUrlGenerator.CurlGenerator.ToCurlAsync(request);'
    curlcompact = 'var curl = global::cUrlGenerator.CurlGenerator.ToCurl(request, pretty: false);'
}
function Write-ExtensionArchive($name, $files) {
    $stream = [IO.File]::Create("$out/$name.vsix")
    $zip = [IO.Compression.ZipArchive]::new($stream, 'Create')
    try {
        $files['[Content_Types].xml'] = @'
<Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
  <Default Extension="vsixmanifest" ContentType="text/xml"/>
  <Default Extension="dll" ContentType="application/octet-stream"/>
  <Default Extension="png" ContentType="image/png"/>
  <Default Extension="txt" ContentType="text/plain"/>
  <Default Extension="pkgdef" ContentType="text/plain"/>
  <Default Extension="snippet" ContentType="text/xml"/>
</Types>
'@
        foreach ($file in $files.GetEnumerator()) {
            if ($file.Value -is [IO.FileInfo]) {
                [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $file.Value.FullName, $file.Key) | Out-Null
                continue
            }
            $writer = [IO.StreamWriter]::new($zip.CreateEntry($file.Key).Open())
            try { $writer.Write($file.Value) } finally { $writer.Dispose() }
        }
    } finally { $zip.Dispose(); $stream.Dispose() }
}

$vs = @{
    'CurlDebugger.dll' = Get-Item "$PSScriptRoot/vs/bin/Release/net472/CurlDebugger.dll"
    'icon.png' = Get-Item "$root/assets/icon.png"
    'LICENSE.txt' = Get-Item "$root/LICENSE"
}
$snippets = @{}
foreach ($key in $items.Keys) {
    $body = $items[$key]
    $snippets["cUrlGenerator $key"] = @{
        prefix = $key
        body = $body.Replace('\','\\').Replace('$','\$') -split '\r?\n'
    }
    $vs["Snippets/$key.snippet"] = @"
<CodeSnippets xmlns="http://schemas.microsoft.com/VisualStudio/2005/CodeSnippet">
  <CodeSnippet Format="1.0.0">
    <Header>
      <Title>cUrlGenerator $key</Title>
      <Shortcut>$key</Shortcut>
      <Description>Insert cUrlGenerator C# code</Description>
      <Author>A-Rahmati</Author>
      <SnippetTypes><SnippetType>Expansion</SnippetType></SnippetTypes>
    </Header>
    <Snippet><Code Language="csharp" Delimiter="~"><![CDATA[$body]]></Code></Snippet>
  </CodeSnippet>
</CodeSnippets>
"@
}
$pkgdef = "$PSScriptRoot/vs/obj/CurlDebugger.pkgdef"
& "$tools/Tools/Bin/CreatePkgDef.exe" "/out=$pkgdef" /codebase $vs['CurlDebugger.dll'].FullName
if ($LASTEXITCODE) { throw 'Package registration generation failed.' }
$vs['cUrlGenerator.pkgdef'] = (Get-Content $pkgdef -Raw) + [Environment]::NewLine + @'
[$RootKey$\Languages\CodeExpansions\CSharp\Paths]
"cUrlGenerator"="$PackageFolder$\Snippets\"
'@
$vs['extension.vsixmanifest'] = @"
<PackageManifest Version="2.0.0" xmlns="http://schemas.microsoft.com/developer/vsx-schema/2011">
  <Metadata>
    <Identity Id="cUrlGenerator.564cf984-10de-41d7-a583-7387ad1275ac" Version="$version" Language="en-US" Publisher="ar3003"/>
    <DisplayName>cUrlGenerator - Copy as cURL</DisplayName>
    <Description xml:space="preserve">Copy a paused C# HttpRequestMessage as a Bash curl command. Includes C# snippets.</Description>
    <MoreInfo>https://github.com/ar3003/Curl-Generator</MoreInfo>
    <License>LICENSE.txt</License>
    <Icon>icon.png</Icon>
    <Tags>curl, C#, HTTP, debugging</Tags>
  </Metadata>
  <Installation>
    <InstallationTarget Id="Microsoft.VisualStudio.Community" Version="[17.0,19.0)">
      <ProductArchitecture>amd64</ProductArchitecture>
    </InstallationTarget>
  </Installation>
  <Dependencies/>
  <Assets><Asset Type="Microsoft.VisualStudio.VsPackage" Path="cUrlGenerator.pkgdef"/></Assets>
  <Prerequisites><Prerequisite Id="Microsoft.VisualStudio.Component.CoreEditor" Version="[17.0,19.0)" DisplayName="Visual Studio core editor"/></Prerequisites>
</PackageManifest>
"@
Write-ExtensionArchive cUrlGenerator-VisualStudio $vs

$stage = Join-Path $PSScriptRoot 'vscode/obj/package'
New-Item -ItemType Directory -Force $stage | Out-Null
Copy-Item "$root/LICENSE","$root/assets/icon.png","$PSScriptRoot/README.md","$PSScriptRoot/vscode/package.json","$PSScriptRoot/vscode/extension.js","$PSScriptRoot/vscode/request.js" $stage
$snippets | ConvertTo-Json -Depth 6 | Set-Content "$stage/snippets.json"
Push-Location $stage
try {
    npx --prefer-offline --yes @vscode/vsce@3.6.2 package --no-dependencies --out "$out/cUrlGenerator-VSCode.vsix"
    if ($LASTEXITCODE) { throw 'VS Code packaging failed.' }
} finally { Pop-Location }
