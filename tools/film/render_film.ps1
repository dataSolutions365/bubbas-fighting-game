# The final film render, in Cycles. Safe to stop and restart at any time: frames already on disk are skipped
# (Blender's overwrite is off and placeholders are on), so running this again carries on where it left off.
#
#   powershell -ExecutionPolicy Bypass -File tools\film\render_film.ps1
#
# Runs Blender at below-normal priority so the laptop stays usable. Frames go to ..\film_render\<shot>\ (outside
# the repo); each finished shot is also encoded to ..\film_render\<shot>.mp4 for a quick look.
param([int]$Percent = 50, [string]$Out = "")
$ErrorActionPreference = "Stop"
$repo = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
if (-not $Out) { $Out = Join-Path (Split-Path -Parent $repo) "film_render" }
$blender = "C:\Program Files\Blender Foundation\Blender 5.3\blender.exe"
$py = "C:\Program Files\Blender Foundation\Blender 5.3\5.3\python\bin\python.exe"
# (01 and 06 come last: they are being rendered again, with the forged-steel hammer and the new volcano ground)
$shots = @(
  @("02_lineup", "film02_lineup", 120), @("03_factory", "film03_factory", 240),
  @("04_fire_ice", "fire_ice", 180), @("05_castle", "film05_castle", 210),
  @("07_temple", "film07_temple", 120), @("08_brawl", "film08_brawl", 360), @("09_megaton", "film09_megaton", 270),
  @("10_finish", "film10_finish", 210), @("11_title", "film11_title", 150),
  @("01_alley", "film01_alley", 180), @("06_bosses", "film06_bosses", 210))
Set-Location $repo
foreach ($s in $shots) {
  $dir = Join-Path $Out $s[0]; New-Item -ItemType Directory -Force $dir | Out-Null
  $have = @(Get-ChildItem $dir -Filter "f*.png" -ErrorAction SilentlyContinue | Where-Object { $_.Length -gt 0 }).Count
  # Blender occasionally crashes mid-shot (seen once in Embree); rendering again resumes at the missing frames
  for ($try = 1; $have -lt $s[2] -and $try -le 6; $try++) {
    # clear empty placeholders left by an interrupted run, so those frames are rendered again
    Get-ChildItem $dir -Filter "f*.png" | Where-Object { $_.Length -eq 0 } | Remove-Item -Force
    Write-Host ("{0:HH:mm} {1}: {2}/{3} frames on disk, rendering (try {4})" -f (Get-Date), $s[0], $have, $s[2], $try)
    $args_ = @("-b", "-P", "tools/film/shots.py", "--", $s[1], $dir, "cycles", "frames", "film", "$Percent")
    $p = Start-Process -FilePath $blender -ArgumentList $args_ -NoNewWindow -PassThru -RedirectStandardOutput (Join-Path $Out ($s[0] + ".log")) -RedirectStandardError (Join-Path $Out ($s[0] + ".err"))
    Start-Sleep -Seconds 2
    try { $p.PriorityClass = "BelowNormal" } catch {}
    $p.WaitForExit()
    $have = @(Get-ChildItem $dir -Filter "f*.png" | Where-Object { $_.Length -gt 0 }).Count
  }
  $mp4 = Join-Path $Out ($s[0] + ".mp4")
  if ($have -ge $s[2] -and -not (Test-Path $mp4)) {
    & $blender -b -P tools/intro/encode.py -- $dir $mp4 5000 1280 192 | Out-Null
    & $py tools/intro/faststart.py $mp4 | Out-Null
    Write-Host ("{0:HH:mm} {1}: done" -f (Get-Date), $s[0])
  }
}
Write-Host "All shots rendered."
