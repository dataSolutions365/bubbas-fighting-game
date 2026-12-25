# Notes for Claude

Before searching or reading code, open [docs/CODEMAP.md](docs/CODEMAP.md). It says which
files hold each fighter, screen and system, so you can open only those. The full file index
is [docs/codemap/files.md](docs/codemap/files.md); after adding, moving or splitting scripts,
run `python3 tools/map/codemap.py` and commit the result.

- For "what calls what": `bash tools/map/graph.sh` builds a Graphify map (`pip install graphifyy` first), then
  `graphify explain "GorillaTouch"` or `graphify path "A" "B"` from inside the printed folder.
- `main` is old. The newest game code is on the work branches (see "Which branch has the newest game" in the map).
- The repo is about 7 GB with art and sound. Fetch one branch with `--filter=blob:limit=200k` and read code with
  `git show <branch>:<path>` or a sparse checkout, instead of fetching every branch with its files.
- This repository is public. Keep private family content out of it.
