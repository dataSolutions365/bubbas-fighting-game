# Finishes the intro film with no one at the keyboard. Runs beside render_flow_final.ps1 and checks every 2 minutes:
#  - each scene video the render finishes is copied to media/intro/film/final/ and pushed;
#  - once all 8 scenes are done it assembles the film with the music and hit sounds (tools/film/finish_film.py),
#    writes ..\Champions_Intro_FINAL.mp4 and a copy on the Desktop, and pushes media/intro/film/final/champions_intro_final.mp4.
# It never deploys. Start it detached so it outlives the session that started it:
#   Invoke-CimMethod Win32_Process -MethodName Create -Arguments @{CommandLine='powershell -ExecutionPolicy Bypass -File <repo>\tools\film\finish_watch.ps1'}
param([string]$Render = "", [string]$Branch = "claude/project-thread-sup1hk")
$repo = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
if (-not $Render) { $Render = Join-Path (Split-Path -Parent $repo) "film_render_v6" }
$log = Join-Path $Render "finish.log"
function Say($m) { $l = "{0:yyyy-MM-dd HH:mm} {1}" -f (Get-Date), $m
  for ($k = 0; $k -lt 10; $k++) { try { Add-Content -Path $log -Value $l -ErrorAction Stop; break } catch { Start-Sleep -Milliseconds 500 } } }
Add-Type -Namespace W -Name Power2 -MemberDefinition '[DllImport("kernel32.dll")] public static extern uint SetThreadExecutionState(uint f);'
[W.Power2]::SetThreadExecutionState([uint32]2147483715) | Out-Null   # keep the screen on so a Modern Standby laptop doesn't suspend
$py = "C:\Program Files\Blender Foundation\Blender 5.3\5.3\python\bin\python.exe"
$scenes = @("alley", "factory", "shrine", "castle", "temple", "volcano", "pit", "finale", "finale_regular")
$final = Join-Path $repo "media\intro\film\final"
New-Item -ItemType Directory -Force $final | Out-Null
Set-Location $repo

function Push-Paths($paths, $msg) {
  & git add -- $paths 2>&1 | Out-Null
  & git diff --cached --quiet -- $paths
  if ($LASTEXITCODE -ne 0) {
    & git commit -q -m $msg -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>" -- $paths 2>&1 | Out-Null
  }
  for ($i = 1; $i -le 5; $i++) {
    & git push -q origin "HEAD:$Branch" 2>&1 | Out-Null
    if ($LASTEXITCODE -eq 0) { Say "pushed: $msg"; return $true }
    Say "push failed (try $i), retrying"; Start-Sleep -Seconds (30 * $i)
  }
  Say "PUSH FAILED after 5 tries: $msg (committed locally; run git push origin HEAD:$Branch)"; return $false
}

Say "watching $Render"
while ($true) {
  $done = 0
  foreach ($s in $scenes) {
    $src = Join-Path $Render "$s.mp4"; $dst = Join-Path $final "$s.mp4"
    if (-not (Test-Path $src)) { continue }
    $done++
    if ((Test-Path $dst) -and ((Get-Item $dst).Length -eq (Get-Item $src).Length)) { continue }
    Start-Sleep -Seconds 20   # let the encode finish writing
    Copy-Item $src $dst -Force
    Say "scene $s copied"
    Push-Paths @("media/intro/film/final/$s.mp4") "Final intro render: $s scene" | Out-Null
  }
  if ($done -eq $scenes.Count) { break }
  Start-Sleep -Seconds 120
}

Say "all scenes rendered, assembling the films"
$bday = Join-Path $final "champions_intro_occasion.mp4"; $reg = Join-Path $final "champions_intro_final.mp4"
& $py (Join-Path $repo "tools\film\finish_film.py") $Render $bday $Render --occasion 2>&1 | ForEach-Object { Say "$_" }
& $py (Join-Path $repo "tools\film\finish_film.py") $Render $reg $Render --regular 2>&1 | ForEach-Object { Say "$_" }
if (-not (Test-Path $bday)) { Say "ASSEMBLY FAILED (see above)"; exit 1 }
$top = Join-Path (Split-Path -Parent $repo) "Champions_Intro_OCCASION.mp4"
Copy-Item $bday $top -Force
if (Test-Path $reg) { Copy-Item $reg (Join-Path (Split-Path -Parent $repo) "Champions_Intro_FINAL.mp4") -Force }
try { Copy-Item $bday (Join-Path ([Environment]::GetFolderPath("Desktop")) "Champions_Intro_OCCASION.mp4") -Force; Say "copied to the Desktop" } catch { Say "Desktop copy failed: $_" }
Push-Paths @("media/intro/film/final/champions_intro_occasion.mp4", "media/intro/film/final/champions_intro_final.mp4") "Final intro film: occasion and regular versions, with music and hit sounds" | Out-Null
Say "ALL_FINISHED $top"
