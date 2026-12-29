# Saves the Apple details that the online iPhone build needs in GitHub's encrypted secrets.
# Needs the AuthKey_XXXXXXXXXX.p8 file from App Store Connect, normally in Downloads.
# The key goes straight from that file to GitHub. It is never shown or copied into this project.
# The two IDs are not secret. Give them as -Team and -Issuer, or type them when asked.
param([string]$Team, [string]$Issuer, [string]$Folder = (Join-Path $HOME 'Downloads'), [string]$Repo = 'codywhit13-coder/Zapnapper')
$ErrorActionPreference = 'Stop'

$file = Get-ChildItem -LiteralPath $Folder -Filter 'AuthKey_*.p8' | Sort-Object LastWriteTime -Descending | Select-Object -First 1
if (-not $file) { "No AuthKey_....p8 file found in $Folder. Download it from App Store Connect first."; exit 1 }
if ($file.Name -notmatch '^AuthKey_([A-Z0-9]{10})( ?\(\d+\))?\.p8$') { "Unexpected file name: $($file.Name)"; exit 1 }
$keyId = $Matches[1]
if ((Get-Content -LiteralPath $file.FullName -TotalCount 1) -notmatch 'BEGIN PRIVATE') { "$($file.Name) does not look like an Apple key."; exit 1 }
"Found $($file.Name)"

$isTeam = '^[A-Z0-9]{10}$'
$isIssuer = '^[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}$'
$Team = $Team.Trim().ToUpper()
$Issuer = $Issuer.Trim().ToLower()
while ($Team -cnotmatch $isTeam) { $Team = (Read-Host 'Team ID (10 letters and numbers)').Trim().ToUpper() }
while ($Issuer -cnotmatch $isIssuer) { $Issuer = (Read-Host 'Issuer ID (long, with dashes)').Trim().ToLower() }
if ((Read-Host "Send this key to GitHub's encrypted storage for ${Repo}? Press Enter for yes, or type n for no").Trim()) { 'Nothing was sent.'; exit 1 }

function Save-Secret([string]$Name, [string]$Value) {
    gh secret set $Name -R $Repo --body $Value
    if ($LASTEXITCODE -ne 0) { "STOPPED: could not save $Name."; exit 1 }
}
Save-Secret APPLE_TEAM_ID $Team
Save-Secret APPLE_KEY_ID $keyId
Save-Secret APPLE_ISSUER_ID $Issuer
cmd /c "gh secret set APPLE_KEY_P8 -R $Repo < `"$($file.FullName)`""
if ($LASTEXITCODE -ne 0) { 'STOPPED: could not save the key.'; exit 1 }
''
'All four Apple details are saved. You can go back to Claude now.'
