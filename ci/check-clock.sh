#!/usr/bin/env bash
# Fails when a fight script reads Unity's clock directly (run tools/online/clockify.sh to fix).
cd "$(dirname "$0")/../game/Assets/Scripts/Gorilla"
bad=$(grep -nE '(^|[^.A-Za-z_])Time\.(time\b|frameCount %|unscaledTime|unscaledDeltaTime|timeScale)|WaitForSecondsRealtime' *.cs | grep -vE '^(GorillaClock|GorillaMusic|GorillaTouch)\.cs:')
if [ -n "$bad" ]; then
  echo "These lines read Unity's clock instead of GorillaClock:"; echo "$bad"; exit 1
fi
# Online, a frame on which the fight waits for the other player must change nothing: every per-frame
# method stops at once on such a frame (the arena, the online driver and the music have their own rules).
loose=$(grep -nE -A2 'void (Update|LateUpdate)\(\)' *.cs | awk '
  /void (Update|LateUpdate)\(\)/ { if (name != "" && !ok) print name; name = $0; ok = 0 }
  /GorillaClock\.Frozen/ { ok = 1 }
  END { if (name != "" && !ok) print name }' | grep -vE '^(GorillaArena|GorillaArenaOnline|GorillaMusic|GorillaArenaFeelCheck|GorillaArenaJawShots)\.cs[:-]')
if [ -n "$loose" ]; then
  echo "These per-frame methods need \"if (GorillaClock.Frozen) return;\" as their first line:"; echo "$loose"; exit 1
fi
echo "Fight scripts all use GorillaClock."
