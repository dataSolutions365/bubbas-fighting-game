"""Does the fight flow? A frame-by-frame check of a built scene, for what reads as "off" even when every hit lands:

  1. side swaps  the two fighters change sides on screen (a run-by, or the camera crossing the line between them),
                 except while one is thrown, carried or flipping; and run-offs: a clip carrying the body more than
                 0.7 m (scaled to his size) off his spot;
  2. facing      a fighter within 3 m of the opponent faces more than 35 degrees away from him (not while thrown,
                 flipping or lying), or backs away while one of his attacks plays;
  3. feet        a planted foot slides more than 2 cm in a frame, or both feet are off the ground by more than
                 4 cm outside a jump, flip, throw, knockdown or hold (ground: a ray down onto the floor mesh);
  4. dead gaps   more than 12 frames in which neither attacks, blocks, reacts, nor closes in;
  5. pops        the root jumps more than 15 cm or 20 degrees in one frame, or a clip cuts in over less than
                 4 frames (hit reactions excepted: they snap in on purpose, over 2 frames).

check(name, f0, f1, pairs, exempt) returns the flags; FLOWCHECK_OUT writes them as JSON."""
import bpy, math, os, json
from mathutils import Vector
from bpy_extras.object_utils import world_to_camera_view

AIR = ("Thrown", "KnockDown", "JumpAttack", "MegaDrop", "JumpSlam", "Backflip", "FlipOver", "FlipKick", "FlipSlash",
       "Dying", "GroundRise", "Roll", "Capoeira", "Macaco", "Cartwheel", "DropKick", "FlyingKnee", "Hurricane", "Whirlwind",
       "TwistFlip", "BackflipCut", "RunFlipSlash", "SlideSlash", "Sweep", "GroundPunch", "SpinKick", "Taunt")
ATTACK = ("Jab", "Cross", "Hook", "Uppercut", "PowerPunch", "BodyCross", "BodyJab", "Kick", "Knee", "Sword", "Hammer",
          "Claw", "Tail", "Spell", "Throw", "Grab", "Fling", "ChokeLift", "MegaDrop", "GroundPunch", "FlipKick", "FlipSlash",
          "SpinKick", "HighKick", "FrontKick", "Horn", "Jaw", "Roar", "FootStomp", "JumpAttack", "JumpSlam")
REACT = ("Hit", "GuardBlock", "SwordGuard", "Thrown", "KnockDown", "Dizzy", "Dying", "GroundRise")
STEP = ("Walk", "GorillaRun", "RunArc", "GorillaWalk")


def _strips_at(f, t):
    return [st for st in f.tracks if st.frame_start <= t < st.frame_end + (1e9 if st.extrapolation == "HOLD_FORWARD" else 0)]


def _top(f, t):
    """The clip that shows at frame t: the newest strip that has started (later tracks override earlier ones)."""
    live = [st for st in f.tracks if st.frame_start <= t and (t < st.frame_end or st.extrapolation == "HOLD_FORWARD")]
    live = [st for st in live if not (st.extrapolation == "NOTHING" and t >= st.frame_end)]
    return live[-1].name if live else ""


def _is(name, kinds):
    if kinds is ATTACK and any(name.startswith(k) for k in REACT): return False    # SwordGuard is a block
    return any(name.startswith(k) for k in kinds)


def _floor_objs():
    return [o for o in bpy.data.objects if o.type == "MESH" and o.name.endswith("_floor")]


def _ground(p, floors):
    best = 0.0; dg = bpy.context.evaluated_depsgraph_get()
    for o in floors:
        mi = o.matrix_world.inverted()
        a = mi @ Vector((p.x, p.y, p.z + 2.0)); b = mi @ Vector((p.x, p.y, p.z - 6.0))
        ok, loc, n, i = o.evaluated_get(dg).ray_cast(a, (b - a).normalized(), distance=(b - a).length)
        if ok: return (o.matrix_world @ loc).z
    return best


def _yaw(f):
    m = f.arm.matrix_world.to_3x3()
    # the rigs are imported with the FBX's 90-degree tilt; their forward is the world direction of local -Y after
    # our yaw: rotation_euler.z, with 0 facing -Y
    z = f.arm.rotation_euler.z
    return Vector((math.sin(z), -math.cos(z), 0))


