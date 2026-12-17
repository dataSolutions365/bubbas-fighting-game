"""Contact on every hit.

A beat registers each strike with hit(): who strikes, with what (fist, foot, claw, tail, shoulder, sword blade,
hammer), whom, and the frame the target's reaction starts. solve() then, for each strike in time order:

  1. measures, frame by frame, the real gap between the striking surface (the deformed vertices of the hand,
     foot... or the weapon's mesh) and the target's deformed body surface, signed: below zero is inside;
  2. retimes the attack clip so its closest approach falls on the planned contact frame (the reaction start),
     so the target reacts exactly on contact;
  3. nudges the attacker (a short, linear delta_location lunge, horizontal only) until the strike meets the body
     within a few cm;
  4. adds a 2-frame hit-pause on that frame and a small impact flash, sparks or dust at the contact point;
  5. checks the camera can see the contact (on screen and not behind a body).

The gaps before and after, the shift and the view check go to RESULTS (and to a JSON file when FILM_HITS_OUT
is set). FILM_HITS=measure only measures (the staging as written); anything else fixes."""
import bpy, math, os, json
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from film_lib import particles_sparks, point_light, light_key

HITS, PAUSES, RESULTS = [], set(), []
CONTACT = 0.01        # aim: the striking surface 1 cm off the body
MAX_SHIFT = 1.2       # the attacker never lunges further than this
MAX_STEP_IN = 0.45   # the rest: the target steps into the blow, at most this
FIGHTERS = []         # every fighter in the beat (for the view check)


def clear():
    HITS.clear(); PAUSES.clear(); RESULTS.clear(); FIGHTERS.clear(); LUNGES.clear(); KNOCKS.clear(); LUNGE_END.clear()


REACT = ("Hit", "GuardBlock", "SwordGuard", "Thrown", "KnockDown", "Dizzy", "Dying")
BLOCKS = ("GuardBlock", "SwordGuard")
KNOCKS = {}   # fighter key -> {frame: push}: the stagger after a blow (a delta_location step away, then back)
PUSH = {"body": 0.12, "metal": 0.12, "heavy": 0.24}


def hit(name, att, parts, tgt, react, attack_strip, kind="body", lead=2, window=None, pause=2, fx=True, fix=True, min_z=None,
        push=None, auto_react=True):
    """att/tgt: Fighters. parts: vertex-group substrings ("RightHand", "LeftFoot", "Tail"...), or "sword", or
    "obj:<mesh name part>". react: the frame the target's reaction strip starts. attack_strip: the NLA strip of
    the attack (returned by Fighter.play). kind: body | metal | heavy (the impact effect). lead: frames after
    the reaction start that contact lands (a hit reaction reads 1-2 frames in; a block should be up first)."""
    for f in (att, tgt):
        if f not in FIGHTERS: FIGHTERS.append(f)
    HITS.append(dict(name=name, att=att, parts=parts, tgt=tgt, planned=int(react + lead), react=int(react), strip=attack_strip,
                     kind=kind, window=window, pause=pause, fx=fx, fix=fix, push=push, auto_react=auto_react,
                     min_z=min_z if min_z is not None else (0.45 if any("Foot" in x for x in parts) else 0.75 if "sword" in parts else 0.0)))   # a blade lands on the body or guard, not the boots


# ------------------------------------------------------------------ geometry

_TRIS, _IDX = {}, {}


def _world_verts(o, dg, idx=None):
    ev = o.evaluated_get(dg); me = ev.to_mesh()
    n = len(me.vertices); co = np.empty(n * 3, np.float32); me.vertices.foreach_get("co", co); co = co.reshape(n, 3)
    if o.name not in _TRIS:
        me.calc_loop_triangles(); t = np.empty(len(me.loop_triangles) * 3, np.int32)
        me.loop_triangles.foreach_get("vertices", t); _TRIS[o.name] = t.reshape(-1, 3)
    ev.to_mesh_clear()
    if idx is not None: co = co[idx]
    mw = np.array(ev.matrix_world)
    return co @ mw[:3, :3].T + mw[:3, 3]


def _body_tree(objs, dg):
    V, T, off = [], [], 0
    for o in objs:
        co = _world_verts(o, dg); V.append(co); T.append(_TRIS[o.name] + off); off += len(co)
    return BVHTree.FromPolygons(np.concatenate(V).tolist(), np.concatenate(T).tolist(), all_triangles=True)


