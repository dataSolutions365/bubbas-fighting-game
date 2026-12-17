"""Planted feet stay planted. For each fighter's feet, a two-bone IK on the leg is baked frame by frame:

  - while the clip has the foot down (ankle within 4 cm of its planted height above the floor, found by a ray down
    onto the floor mesh), its target stays where the foot landed, so moving the body over it (a lunge, a stagger,
    a shove, walking faster than the clip's stride) can't make it slide;
  - if the body moves more than 15 cm off a locked foot, the foot steps: it lifts and moves to where the clip
    would put it four frames later, over four frames;
  - when the clip lifts the foot, the lock lets go over three frames and the leg is the clip's own again;
  - in flights, throws, flips and holds (and for a fighter that floats by design) the legs are left alone.

lock(fighter, f0, f1, free) bakes it; it returns the frames each foot planted (for dust and camera shake)."""
import bpy, math
from mathutils import Vector
from flowcheck import _ground, _floor_objs, _top, _is, AIR
from film_lib import _fcurves

LIFT, STEP, REACH, LAND = 0.04, 4, 0.15, 3
STANCE = ("FightIdle", "Idle", "BoxIdle", "SwordGuard", "GuardBlock")   # guard stances: both feet stay down


def lock(f, f0, f1, free=()):
    sc = bpy.context.scene; floors = _floor_objs(); keep = sc.frame_current
    legs = [(s, f.find_bone(s + "Leg"), f.find_bone(s + "Foot")) for s in ("Left", "Right")]
    legs = [(s, l, ft) for s, l, ft in legs if l and ft]
    if not legs: return {}
    k_ = max(1.0, f.height / 1.8)
    LIFT_, REACH_ = 0.06 * k_, 0.15 * k_     # a foot this low is on the ground (wider than the checker's 4 cm, so
                                             # a foot skimming the floor is held and then stepped, never dragged)
    cons = {}
    for s, leg, ft in legs:
        e = bpy.data.objects.new(f.key + "_ik_" + s, None); sc.collection.objects.link(e)
        c = leg.constraints.new("IK"); c.target = e; c.chain_count = 2; c.use_tail = True; c.influence = 0.0
        # a guard's bounce lifts the hips past the leg's reach by a few cm: the leg may give 6% (not visible) so
        # the foot still stays down
        c.use_stretch = True
        for b in (leg, leg.parent):
            if b is not None: b.ik_stretch = 0.06
        cons[s] = (e, c)
    def isfree(t): return any(a <= t <= b for a, b in free) or _is(_top(f, t), AIR)
    # 1. the clip's own ankle path (IK off)
    nat = {s: {} for s, _, _ in legs}; gnd = {s: {} for s, _, _ in legs}
    rootz = {}
    for t in range(f0, f1 + 5):
        sc.frame_set(t); rootz[t] = f.arm.matrix_world.translation.z
        for s, leg, ft in legs:
            w = f.arm.matrix_world @ ft.head; nat[s][t] = w; gnd[s][t] = _ground(w, floors)
    plants = {s: [] for s, _, _ in legs}
    stepping = set()     # frames a foot is in the air for a step: the other foot waits (never both up at once)
    for s, leg, ft in legs:
        hs = sorted(nat[s][t].z - gnd[s][t] for t in range(f0, f1 + 1) if not isfree(t))
        if not hs: continue
        base = hs[len(hs) // 10]
        e, c = cons[s]
        L = None; step = None; rel = None
        for t in range(f0, f1 + 1):
            N = nat[s][t]; h = N.z - gnd[s][t] - base
            tgt, inf = N.copy(), 0.0
            if isfree(t) or rootz[t] > 0.5:
                L = None; step = None; rel = None
            elif h < (0.2 * k_ if _is(_top(f, t), STANCE) else LIFT_):
                stance = _is(_top(f, t), STANCE)
                if L is None:
                    L = N.copy(); plants[s].append(t)
                    if stance: L.z = gnd[s][t] + base      # a guard starts with the foot on the ground
                if step is None and Vector((N.x - L.x, N.y - L.y)).length > REACH_ \
                        and not any(u in stepping for u in range(t, t + STEP + 1)):
                    P1 = nat[s].get(t + STEP, N).copy(); step = (t, L.copy(), P1)
                    stepping.update(range(t, t + STEP + 1))
                if step:
                    k = (t - step[0]) / STEP
                    tgt = step[1].lerp(step[2], k); tgt.z = max(N.z, step[1].z) + 0.11 * k_ * math.sin(math.pi * k); inf = 1.0
                    if k >= 1: L = step[2].copy(); step = None; plants[s].append(t)
                else:
                    tgt = Vector((L.x, L.y, gnd[s][t] + base if stance else N.z)); inf = 1.0   # in a guard: down
                rel = None
            else:
                if L is not None: rel = (t, L.copy()); L = None; step = None
                if rel and t - rel[0] < LAND:
                    k = (t - rel[0] + 1) / LAND; tgt = rel[1].lerp(N, k); tgt.z = max(tgt.z, N.z); inf = 1.0 - k * 0.999
            e.location = tgt; e.keyframe_insert("location", frame=t)
            c.influence = inf; c.keyframe_insert("influence", frame=t)
        for fc in _fcurves(e.animation_data.action):
            for kp in fc.keyframe_points: kp.interpolation = "LINEAR"
    sc.frame_set(keep)
    return plants
