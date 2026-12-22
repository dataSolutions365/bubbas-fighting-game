"""Assemble the finished intro film: the scene videos joined in order, the music under them (never stopping: one
short dip on Megaton's landing shockwave and a fade at the end) and a hit sound on every hit and ground impact.
Plain Python + ffmpeg; nothing else needed.

  python tools/film/finish_film.py <scene mp4 dir> <out.mp4> [marks root]

<scene mp4 dir> holds alley.mp4 ... finale.mp4. The hit timings come from media/intro/film/final/sfx/<scene>.json
(tools/film/sfx_map.py). [marks root] is the folder with <scene>/marks.json, for the music dip (optional).
All sounds are Pixabay (Pixabay Content License), credited in media/intro/film/final/CREDITS.md."""
import json, os, shutil, subprocess, sys, time

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OCCASION = True   # the occasion finale (group "" and BUBBA'S title); False: the everyday finale
BASE = ["alley", "factory", "shrine", "castle", "temple", "volcano", "pit"]
SFX = os.path.join(ROOT, "game", "Assets", "Resources", "Sfx")
MUSIC = os.path.join(ROOT, "game", "Assets", "Resources", "Music", "theme_epic.mp3")
MAPS = os.path.join(ROOT, "media", "intro", "film", "final", "sfx")
KINDS = {   # kind: (sound files to rotate through, volume)
    "punch": (["punch_impact_hit.wav", "punch_classic.wav", "punch_03.wav", "punch_power.wav", "punch_04.wav", "punch_06.wav"], 0.9),
    "heavy": (["punch_hard.wav", "impact_hard_heavy.wav", "smack_heavy_00.wav", "smack_heavy_01.wav"], 1.0),
    "sword": (["sword_clashhit.wav", "sword_clash.wav"], 0.85),
    "block": (["block_knock_00.wav", "block_knock_01.wav", "block_knock_02.wav"], 0.8),
    "boom":  (["boom_cinematic05.wav", "slam_ground.wav"], 1.0),
    "thud":  (["impact_ground.wav", "body_thump_00.wav", "body_thump_01.wav"], 0.7),
    "shimmer": (["magic_whoosh03.wav"], 0.8),
    "cheer": ([os.path.join(ROOT, "media", "intro", "film", "final", "occasion_shout.wav")], 1.0),
}
FPS = 30


def ffmpeg():
    p = shutil.which("ffmpeg")
    if p: return p
    base = os.path.expandvars(r"%LOCALAPPDATA%\Microsoft\WinGet\Packages")
    for d, _, files in os.walk(base):
        if "ffmpeg.exe" in files: return os.path.join(d, "ffmpeg.exe")
    sys.exit("ffmpeg not found")


def main(scene_dir, out, marks_root=None, occasion=OCCASION):
    ORDER = BASE + ["finale" if occasion else "finale_regular"]
    t0 = time.time(); ff = ffmpeg()
    work = out + ".work"; os.makedirs(work, exist_ok=True)
    # 1. the scenes, joined without re-encoding (they were all encoded the same way)
    lst = os.path.join(work, "scenes.txt")
    with open(lst, "w") as fh:
        for s in ORDER: fh.write("file '%s'\n" % os.path.join(scene_dir, s + ".mp4").replace("\\", "/"))
    video = os.path.join(work, "video.mp4")
    subprocess.run([ff, "-y", "-loglevel", "error", "-f", "concat", "-safe", "0", "-i", lst, "-map", "0:v", "-c", "copy", video], check=True)
    # 2. where each scene starts, and every sound event in film frames
    start, events, dip = 1, [], None
    for s in ORDER:
        m = json.load(open(os.path.join(MAPS, s + ".json")))
        for e in m["events"]: events.append((start - 1 + e["i"], e["kind"]))
        if marks_root and s == "volcano":
            try: dip = start - 1 + json.load(open(os.path.join(marks_root, s, "marks.json")))["dip"]
            except Exception: pass
        start += m["frames"]
    total = start - 1; secs = total / FPS
    # 3. the audio mix
    args = [ff, "-y", "-loglevel", "error", "-i", video, "-i", MUSIC]
    terms = []
    if dip:
        d = (dip - 1) / FPS
        terms.append("if(between(t,%.3f,%.3f),0.45,1)" % (d + 0.06, d + 0.5))
    for f, kind in events:   # the music ducks about 10 dB under the occasion shout, so every word is clear
        if kind == "cheer":
            c = (f - 1) / FPS
            terms.append("if(between(t,%.3f,%.3f),0.32,if(between(t,%.3f,%.3f),0.32+0.68*(t-%.3f)/0.6,1))" % (c - 0.15, c + 1.5, c + 1.5, c + 2.1, c + 1.5))
    vol = "volume='%s':eval=frame" % ("*".join(terms) if terms else "1")
    chains = ["[1:a]atrim=0:%.3f,asetpts=N/SR/TB,%s,afade=t=out:st=%.3f:d=1.0,volume=0.8[m]" % (secs, vol, secs - 1.0)]
    used, n = {}, 2
    for f, kind in events:
        files, v = KINDS.get(kind, KINDS["punch"])
        k = used.get(kind, 0); used[kind] = k + 1
        args += ["-i", os.path.join(SFX, files[k % len(files)])]
        ms = int(round((f - 1) / FPS * 1000))
        chains.append("[%d:a]aformat=sample_rates=48000:channel_layouts=stereo,volume=%.2f,adelay=%d|%d[s%d]" % (n, v, ms, ms, n))
        n += 1
    mix = "[m]" + "".join("[s%d]" % i for i in range(2, n))
    chains.append("%samix=inputs=%d:duration=first:normalize=0,alimiter=limit=0.95[a]" % (mix, n - 1))
    args += ["-filter_complex", ";".join(chains), "-map", "0:v", "-map", "[a]", "-c:v", "copy",
             "-c:a", "aac", "-b:a", "192k", "-t", "%.3f" % secs, "-movflags", "+faststart", out]
    subprocess.run(args, check=True)
    shutil.rmtree(work, ignore_errors=True)
    print("FINISH", out, "%.1f s of film, %d sounds, built in %.0f s" % (secs, len(events), time.time() - t0), flush=True)


if __name__ == "__main__":
    a = [x for x in sys.argv[1:] if not x.startswith("--")]
    bd = OCCASION if "--regular" not in sys.argv and "--occasion" not in sys.argv else "--occasion" in sys.argv
    main(a[0], a[1], a[2] if len(a) > 2 else None, bd)
