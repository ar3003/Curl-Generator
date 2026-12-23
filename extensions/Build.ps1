#requires -Version 7.0
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$out = Join-Path $root artifacts
New-Item -ItemType Directory -Force $out | Out-Null
$version = '1.0.0'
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
  <Default Extension="json" ContentType="application/json"/>
  <Default Extension="pkgdef" ContentType="text/plain"/>
  <Default Extension="snippet" ContentType="text/xml"/>
</Types>
'@
        foreach ($file in $files.GetEnumerator()) {
            $writer = [IO.StreamWriter]::new($zip.CreateEntry($file.Key).Open())
            try { $writer.Write($file.Value) } finally { $writer.Dispose() }
        }
    } finally { $zip.Dispose(); $stream.Dispose() }
}

$vs = @{}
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
$vs['cUrlGenerator.pkgdef'] = @'
[$RootKey$\Languages\CodeExpansions\CSharp\Paths]
"cUrlGenerator"="$PackageFolder$\Snippets\"
'@
$vs['extension.vsixmanifest'] = @"
<PackageManifest Version="2.0.0" xmlns="http://schemas.microsoft.com/developer/vsx-schema/2011">
  <Metadata>
    <Identity Id="cUrlGenerator.564cf984-10de-41d7-a583-7387ad1275ac" Version="$version" Language="en-US" Publisher="A-Rahmati"/>
    <DisplayName>cUrlGenerator</DisplayName>
    <Description xml:space="preserve">C# snippets for converting HTTP requests to curl.</Description>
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

$code = @{}
$code['extension/snippets.json'] = $snippets | ConvertTo-Json -Depth 6
$code['extension/package.json'] = @{
    name = 'curlgenerator'
    displayName = 'cUrlGenerator'
    publisher = 'curlgenerator'
    version = $version
    description = 'C# snippets for converting HTTP requests to curl.'
    engines = @{ vscode = '^1.70.0' }
    categories = @('Snippets')
    contributes = @{ snippets = @(@{language='csharp'; path='./snippets.json'}) }
} | ConvertTo-Json -Depth 6
$code['extension.vsixmanifest'] = @"
<PackageManifest Version="2.0.0" xmlns="http://schemas.microsoft.com/developer/vsx-schema/2011">
  <Metadata>
    <Identity Language="en-US" Id="curlgenerator" Version="$version" Publisher="curlgenerator"/>
    <DisplayName>cUrlGenerator</DisplayName>
    <Description xml:space="preserve">C# snippets for converting HTTP requests to curl.</Description>
    <Categories>Snippets</Categories>
    <Properties><Property Id="Microsoft.VisualStudio.Code.Engine" Value="^1.70.0"/></Properties>
  </Metadata>
  <Installation><InstallationTarget Id="Microsoft.VisualStudio.Code"/></Installation>
  <Dependencies/>
  <Assets><Asset Type="Microsoft.VisualStudio.Code.Manifest" Path="extension/package.json" Addressable="true"/></Assets>
</PackageManifest>
"@
Write-ExtensionArchive cUrlGenerator-VSCode $code
