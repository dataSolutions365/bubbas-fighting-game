# The final render of the flowing intro (tools/film/flow.py), in Cycles, scene by scene. Safe to stop and restart
# at any time: frames already on disk are skipped, so running it again carries on where it left off.
#
#   powershell -ExecutionPolicy Bypass -File tools\film\render_flow_final.ps1
#
# Before each scene the flow check and the hits check run on it; the scene is only rendered if both are clean
# (zero flow flags, every hit within 5 cm). Blender runs at below-normal priority and is restarted if it crashes.
# Frames go to ..\film_render_v6\<scene>\ (outside the repo); each finished scene is encoded to
# ..\film_render_v6\<scene>.mp4 (960x540 frames, upscaled to 1280x720). Progress lines go to ..\film_render_v6\progress.log.
param([int]$Percent = 50, [string]$Out = "", [string]$Only = "", [int]$Samples = 64, [double]$Thresh = 0.05, [string]$Engine = "cycles")
$env:FILM_SAMPLES = "$Samples"; $env:FILM_THRESH = "$Thresh"
$ErrorActionPreference = "Stop"
# Keep the laptop from sleeping while this runs (for this process only; no power settings are changed).
# Start it detached so it outlives the window or session that launched it:
#   Invoke-CimMethod Win32_Process -MethodName Create -Arguments @{CommandLine='powershell -ExecutionPolicy Bypass -File <repo>\tools\film\render_flow_final.ps1'}
Add-Type -Namespace W -Name Power -MemberDefinition '[DllImport("kernel32.dll")] public static extern uint SetThreadExecutionState(uint f);'
[W.Power]::SetThreadExecutionState([uint32]2147483715) | Out-Null   # continuous + system + display required + away mode: on Modern Standby laptops the screen going off would otherwise suspend Blender
$repo = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
if (-not $Out) { $Out = Join-Path (Split-Path -Parent $repo) "film_render_v6" }
New-Item -ItemType Directory -Force $Out | Out-Null
$log = Join-Path $Out "progress.log"
function Say($m) { $l = "{0:yyyy-MM-dd HH:mm} {1}" -f (Get-Date), $m; Write-Host $l
  for ($k = 0; $k -lt 10; $k++) { try { Add-Content -Path $log -Value $l -ErrorAction Stop; break } catch { Start-Sleep -Milliseconds 500 } } }
$blender = "C:\Program Files\Blender Foundation\Blender 5.3\blender.exe"
$py = "C:\Program Files\Blender Foundation\Blender 5.3\5.3\python\bin\python.exe"
# frame counts after hit-pauses and freeze-frames (shrine and temple were reworked and shortened on Dec 21, temple again on Dec 22;
# "finale" is the occasion finale, "finale_regular" the everyday one, which shares the occasion one's first 72 frames)
$scenes = @(@("alley", 213), @("factory", 253), @("shrine", 206), @("temple", 272), @("finale", 393), @("finale_regular", 190),
            @("castle", 236), @("volcano", 335), @("pit", 382))   # the scenes with the most new content go first
$env:FILM_HITS = "fix"
Set-Location $repo
function Run-Low($argList, $stdout, $stderr) {
  $p = Start-Process -FilePath $blender -ArgumentList $argList -NoNewWindow -PassThru -RedirectStandardOutput $stdout -RedirectStandardError $stderr
  Start-Sleep -Seconds 2
  try { $p.PriorityClass = "BelowNormal" } catch {}
  $p.WaitForExit()
}
if ($Only) { $pick = $Only.Split(","); $scenes = @($scenes | Where-Object { $pick -contains $_[0] }) }
foreach ($s in $scenes) {
  $name = $s[0]; $want = $s[1]
  $dir = Join-Path $Out $name; New-Item -ItemType Directory -Force $dir | Out-Null
  $mp4 = Join-Path $Out ($name + ".mp4")
  if (Test-Path $mp4) { Write-Host "$name already done"; continue }
  if ($name -eq "finale_regular") {   # the collision is the same in both finales: reuse the occasion one's frames
    $src = Join-Path $Out "finale"
    for ($i = 1; $i -le 72; $i++) { $f = "f{0:D4}.jpg" -f $i; $a = Join-Path $src $f; $b = Join-Path $dir $f
      if ((Test-Path $a) -and -not (Test-Path $b) -and (Get-Item $a).Length -gt 0) { Copy-Item $a $b } }
  }
  if (-not $name.StartsWith("finale")) {
    $chk = Join-Path $Out ($name + "_check.log")
    Run-Low @("-b", "-P", "tools/film/flowcheck_run.py", "--", $name, (Join-Path $Out ($name + "_flags.json"))) $chk ($chk + ".err")
    $txt = Get-Content $chk -Raw
    if ($txt -notmatch ("FLOWCHECK " + $name + " 0 ") -or $txt -notmatch ("HITCHECK " + $name + " \d+ hits, 0 off")) {
      Say "$name STOPPED: the flow or hits check is not clean (see $chk)"; exit 1
    }
    Say "$name checks clean: 0 flow flags, every hit within 5 cm"
  }
  $env:FILM_HITS_OUT = Join-Path $Out ($name + "_hits.json")
  $have = @(Get-ChildItem $dir -Filter "f*.jpg" -ErrorAction SilentlyContinue | Where-Object { $_.Length -gt 0 }).Count
  for ($try = 1; $have -lt $want -and $try -le 8; $try++) {
    Get-ChildItem $dir -Filter "f*.jpg" | Where-Object { $_.Length -eq 0 } | Remove-Item -Force
    Say ("{0}: {1}/{2} frames on disk, rendering (try {3})" -f $name, $have, $want, $try)
    Run-Low @("-b", "-P", "tools/film/flow.py", "--", $name, $dir, $Engine, "film", "$Percent") (Join-Path $Out ($name + ".log")) (Join-Path $Out ($name + ".err"))
    $have = @(Get-ChildItem $dir -Filter "f*.jpg" | Where-Object { $_.Length -gt 0 }).Count
  }
  if ($have -lt $want) { Say "$name STOPPED: only $have/$want frames after 8 tries"; exit 1 }
  & $blender -b -P tools/intro/encode.py -- $dir $mp4 6000 1280 192 | Out-Null
  & $py tools/intro/faststart.py $mp4 | Out-Null
  Say "SCENE_DONE $name $have frames"
}
Say "ALL_DONE"
