#!/usr/bin/env bash
# Builds a Graphify map (who calls what) of the game's code, without checking out the art.
#   bash tools/map/graph.sh [branch]      default: HEAD
# Output: graphify-out/ in a temp folder (path printed at the end): graph.html to open in a
# browser, GRAPH_REPORT.md, graph.json for `graphify explain "GorillaTouch"` / `graphify path "A" "B"`.
# Needs graphify (PyPI package "graphifyy", Python 3.10-3.14). Code only, so it uses no AI.
set -euo pipefail
rev="${1:-HEAD}"
cd "$(git rev-parse --show-toplevel)"
command -v graphify >/dev/null || { echo "Install first: pip install graphifyy  (or: uv tool install graphifyy)"; exit 1; }
out="${GRAPH_DIR:-${TMPDIR:-/tmp}/bubba-graph}"
rm -rf "$out" && mkdir -p "$out"
git archive "$rev" game/Assets/Scripts game/Assets/Editor game/Web/bubba-firebase.js game/Web/intro/bubba-intro.js \
  firebase/functions/src ci tools docs/CODEMAP.md CLAUDE.md README.md | tar -x -C "$out"
find "$out" -name '*.meta' -delete
graphify update "$out"
echo "Map: $out/graphify-out (open graph.html; run graphify explain/path from inside $out)"