def _target_objs(f):
    objs = list(f.meshes)
    for h in f.props:
        objs += [c for c in h.children if c.type == "MESH"]
    return objs


def _striker(f, parts):
    """[(object, vertex indices)] for the striking surface."""
    key = (f.key, tuple(parts))
    if key in _IDX: return _IDX[key]
    out = []
    for p in parts:
        if p == "sword":
            for h in f.props:
                for c in h.children:
                    if c.type != "MESH": continue
                    z = np.array([v.co.z for v in c.data.vertices]); keep = np.nonzero(z > z.max() * 0.2)[0]
                    out.append((c, keep[:: max(1, len(keep) // 300)]))
        elif p.startswith("obj:"):
            for o in f.meshes:
                if p[4:] in o.name:
                    keep = np.arange(len(o.data.vertices)); out.append((o, keep[:: max(1, len(keep) // 300)]))
    groups = [p for p in parts if p != "sword" and not p.startswith("obj:")]
    if groups:
        for o in f.meshes:
            gi = {g.index for g in o.vertex_groups if any(s in g.name.split(":")[-1] for s in groups)}
            if not gi: continue
            keep = [v.index for v in o.data.vertices if any(g.group in gi and g.weight > 0.4 for g in v.groups)]
            if not keep: keep = [v.index for v in o.data.vertices if any(g.group in gi and g.weight > 0.1 for g in v.groups)]
            if keep:
                keep = np.array(keep); out.append((o, keep[:: max(1, len(keep) // 300)]))
    _IDX[key] = out
    return out


_RAYS = (Vector((0.577, 0.577, 0.577)), Vector((-0.707, 0.0, 0.707)), Vector((0.0, -0.8, -0.6)))


def _inside(tree, p):
    """A point is inside the body if rays from it cross the surface an odd number of times (2 of 3 rays)."""
    odd = 0
    for d in _RAYS:
        n, o = 0, p.copy()
        for _ in range(16):
            loc, nrm, idx, dist = tree.ray_cast(o, d)
            if loc is None: break
            n += 1; o = loc + d * 1e-4
        odd += n % 2
    return odd >= 2


def gap(h, frame):
    """(signed gap in m, striker point, nearest body point, body normal) at frame."""
    sc = bpy.context.scene; sc.frame_set(int(frame)); dg = bpy.context.evaluated_depsgraph_get()
    tree = _body_tree(_target_objs(h["tgt"]), dg)
    best = (1e9, None, None, None)
    for o, idx in _striker(h["att"], h["parts"]):
        for p in _world_verts(o, dg, idx):
            p = Vector(p)
            if p.z < h["min_z"]: continue          # the standing foot is not the kick
            loc, nrm, _, d = tree.find_nearest(p)
            if loc is None: continue
            s = -d if (d < 0.12 and _inside(tree, p)) else d   # inside: by counting surface crossings (normals lie on layered clothes)
            if s < best[0]: best = (s, p, loc, nrm)
    return best


# ------------------------------------------------------------------ fixing

def _strip_move(st, dt):
    if dt: st.frame_start_ui = st.frame_start + dt   # moves the strip, keeping its length


def _delta_fc(arm):
    act = arm.animation_data.action
    from film_lib import _fcurves
    return [fc for fc in _fcurves(act) if fc.data_path == "delta_location"] if act else []


def _delta_at(arm, frame):
    fcs = _delta_fc(arm)
    if not fcs: return Vector((0, 0, 0))
    v = [0.0, 0.0, 0.0]
    for fc in fcs: v[fc.array_index] = fc.evaluate(frame)
    return Vector(v)


LUNGES = {}   # fighter key -> {contact frame: shift}
LUNGE_END = {}   # fighter key -> {contact frame: the frame the attack clip ends (the lunge is held until then)}


def _shown_until(f, st):
    """The frame his attacking stops showing: the attack's end, or where a later clip takes over; if that clip is
    another attack, on to its end (he keeps coming through a run of blows)."""
    from flowcheck import ATTACK, _is
    end = st.frame_end
    later = f.tracks[f.tracks.index(st) + 1:] if st in f.tracks else []
    for o in later:
        if o.frame_start > st.frame_start + 2: end = min(end, o.frame_start)
    nxt = next((o for o in later if o.frame_start == end), None)
    if nxt is not None and _is(nxt.name, ATTACK) and nxt is not st: return _shown_until(f, nxt)
    return end


def _write_lunges(f):
    keys = dict(LUNGES.get(f.key, {}))
    # staggers in a run of blows add up (each drives him further back) and hold until the next one, so he gives
    # ground through a combo instead of springing back between blows
    held = {}; cum = Vector((0, 0, 0)); last = None
    for t, v in sorted(KNOCKS.get(f.key, {}).items()):
        prev = cum.copy() if last is not None and t - last <= 20 else Vector((0, 0, 0))
        cum = prev + v
        base = max([(k, w) for k, w in keys.items() if k <= t - 2], default=(None, Vector((0, 0, 0))))
        b = base[1] if base[0] is not None and t - base[0] <= 6 else Vector((0, 0, 0))
        keys[t] = b + cum
        if prev.length: held[t] = b + prev
        last = t
    keys = sorted(keys.items())
    arm = f.arm
    # remove old delta keys (Blender 5 layered actions: clear the channel through keyframe_delete)
    for fc in _delta_fc(arm):
        while fc.keyframe_points: fc.keyframe_points.remove(fc.keyframe_points[0])
    pts = []
    ends = LUNGE_END.get(f.key, {})
    for i, (t, v) in enumerate(keys):
        # in no faster than 10 cm a frame; held to the end of the attack (no sliding back mid-swing), then back
        # out over at least 12 frames (the foot locks turn the way back into steps)
        n_in = max(5, int(math.ceil(v.length / 0.10)))
        hold = max(t + 2, int(ends.get(t, t + 2)))
        pre, post = t - n_in, hold + max(12, int(math.ceil(v.length / 0.05)))
        land = t
        if t in KNOCKS.get(f.key, {}):                              # a stagger: knocked back from the contact frame,
            if i and t - 4 > keys[i - 1][0] + 1 and pts and pts[-1][0] < t - 4:   # held where he was until then
                pts.append((t - 4, held.get(t, pts[-1][1])))
            # a long way back takes longer (no more than 7 cm a frame), as long as the next move allows
            d_ = (v - (pts[-1][1] if pts else Vector((0, 0, 0)))).length
            n_ = max(4, int(math.ceil(d_ / 0.07)))
            nx_ = keys[i + 1][0] - 6 if i + 1 < len(keys) else 1e9
            land = int(min(t - 4 + n_, max(t, nx_ - 2)))
            pre = None
        if i and pre is not None and pre <= keys[i - 1][0] + 30: pre = None            # straight on from the last lunge
        if i + 1 < len(keys) and post >= keys[i + 1][0] - 5: post = None
        if pre is not None: pts.append((pre, Vector((0, 0, 0))))
        pts += [(land, v), (land + 2, v)]
        if i + 1 < len(keys):
            tn, vn = keys[i + 1]
            nxt0 = tn - 4 if tn in KNOCKS.get(f.key, {}) else tn - max(5, int(math.ceil(vn.length / 0.10)))
            far = tn - t > 30              # the next move starts from rest: leave time to get back first
            hold = min(hold, (nxt0 - max(12, int(math.ceil(v.length / 0.05)))) if far else tn - 6)
        if hold > land + 2: pts.append((hold, v))
        if post is not None: pts.append((post, Vector((0, 0, 0))))
    for fr, v in pts:
        arm.delta_location = v; arm.keyframe_insert("delta_location", frame=fr)
    for fc in _delta_fc(arm):      # eased (auto-clamped: no overshoot), so a step-in speeds up and slows down
        for k in fc.keyframe_points:
            k.interpolation = "BEZIER"; k.handle_left_type = k.handle_right_type = "AUTO_CLAMPED"
        fc.update()
    arm.delta_location = (0, 0, 0)


def _view(h, q, frame):
    from bpy_extras.object_utils import world_to_camera_view
    sc = bpy.context.scene; sc.frame_set(int(frame)); dg = bpy.context.evaluated_depsgraph_get(); cam = sc.camera
    uv = world_to_camera_view(sc, cam, q)
    if not (0.03 < uv.x < 0.97 and 0.03 < uv.y < 0.97 and uv.z > 0): return "off screen"
    bodies = {o.name: f.key for f in FIGHTERS for o in _target_objs(f)}
    o0 = cam.matrix_world.translation.copy(); d = (q - o0); L = d.length; d.normalize(); start = o0
    for _ in range(12):
        ok, loc, nrm, idx, ob, mat = sc.ray_cast(dg, start, d, distance=L - (start - o0).length + 0.2)
        if not ok: return "clear"
        if ob.name in bodies or (ob.original and ob.original.name in bodies):
            nm = bodies.get(ob.name) or bodies.get(ob.original.name)
            if (loc - q).length < 0.12 or (loc - o0).length > L - 0.05: return "clear"
            if nm in (h["att"].key, h["tgt"].key) and (loc - q).length < 0.3: return "clear"
            return "behind " + nm
        start = loc + d * 0.01
    return "clear"


def _impact_fx(h, q, frame):
    name = "imp_" + h["name"]
    bpy.ops.mesh.primitive_ico_sphere_add(radius=0.03, location=q); e = bpy.context.object; e.name = name + "_src"
    e.show_instancer_for_render = False
    if h["kind"] == "metal":
        ps = particles_sparks(name, e, frame, frame + 1, 160, (1, 0.6, 0.25), 0.005, 3.2, 1.0); ps.lifetime = 10
        col, en = (1, 0.7, 0.4), 260
    else:
        # flecks of dust and sweat off the body, and a soft white flash
        ps = particles_sparks(name, e, frame, frame + 1, 60, (0.9, 0.85, 0.75), 0.004, 1.6, 1.4); ps.lifetime = 9
        col, en = (1, 0.92, 0.85), 90 if h["kind"] == "body" else 220
    # the flash sits a little off the body, toward the camera, so it lights the contact without burning it out
    cam = bpy.context.scene.camera
    if cam: q = q + (cam.matrix_world.translation - q).normalized() * 0.25
    L = point_light(name + "_flash", q, 0, col, 0.3)
    light_key(L, ((frame - 1, 0), (frame, en), (frame + 2, en * 0.4), (frame + 6, 0)))


LATERAL = 0.15   # a step-in stays within this of the line between the two (no stepping round the side of him)


def _lunge(f, P, v, cap, end=None, axis=None):
    cur = LUNGES.setdefault(f.key, {}).get(P, _delta_at(f.arm, P))
    new = cur + v
    if axis is not None:
        along = axis * new.dot(axis); lat = new - along
        if lat.length > LATERAL: new = along + lat.normalized() * LATERAL
    if new.length > cap: new = new.normalized() * cap
    LUNGES[f.key][P] = new
    if end is not None: LUNGE_END.setdefault(f.key, {})[P] = end
    _write_lunges(f)
    return new


def _space(h, P, rounds=5):
    """Lunge until the strike meets the body; past the cap, the target steps in for the rest."""
    total = LUNGES.get(h["att"].key, {}).get(P, Vector((0, 0, 0))); step = LUNGES.get(h["tgt"].key, {}).get(P, Vector((0, 0, 0)))
    for it in range(rounds):
        d, p, q, n = gap(h, P)
        if p is None or abs(d - CONTACT) < 0.015: break
        if d > 0.15: v = (q + n * CONTACT) - p; v.z = 0          # far: head straight for the body
        else:
            # close: the horizontal move that changes the signed gap by (CONTACT - d) along the body's outward
            # normal (taken from striker and surface point, so flipped cloth normals do not matter)
            o = (p - q); o = o.normalized() * (1 if d >= 0 else -1) if o.length > 1e-4 else n
            nx = Vector((o.x, o.y, 0)); k = max(nx.length, 0.3)
            if nx.length < 1e-4: break
            v = nx.normalized() * ((CONTACT - d) / k)
        if v.length < 1e-4: break
        bpy.context.scene.frame_set(P)
        ax = h["tgt"].arm.matrix_world.translation - h["att"].arm.matrix_world.translation; ax.z = 0
        ax = ax.normalized() if ax.length > 1e-3 else None
        cur_a = LUNGES.get(h["att"].key, {}).get(P, _delta_at(h["att"].arm, P))
        if ax is not None and (cur_a + v).dot(ax) < 0 and v.dot(ax) < 0:
            # the blow is in too deep: the attacker never backs off mid-swing, the target gives the ground instead
            vb = ax * v.dot(ax)
            step = _lunge(h["tgt"], P, -vb, MAX_STEP_IN, axis=ax); v = v - vb
            if v.length < 1e-4: continue
        before_cap = LUNGES.get(h["att"].key, {}).get(P, _delta_at(h["att"].arm, P)) + v
        total = _lunge(h["att"], P, v, MAX_SHIFT, end=_shown_until(h["att"], h["strip"]), axis=ax)
        rest = before_cap - total
        if ax is not None: rest = ax * rest.dot(ax)     # what the cap left over, taken up along the line only
        if rest.length > 0.01: step = _lunge(h["tgt"], P, -rest, MAX_STEP_IN, axis=ax)
    return total, step


PRE_SOLVE = []   # called before solving (the beat's fighters turned to face each other first: facing moves the blows)


def solve(beat):
    for fn in PRE_SOLVE: fn()
    mode = os.environ.get("FILM_HITS", "fix")
    sc = bpy.context.scene; keep = sc.frame_current
    HITS.sort(key=lambda h: h["planned"])
    for h in HITS:
        P = h["planned"]
        st = h["strip"]
        w0, w1 = h["window"] or (int(st.frame_start), int(st.frame_end))
        before = gap(h, P)[0]
        r = dict(beat=beat, hit=h["name"], attacker=h["att"].key, target=h["tgt"].key, frame=P, before_cm=round(before * 100, 1))
        if mode != "measure" and h["fix"]:
            # time: the swing's contact moment onto the planned frame. Cost: the gap off contact, plus 2 cm per
            # frame moved, so a strike that already lands stays put. The attack may not be moved before an earlier
            # attack of this fighter has landed (the later strip would take over), nor past its next attack.
            tr = h["att"].tracks; k = tr.index(st) if st in tr else -1
            lo_start = max([g["planned"] + 2 for g in HITS if g["att"] is h["att"] and g["strip"] in tr and tr.index(g["strip"]) < k] +
                           [tr[k - 1].frame_start + 2 if k > 0 else -1e9])
            nxt = tr[k + 1].frame_start if 0 <= k < len(tr) - 1 else 1e9
            cands = []
            for f in range(w0, w1 + 1):
                dt = P - f
                if abs(dt) > 10 or st.frame_start + dt < lo_start: continue
                d, p_, q_, n_ = gap(h, f)
                # a lunge can only close a gap sideways: a blow still above (or below) the body costs its height
                c = (abs((p_ - q_).z) + 0.3 * abs(d - CONTACT) if (p_ is not None and d > 0.05) else abs(d - CONTACT)) + 0.02 * abs(dt)
                if p_ is not None: cands.append((c, dt))
            # try the four best timings for real (retime, then lunge) and keep the one that lands best
            import copy
            tried, seen = [], set()
            for c, dt in sorted(cands) + [(0, 0)]:
                if dt in seen or len(seen) >= 4: continue
                seen.add(dt); saved = copy.deepcopy(LUNGES)
                _strip_move(st, dt); total, step = _space(h, P)
                d = gap(h, P)[0]; tried.append((abs(d - CONTACT) + 0.002 * abs(dt), dt))
                _strip_move(st, -dt); LUNGES.clear(); LUNGES.update(saved); _write_lunges(h["att"]); _write_lunges(h["tgt"])
            dt = min(tried)[1] if tried else 0
            _strip_move(st, dt); r["retimed_frames"] = dt
            if P >= nxt: r["note"] = "next move starts before contact"
            total, step = _space(h, P)
            r["shift_cm"] = round(total.length * 100, 1)
            if step.length: r["target_step_cm"] = round(step.length * 100, 1)
        d, p, q, n = gap(h, P)
        if h["pause"] and mode != "measure": PAUSES.add(P)
        if h["fx"] and mode != "measure" and q is not None: _impact_fx(h, (p + q) / 2, P)
        r["after_cm"] = round(d * 100, 1)
        r["point"] = [round(x, 3) for x in ((p + q) / 2)] if q is not None else None
        RESULTS.append(r)
    # the targets' reactions go in (they change the target's pose at contact, so they come before settling)
    if mode != "measure":
        for h, r in zip(HITS, RESULTS): _react(h, r)
        for f in FIGHTERS: _write_lunges(f)
    # a later fix can disturb an earlier hit (shared lunges, reactions): settle them again
    if mode != "measure":
        for _ in range(4):
            for h, r in zip(HITS, RESULTS):
                if h["fix"] and abs(gap(h, h["planned"])[0] - CONTACT) > 0.03:
                    total, step = _space(h, h["planned"], 5)
                    r["shift_cm"] = round(total.length * 100, 1)
                    if step.length: r["target_step_cm"] = round(step.length * 100, 1)
    # an attacker never gives ground in the middle of his own combo: where a blow needs less reach than the one
    # before, he keeps coming and the earlier blow drives the target back by the difference instead (both move the
    # same amount at the later contact, so it still lands)
    if mode != "measure":
        for _ in range(3):
            moved = False
            for f in FIGHTERS:
                ks = sorted(LUNGES.get(f.key, {}).items())
                for (P1, v1), (P2, v2) in zip(ks, ks[1:]):
                    if P2 - P1 > 30: continue
                    h2 = next((h for h in HITS if h["att"] is f and h["planned"] == P2), None)
                    if h2 is None: continue
                    tgt = h2["tgt"]; sc.frame_set(P2)
                    dn = tgt.arm.matrix_world.translation - f.arm.matrix_world.translation; dn.z = 0
                    if dn.length < 1e-3: continue
                    dn.normalize(); back = (v1 - v2).dot(dn)
                    if back <= 0.01: continue
                    shift = dn * back
                    LUNGES[f.key][P2] = v2 + shift
                    kk = KNOCKS.setdefault(tgt.key, {}); kk[P1 + 4] = kk.get(P1 + 4, Vector((0, 0, 0))) + shift
                    _write_lunges(f); _write_lunges(tgt); moved = True
            if not moved: break
        for _ in range(2):
            for h, r in zip(HITS, RESULTS):
                if h["fix"] and abs(gap(h, h["planned"])[0] - CONTACT) > 0.03:
                    total, step = _space(h, h["planned"], 5)
    # final pass: every hit measured again with all the fixes in, and the view checked
    for h, r in zip(HITS, RESULTS):
        r["reaction"] = _reaction_at(h)
        d, p, q, n = gap(h, h["planned"])
        r["after_cm"] = round(d * 100, 1)
        if q is not None:
            r["point"] = [round(x, 3) for x in ((p + q) / 2)]
            r["view"] = _view(h, (p + q) / 2, h["planned"])
        print("HIT", json.dumps(r), flush=True)
    out = os.environ.get("FILM_HITS_OUT")
    if out:
        os.makedirs(os.path.dirname(out), exist_ok=True)
        json.dump(RESULTS, open(out, "w"), indent=1)
    sc.frame_set(keep)


# ------------------------------------------------------------------ reactions

def _is_react(st): return st is not None and st.name.startswith(REACT)


def _reaction_at(h):
    """The reaction strip that is playing on the target at contact, and how many frames before contact it began."""
    P = h["planned"]; best = None
    for st in h["tgt"].tracks:
        if _is_react(st) and st.frame_start <= P + 2 and st.frame_end >= P:
            if best is None or st.frame_start > best.frame_start: best = st
    if best is None: return "NONE"
    return "%s %+d" % (best.name, int(round(best.frame_start - P)))


def _react(h, r):
    """Make the target answer the blow: its reaction strip starts 1 frame before contact and blends in hard (a
    block keeps its guard up early); if the beat gave none, a hit reaction scaled to where and how hard the
    blow lands; then a stagger step back, away from the attacker."""
    tgt, P = h["tgt"], h["planned"]
    st = None
    for s_ in tgt.tracks:
        if _is_react(s_) and abs(s_.frame_start - h["react"]) <= 3: st = s_
    if st is not None and not st.name.startswith(BLOCKS):
        _strip_move(st, (P - 1) - int(st.frame_start)); st.blend_in = 1
    elif st is not None:
        st.blend_in = min(st.blend_in, 3)
    elif not h.get("auto_react", True):
        pass   # the beat keyed the reaction itself (a fighter on the floor keeps lying there)
    else:
        d, p, q, n = gap(h, P); z = (q.z - tgt.arm.location.z) / max(tgt.height, 0.5) if q is not None else 0.6
        # (HitBody is not used: on these rigs it carries the body a metre or more, forward into the attacker)
        clip = "HitHead" if z > 0.78 else "HitStomach"
        st = tgt.play(clip, P - 1, blend=1, part=(0.0, 0.75 if h["kind"] == "heavy" else 0.6))
        if st is not None:
            st.extrapolation = "NOTHING"; st.blend_out = 6
            tgt.tracks.remove(st); tgt.tracks.insert(0, st)   # not "the previous move" of anything that follows
        r["reaction_added"] = clip
    # stagger: pushed back along the line of the blow
    a = h["att"].arm.matrix_world.translation; b = tgt.arm.matrix_world.translation
    v = Vector((b.x - a.x, b.y - a.y, 0))
    k = h["push"] if h["push"] is not None else PUSH.get(h["kind"], 0.12) * (0.6 if st is not None and st.name.startswith(BLOCKS) else 1.0)
    if v.length > 1e-3 and k > 0:
        KNOCKS.setdefault(tgt.key, {})[P + 4] = v.normalized() * k
        r["push_cm"] = round(k * 100)
