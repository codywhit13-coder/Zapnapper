# Runs the already-built tests on modern .NET (what the server will use).
# The cross-check code must equal the one printed by run-tests.ps1.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$exe = Join-Path $PSScriptRoot 'build\RulesTests.exe'
$config = Join-Path $PSScriptRoot 'build\modern.runtimeconfig.json'
'{"runtimeOptions":{"tfm":"net10.0","framework":{"name":"Microsoft.NETCore.App","version":"10.0.0"}}}' |
    Out-File $config -Encoding ascii
$settings = Join-Path $root 'Game\Assets\Resources\Settings.txt'

$parts = [Math]::Max(1, [Math]::Min(6, [Environment]::ProcessorCount - 2))
$running = for ($i = 0; $i -lt $parts; $i++) {
    $info = New-Object System.Diagnostics.ProcessStartInfo 'dotnet', "exec --runtimeconfig `"$config`" `"$exe`" `"$settings`" $i $parts"
    $info.UseShellExecute = $false
    $info.RedirectStandardOutput = $true
    $p = [System.Diagnostics.Process]::Start($info)
    [pscustomobject]@{ Process = $p; Output = $p.StandardOutput.ReadToEndAsync() }
}
$failed = 0
[uint64]$check = 0
foreach ($r in $running) {
    $r.Process.WaitForExit()
    if ($r.Process.ExitCode -ne 0) { $failed++ }
    foreach ($line in ($r.Output.Result -split "`r?`n")) {
        if ($line -match '^cross-check (\w+)$') { $check = $check -bxor [Convert]::ToUInt64($Matches[1], 16) }
        elseif ($line -match 'FAIL') { $line }
    }
}
"Modern .NET cross-check code: {0:x16}" -f $check
if ($failed) { "$failed of $parts PARTS FAILED"; exit 1 }
"ALL TESTS PASSED ON MODERN .NET ($parts parts)"
