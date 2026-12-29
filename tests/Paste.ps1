# Compile both converters' output against a clean project without sending any requests.
#requires -Version 7.0
$ErrorActionPreference = 'Stop'
Add-Type -Path (Resolve-Path "$PSScriptRoot/../src/bin/Release/netstandard2.1/cUrlGenerator.dll")
$project = Join-Path $PSScriptRoot "../artifacts/paste-$([guid]::NewGuid())"
dotnet new console --framework net10.0 --no-restore -o $project
if ($LASTEXITCODE) { throw 'Cannot create test project' }
$program = [Text.StringBuilder]::new()
foreach ($sample in @(
    "curl https://example.org -H 'Content-Type: application/json' --data-raw '{""key"":""value""}'",
    "curl https://example.org -F 'q=hello world'",
    "curl 'https://example.org' -H 'X-Test: demo' -d 'q=hello+world'"
)) {
    $cs = [cUrlGenerator.CurlParser]::ToCSharp($sample)
    $js = node -e "console.log(require(process.argv[1]).toCSharp(process.argv[2]))" "$PSScriptRoot/../extensions/vscode/parser.js" $sample
    if ($LASTEXITCODE -or ($js -join "`n").Trim() -cne ($cs -split '\r?\n' -join "`n").Trim()) {
        throw 'C# and JavaScript generated different code'
    }
    $null = $program.AppendLine('{').AppendLine($cs).AppendLine('
        if (request.Method != HttpMethod.Post || request.RequestUri?.Host != "example.org")
            throw new Exception("Request mismatch");
        if (!(await request.Content.ReadAsStringAsync()).Contains("hello") &&
            !(await request.Content.ReadAsStringAsync()).Contains("value"))
            throw new Exception("Body mismatch");
        request.Dispose();
    }')
}
$program.ToString() | Set-Content "$project/Program.cs"
dotnet run --project $project
if ($LASTEXITCODE) { throw 'Generated code failed' }
Write-Host 'Generated C# passed'
