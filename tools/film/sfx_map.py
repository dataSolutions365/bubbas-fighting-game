# Where the sounds go in a rendered scene: builds the scene exactly as the render does (hits solved) and writes the
# output frame index (1-based, after hit-pauses and freeze-frames) of every hit and every ground impact.
#   blender -b -P tools/film/sfx_map.py -- <scene> <out.json>
# The film's assembly (tools/film/finish_film.py) reads these to lay the hit sounds over the music.
import sys, os, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
a = sys.argv[sys.argv.index("--") + 1:]
name, out = a[0], a[1]
os.environ.setdefault("FILM_HITS", "fix")
import flow
H, FX = flow.H, flow.FX
impacts = []
_gi = FX.ground_impact
def _rec(loc, f, *args, **kw):
    impacts.append((int(f), float(args[0]) if args else 4.0, args[3] if len(args) > 3 else kw.get("name", "")))
    return _gi(loc, f, *args, **kw)
FX.ground_impact = _rec
flow.FX.ground_impact = _rec

H.clear(); flow.MARKS.clear(); H.PRE_SOLVE[:] = [flow.absorb, flow.engage] if name != "finale" else []
f0, f1, freezes = dict(flow.BEATS)[name]("eevee", "draft")
flow.finish(name, f0, f1)
pauses = set(H.PAUSES) - set(freezes)
seq = []
for fr in range(f0, f1 + 1):
    seq.append(fr)
    if fr in pauses: seq.extend([fr] * 2)
    if fr in freezes: seq.extend([fr] * (flow.FREEZE - 1))
first = {}
for i, fr in enumerate(seq, 1): first.setdefault(fr, i)
def at(fr): return first.get(int(fr), first.get(min(first, key=lambda k: abs(k - fr))))

ev = []
for r in H.RESULTS:
    att, hit = r.get("attacker", ""), r.get("hit", "")
    kind = "sword" if att in ("phantom", "aurelius") or "sword" in hit else \
           "heavy" if att in ("megaton", "jacke", "dino") or any(k in hit for k in ("hammer", "power", "heavy", "slam", "bash", "saw")) else \
           "block" if str(r.get("reaction", "")).startswith(("GuardBlock", "SwordGuard")) else "punch"
    ev.append({"i": at(r["frame"]), "kind": kind, "what": hit})
for f, strength, nm in impacts:
    if f0 <= f <= f1: ev.append({"i": at(f), "kind": "boom" if strength >= 6 else "thud", "what": nm})
for f, kind in flow.MARKS.get("sfx", []):
    if f0 <= f <= f1: ev.append({"i": at(f), "kind": kind, "what": "mark"})
json.dump({"scene": name, "frames": len(seq), "events": sorted(ev, key=lambda e: e["i"])}, open(out, "w"), indent=1)
print("SFXMAP", name, len(seq), "frames", len(ev), "events", flush=True)
