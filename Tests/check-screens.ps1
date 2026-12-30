# Plays set moments of the game in several screen shapes and saves pictures of each.
# Small game windows open and close by themselves. Needs Unity; takes about half a minute.
# Pictures and a report for each shape go to Tests\build\screens.
# -Only iphone-17 checks a single shape, for a quick look.
param([switch]$SkipBuild, [string]$Only)
$root = Split-Path $PSScriptRoot
$out = Join-Path $PSScriptRoot 'build\screens'
$game = Join-Path $root 'Game\Builds\Windows\Game.exe'
# Windows blocks the unsigned files that Unity's Burst compiler makes, so PC builds do without it. iPhone builds use it.
$env:UNITY_BURST_DISABLE_COMPILATION = '1'
if (-not $SkipBuild) {
    $version = ((Get-Content (Join-Path $root 'Game\ProjectSettings\ProjectVersion.txt'))[0] -split ' ')[1]
    $unity = "C:\Program Files\Unity\Hub\Editor\$version\Editor\Unity.exe"
    $log = Join-Path $PSScriptRoot 'build\unity-build.log'
    New-Item -ItemType Directory -Force (Split-Path $log) | Out-Null
    $build = Start-Process $unity -PassThru -Wait -ArgumentList '-batchmode','-quit','-projectPath',"`"$root\Game`"",'-executeMethod','BuildTools.BuildWindows','-logFile',"`"$log`""
    if ($build.ExitCode -ne 0) { Select-String -Path $log -Pattern 'error CS|Exception|Build failed' | Select-Object -First 20 -ExpandProperty Line; 'BUILD FAILED'; exit 1 }
}

# Name, width, height, space taken at the top (notch or status bar) and bottom (home bar), in points.
$shapes = @(
    @('iphone-se',       375, 667, 20, 0),
    @('iphone-13-mini',  375, 812, 50, 34),
    @('iphone-17',       402, 874, 62, 34),
    @('iphone-pro-max',  440, 956, 62, 34),
    @('ipad-2-by-3',     480, 720, 20, 0),
    @('ipad-square',     800, 800, 20, 0),
    @('ipad-wide',      1100, 800, 20, 0)
)
if ($Only) { $shapes = @($shapes | Where-Object { $_[0] -eq $Only }) }
if ($shapes.Count -eq 1 -or $Only) { $shapes = @(,@($shapes | ForEach-Object { $_ })) }
$failed = $false
for ($first = 0; $first -lt $shapes.Count; $first += 4) {
    $batch = $shapes[$first..([Math]::Min($first + 3, $shapes.Count - 1))]
    $running = foreach ($s in $batch) {
        $folder = Join-Path $out $s[0]
        New-Item -ItemType Directory -Force $folder | Out-Null
        Remove-Item (Join-Path $folder 'report.txt') -ErrorAction SilentlyContinue
        Start-Process $game -PassThru -ArgumentList '-popupwindow','-screen-fullscreen','0','-screen-width',$s[1],'-screen-height',$s[2],
            '-check',"`"$folder`"",'-notch-top',$s[3],'-notch-bottom',$s[4],'-logFile',"`"$folder\game.log`""
    }
    foreach ($p in $running) { if (-not $p.WaitForExit(120000)) { $p.Kill(); 'TOOK TOO LONG, CLOSED IT' } }
}
foreach ($s in $shapes) {
    $report = Join-Path $out "$($s[0])\report.txt"
    "== $($s[0])"
    if (Test-Path $report) {
        $text = Get-Content $report; $text
        if ($text -match 'PROBLEM') { $failed = $true }
        if ($text[0] -notmatch "screen $($s[1])x$($s[2])" -and "$text" -notmatch "screen $($s[1])x$($s[2]);") { 'PROBLEM: the window had the wrong size'; $failed = $true }
    } else { 'PROBLEM: no report'; $failed = $true }
    Select-String -Path (Join-Path $out "$($s[0])\game.log") -Pattern 'Exception|Shader error|NullReference' | Select-Object -First 5 -ExpandProperty Line
}
if ($failed) { 'SOME SHAPES HAVE PROBLEMS'; exit 1 }
'ALL SHAPES OK'
