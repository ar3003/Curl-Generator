#requires -Version 7.0
param([string]$ReleaseTag)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
function Invoke-CheckedCommand {
    $exe, $arguments = $args
    & $exe @arguments
    if ($LASTEXITCODE -ne 0) { throw "$exe failed with exit code $LASTEXITCODE" }
}
try {
    $version = ([xml](Get-Content src/cUrlGenerator.csproj -Raw)).Project.PropertyGroup.Version
    if ($ReleaseTag -and ($ReleaseTag -cne "v$version" -or $ReleaseTag -notmatch '^v\d+\.\d+\.\d+$')) {
        throw "Expected stable tag v$version"
    }
    Invoke-CheckedCommand dotnet build cUrlGenerator.sln -c Release
    foreach ($target in 'net462','net48','net5.0','net9.0','net10.0') {
        Write-Host "Testing $target"
        Invoke-CheckedCommand "./tests/bin/Release/$target/Smoke.exe"
    }
    Invoke-CheckedCommand dotnet run --project samples/Example.csproj -c Release --no-build
    Invoke-CheckedCommand dotnet pack src/cUrlGenerator.csproj -c Release --no-build -o artifacts
    Copy-Item src/CurlGenerator.cs artifacts/
    # NuGet releases only need the library and must not invoke npm tooling.
    if (!$ReleaseTag) { & ./extensions/Build.ps1 }
} finally {
    Pop-Location
}
