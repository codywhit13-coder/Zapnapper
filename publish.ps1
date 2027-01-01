# Sends the latest saved version to the PUBLIC GitHub copy.
# HANDOFF.md (private notes), the server's code and the real email address are left out.
# Never push "main" itself: its history contains both.
# -Branch storm-look sends that working branch, cleaned the same way, to a public branch of the same name.
param([string]$Message = 'Update', [string]$Branch = 'main')
$ErrorActionPreference = 'Stop'
$private = @('HANDOFF.md', 'Server')
$name = 'codywhit13-coder'
$email = '266902069+codywhit13-coder@users.noreply.github.com'
Set-Location $PSScriptRoot
if (git status --porcelain) { 'Save your changes in Git first.'; exit 1 }

# Build the public file list in a separate index, so the working files are not touched.
git rev-parse --verify --quiet "refs/heads/$Branch" | Out-Null
if ($LASTEXITCODE -ne 0) { "STOPPED: there is no branch called $Branch."; exit 1 }
$env:GIT_INDEX_FILE = Join-Path (git rev-parse --absolute-git-dir) 'public-index'
try {
    git read-tree $Branch
    foreach ($file in $private) { git rm -r --cached --quiet --ignore-unmatch -- $file }
    $tree = git write-tree
} finally {
    Remove-Item $env:GIT_INDEX_FILE -ErrorAction SilentlyContinue
    Remove-Item Env:GIT_INDEX_FILE
}
if (-not $tree) { 'STOPPED: the list of files could not be made.'; exit 1 }

foreach ($file in $private) { if (git ls-tree -r --name-only $tree -- $file) { "STOPPED: $file would have been published."; exit 1 } }
# newtypography.co.uk is the designer of the font Anton, whose licence must be passed on word for word.
$leaks = git grep -nIP '[A-Za-z0-9._-]+@(?!users\.noreply|anthropic\.com|newtypography\.co\.uk\b)[A-Za-z0-9.-]+\.[a-z]{2,}|BEGIN [A-Z ]*PRIVATE KEY|C:[\\/]+Users' $tree -- . ':!publish.ps1'
if ($LASTEXITCODE -gt 1) { 'STOPPED: the check for private details did not work.'; exit 1 }
if ($leaks) { 'STOPPED: private details found:'; $leaks; exit 1 }

$env:GIT_AUTHOR_NAME = $env:GIT_COMMITTER_NAME = $name
$env:GIT_AUTHOR_EMAIL = $env:GIT_COMMITTER_EMAIL = $email
$public = if ($Branch -eq 'main') { 'public' } else { "public-$Branch" }
$parent = git for-each-ref --format='%(objectname)' "refs/heads/$public"
if (-not $parent) { $parent = git for-each-ref --format='%(objectname)' refs/heads/public }
if ($parent -and (git rev-parse "$parent^{tree}") -eq $tree) { 'No changes to add.'; git update-ref "refs/heads/$public" $parent }
else {
    $text = "$Message`n`nCo-Authored-By: Claude Opus 5.6 <noreply@anthropic.com>"
    if ($parent) { $commit = git commit-tree $tree -p $parent -m $text } else { $commit = git commit-tree $tree -m $text }
    git update-ref "refs/heads/$public" $commit
}
if (git remote) { git push origin "${public}:$Branch" } else { 'Prepared locally; no online copy is connected yet.' }
