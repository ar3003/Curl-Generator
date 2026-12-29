#requires -Version 7.0
# Run after Build.ps1. Use a separate VS automation instance and synthetic request data.
$ErrorActionPreference = 'Stop'
function Invoke-DteWhenReady($call) {
    for ($i = 0; $i -lt 100; $i++) {
        try { return (& $call) } catch {
            if ($_.Exception.Message -notmatch 'rejected|RETRYLATER|busy|0x80010001') { throw }
            Start-Sleep -Milliseconds 400
        }
    }
    throw "Visual Studio did not become ready."
}

$dir = (New-Item -ItemType Directory -Force "$PSScriptRoot/obj/vs-$([guid]::NewGuid())").FullName
[IO.Compression.ZipFile]::ExtractToDirectory("$PSScriptRoot/../../artifacts/cUrlGenerator-VisualStudio.vsix", "$dir/package")
Copy-Item "$PSScriptRoot/Program.cs" $dir
(Get-Content "$PSScriptRoot/Fixture.csproj" -Raw).Replace('TargetFrameworks','TargetFramework').Replace('net48;net10.0','net48') |
    Set-Content "$dir/Fixture.csproj"
dotnet new sln --format sln -n Fixture -o $dir
dotnet sln "$dir/Fixture.sln" add "$dir/Fixture.csproj"
dotnet build "$dir/Fixture.sln"
if ($LASTEXITCODE) { throw 'Fixture build failed.' }

$vs = Invoke-DteWhenReady { New-Object -ComObject VisualStudio.DTE.17.0 }
try {
    Invoke-DteWhenReady { $vs.SuppressUI = $true }
    Invoke-DteWhenReady { $vs.Solution.Open("$dir\Fixture.sln") }
    Start-Sleep -Seconds 8
    $debuggerService = Invoke-DteWhenReady { $vs.Debugger }
    if (!$debuggerService) { throw "Visual Studio did not initialize its debugger." }
    Invoke-DteWhenReady { $debuggerService.Go($false) }
    for ($i = 0; $i -lt 90; $i++) {
        Start-Sleep -Seconds 1
        if ((Invoke-DteWhenReady { [int]$debuggerService.CurrentMode }) -eq 2) { break }
    }
    if ([int]$debuggerService.CurrentMode -ne 2) { throw 'Breakpoint missed.' }
    # Break mode can be reported before the selected stack frame is ready.
    for ($i = 0; $i -lt 30; $i++) {
        $probe = Invoke-DteWhenReady { $debuggerService.GetExpression('request.Method.Method',$false,5000) }
        if ($probe.IsValidValue -and $probe.Value -eq '"POST"') { break }
        Start-Sleep -Milliseconds 500
    }
    if ($probe.Value -ne '"POST"') { throw 'Request is not available in the active frame.' }
    $assembly = [Reflection.Assembly]::LoadFrom("$dir/package/CurlDebugger.dll")
    $resources = [Resources.ResourceSet]::new($assembly.GetManifestResourceStream('VSPackage.resources'))
    try {
        if ($resources.GetObject('Menus.ctmenu') -isnot [byte[]]) { throw 'Menu resource missing.' }
    } finally { $resources.Dispose() }
    $method = $assembly.GetType("CurlDebugger.Request").GetMethod("Build",[Reflection.BindingFlags]'Static,NonPublic')
    $evaluate = [Func[string,string]]{
        param($expression)
        $result = Invoke-DteWhenReady { $debuggerService.GetExpression($expression,$false,5000) }
        if (!$result.IsValidValue) { Write-Verbose "Evaluation failed for $expression"; return $null }
        $result.Value
    }
    foreach ($variable in 'upload','form') {
        $mode = [Enum]::Parse($assembly.GetType("CurlDebugger.CopyMode"), 'Pretty')
        $command = $method.Invoke($null,@($variable,$mode,$evaluate))
        if ($variable -eq 'upload' -and (!$command.Contains('note=@literal') -or !$command.Contains('REPLACE_WITH_FILE_PATH'))) { throw 'Multipart mismatch' }
        if ($variable -eq 'form' -and !$command.Contains('q=hello+world')) { throw 'Form mismatch' }
        Write-Host "Passed $variable"
    }
    foreach ($mode in [Enum]::GetValues($assembly.GetType("CurlDebugger.CopyMode"))) {
        $command = $method.Invoke($null,@('request',$mode,$evaluate))
        if ("$mode" -eq 'Cmd') { $command = $command.Replace('^&','&') }
        if (!$command.Contains('https://example.org/items?x=1&y=2') -or
            ($command.Contains('Bearer demo') -ne ("$mode" -ne 'Redact')) -or
            ($command.Contains('--data-raw') -ne ("$mode" -ne 'Headers')) -or
            ($command.Contains([char]10) -ne ("$mode" -ne 'Compact'))) {
            throw "Unexpected output for $mode"
        }
        Write-Host "Passed $mode"
    }
} finally {
    try {
        if ($debuggerService -and $vs.Solution.IsOpen) {
            if ([int]$debuggerService.CurrentMode -ne 1) { $debuggerService.Stop($false) }
        }
    } finally { Invoke-DteWhenReady { $vs.Quit() } }
}
