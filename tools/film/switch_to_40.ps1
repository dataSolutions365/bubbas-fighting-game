# Waits for factory.mp4, then restarts the render queue at the 40% render size (32 samples / 0.08).
# Every scene is still upscaled to 1280x720 by encode.py. Any castle frames already made at 50% are removed first,
# so no scene mixes sizes.
$out = "C:\Users\prest\VideoGameCreations\film_render_v6"; $repo = "C:\Users\prest\VideoGameCreations\bubbas-intro-new"
$log = Join-Path $out "progress.log"
function Say($m) { for ($i = 0; $i -lt 10; $i++) { try { Add-Content $log ("{0} {1}" -f (Get-Date -Format "yyyy-MM-dd HH:mm"), $m) -ErrorAction Stop; return } catch { Start-Sleep 1 } } }
while (-not (Test-Path (Join-Path $out "factory.mp4"))) { Start-Sleep 15 }
Start-Sleep 5
$all = Get-CimInstance Win32_Process
$run = $all | Where-Object { $_.CommandLine -like "*render_flow_final.ps1*" -and $_.Name -eq "powershell.exe" }
foreach ($r in $run) {
  $all | Where-Object { $_.ParentProcessId -eq $r.ProcessId -and $_.Name -eq "blender.exe" } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force }
  Stop-Process -Id $r.ProcessId -Force
  $all | Where-Object { $_.ProcessId -eq $r.ParentProcessId -and $_.Name -eq "cmd.exe" } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force }
}
Start-Sleep 3
foreach ($sc in "shrine", "castle") { Get-ChildItem (Join-Path $out $sc) -Filter "f*.jpg" -ErrorAction SilentlyContinue | Remove-Item -Force }
Say "switching the remaining scenes to the 40% render size (32 samples / 0.08), upscaled to 1280x720 like the rest"
Invoke-CimMethod Win32_Process -MethodName Create -Arguments @{ CommandLine = "cmd.exe /c powershell.exe -NoProfile -ExecutionPolicy Bypass -File `"$repo\tools\film\render_flow_final.ps1`" -Percent 40 -Samples 32 -Thresh 0.08 >> `"$out\runner.log`" 2>&1"; CurrentDirectory = $repo } | Out-Null
# Pace check on the first 10 frames at 40%: over 28 s a frame, restart at 24 samples (same 0.08 threshold, OIDN).
# The frames already made at 32 samples are removed so the scene doesn't mix sample counts.
$first = Join-Path $out "shrine"
while (@(Get-ChildItem $first -Filter "f*.jpg" -ErrorAction SilentlyContinue | Where-Object { $_.Length -gt 0 }).Count -lt 11) { Start-Sleep 20 }
$t = @(Get-ChildItem $first -Filter "f*.jpg" | Sort-Object LastWriteTime | Select-Object -First 11 | ForEach-Object { $_.LastWriteTime })
$avg = ($t[10] - $t[0]).TotalSeconds / 10
Say ("40% pace on the first 10 shrine frames: {0:N1} s a frame" -f $avg)
if ($avg -gt 28) {
  $all = Get-CimInstance Win32_Process
  foreach ($r in ($all | Where-Object { $_.CommandLine -like "*render_flow_final.ps1*" -and $_.Name -eq "powershell.exe" })) {
    $all | Where-Object { $_.ParentProcessId -eq $r.ProcessId -and $_.Name -eq "blender.exe" } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force }
    Stop-Process -Id $r.ProcessId -Force
    $all | Where-Object { $_.ProcessId -eq $r.ParentProcessId -and $_.Name -eq "cmd.exe" } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force } }
  Start-Sleep 3; Get-ChildItem $first -Filter "f*.jpg" | Remove-Item -Force
  Say "switching to 24 samples (0.08, 40% size) for every remaining scene"
  (Get-Content "$repo\tools\film\keep_running.ps1") -replace "-Samples 32", "-Samples 24" | Set-Content "$repo\tools\film\keep_running.ps1"
  Invoke-CimMethod Win32_Process -MethodName Create -Arguments @{ CommandLine = "cmd.exe /c powershell.exe -NoProfile -ExecutionPolicy Bypass -File `"$repo\tools\film\render_flow_final.ps1`" -Percent 40 -Samples 24 -Thresh 0.08 >> `"$out\runner.log`" 2>&1"; CurrentDirectory = $repo } | Out-Null
}
