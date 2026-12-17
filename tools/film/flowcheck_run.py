# Build a scene exactly as the render does (hits solved), then run the flow check on it.
#   blender -b -P tools/film/flowcheck_run.py -- <scene> [out.json]
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
a = sys.argv[sys.argv.index("--") + 1:]
name = a[0]
if len(a) > 1: os.environ["FLOWCHECK_OUT"] = a[1]
import flow, flowcheck, film_lib
flow.H.clear(); flow.MARKS.clear(); flow.H.PRE_SOLVE[:] = [flow.absorb, flow.engage]
f0, f1, freezes = dict(flow.BEATS)[name]("eevee", "draft")
if os.environ.get("FLOWCHECK_RAW") != "1": flow.finish(name, f0, f1)
R = [f for f in film_lib.ROSTER]
pairs = flow.MARKS.get("pairs") or ([(R[0], R[1])] if len(R) == 2 else [])
flowcheck.check(name, f0, f1, pairs, flow.MARKS.get("free", []), floats=flow.FLOATS, solo=flow.MARKS.get("solo", []))

import hits as _H
bad = [r["hit"] for r in _H.RESULTS if abs(r.get("after_cm", 99)) > 5.0]
print("HITCHECK", name, len(_H.RESULTS), "hits,", len(bad), "off by more than 5 cm", bad, flush=True)
