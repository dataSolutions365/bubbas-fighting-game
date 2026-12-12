# Copies the live game (the gh-pages branch) to the Firebase backup site:
#   https://bubba-street-fight-b7f9f.web.app
#
# Run from anywhere inside this repo, on a PC signed in to the Firebase CLI
# (npx firebase-tools login, once):
#   powershell -ExecutionPolicy Bypass -File hosting\deploy-backup.ps1
#
# The GitHub workflow .github/workflows/firebase-backup.yml does the same thing
# by itself after every publish to gh-pages, once its secret is set up. This
# script is the manual way, for the first copy or if GitHub is down.
$ErrorActionPreference = "Stop"
$repo = (git rev-parse --show-toplevel).Trim()
$here = Join-Path $repo "hosting"
$site = Join-Path ([IO.Path]::GetTempPath()) ("bubba-backup-" + [Guid]::NewGuid().ToString("N").Substring(0, 8))

git -C $repo fetch origin gh-pages
if ($LASTEXITCODE -ne 0) { throw "Could not fetch gh-pages from GitHub." }
git -C $repo worktree add --detach $site FETCH_HEAD
if ($LASTEXITCODE -ne 0) { throw "Could not check out gh-pages." }
try {
    Copy-Item (Join-Path $here "firebase.json") $site
    Copy-Item (Join-Path $here ".firebaserc") $site
    Push-Location $site
    try {
        npx --yes firebase-tools@latest deploy --only hosting --project bubba-street-fight-b7f9f --non-interactive --message ("gh-pages " + (git rev-parse --short HEAD))
        if ($LASTEXITCODE -ne 0) { throw "Firebase deploy failed." }
    } finally { Pop-Location }
    Write-Host "Backup is live: https://bubba-street-fight-b7f9f.web.app"
} finally {
    git -C $repo worktree remove --force $site
}
