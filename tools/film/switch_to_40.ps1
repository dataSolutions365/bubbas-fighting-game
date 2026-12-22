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
Get-ChildItem (Join-Path $out "castle") -Filter "f*.jpg" -ErrorAction SilentlyContinue | Remove-Item -Force
Say "switching the remaining scenes to the 40% render size (32 samples / 0.08), upscaled to 1280x720 like the rest"
Invoke-CimMethod Win32_Process -MethodName Create -Arguments @{ CommandLine = "cmd.exe /c powershell.exe -NoProfile -ExecutionPolicy Bypass -File `"$repo\tools\film\render_flow_final.ps1`" -Percent 40 -Samples 32 -Thresh 0.08 >> `"$out\runner.log`" 2>&1"; CurrentDirectory = $repo } | Out-Null
