#!/usr/bin/env bash
# Fails when a fight script reads Unity's clock directly (run tools/online/clockify.sh to fix).
cd "$(dirname "$0")/../game/Assets/Scripts/Gorilla"
bad=$(grep -nE '(^|[^.A-Za-z_])Time\.(time\b|frameCount %|unscaledTime|unscaledDeltaTime|timeScale)|WaitForSecondsRealtime' *.cs | grep -vE '^(GorillaClock|GorillaMusic|GorillaTouch)\.cs:')
if [ -n "$bad" ]; then
  echo "These lines read Unity's clock instead of GorillaClock:"; echo "$bad"; exit 1
fi
echo "Fight scripts all use GorillaClock."
