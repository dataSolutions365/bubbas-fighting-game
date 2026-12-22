# Started by the scheduled task "Bubba intro render" (at logon, then every 10 minutes): makes sure the final render
# (render_flow_final.ps1, 32 samples) and the finisher (finish_watch.ps1) are running, and starts whichever is not.
# Each one carries on where it stopped. Once the film is finished it removes the scheduled task.
$repo = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$out = Join-Path (Split-Path -Parent $repo) "film_render_v6"
$log = Join-Path $out "keep_running.log"
function Say($m) { try { Add-Content -Path $log -Value ("{0:yyyy-MM-dd HH:mm} {1}" -f (Get-Date), $m) } catch {} }
$fin = Join-Path $out "finish.log"
if ((Test-Path $fin) -and (Select-String -Path $fin -Pattern "ALL_FINISHED" -Quiet)) {
  schtasks /Delete /TN "Bubba intro render" /F | Out-Null; Say "film finished: scheduled task removed"; exit 0 }
$procs = Get-CimInstance Win32_Process -Filter "Name='powershell.exe'" | ForEach-Object { $_.CommandLine }
function Start-Detached($cmd) {
  $r = Invoke-CimMethod Win32_Process -MethodName Create -Arguments @{CommandLine = $cmd; CurrentDirectory = $repo}
  Say ("started (rv {0}): {1}" -f $r.ReturnValue, $cmd) }
$prog = Join-Path $out "progress.log"
$renderDone = (Test-Path $prog) -and (Select-String -Path $prog -Pattern "ALL_DONE" -Quiet)
if (-not $renderDone -and -not ($procs | Where-Object { $_ -like "*render_flow_final.ps1*" })) {
  Start-Detached ("cmd.exe /c powershell.exe -NoProfile -ExecutionPolicy Bypass -File `"$repo\tools\film\render_flow_final.ps1`" -Percent 40 -Samples 24 -Thresh 0.08 -Engine eevee >> `"$out\runner.log`" 2>&1") }
if (-not ($procs | Where-Object { $_ -like "*finish_watch.ps1*" })) {
  Start-Detached ("powershell.exe -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File `"$repo\tools\film\finish_watch.ps1`"") }