def check(name, f0, f1, pairs, exempt=(), floats=(), solo=()):
    """pairs: [(fighterA, fighterB)]. exempt: [(f0, f1)] frame ranges with scripted throws, holds or flights.
    floats: fighter keys that float by design (Chrome Sea)."""
    sc = bpy.context.scene; cam = sc.camera; floors = _floor_objs()
    fighters = []
    for a, b in pairs:
        for f in (a, b):
            if f not in fighters: fighters.append(f)
    feet = {f.key: [(s, f.find_bone(s + "Foot")) for s in ("Left", "Right")] for f in fighters}
    S = {}   # per frame samples
    for t in range(f0, f1 + 1):
        sc.frame_set(t)
        row = {}
        for f in fighters:
            hp = f.bone_world("Hips")
            ft = {}
            for side, pb in feet[f.key]:
                if pb is None: continue
                w = f.arm.matrix_world @ pb.head
                ft[side] = (w, w.z - _ground(w, floors))
            row[f.key] = dict(root=f.arm.matrix_world.translation.copy(), hips=hp, yaw=f.arm.rotation_euler.z,
                              fwd=_yaw(f), clip=_top(f, t), feet=ft,
                              sx=world_to_camera_view(sc, cam, hp).x if cam else 0.5)
        S[t] = row
    flags = []
    def flag(kind, t, who, msg): flags.append(dict(scene=name, kind=kind, frame=t, who=who, msg=msg))
    def free(t): return any(a <= t <= b for a, b in exempt)
    FLT = {}; LASTAIR = {}
    # foot baselines: the ankle's own height above the floor when it is planted (10th percentile)
    base = {}
    for f in fighters:
        for side in ("Left", "Right"):
            hs = sorted(S[t][f.key]["feet"][side][1] for t in S if side in S[t][f.key]["feet"]
                        and not free(t) and not _is(S[t][f.key]["clip"], AIR))
            if hs: base[(f.key, side)] = hs[len(hs) // 10]
    for t in range(f0 + 1, f1 + 1):
        r0, r1 = S[t - 1], S[t]
        for a, b in pairs:
            A, B = r1[a.key], r1[b.key]; A0, B0 = r0[a.key], r0[b.key]
            dist = (A["hips"] - B["hips"]); dist.z = 0
            busy = free(t) or _is(A["clip"], AIR) or _is(B["clip"], AIR)
            # 1. side swaps (screen-x order of the two flips)
            if (A0["sx"] - B0["sx"]) * (A["sx"] - B["sx"]) < 0 and not busy and dist.length < 6:
                camd = (cam.matrix_world.translation - S[t - 1].get("_cam", cam.matrix_world.translation)).length if cam else 0
                flag("side_swap", t, a.key + "/" + b.key, "screen sides flip")
            # 2. facing, and backing away mid-attack
            for X, Y, X0, Y0, f in ((A, B, A0, B0, a), (B, A, B0, A0, b)):
                if f.key in floats or busy or _is(X["clip"], AIR) or _is(X["clip"], ("Hit", "Dizzy")): continue
                d = (Y["root"] - X["root"]); d.z = 0
                if 0.2 < d.length < 3.0:
                    ang = math.degrees(X["fwd"].angle(d.normalized()))
                    if ang > 35: flag("facing", t, f.key, "%.0f deg off the opponent" % ang)
                if _is(X["clip"], ATTACK):
                    v = X["root"] - X0["root"]; v.z = 0
                    if v.dot(d.normalized() if d.length > 1e-3 else v) < -0.01: flag("backs_off", t, f.key, "moves away during " + X["clip"])
        # 3. feet: slide and float
        for f in fighters:
            X, X0 = r1[f.key], r0[f.key]
            if f.key in floats or free(t) or free(t - 1) or _is(X["clip"], AIR) or _is(X0["clip"], AIR): continue
            if X["root"].z > 0.5 or X0["root"].z > 0.5: continue   # placed in the air by the beat (a drop, a flight)
            up = []
            for side in ("Left", "Right"):
                if side not in X["feet"] or side not in X0["feet"]: continue
                (w, h), (w0, h0) = X["feet"][side], X0["feet"][side]
                b0 = base.get((f.key, side), 0.0)
                if h - b0 < 0.04 and h0 - b0 < 0.04:
                    mv = (w - w0); mv.z = 0
                    if mv.length > 0.02: flag("foot_slide", t, f.key, "%s foot slides %.1f cm" % (side, mv.length * 100))
                up.append(h - b0 > 0.04)
            fl = up and all(up) and not _is(X["clip"], STEP + ATTACK + REACT)
            FLT[f.key] = FLT.get(f.key, 0) + 1 if fl else 0
            if FLT[f.key] >= 4:   # 4 frames running: a hop in a boxer's bounce is not a float
                flag("float", t, f.key, "both feet up %.0f cm in %s" % (min(X["feet"][s][1] - base.get((f.key, s), 0) for s in X["feet"]) * 100, X["clip"]))
        # 1b. run-offs: the clip carries the body far off its spot (a reel that travels through the opponent)
        for f in fighters:
            X = r1[f.key]
            if _is(X["clip"], AIR): LASTAIR[f.key] = t
            if f.key in floats or free(t) or t - LASTAIR.get(f.key, -99) <= 8: continue   # (and while landing)
            off = X["hips"] - X["root"]; off.z = 0
            if off.length > 0.7 * max(1.0, f.height / 2.0):
                flag("run_off", t, f.key, "body %.0f cm off its spot in %s" % (off.length * 100, X["clip"]))
        # 5. pops: the root jumps
        for f in fighters:
            X, X0 = r1[f.key], r0[f.key]
            if max(X["root"].z, X0["root"].z) > 5.0: continue        # staged out of shot (in the sky)
            # a jump is a change of speed no foot could make (a run at speed is fine): 15 cm more than last frame's move
            if t - 2 >= f0:
                v1 = X["root"] - X0["root"]; v0 = X0["root"] - S[t - 2][f.key]["root"]
                if (v1 - v0).length > 0.15 and not free(t) and not _is(X["clip"], AIR):
                    flag("teleport", t, f.key, "root jumps %.0f cm" % ((v1 - v0).length * 100))
            dy = abs(math.degrees(X["yaw"] - X0["yaw"]))
            if dy > 20 and not free(t): flag("teleport", t, f.key, "turns %.0f deg in a frame" % dy)
    # 5b. clip cuts
    for f in fighters:
        for st in f.tracks:
            if f0 <= st.frame_start <= f1 and st.blend_in < 4 and not _is(st.name, REACT) and st is not f.tracks[0]:
                flag("pop", int(st.frame_start), f.key, "%s blends in over %d frames" % (st.name, st.blend_in))
    # 4. dead gaps
    for a, b in pairs:
        run = 0; start = None
        for t in range(f0 + 1, f1 + 1):
            A, B = S[t][a.key], S[t][b.key]
            d1 = (A["hips"] - B["hips"]); d1.z = 0; d0 = (S[t - 1][a.key]["hips"] - S[t - 1][b.key]["hips"]); d0.z = 0
            act = any(_is(X["clip"], ATTACK + REACT + AIR) for X in (A, B)) or d0.length - d1.length > 0.01 or free(t) \
                or any(p <= t <= q for p, q in solo)      # the fight is over: one of them leaves
            if act:
                if run > 12: flag("dead_gap", start, a.key + "/" + b.key, "%d frames with nothing happening" % run)
                run = 0
            else:
                if run == 0: start = t
                run += 1
        if run > 12: flag("dead_gap", start, a.key + "/" + b.key, "%d frames with nothing happening (to the end)" % run)
    out = os.environ.get("FLOWCHECK_OUT")
    if out:
        os.makedirs(os.path.dirname(out), exist_ok=True); json.dump(flags, open(out, "w"), indent=1)
    from collections import Counter
    print("FLOWCHECK", name, len(flags), dict(Counter(x["kind"] for x in flags)), flush=True)
    return flags
