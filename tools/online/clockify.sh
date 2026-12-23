#!/usr/bin/env bash
# Points the fight scripts at the fight's own clock (GorillaClock) instead of Unity's.
# Online fights need both devices to count time identically; see GorillaClock.cs.
# Safe to run again and again: run it after merging any branch that added fight code.
set -euo pipefail
cd "$(dirname "$0")/../../game/Assets/Scripts/Gorilla"
for f in *.cs; do
  [ "$f" = GorillaClock.cs ] && continue
  # Music fades and the touch buttons' own timers belong to this device alone: they keep real time.
  if [ "$f" != GorillaMusic.cs ] && [ "$f" != GorillaTouch.cs ]; then
    sed -i -E \
      -e 's/(^|[^.A-Za-z_])Time\.(unscaledTime|unscaledDeltaTime|timeScale)\b/\1GorillaClock.\2/g' \
      -e 's/new WaitForSecondsRealtime\(/GorillaClock.WaitReal(/g' \
      "$f"
  fi
  sed -i -E \
    -e 's/(^|[^.A-Za-z_])Time\.time\b/\1GorillaClock.time/g' \
    -e 's/(^|[^.A-Za-z_])Time\.frameCount %/\1GorillaClock.frame %/g' \
    "$f"
done
