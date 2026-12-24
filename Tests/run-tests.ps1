# Builds and runs the rules tests with the C# compiler that ships with Windows.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$out = Join-Path $PSScriptRoot 'build'
New-Item -ItemType Directory -Force $out | Out-Null

$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$exe = Join-Path $out 'RulesTests.exe'
$rules = Get-ChildItem (Join-Path $root 'Game\Assets\Rules\*.cs') | ForEach-Object { $_.FullName }

# The server runs these same files, so they must not use Unity, decimals or the clock.
$banned = Select-String -Path $rules -Pattern 'UnityEngine|UnityEditor|\bfloat\b|\bdouble\b|\bdecimal\b|DateTime|System\.Random'
if ($banned) { 'RULES CODE USES SOMETHING THE SERVER CANNOT REPEAT:'; $banned | ForEach-Object { "$_" }; exit 1 }
& $csc /nologo /optimize+ /warnaserror+ "/out:$exe" $rules (Join-Path $PSScriptRoot 'RulesTests.cs')
if ($LASTEXITCODE -ne 0) { exit 1 }

$settings = Join-Path $root 'Game\Assets\Resources\Settings.txt'

# The slow tests are split into parts that run side by side on spare processor cores.
$parts = [Math]::Max(1, [Math]::Min(6, [Environment]::ProcessorCount - 2))
$running = for ($i = 0; $i -lt $parts; $i++) {
    $info = New-Object System.Diagnostics.ProcessStartInfo $exe, "`"$settings`" $i $parts"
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
        elseif ($line) { $line }
    }
}
''
"Cross-check code: {0:x16}" -f $check
if ($failed) { "$failed of $parts PARTS FAILED"; exit 1 }
"ALL TESTS PASSED ($parts parts)"
