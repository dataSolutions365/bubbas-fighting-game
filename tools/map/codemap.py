#!/usr/bin/env python3
"""Makes docs/codemap/files.md: every code file with its size, classes and first comment line.

Reads straight from git, so it works on any branch without checking the big art files out:

    python3 tools/map/codemap.py                 # the branch you're on (HEAD)
    python3 tools/map/codemap.py origin/<branch> # another branch

Run it again after adding, moving or splitting scripts. The hand-written overview
is docs/CODEMAP.md; this script only rewrites the file index it links to.
"""
import os
import re
import subprocess
import sys
from collections import defaultdict

CODE = re.compile(r"\.(cs|js|mjs|ts|py|sh)$")
SKIP = ("node_modules/", "game/Assets/Photon/", "prototypes/")
CLASS = re.compile(r"\b(partial\s+)?(class|struct|interface|enum)\s+(\w+)")
COMMENT = re.compile(r"^(///|//|#|\*|/\*\*)\s*(.*)")


def git(*args):
    return subprocess.run(["git", *args], capture_output=True, text=True, check=True).stdout


def summary(lines):
    for raw in lines[:60]:
        s = raw.strip()
        if s.startswith(("#!", "#if", "#endif", "#region", "#else", "#elif", "#define")):
            continue
        m = COMMENT.match(s)
        if m:
            text = re.sub(r"</?summary>", "", m.group(2)).strip()
            if len(text) > 12:
                # This index is public: the game's maker is "the creator" here, as in the credits.
                text = re.sub(r"\bPreston's\b", "the creator's", text)
                text = re.sub(r"\bPreston\b", "the creator", text)
                return text[:160].replace("|", "/")
    return ""


def main():
    rev = sys.argv[1] if len(sys.argv) > 1 else "HEAD"
    root = git("rev-parse", "--show-toplevel").strip()
    os.chdir(root)
    files = [f for f in git("ls-tree", "-r", "--name-only", rev).splitlines()
             if CODE.search(f) and not f.startswith(SKIP)]
    groups = defaultdict(list)
    partials = defaultdict(list)
    for f in files:
        text = git("show", f"{rev}:{f}")
        lines = text.splitlines()
        names = []
        for part, _, name in CLASS.findall(text):
            label = name + (" (partial)" if part else "")
            if label not in names:
                names.append(label)
            if part:
                partials[name].append(f)
        groups[os.path.dirname(f)].append((os.path.basename(f), len(lines), ", ".join(names[:6]), summary(lines)))

    sha = git("rev-parse", "--short", rev).strip()
    out = [
        "# Code file index",
        "",
        f"Made by `tools/map/codemap.py` from `{rev}` at commit {sha}. Don't edit by hand; run the script again.",
        "Start with [../CODEMAP.md](../CODEMAP.md), which explains how the pieces fit together.",
        "",
        "## Classes split across many files",
        "",
        "C# `partial` classes: one class, many files. Search all of these when changing one.",
        "",
    ]
    for name, fs in sorted(partials.items(), key=lambda kv: -len(kv[1])):
        if len(fs) > 1:
            out.append(f"- **{name}**: {len(fs)} files")
    out.append("")
    for folder in sorted(groups):
        out += [f"## {folder}/", "", "| File | Lines | Types | What it is |", "| --- | ---: | --- | --- |"]
        for name, n, types, summ in sorted(groups[folder]):
            out.append(f"| `{name}` | {n} | {types} | {summ} |")
        out.append("")
    path = os.path.join("docs", "codemap", "files.md")
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8") as fh:
        fh.write("\n".join(out))
    print(f"wrote {path}: {len(files)} files")


if __name__ == "__main__":
    main()
