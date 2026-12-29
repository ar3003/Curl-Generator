# Run after building Release. Only synthetic requests to the loopback listener are executed.
#requires -Version 7.3
$ErrorActionPreference = 'Stop'
Add-Type -Path (Resolve-Path "$PSScriptRoot/../src/bin/Release/netstandard2.1/cUrlGenerator.dll")
$listener = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, 0)
$listener.Start()
try {
    $request = [Net.Http.HttpRequestMessage]::new([Net.Http.HttpMethod]::Post,
        "http://127.0.0.1:$($listener.LocalEndpoint.Port)/test?a=1&b=2")
    $body = '{"name":"O''Brien & $HOME (ok) | ^ <>","path":"C:\\tmp\\"}'
    $request.Content = [Net.Http.StringContent]::new($body)
    $dir = New-Item -ItemType Directory -Path "$PSScriptRoot/../artifacts/shell-$([guid]::NewGuid())"
    foreach ($shell in 'Cmd','PowerShell','Bash') {
        $command = [cUrlGenerator.CurlGenerator]::ToCurl($request, [cUrlGenerator.CurlShell]$shell, $true, $true, $false, $null)
        $command = $command.Replace(' --globoff',' -q --silent --noproxy 127.0.0.1 --max-time 8 --globoff')
        $start = [Diagnostics.ProcessStartInfo]::new()
        $start.WorkingDirectory = $dir.FullName
        $start.UseShellExecute = $false
        $start.CreateNoWindow = $true
        switch ($shell) {
            Cmd { $start.FileName = 'cmd.exe'; $start.Arguments = '/d /v:off /c test.cmd'; $file = 'test.cmd' }
            PowerShell { $start.FileName = 'pwsh.exe'; $start.Arguments = '-NoProfile -File test.ps1'; $file = 'test.ps1' }
            Bash { $start.FileName = "$env:ProgramFiles/Git/bin/bash.exe"; $start.Arguments = 'test.sh'; $file = 'test.sh' }
        }
        [IO.File]::WriteAllText("$dir/$file", $command)
        $process = [Diagnostics.Process]::Start($start)
        $client = $listener.AcceptTcpClientAsync().WaitAsync([TimeSpan]::FromSeconds(10)).GetAwaiter().GetResult()
        try {
            $stream = $client.GetStream()
            $stream.ReadTimeout = 5000
            $reader = [IO.StreamReader]::new($stream)
            $line = $reader.ReadLine()
            $length = 0
            while ($header = $reader.ReadLine()) {
                if ($header -match '^Content-Length: (\d+)') { $length = [int]$Matches[1] }
            }
            $buffer = [char[]]::new($length)
            $null = $reader.ReadBlock($buffer,0,$length)
            $stream.Write([Text.Encoding]::ASCII.GetBytes("HTTP/1.1 204 OK`r`n`r`n"))
            if ($line -cne 'POST /test?a=1&b=2 HTTP/1.1' -or ($buffer -join '') -cne $body) {
                throw "$shell mismatch $line $($buffer -join '')"
            }
            Write-Host "Passed $shell"
        } finally { $client.Dispose() }
    }
} finally { $listener.Stop() }
