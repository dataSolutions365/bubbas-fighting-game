# Step 2 for the dino: skeleton, skin weights, every move, and the game FBX.
#   blender -b --python 2_dino_rig_moves.py -- <dino_clean.blend from step 1> <out Dino.fbx> [preview folder] [clip,clip,...]
# Mixamo can't be used (he isn't shaped like a person), so the skeleton is made here and every move
# is keyframed below. Bones use the same names as the other fighters (Hips, Spine1, Spine2, Neck, Head,
# LeftArm, LeftForeArm, LeftHand, LeftUpLeg, LeftLeg, LeftFoot ...) so the game's aiming, reach and
# foot-on-floor code works unchanged. Extra bones: Jaw (lower jaw), Tail1-6, HornTip (where the beam
# starts, not skinned).
# Another dino-shaped model (Intaragias): set DINO_FIT to a JSON file with "mesh" (object name), "J" (the joints,
# same layout as below), "loc_scale" (hip moves in metres are scaled by it), and "jaw": [ay, by, az, bz, ax] to map
# the jaw/mouth cut-out (written for this dino) onto the other head: y_old = (y - by) / ay, z_old = (z - bz) / az + 1.16,
# x_old = x / ax. DINO_TALL (JSON pose, {} for none) replaces the standing-taller fix below.
# With a preview folder, it also renders the key frames of each clip there (side and front view) to check
# the moves (DINO_CLOSE=1: a close-up of the head instead, for the bites).
# Moves are written frame by frame with easing curves (wind-ups settle, strikes speed up into the hit,
# the jaw snaps shut in the last frame), and the tail and claws are springs that trail and swing through.
import bpy, sys, math, os
from mathutils import Vector, Euler, Quaternion, Matrix

args = sys.argv[sys.argv.index('--') + 1:]
src, dst = args[0], args[1]
preview = args[2] if len(args) > 2 else None
only = set(args[3].split(',')) if len(args) > 3 else None
bpy.ops.wm.open_mainfile(filepath=src)
import json as _json0
FIT = _json0.load(open(os.environ['DINO_FIT'])) if 'DINO_FIT' in os.environ else {}
mesh = bpy.data.objects[FIT.get('mesh', 'Dino')]
LOC_S = FIT.get('loc_scale', 1.0)
FPS = 30
bpy.context.scene.render.fps = FPS

# ------------------------------------------------------------------ skeleton
# Blender axes for this model: -Y = forward (where he looks), +X = his left, +Z = up.
J = {  # bone: (head, tail, parent)
    'Hips':          ((0, 0.12, 0.72), (0, 0.02, 0.80), None),
    'Spine':         ((0, 0.02, 0.80), (0, -0.10, 0.87), 'Hips'),
    'Spine1':        ((0, -0.10, 0.87), (0, -0.22, 0.95), 'Spine'),
    'Spine2':        ((0, -0.22, 0.95), (0, -0.34, 1.06), 'Spine1'),
    'Neck':          ((0, -0.34, 1.06), (0, -0.46, 1.19), 'Spine2'),
    'Head':          ((0, -0.46, 1.19), (0, -0.93, 1.27), 'Neck'),
    'Jaw':           ((0, -0.57, 1.15), (0, -0.91, 1.07), 'Head'),
    'HornTip':       ((0, -0.58, 1.70), (0, -0.585, 1.76), 'Head'),
    'LeftShoulder':  ((0.10, -0.30, 1.00), (0.31, -0.38, 0.97), 'Spine2'),
    'LeftArm':       ((0.31, -0.38, 0.97), (0.53, -0.36, 0.73), 'LeftShoulder'),
    'LeftForeArm':   ((0.53, -0.36, 0.73), (0.64, -0.50, 0.52), 'LeftArm'),
    'LeftHand':      ((0.64, -0.50, 0.52), (0.72, -0.62, 0.36), 'LeftForeArm'),
    'LeftUpLeg':     ((0.20, 0.03, 0.72), (0.28, -0.16, 0.44), 'Hips'),
    'LeftLeg':       ((0.28, -0.16, 0.44), (0.33, -0.10, 0.16), 'LeftUpLeg'),
    'LeftFoot':      ((0.33, -0.10, 0.16), (0.40, -0.38, 0.05), 'LeftLeg'),
    'LeftToeBase':   ((0.40, -0.38, 0.05), (0.44, -0.62, 0.03), 'LeftFoot'),
    'Tail1':         ((0, 0.14, 0.70), (0, 0.28, 0.65), 'Hips'),
    'Tail2':         ((0, 0.28, 0.65), (0, 0.42, 0.57), 'Tail1'),
    'Tail3':         ((0, 0.42, 0.57), (0, 0.56, 0.48), 'Tail2'),
    'Tail4':         ((0, 0.56, 0.48), (0, 0.70, 0.39), 'Tail3'),
    'Tail5':         ((0, 0.70, 0.39), (0, 0.83, 0.31), 'Tail4'),
    'Tail6':         ((0, 0.83, 0.31), (0, 0.96, 0.23), 'Tail5'),
}
if 'J' in FIT: J = {k: (tuple(v[0]), tuple(v[1]), v[2]) for k, v in FIT['J'].items()}
for n in list(J):
    if n.startswith('Left'):
        h, t, p = J[n]
        J['Right' + n[4:]] = ((-h[0], h[1], h[2]), (-t[0], t[1], t[2]), p.replace('Left', 'Right') if p.startswith('Left') else p)

arm_data = bpy.data.armatures.new('Armature')
arm = bpy.data.objects.new('Armature', arm_data)
bpy.context.scene.collection.objects.link(arm)
bpy.context.view_layer.objects.active = arm
bpy.ops.object.mode_set(mode='EDIT')
for n, (h, t, p) in J.items():
    b = arm_data.edit_bones.new(n)
    b.head, b.tail = Vector(h), Vector(t)
    b.roll = 0
for n, (h, t, p) in J.items():
    if p:
        b = arm_data.edit_bones[n]
        b.parent = arm_data.edit_bones[p]
        b.use_connect = False
bpy.ops.object.mode_set(mode='OBJECT')
arm_data.bones['HornTip'].use_deform = False

# ------------------------------------------------------------------ skin
for o in bpy.context.selected_objects: o.select_set(False)
mesh.select_set(True); arm.select_set(True)
bpy.context.view_layer.objects.active = arm
bpy.ops.object.parent_set(type='ARMATURE_AUTO')
unweighted = sum(1 for v in mesh.data.vertices if not any(g.weight > 0.001 for g in v.groups))
print('DINO: verts without weights', unweighted, 'of', len(mesh.data.vertices))
if unweighted > 0:
    # heat weighting can miss bits (spikes); give those to the closest bone
    import mathutils
    segs = [(b.name, b.head_local, b.tail_local) for b in arm_data.bones if b.use_deform]
    for v in mesh.data.vertices:
        if any(g.weight > 0.001 for g in v.groups): continue
        best = min(segs, key=lambda s: (mathutils.geometry.intersect_point_line(v.co, s[1], s[2])[0] - v.co).length
                   if 0 <= mathutils.geometry.intersect_point_line(v.co, s[1], s[2])[1] <= 1 else min((v.co - s[1]).length, (v.co - s[2]).length))
        vg = mesh.vertex_groups.get(best[0]) or mesh.vertex_groups.new(name=best[0])
        vg.add([v.index], 1.0, 'REPLACE')

# The lower jaw goes with the Jaw bone only, the snout and upper teeth with the Head only.
# (Heat weights blur it across the open mouth.) The upper teeth hang down past the mouth line and the
# lower teeth stick up past it, so height alone can't tell them apart: near the line, each point goes
# with the side it is closer to when walking over the surface (a tooth tip is close to its own gum and
# far from the other jaw), so the teeth stay whole and sharp when the mouth opens wide.
import heapq
hinge = Vector((0, -0.57, 1.16))
jg, hg = mesh.vertex_groups['Jaw'], mesh.vertex_groups['Head']
mverts = mesh.data.vertices
_ay, _by, _az, _bz, _ax = FIT.get('jaw', [1, 0, 1, 1.16, 1])
MC = [Vector((v.co.x / _ax, (v.co.y - _by) / _ay, (v.co.z - _bz) / _az + 1.16)) for v in mverts]   # positions in this dino's frame
def mouth_line(p): return 1.16 + (p.y - hinge.y) * 0.05   # from the hinge down to the front of the snout
region = {v.index for v in mverts if MC[v.index].y < -0.5 and 0.9 < MC[v.index].z < 1.32 and abs(MC[v.index].x) < 0.22}
nbr = {i: [] for i in region}
for e in mesh.data.edges:
    a, b = e.vertices
    if a in region and b in region:
        d = (MC[a] - MC[b]).length
        nbr[a].append((b, d)); nbr[b].append((a, d))
BAND = 0.075
def walk(seeds):
    dist = {i: 0.0 for i in seeds}
    q = [(0.0, i) for i in seeds]
    while q:
        d, i = heapq.heappop(q)
        if d > dist.get(i, 9e9): continue
        for j, l in nbr[i]:
            if d + l < dist.get(j, 9e9):
                dist[j] = d + l; heapq.heappush(q, (d + l, j))
    return dist
dH = walk([i for i in region if MC[i].z > mouth_line(MC[i]) + BAND])
dJ = walk([i for i in region if MC[i].z < mouth_line(MC[i]) - BAND])
for i in region:
    p = MC[i]
    if p.y > -0.55 or p.z > 1.25 or p.z < 0.95 or abs(p.x) > 0.2: continue
    line = mouth_line(p)
    if p.z > line + BAND: w = 0.0
    elif p.z < line - BAND: w = 1.0
    else:
        h, j = dH.get(i, 9e9), dJ.get(i, 9e9)
        r = h / max(1e-6, h + j)                     # 0 = right by the snout, 1 = right by the jaw
        r = max(0.0, min(1.0, (r - 0.35) / 0.3))
        w = r * r * (3 - 2 * r)
    if p.y > -0.62: w *= (-0.55 - p.y) / 0.07         # blend into the head at the hinge
    for g in list(mverts[i].groups):
        if mesh.vertex_groups[g.group].name not in ('Jaw', 'Head'):
            mesh.vertex_groups[g.group].remove([i])
    jg.add([i], w, 'REPLACE'); hg.add([i], 1 - w, 'REPLACE')


# ------------------------------------------------------------------ posing helpers
# A pose is {bone: (x, y, z) degrees}: turns about the model's own axes (X = pitch, nose down for +;
# Y = roll; Z = turn to his left for +), relative to the parent. "Arm" etc. without Left/Right
# means both sides, mirrored. '_loc' moves the hips (metres, model axes).
SIDED = ('Shoulder', 'Arm', 'ForeArm', 'Hand', 'UpLeg', 'Leg', 'Foot', 'ToeBase')
rest_q = {b.name: b.matrix_local.to_quaternion() for b in arm_data.bones}

def expand(pose):
    out = {}
    for k, v in pose.items():
        if k in SIDED:
            out.setdefault('Left' + k, v)
            out.setdefault('Right' + k, (v[0], -v[1], -v[2]))
        elif k.startswith('L_') or k.startswith('R_'):
            out['Left' + k[2:] if k[0] == 'L' else 'Right' + k[2:]] = v if k[0] == 'L' else (v[0], -v[1], -v[2])
        else:
            out[k] = v
    return out

def mix(*poses):
    """Later poses replace bones of earlier ones."""
    out = {}
    for p in poses: out.update(expand(p))
    return out

def add(base, *deltas):
    """Later poses are added on top of the first one (so a move keeps the stance it starts from)."""
    out = dict(expand(base))
    for d in deltas:
        for k, v in expand(d).items():
            out[k] = tuple(a + b for a, b in zip(out.get(k, (0, 0, 0)), v))
    return out

def lerp(a, b, t):
    a, b = expand(a), expand(b)
    out = {}
    for k in set(a) | set(b):
        va, vb = a.get(k, (0, 0, 0)), b.get(k, (0, 0, 0))
        out[k] = tuple(x + (y - x) * t for x, y in zip(va, vb))
    return out

def scaled(pose, s):
    return {k: tuple(x * s for x in v) for k, v in expand(pose).items()}

# He stands taller than the scan: legs straighter, chest and head up. Added on top of every pose
# (so each move keeps its own shape), and the hips go up so the feet stay on the floor.
import json as _json, os as _os
TALL = _json.loads(_os.environ['DINO_TALL']) if 'DINO_TALL' in _os.environ else {
    '_loc': (0, 0, 0.05), 'Hips': (-12, 0, 0), 'Spine1': (-5, 0, 0), 'Spine2': (-3, 0, 0), 'Neck': (-4, 0, 0), 'Head': (24, 0, 0),
    'UpLeg': (55, 0, 0), 'Leg': (-60, 0, 0), 'Foot': (5, 0, 0), 'Tail1': (12, 0, 0)}
TALL_X = expand(TALL)

def apply(pose, frame, last):
    pose = dict(pose)
    for k, v in TALL_X.items():
        pose[k] = tuple(a + b for a, b in zip(pose.get(k, (0, 0, 0)), v))
    # the fit file can curve the tail up a little in every pose (Intaragias: his scan's tail droops to the floor)
    for k, v in FIT.get('tail_lift', {}).items():
        pose[k] = tuple(a + b for a, b in zip(pose.get(k, (0, 0, 0)), v))
    for pb in arm.pose.bones:
        pb.rotation_mode = 'QUATERNION'
        r = pose.get(pb.name, (0, 0, 0))
        q_arm = Euler([math.radians(a) for a in r], 'XYZ').to_quaternion()
        rq = rest_q[pb.name]
        q = rq.inverted() @ q_arm @ rq
        if pb.name in last and last[pb.name].dot(q) < 0: q = -q
        last[pb.name] = q
        pb.rotation_quaternion = q
        pb.keyframe_insert('rotation_quaternion', frame=frame)
        loc = Vector(pose.get('_loc', (0, 0, 0))) * LOC_S if pb.name == 'Hips' else Vector()
        pb.location = rq.inverted() @ loc
        pb.keyframe_insert('location', frame=frame)

# ------------------------------------------------------------------ timing
# Every move is written out frame by frame (30 a second). Between two keys the pose follows an
# easing curve, chosen per key (the curve used to arrive at that key):
#   'io'   slow out, slow in (default)       'out'  fast start, settles into the key (wind-ups, recoils)
#   'in'   speeds up into the key (strikes) 'hit'  like 'in' but a bit softer
#   'snap' stays put, then shuts in the last frame (the jaw closing on a bite)
#   'back' goes a little past the key and comes back (overshoot)     'lin' straight
# A key can also give single bones their own curve: (frame, pose, 'in', {'Jaw': 'snap'}).
# On top of the keys, clip() adds overlapping motion: the neck and head move a frame or so ahead of
# the body, and the tail and claws are springs that trail behind, swing past and settle.
EASES = {
    'lin': lambda t: t,
    'io': lambda t: t * t * (3 - 2 * t),
    'out': lambda t: 1 - (1 - t) ** 3,
    'in': lambda t: t ** 3,
    'hit': lambda t: t ** 2,
    'snap': lambda t: t ** 4,
    'back': lambda t: 1 + 2.70158 * (t - 1) ** 3 + 1.70158 * (t - 1) ** 2,
}

def norm_keys(keys):
    out = {}
    for k in keys:
        f, p = k[0], k[1]
        e = k[2] if len(k) > 2 else 'io'
        be = expand(k[3]) if len(k) > 3 else {}
        out[f] = (f, expand(p), e, be)
    return [out[f] for f in sorted(out)]

def sample(keys, f, loop):
    F0, F1 = keys[0][0], keys[-1][0]
    if loop and F1 > F0: f = F0 + (f - F0) % (F1 - F0)
    f = min(max(f, F0), F1)
    if f <= F0: return dict(keys[0][1])
    for i in range(1, len(keys)):
        if f <= keys[i][0]:
            f0, a, _, _ = keys[i - 1]
            f1, b, e, be = keys[i]
            t = (f - f0) / max(1e-6, f1 - f0)
            et = EASES[e](t)
            out = {}
            for k in set(a) | set(b):
                va, vb = a.get(k, (0, 0, 0)), b.get(k, (0, 0, 0))
                tt = EASES[be[k]](t) if k in be else et
                out[k] = tuple(x + (y - x) * tt for x, y in zip(va, vb))
            return out
    return dict(keys[-1][1])

def spring(target, hz, zeta, loop):
    """A damped spring that chases the target values frame by frame (lags, swings past, settles)."""
    w = 2 * math.pi * hz
    sub = 4
    dt = 1.0 / FPS / sub
    seq = target[:-1] if loop and len(target) > 1 else target
    x, v = seq[0], 0.0
    out = list(seq)
    for rep in range(3 if loop else 1):
        for i, tg in enumerate(seq):
            for _ in range(sub):
                a = w * w * (tg - x) - 2 * zeta * w * v
                v += a * dt
                x += v * dt
            out[i] = x
    if loop and len(target) > 1: out.append(out[0])
    return out

TAIL = ['Tail1', 'Tail2', 'Tail3', 'Tail4', 'Tail5', 'Tail6']
TAIL_HZ = [5.0, 4.3, 3.7, 3.2, 2.8, 2.5]

def chain_follow(poses, root, chain, hzs, zeta, loop, axes=(0, 2), limit=28.0, extra=None):
    """Makes a chain of bones trail behind its root: each bone's angle (added up from the root) is a
    spring, looser further down the chain, so a turn of the body whips along the tail."""
    n = len(poses)
    for ax in axes:
        base = [p.get(root, (0, 0, 0))[ax] for p in poses]
        cum, run = [], base[:]
        for b in chain:
            run = [r + p.get(b, (0, 0, 0))[ax] for r, p in zip(run, poses)]
            cum.append(run)
        off = extra(ax) if extra else [0.0] * n
        filt = [spring([c + o for c, o in zip(cum[i], off)], hzs[i], zeta, loop) for i in range(len(chain))]
        for i, b in enumerate(chain):
            prev = base if i == 0 else filt[i - 1]
            for f in range(n):
                want = poses[f].get(b, (0, 0, 0))
                local = filt[i][f] - prev[f]
                local = want[ax] + max(-limit, min(limit, local - want[ax]))
                v = list(want); v[ax] = local
                poses[f][b] = tuple(v)

def secondary(poses, loop):
    n = len(poses)
    # Tail: trails behind the hips, droops when he goes up and whips up when he comes down.
    z = [p.get('_loc', (0, 0, 0))[2] for p in poses]
    def vert(ax):
        if ax != 0: return [0.0] * n
        out = []
        for f in range(n):
            a, b = (f - 1) % n if loop else max(0, f - 1), (f + 1) % n if loop else min(n - 1, f + 1)
            vz = (z[b] - z[a]) * FPS / max(1, (b - a) if not loop else 2)
            out.append(max(-25.0, min(25.0, -vz * 14.0)))
        return out
    chain_follow(poses, 'Hips', TAIL, TAIL_HZ, 0.42, loop, extra=vert)
    # Claws: the forearms and hands drag behind the upper arm and swing through.
    for s in ('Left', 'Right'):
        chain_follow(poses, s + 'Arm', [s + 'ForeArm', s + 'Hand'], [6.5, 5.0], 0.5, loop, axes=(0, 1, 2), limit=18.0)

# The tail never goes under the floor (Intaragias's tail is longer than he is tall: when a heavy move drops
# his hips or throws his body forward it sank through the floor). With "tail_floor" in the fit file (a height,
# in the model's units), every keyed frame is checked from the root of the tail to the tip, and a joint whose end
# would be lower turns up, round the level line across it, until the end is on that height.
TAIL_FLOOR = FIT.get('tail_floor')
def clamp_tail(f0, f1):
    sc = bpy.context.scene; mw = arm.matrix_world; mwi = mw.inverted(); fixed = 0
    mesh.hide_viewport = True   # only the bones are needed: much quicker
    prev = {}
    for f in range(f0, f1 + 1):
        sc.frame_set(f)
        for b in TAIL:
            pb = arm.pose.bones.get(b)
            if pb is None: continue
            bpy.context.view_layer.update()
            head = mw @ pb.head; end = mw @ pb.tail
            if end.z < TAIL_FLOOR:
                seg = end - head; L = seg.length
                axis = seg.cross(Vector((0, 0, 1)))
                if L > 1e-5 and axis.length > 1e-6:
                    want = math.asin(max(-1, min(1, (TAIL_FLOOR - head.z) / L)))
                    now = math.asin(max(-1, min(1, seg.z / L)))
                    R = Matrix.Rotation(want - now, 4, axis.normalized())
                    Mw = mw @ pb.matrix
                    Mw = Matrix.Translation(head) @ R @ Matrix.Translation(-head) @ Mw
                    pb.matrix = mwi @ Mw
                    fixed += 1
            q = pb.rotation_quaternion.copy()
            if b in prev and prev[b].dot(q) < 0: q = -q
            prev[b] = q; pb.rotation_quaternion = q
            pb.keyframe_insert('rotation_quaternion', frame=f)
    mesh.hide_viewport = False
    return fixed

bpy.context.preferences.edit.keyframe_new_interpolation_type = 'LINEAR'  # every frame is keyed
CLIPS = {}
CLIP_KEYS = {}
LEAD = {'Neck': 1.0, 'Head': 1.5}
def clip(name, keys, loop=False, lead=True, follow=True):
    """keys: [(frame, pose[, ease[, {bone: ease}]])], frames at 30 per second. loop: the last key repeats the first.
    lead: the neck and head move a little ahead of the body (attacks). follow: springy tail and claws."""
    if only and name not in only: return
    keys = norm_keys(keys)
    F0, F1 = keys[0][0], keys[-1][0]
    poses = []
    for f in range(F0, F1 + 1):
        p = sample(keys, f, loop)
        if lead:
            for b, d in LEAD.items():
                p[b] = sample(keys, f + d, loop).get(b, (0, 0, 0))
        poses.append(p)
    if follow: secondary(poses, loop)
    act = bpy.data.actions.new(name); act.use_fake_user = True
    arm.animation_data_create(); arm.animation_data.action = act
    last = {}
    for i, p in enumerate(poses): apply(p, F0 + i + 1, last)
    if TAIL_FLOOR is not None:
        n = clamp_tail(F0 + 1, F0 + len(poses))
        if n: print('DINO: %s tail kept above the floor on %d joints' % (name, n))
    CLIPS[name] = act
    CLIP_KEYS[name] = [k[0] for k in keys]

def alias(new, old):
    if old in CLIPS and (not only or new in only):
        a = CLIPS[old].copy(); a.name = new; a.use_fake_user = True; CLIPS[new] = a
        CLIP_KEYS[new] = CLIP_KEYS[old]

def every_frame(f0, f1, fn):
    """Keys on every frame from f0 to f1, made by fn(t) with t going 0 to 1 (for flips and waves)."""
    return [(f, fn((f - f0) / max(1, f1 - f0)), 'lin') for f in range(f0, f1 + 1)]

def turned(pose, x=0, z=0):
    """The same pose after a full flip (x) or spin (z): keeps the angle counting up so it doesn't spin back."""
    return add(pose, {'Hips': (x, 0, z)})

# ------------------------------------------------------------------ poses
TAIL_UP = {'Tail1': (8, 0, 0), 'Tail2': (6, 0, 0), 'Tail3': (5, 0, 0), 'Tail4': (5, 0, 0)}
def tail_sway(a, up=0):
    return {'Tail1': (up, 0, a * 0.4), 'Tail2': (up * 0.6, 0, a * 0.6), 'Tail3': (0, 0, a * 0.8), 'Tail4': (0, 0, a), 'Tail5': (0, 0, a * 1.1), 'Tail6': (0, 0, a * 1.2)}
TAIL_HIGH = {'Tail1': (25, 0, 0), 'Tail2': (25, 0, 0), 'Tail3': (20, 0, 0), 'Tail4': (15, 0, 0), 'Tail5': (10, 0, 0), 'Tail6': (10, 0, 0)}
TAIL_SLAM = {'Tail1': (-15, 0, 0), 'Tail2': (-20, 0, 0), 'Tail3': (-20, 0, 0), 'Tail4': (-15, 0, 0), 'Tail5': (-10, 0, 0), 'Tail6': (-5, 0, 0)}

STAND = mix({'Spine2': (-4, 0, 0), 'Neck': (-6, 0, 0), 'Head': (4, 0, 0), 'Jaw': (6, 0, 0),
             'Arm': (-10, 6, 0), 'ForeArm': (-10, 0, 0), 'Hand': (-5, 0, 0)}, tail_sway(0, 4))
# fight stance: lower, claws up and forward, head down a little and glaring
GUARD = mix(STAND, {'_loc': (0, 0, -0.05), 'Hips': (4, 0, 0), 'Spine1': (3, 0, 0), 'Neck': (2, 0, 0), 'Head': (-6, 0, 0),
                    'Arm': (-35, 10, 0), 'ForeArm': (-45, 0, 0), 'Hand': (-20, 0, 0),
                    'UpLeg': (-12, 0, 0), 'Leg': (18, 0, 0), 'Foot': (-6, 0, 0), 'Jaw': (10, 0, 0)})
BLOCK = mix(GUARD, {'Arm': (-55, -10, -15), 'ForeArm': (-70, 0, -20), 'Hand': (-30, 0, 0), 'Neck': (12, 0, 0), 'Head': (12, 0, 0), 'Jaw': (2, 0, 0)})

def legs(a, lift_l=0, lift_r=0):
    """Walking legs: a = how far the left thigh is forward (degrees), the right does the opposite."""
    return {'L_UpLeg': (-a - lift_l, 0, 0), 'L_Leg': (lift_l * 1.6, 0, 0), 'L_Foot': (a * 0.5 - lift_l * 0.5, 0, 0),
            'R_UpLeg': (a - lift_r, 0, 0), 'R_Leg': (lift_r * 1.6, 0, 0), 'R_Foot': (-a * 0.5 - lift_r * 0.5, 0, 0)}

def wave(t, cycles=1, phase=0.0):
    return math.sin((t * cycles + phase) * 2 * math.pi)

# ------------------------------------------------------------------ the moves
# Standing still: breathing (chest rises, jaw parts a little), a slow sway, the tail drifting.
def idle(t):
    b, s, c = wave(t, 2), wave(t), wave(t, 1, 0.25)
    return add(STAND, {'_loc': (0.006 * s, 0, 0.008 * b), 'Hips': (0, 0, 2.5 * s), 'Spine1': (-1.2 * b, 0, 0), 'Spine2': (-1.6 * b, 0, -1.2 * s),
                       'Neck': (1.0 * b, 0, -1.0 * s), 'Head': (0.6 * b, 1.5 * c, 2.5 * c), 'Jaw': (2 + 2 * b, 0, 0),
                       'Arm': (-2 * b, 1.5 * b, 0), 'ForeArm': (-3 * b, 0, 0), 'Hand': (-2 * b, 0, 0)}, tail_sway(6 * c, 1.5 * b))
clip('Idle', every_frame(0, 90, idle), loop=True)
alias('FightIdle', 'Idle')
# Fight stance: bouncing a little on his legs, claws flexing, glaring, tail swishing.
def box_idle(t):
    b, s, c = wave(t, 2), wave(t), wave(t, 1, 0.25)
    d = 0.5 - 0.5 * b  # 0 up, 1 down
    return add(GUARD, {'_loc': (0.008 * s, 0, -0.022 * d), 'Hips': (1.5 * d, 0, 3 * s), 'UpLeg': (-6 * d, 0, 0), 'Leg': (10 * d, 0, 0), 'Foot': (-4 * d, 0, 0),
                       'Spine1': (-1.5 * b, 0, 0), 'Spine2': (-2 * b, 0, -2 * s), 'Neck': (2 * d, 0, -1.5 * s), 'Head': (-1.5 * d, 0, 3 * c),
                       'Jaw': (3 + 3 * b, 0, 0), 'Arm': (-4 * b, 2 * c, 0), 'ForeArm': (-5 * b, 0, 0), 'Hand': (-8 * b, 0, 0)}, tail_sway(9 * c, 2 * b))
clip('BoxIdle', every_frame(0, 60, box_idle), loop=True)

# Walk: 32 frames, two steps. Run: 20 frames. The hips sway and roll over the standing leg, the
# shoulders turn against the hips, the head stays level.
def walk(name, frames, a, lean, bob, lift, arms):
    q = frames // 4
    base = add(GUARD, {'Hips': (lean, 0, 0), 'Neck': (-lean * 0.6, 0, 0), 'Head': (-lean * 0.4, 0, 0)})
    def k(i, s, hz, liftl, liftr, sway, roll):
        return (i, add(base, legs(s, liftl, liftr), {'_loc': (roll * 0.002, 0, hz), 'Hips': (0, roll, -s * 0.3), 'Spine2': (0, -roll * 0.5, s * 0.35),
                                                     'Neck': (abs(s) * 0.1, 0, s * 0.1),
                                                     'L_Arm': (s * arms, 0, 0), 'R_Arm': (-s * arms, 0, 0)}, tail_sway(sway, 0)))
    clip(name, [k(0, a, -bob, 0, 0, 6, 0), k(q, 0, bob, 0, lift, 0, 4), k(2 * q, -a, -bob, 0, 0, -6, 0),
                k(3 * q, 0, bob, lift, 0, 0, -4), k(4 * q, a, -bob, 0, 0, 6, 0)], loop=True)
walk('GorillaWalk', 32, 24, 4, 0.025, 30, 0.3)
alias('Walk', 'GorillaWalk')
walk('GorillaRun', 20, 38, 14, 0.06, 45, 0.6)
alias('RunArc', 'GorillaRun')

DIZZY = mix(STAND, {'Arm': (-5, 15, 0), 'ForeArm': (-5, 0, 0), 'Jaw': (25, 0, 0)})
clip('Dizzy', [(0, mix(DIZZY, {'Spine1': (0, 8, 0), 'Head': (0, 15, 10)})),
               (20, mix(DIZZY, {'Spine1': (4, 0, 6), 'Head': (12, 0, 15)})),
               (40, mix(DIZZY, {'Spine1': (0, -8, 0), 'Head': (0, -15, -10)})),
               (60, mix(DIZZY, {'Spine1': (4, 0, -6), 'Head': (12, 0, -15)})),
               (80, mix(DIZZY, {'Spine1': (0, 8, 0), 'Head': (0, 15, 10)}))], loop=True, lead=False)

clip('GuardBlock', [(0, GUARD), (5, add(BLOCK, {'_loc': (0, 0.03, -0.01)}), 'out'), (9, BLOCK, 'io'), (24, add(BLOCK, {'_loc': (0, 0, -0.02)}))], lead=False)

# Claw swipes: shoulders wind away, the claw whips across (fast into the hit frame), the body
# follows through past it, then settles back. hit = the frame the claw passes in front of him.
def swipe(name, side, frames, hit, low=False, big=False):
    S, O = ('L_', 'R_') if side == 'L' else ('R_', 'L_')
    turn = 1 if side == 'L' else -1          # winding up turns the shoulders away from the swiping arm
    dip = 14 if low else 0
    wind = mix(GUARD, {'_loc': (0, 0.03, 0), 'Spine1': (dip * 0.5, 0, 14 * turn), 'Spine2': (dip * 0.5, 0, 12 * turn), 'Hips': (0, 0, 4 * turn),
                       S + 'Arm': (-80 if not low else -40, -60 if big else -45, 10), S + 'ForeArm': (-35, 0, 0), S + 'Hand': (-40, 0, 0),
                       'Neck': (4, 0, -4 * turn), 'Head': (-2, 0, -6 * turn), 'Jaw': (16, 0, 0)})
    strike = mix(GUARD, {'_loc': (0, -0.05, -0.01), 'Spine1': (dip, 0, -18 * turn), 'Spine2': (dip * 0.6, 0, -14 * turn), 'Hips': (dip * 0.4, 0, -6 * turn),
                         S + 'Arm': (-70 if not low else -35, 25, -35 * turn), S + 'ForeArm': (-30 if not low else -10, 0, -20 * turn), S + 'Hand': (10, 0, 0),
                         O + 'Arm': (-20, 15, 0), 'Neck': (6, 0, 6 * turn), 'Head': (4, 0, 8 * turn), 'Jaw': (30, 0, 0)})
    follow = mix(GUARD, {'_loc': (0, -0.06, -0.02), 'Spine1': (dip, 0, -27 * turn), 'Spine2': (dip * 0.6, 0, -19 * turn), 'Hips': (dip * 0.4, 0, -10 * turn),
                         S + 'Arm': (-25 if not low else -8, 50, -60 * turn), S + 'ForeArm': (-12, 0, -10 * turn), S + 'Hand': (25, 0, 0),
                         O + 'Arm': (-25, 15, 0), 'Head': (6, 0, 10 * turn), 'Jaw': (24, 0, 0)})
    w = max(2, int(round(hit * 0.6)))
    fo = hit + max(3, frames // 6)
    clip(name, [(0, GUARD), (w, wind, 'out'), (hit, strike, 'hit'), (fo, follow, 'out'), (frames, GUARD, 'io')])

swipe('Jab', 'L', 18, 9)
swipe('Cross', 'R', 18, 5)
swipe('ClawSwipe', 'R', 26, 9, big=True)
swipe('Hook', 'L', 24, 8, big=True)
swipe('BodyJab', 'L', 18, 10, low=True)
swipe('BodyCross', 'R', 20, 5, low=True)

# Both claws rake upward
RAKE_LOW = mix(GUARD, {'_loc': (0, 0, -0.1), 'Spine1': (14, 0, 0), 'Spine2': (10, 0, 0), 'Arm': (-5, -10, 0), 'ForeArm': (10, 0, 0), 'Hand': (10, 0, 0), 'Head': (8, 0, 0),
                       'UpLeg': (-20, 0, 0), 'Leg': (28, 0, 0)})
RAKE_HIGH = mix(GUARD, {'_loc': (0, -0.03, 0.04), 'Spine1': (-10, 0, 0), 'Spine2': (-12, 0, 0), 'Arm': (-120, 20, 0), 'ForeArm': (-30, 0, 0), 'Hand': (-30, 0, 0), 'Head': (-15, 0, 0), 'Jaw': (34, 0, 0)})
clip('Uppercut', [(0, GUARD), (6, RAKE_LOW, 'out'), (9, RAKE_HIGH, 'in'), (14, add(RAKE_HIGH, {'Arm': (-14, 5, 0), 'Spine2': (-3, 0, 0), '_loc': (0, 0, 0.01)}), 'out'), (30, GUARD)])

# ---- Bites. Read from the side: the head pulls back and up and the jaw drops WIDE open (teeth showing),
# a beat with the mouth open, then the head lunges forward and the jaw slams shut in the last frame
# (that frame is the hit: hitAt in GorillaArena.DinoMoves), a small recoil from the clamp.
BITE_PULL = add(GUARD, {'_loc': (0, 0.07, 0.02), 'Hips': (-4, 0, 0), 'Spine1': (-3, 0, 0), 'Spine2': (-8, 0, 0), 'Neck': (-26, 0, 0), 'Head': (-20, 0, 0), 'Jaw': (34, 0, 0),
                        'Arm': (14, 26, 0), 'ForeArm': (5, 0, 0), 'Hand': (-15, 0, 0), 'UpLeg': (-6, 0, 0), 'Leg': (10, 0, 0)}, {'Tail1': (6, 0, 0), 'Tail2': (4, 0, 0)})
BITE_WIDE = add(BITE_PULL, {'Jaw': (4, 0, 0), 'Neck': (-2, 0, 0), 'Head': (-3, 0, 0), '_loc': (0, 0.01, 0.005)})
BITE_SNAP = add(GUARD, {'_loc': (0, -0.2, -0.03), 'Hips': (8, 0, 0), 'Spine1': (6, 0, 0), 'Spine2': (2, 0, 0), 'Neck': (6, 0, 0), 'Head': (-6, 0, 0), 'Jaw': (-10, 0, 0),
                        'Arm': (12, 24, 0), 'ForeArm': (-15, 0, 0), 'Hand': (10, 0, 0),
                        'L_UpLeg': (-22, 0, 0), 'L_Leg': (18, 0, 0), 'R_UpLeg': (14, 0, 0), 'R_Leg': (6, 0, 0)})
BITE_CLAMP = add(BITE_SNAP, {'_loc': (0, 0.02, 0.01), 'Neck': (-4, 0, 0), 'Head': (-3, 0, 0)})
clip('PowerPunch', [(0, GUARD), (8, BITE_PULL, 'out'), (10, BITE_WIDE), (13, BITE_SNAP, 'in', {'Jaw': 'snap'}), (16, BITE_CLAMP, 'out'),
                    (20, add(BITE_CLAMP, {'Neck': (0, 0, 8), 'Head': (0, 6, 10)})), (32, GUARD)])
# Jaw Clamp Spin: the bite above, then he holds on and thrashes his head side to side (the game spins
# him round with them in his jaws), winds his head the other way and flings them off.
HOLD = add(BITE_SNAP, {'_loc': (0, 0.06, -0.02), 'Hips': (-6, 0, 0), 'Spine1': (-6, 0, 0), 'Neck': (-10, 0, 0), 'Arm': (2, 6, 0)}, TAIL_UP)
def thrash(sgn, k=1.0):
    return add(HOLD, {'Neck': (0, 0, 11 * sgn * k), 'Head': (0, 9 * sgn * k, 17 * sgn * k), 'Spine2': (0, 0, -5 * sgn * k), 'Spine1': (0, 0, -3 * sgn * k)})
FLING_WIND = add(HOLD, {'Neck': (0, 0, 22), 'Head': (0, 0, 16), 'Spine2': (0, 0, 10), 'Spine1': (0, 0, 6), 'Hips': (0, 0, 4)})
FLING = add(GUARD, {'Neck': (-22, 0, -30), 'Head': (-18, 0, -22), 'Jaw': (42, 0, 0), 'Spine2': (-8, 0, -18), 'Spine1': (0, 0, -10), 'Hips': (0, 0, -6), 'Arm': (-20, 30, 0)})
FLING_FOLLOW = add(FLING, {'Neck': (-4, 0, -8), 'Head': (-3, 0, -8), 'Spine2': (0, 0, -5)})
clip('JawClampSpin', [(0, GUARD), (8, BITE_PULL, 'out'), (11, BITE_WIDE), (14, BITE_SNAP, 'in', {'Jaw': 'snap'}), (17, BITE_CLAMP, 'out'),
                      (21, thrash(1, 0.8)), (25, thrash(-1)), (29, thrash(1)), (33, thrash(-1)), (37, thrash(1)), (41, thrash(-1, 0.7)),
                      (46, FLING_WIND), (50, FLING, 'in'), (55, FLING_FOLLOW, 'out'), (70, GUARD)])

# ---- Stomps with the big feet. Foot Stomp: weight onto the other leg, knee comes up high (he looks
# down at where it will land, arms out for balance, tail up), a beat at the top, then the foot drives
# straight down (fast into the hit frame), the whole body sinks into it and rebounds.
def stomp(name, side, frames, hit, size=1.0):
    S, O = ('L_', 'R_') if side == 'L' else ('R_', 'L_')
    sg = 1 if side == 'R' else -1      # shift the weight over the other leg (+X is his left)
    shift = add(GUARD, {'_loc': (0.03 * sg * size, 0.02, -0.02), 'Neck': (6, 0, 0), 'Head': (3, 0, 0), 'Jaw': (4, 0, 0)})
    lift = add(GUARD, {'_loc': (0.03 * sg * size, 0.06 * size, 0.05 * size), 'Hips': (-8 * size, 0, 0), 'Spine1': (-6 * size, 0, 0), 'Spine2': (-4, 0, 0),
                       'Neck': (12, 0, 0), 'Head': (10, 0, 0), 'Jaw': (14, 0, 0),
                       S + 'UpLeg': (-80 * size, 0, 0), S + 'Leg': (85 * size, 0, 0), S + 'Foot': (-25, 0, 0), O + 'UpLeg': (-6, 0, 0), O + 'Leg': (10, 0, 0),
                       'Arm': (-25, 30 * size, 0), 'ForeArm': (10, 0, 0)}, scaled(TAIL_UP, 2 * size))
    top = add(lift, {'_loc': (0, 0.005, 0.015 * size), S + 'UpLeg': (-5, 0, 0), S + 'Leg': (4, 0, 0)})
    down = add(GUARD, {'_loc': (0.0, -0.06, -0.08 * size), 'Hips': (2, 0, 0), 'Spine1': (4, 0, 0), 'Spine2': (2, 0, 0), 'Neck': (8, 0, 0), 'Head': (2, 0, 0), 'Jaw': (28, 0, 0),
                       S + 'UpLeg': (-40, 0, 0), S + 'Leg': (6, 0, 0), S + 'Foot': (16, 0, 0), O + 'UpLeg': (8, 0, 0), O + 'Leg': (14, 0, 0),
                       'Arm': (5, 18, 0), 'ForeArm': (-10, 0, 0)}, TAIL_SLAM)
    squash = add(down, {'_loc': (0, 0, -0.03 * size), 'Hips': (3, 0, 0), 'Spine2': (4, 0, 0), 'Neck': (6, 0, 0), O + 'Leg': (8, 0, 0), 'Jaw': (6, 0, 0)})
    grind = add(down, {'_loc': (0, 0, 0.01), 'Neck': (2, 0, 0)})
    s = frames / 36.0
    clip(name, [(0, GUARD), (round(4 * s), shift), (round(11 * s), lift, 'out'), (hit - 3, top), (hit, down, 'in'),
                (hit + 2, squash, 'out'), (hit + max(4, round(8 * s)), grind), (frames, GUARD)])
stomp('FootStomp', 'R', 36, 16)
alias('FrontKick', 'FootStomp')
stomp('KickFront', 'R', 22, 10, size=0.7)

# High kick: chamber the knee, shove the foot out at belly height, pull it back and plant it.
CHAMBER = add(GUARD, {'_loc': (-0.02, 0.06, 0.03), 'Hips': (-10, 0, 0), 'Spine1': (-6, 0, 0), 'Neck': (8, 0, 0), 'Head': (6, 0, 0), 'Jaw': (10, 0, 0),
                      'L_UpLeg': (-85, 0, 0), 'L_Leg': (95, 0, 0), 'L_Foot': (-20, 0, 0), 'R_Leg': (8, 0, 0), 'Arm': (-15, 25, 0)}, TAIL_UP)
EXTEND = add(GUARD, {'_loc': (-0.02, 0.0, 0.02), 'Hips': (-16, 0, 0), 'Spine1': (-8, 0, 0), 'Spine2': (-4, 0, 0), 'Neck': (12, 0, 0), 'Head': (8, 0, 0), 'Jaw': (24, 0, 0),
                     'L_UpLeg': (-80, 0, 0), 'L_Leg': (-10, 0, 0), 'L_Foot': (15, 0, 0), 'R_UpLeg': (6, 0, 0), 'R_Leg': (10, 0, 0), 'Arm': (-5, 30, 0)}, scaled(TAIL_UP, 2))
PLANT = add(GUARD, {'_loc': (0, -0.06, -0.05), 'Hips': (6, 0, 0), 'L_UpLeg': (-25, 0, 0), 'L_Leg': (5, 0, 0), 'Neck': (6, 0, 0), 'Jaw': (12, 0, 0)}, TAIL_SLAM)
clip('HighKick', [(0, GUARD), (9, CHAMBER, 'out'), (14, EXTEND, 'in'), (18, add(CHAMBER, {'L_UpLeg': (5, 0, 0)}), 'out'), (23, PLANT, 'in'), (25, add(PLANT, {'_loc': (0, 0, -0.015)}), 'out'), (34, GUARD)])

# Headbutt (used when chest to chest)
clip('Knee', [(0, GUARD), (7, add(GUARD, {'_loc': (0, 0.05, 0), 'Neck': (-27, 0, 0), 'Head': (-14, 0, 0), 'Spine2': (-10, 0, 0), 'Jaw': (-5, 0, 0)}), 'out'),
              (11, add(GUARD, {'_loc': (0, -0.12, 0), 'Neck': (23, 0, 0), 'Head': (31, 0, 0), 'Spine1': (7, 0, 0), 'Jaw': (-10, 0, 0)}), 'in'),
              (14, add(GUARD, {'_loc': (0, -0.1, 0), 'Neck': (14, 0, 0), 'Head': (18, 0, 0), 'Spine1': (5, 0, 0)}), 'out'), (30, GUARD)])

# Tail Smack: winds the other way, spins his back to them (faster and faster), the tail comes down hard
# on them, then he turns back round.
SPINNING = mix(GUARD, {'Arm': (-20, 30, 0), 'Spine1': (4, 0, 0), 'Jaw': (25, 0, 0)})
clip('TailSmack', [(0, GUARD), (5, add(GUARD, {'Hips': (2, 0, -25), 'Spine2': (0, 0, -10), '_loc': (0, 0, -0.03), 'Jaw': (6, 0, 0)}, TAIL_UP), 'out'),
                   (15, add(SPINNING, {'Hips': (0, 0, 160)}, TAIL_HIGH), 'in'),
                   (21, add(SPINNING, {'Hips': (6, 0, 190), '_loc': (0, 0, -0.07), 'Spine1': (6, 0, 0)}, TAIL_SLAM), 'hit'),
                   (25, add(SPINNING, {'Hips': (6, 0, 182), '_loc': (0, 0, -0.06)}, TAIL_SLAM), 'out'),
                   (40, add(SPINNING, {'Hips': (0, 0, 355)}), 'io'), (46, turned(GUARD, z=360))])
alias('SpinKick', 'TailSmack')
# Low tail sweep that takes the legs out: a full low spin.
LOWSPIN = mix(GUARD, {'_loc': (0, 0, -0.14), 'Spine1': (10, 0, 0), 'UpLeg': (-25, 0, 0), 'Leg': (35, 0, 0), 'Arm': (-30, 35, 0),
                      'Tail1': (-12, 0, 0), 'Tail2': (-10, 0, 0), 'Tail3': (-6, 0, 0)})
clip('Sweep', [(0, GUARD), (4, add(LOWSPIN, {'Hips': (0, 0, -20)}), 'out'), (15, add(LOWSPIN, {'Hips': (0, 0, 200)}), 'in'),
               (26, add(LOWSPIN, {'Hips': (0, 0, 362)}), 'out'), (34, turned(GUARD, z=360))])

# Jumps
CROUCH = mix(GUARD, {'_loc': (0, 0, -0.18), 'Hips': (12, 0, 0), 'UpLeg': (-40, 0, 0), 'Leg': (50, 0, 0), 'Foot': (-10, 0, 0), 'Arm': (-10, 20, 0), 'Spine1': (8, 0, 0)})
AIR = mix(GUARD, {'_loc': (0, 0, 0.7), 'Hips': (-8, 0, 0), 'UpLeg': (-45, 0, 0), 'Leg': (55, 0, 0), 'Foot': (10, 0, 0),
                  'Arm': (-110, 25, 0), 'ForeArm': (-30, 0, 0), 'Jaw': (35, 0, 0), 'Head': (-10, 0, 0)}, TAIL_UP)
SLAM = mix(GUARD, {'_loc': (0, -0.1, -0.2), 'Hips': (18, 0, 0), 'Spine1': (14, 0, 0), 'Spine2': (10, 0, 0), 'UpLeg': (-45, 0, 0), 'Leg': (55, 0, 0),
                   'Arm': (-30, 10, 0), 'ForeArm': (10, 0, 0), 'Hand': (20, 0, 0), 'Neck': (10, 0, 0), 'Jaw': (35, 0, 0)}, TAIL_SLAM)
SLAM_SQUASH = add(SLAM, {'_loc': (0, 0, -0.04), 'Hips': (4, 0, 0), 'Spine1': (4, 0, 0), 'Neck': (6, 0, 0), 'Leg': (6, 0, 0)})
TUCK = mix(AIR, {'UpLeg': (-75, 0, 0), 'Leg': (80, 0, 0), 'Arm': (-60, 10, 0), 'ForeArm': (-70, 0, 0), 'Neck': (20, 0, 0), 'Head': (15, 0, 0),
                 'Tail1': (-20, 0, 0), 'Tail2': (-20, 0, 0), 'Tail3': (-15, 0, 0), 'Tail4': (-15, 0, 0)})
# Jump Slam: deep crouch, spring up into a front flip, hang at the top with the claws high, then
# drop hard onto them (the hit), squash on landing, and stand back up.
def flip(t):
    p = lerp(AIR, TUCK, math.sin(math.pi * t))
    p['Hips'] = tuple(a + b for a, b in zip(p.get('Hips', (0, 0, 0)), (360 * EASES['io'](t), 0, 0)))
    p['_loc'] = (0, 0, 0.3 + 0.6 * math.sin(math.pi * t) + 0.25 * t)
    return p
clip('JumpSlam', [(0, GUARD), (6, add(CROUCH, {'_loc': (0, 0, -0.03), 'Neck': (6, 0, 0)}), 'out'), (8, mix(AIR, {'_loc': (0, 0, 0.3)}), 'in')] + every_frame(8, 20, flip)[1:] +
                 [(24, turned(mix(AIR, {'_loc': (0, 0, 0.45), 'Arm': (-145, 25, 0), 'Jaw': (45, 0, 0)}), x=360), 'out'),
                  (29, turned(SLAM, x=360), 'in'), (31, turned(SLAM_SQUASH, x=360), 'out'), (36, turned(SLAM, x=360)), (48, turned(GUARD, x=360))])
alias('FlipKick', 'JumpSlam')
alias('DropKick', 'JumpSlam')
# Space: a jump (the game plays the first 42% over the jump), then the same slam for Sky Pound.
clip('JumpAttack', [(0, GUARD), (3, CROUCH, 'out'), (7, mix(AIR, {'_loc': (0, 0, 0.3)}), 'in'), (13, AIR, 'out'), (18, mix(AIR, {'_loc': (0, 0, 0.3)}), 'in'),
                    (20, CROUCH, 'out'), (30, mix(AIR, {'Arm': (-140, 25, 0)}), 'out'), (37, SLAM, 'in'), (39, SLAM_SQUASH, 'out'), (42, SLAM), (48, GUARD)])

# Horn Charge: head down, horn first, running (a loop the game plays while he charges)
HORN_DOWN = {'Spine2': (6, 0, 0), 'Neck': (35, 0, 0), 'Head': (40, 0, 0), 'Jaw': (8, 0, 0), 'Arm': (-20, 30, 0), 'ForeArm': (-40, 0, 0)}
def horn_run():
    q = 5
    base = mix(GUARD, {'Hips': (16, 0, 0)}, HORN_DOWN, TAIL_UP)
    def k(i, s, hz, liftl, liftr, roll):
        return (i, add(base, legs(s, liftl, liftr), {'_loc': (0, 0, -0.01 + hz), 'Hips': (0, roll, -s * 0.15), 'Neck': (-hz * 40, 0, 0)}))
    clip('HornCharge', [k(0, 40, -0.05, 0, 0, 0), k(q, 0, 0.05, 0, 45, 4), k(2 * q, -40, -0.05, 0, 0, 0), k(3 * q, 0, 0.05, 45, 0, -4), k(4 * q, 40, -0.05, 0, 0, 0)], loop=True)
horn_run()
# Horn Beam: rears up, horn glowing, then lowers the head and points the horn at them (ends aiming)
REAR = mix(GUARD, {'_loc': (0, 0.05, 0.04), 'Hips': (-5, 0, 0), 'Spine1': (-5, 0, 0), 'Spine2': (-6, 0, 0), 'Neck': (-18, 0, 0), 'Head': (-20, 0, 0), 'Jaw': (40, 0, 0),
                   'Arm': (-60, 50, 0), 'ForeArm': (-40, 0, 0), 'Hand': (-20, 0, 0)}, TAIL_UP)
AIM = mix(GUARD, {'_loc': (0, -0.05, -0.1), 'Hips': (10, 0, 0), 'Spine1': (6, 0, 0), 'Neck': (25, 0, 0), 'Head': (45, 0, 0), 'Jaw': (20, 0, 0),
                  'Arm': (-30, 35, 0), 'ForeArm': (-30, 0, 0), 'UpLeg': (-25, 0, 0), 'Leg': (30, 0, 0), 'R_UpLeg': (5, 0, 0)}, TAIL_SLAM)
clip('HornBeam', [(0, GUARD), (6, add(GUARD, {'Neck': (10, 0, 0), 'Head': (8, 0, 0), '_loc': (0, 0, -0.03)}), 'out'), (13, REAR, 'out'),
                  (17, mix(REAR, {'Head': (-25, 0, 5)})), (21, mix(REAR, {'Head': (-25, 0, -5)})), (25, mix(REAR, {'Head': (-25, 0, 5)})),
                  (29, REAR), (35, AIM, 'in'), (37, add(AIM, {'_loc': (0, 0.0, -0.015), 'Neck': (3, 0, 0)}), 'out'), (40, mix(AIM, {'_loc': (0, 0.04, -0.1)}))])
clip('HornBeamHold', [(0, mix(AIM, {'_loc': (0, 0.04, -0.1)})), (3, mix(AIM, {'_loc': (0, 0.05, -0.11), 'Head': (44, 0, 1)})),
                      (6, mix(AIM, {'_loc': (0, 0.04, -0.1)}))], loop=True, lead=False)

# Roars
ROAR = mix(GUARD, {'_loc': (0, 0.04, 0.05), 'Hips': (-10, 0, 0), 'Spine1': (-8, 0, 0), 'Spine2': (-10, 0, 0), 'Neck': (-25, 0, 0), 'Head': (-25, 0, 0), 'Jaw': (48, 0, 0),
                   'Arm': (-50, 60, 0), 'ForeArm': (-30, 0, 0), 'Hand': (-30, 0, 0)}, TAIL_UP)
clip('RoarMutant', [(0, GUARD), (8, mix(GUARD, {'Neck': (15, 0, 0), 'Head': (10, 0, 0), 'Arm': (-20, 20, 0), '_loc': (0, 0, -0.08)}), 'out'), (14, ROAR, 'in'),
                    (18, mix(ROAR, {'Head': (-25, 0, 6)})), (22, mix(ROAR, {'Head': (-25, 0, -6)})), (26, mix(ROAR, {'Head': (-25, 0, 6)})),
                    (30, mix(ROAR, {'Head': (-25, 0, -6)})), (36, ROAR), (52, GUARD)])
clip('Flex', [(0, GUARD), (10, mix(ROAR, {'Arm': (-30, 70, 0), 'ForeArm': (-90, 0, 0), 'Jaw': (35, 0, 0)}), 'back'), (24, mix(ROAR, {'Arm': (-30, 70, 0), 'ForeArm': (-95, 0, 0), 'Jaw': (40, 0, 0)})), (36, GUARD)])
clip('Victory', [(0, mix(ROAR, {'Arm': (-130, 40, 0)})), (20, mix(ROAR, {'Arm': (-140, 45, 0), 'Head': (-30, 0, 8)}, tail_sway(10, 10))),
                 (40, mix(ROAR, {'Arm': (-120, 35, 0), 'Head': (-30, 0, -8)}, tail_sway(-10, 10))), (60, mix(ROAR, {'Arm': (-130, 40, 0)}))], loop=True, lead=False)
clip('Taunt', [(0, GUARD), (10, mix(GUARD, {'Arm': (-40, 60, 0), 'ForeArm': (-20, 0, 0), 'Jaw': (45, 0, 0), 'Head': (-10, 0, 0)}), 'out'),
               (14, mix(GUARD, {'Jaw': (0, 0, 0), 'Head': (6, 0, 0), 'Arm': (-40, 60, 0)}), 'in', {'Jaw': 'snap'}), (20, mix(GUARD, {'Jaw': (45, 0, 0), 'Head': (-10, 0, 0), 'Arm': (-40, 60, 0)}), 'out'),
               (24, mix(GUARD, {'Jaw': (0, 0, 0), 'Head': (6, 0, 0), 'Arm': (-40, 60, 0)}), 'in', {'Jaw': 'snap'}), (44, GUARD)])
# a stomping dance with the tail swishing
clip('Capoeira', [(0, GUARD), (8, mix(GUARD, legs(0, 40, 0), tail_sway(20, 6)), 'out'), (12, mix(GUARD, {'_loc': (0, 0, -0.08)}, tail_sway(10)), 'in'),
                  (22, mix(GUARD, legs(0, 0, 40), tail_sway(-20, 6)), 'out'), (26, mix(GUARD, {'_loc': (0, 0, -0.08)}, tail_sway(-10)), 'in'), (40, GUARD)])

# Getting hit: snaps to the hit pose in a couple of frames, rocks a little further, then recovers.
def hit_clip(name, pose, more):
    clip(name, [(0, GUARD), (3, pose, 'out'), (7, add(pose, more), 'io'), (20, GUARD, 'io')], lead=False)
hit_clip('HitHead', add(GUARD, {'_loc': (0, 0.08, 0.02), 'Neck': (-32, 0, 10), 'Head': (-31, 0, 10), 'Spine2': (-10, 0, 0), 'Jaw': (25, 0, 0), 'Arm': (25, 20, 0)}),
         {'Neck': (-4, 0, 3), 'Head': (-5, 0, 4), 'Jaw': (6, 0, 0)})
hit_clip('HitStomach', add(GUARD, {'_loc': (0, 0.1, -0.01), 'Hips': (6, 0, 0), 'Spine1': (15, 0, 0), 'Spine2': (12, 0, 0), 'Neck': (8, 0, 0), 'Jaw': (20, 0, 0), 'Arm': (25, 0, 0)}),
         {'Spine1': (3, 0, 0), 'Neck': (4, 0, 0)})
hit_clip('HitRib', add(GUARD, {'_loc': (0, 0.08, -0.01), 'Spine1': (5, 12, -12), 'Spine2': (6, 10, -10), 'Neck': (-2, 0, -10), 'Jaw': (15, 0, 0), 'R_Arm': (30, -20, 0)}),
         {'Spine1': (0, 3, -3), 'Neck': (0, 0, -4)})
# Knocked down: over onto his side, a bounce, lying there at the end
DOWN = mix(STAND, {'_loc': (0, 0.2, -0.45), 'Hips': (-10, -85, 0), 'Neck': (-10, 0, 10), 'Head': (-10, 0, 10), 'Jaw': (25, 0, 0),
                   'Arm': (-30, 30, 0), 'ForeArm': (-20, 0, 0), 'UpLeg': (-35, 0, 0), 'Leg': (40, 0, 0), 'Tail1': (0, 0, -10), 'Tail3': (0, 0, -10)})
clip('KnockDown', [(0, GUARD), (4, mix(GUARD, {'_loc': (0, 0.15, -0.02), 'Hips': (-15, -20, 0), 'Neck': (-25, 0, 0), 'Jaw': (35, 0, 0), 'Arm': (-40, 50, 0)}), 'out'),
                   (13, mix(DOWN, {'_loc': (0, 0.2, -0.38), 'Hips': (-10, -92, 0)}), 'in'), (16, mix(DOWN, {'_loc': (0, 0.2, -0.39), 'Neck': (-20, 0, 15)}), 'out'),
                   (20, DOWN, 'in'), (30, DOWN)], lead=False)
clip('Dying', [(0, GUARD), (8, mix(GUARD, {'_loc': (0, 0.1, -0.05), 'Hips': (-10, -15, 0), 'Neck': (-30, 0, 0), 'Jaw': (45, 0, 0), 'Arm': (-50, 60, 0)}), 'out'),
               (20, mix(DOWN, {'_loc': (0, 0.2, -0.4), 'Hips': (-10, -95, 0)}), 'in'), (24, mix(DOWN, {'_loc': (0, 0.2, -0.39), 'Neck': (-15, 0, 12)}), 'out'),
               (30, mix(DOWN, {'Jaw': (35, 0, 0), 'Neck': (5, 0, 10)}), 'in'), (45, mix(DOWN, {'Jaw': (35, 0, 0), 'Neck': (5, 0, 10)}))], lead=False)
clip('Roll', [(0, DOWN), (10, mix(DOWN, {'Hips': (-5, -60, 0), '_loc': (0, 0.15, -0.35), 'Arm': (-80, 20, 0)}), 'io'),
              (20, mix(CROUCH, {'Hips': (10, -15, 0)}), 'io'), (25, add(GUARD, {'_loc': (0, 0, 0.02)}), 'out'), (32, GUARD)], lead=False)
# Grabbed by the other fighter: thrown over onto his back, and flying through the air
BACK = mix(STAND, {'_loc': (0, 0.1, -0.5), 'Hips': (-15, 175, 0), 'UpLeg': (-30, 0, 0), 'Leg': (40, 0, 0), 'Arm': (-20, 40, 0), 'Jaw': (30, 0, 0), 'Neck': (-15, 0, 0)})
clip('ThrowV', [(0, GUARD), (10, mix(GUARD, {'Hips': (-40, 60, 0), '_loc': (0, 0, -0.1), 'Arm': (-90, 40, 0), 'Jaw': (40, 0, 0)})), (22, mix(BACK, {'_loc': (0, 0.1, -0.4)}), 'in'), (30, BACK, 'out')], lead=False)
clip('Thrown', [(0, mix(GUARD, {'Arm': (-120, 50, 0), 'Jaw': (45, 0, 0), 'UpLeg': (-50, 0, 0)}, tail_sway(20, 20))),
                (10, mix(GUARD, {'Arm': (-60, 70, 0), 'Jaw': (35, 0, 0), 'UpLeg': (-20, 0, 0), 'Leg': (50, 0, 0)}, tail_sway(-20, 10))),
                (20, mix(GUARD, {'Arm': (-120, 50, 0), 'Jaw': (45, 0, 0), 'UpLeg': (-50, 0, 0)}, tail_sway(20, 20)))], loop=True, lead=False)

print('DINO: clips', len(CLIPS), sorted(CLIPS))

# How tall he stands in the fight stance (the game sizes every fighter from BoxIdle).
if 'BoxIdle' in CLIPS:
    arm.animation_data.action = CLIPS['BoxIdle']; bpy.context.scene.frame_set(1)
    ev = mesh.evaluated_get(bpy.context.evaluated_depsgraph_get())
    zs = [(mesh.matrix_world @ v.co).z for v in ev.data.vertices]
    bone = lambda n, end='head': (arm.matrix_world @ getattr(arm.pose.bones[n], end)).z
    print('DINO: stance low %.3f top %.3f hips %.3f neck %.3f snout %.3f horn %.3f toe %.3f' % (
        min(zs), max(zs), bone('Hips'), bone('Head'), bone('Head', 'tail'), bone('HornTip'), bone('LeftToeBase', 'tail')))

# ------------------------------------------------------------------ export
for a in bpy.data.actions:
    if a.name not in CLIPS: a.use_fake_user = False
arm.animation_data.action = CLIPS.get('Idle') or next(iter(CLIPS.values()))
for o in bpy.context.selected_objects: o.select_set(False)
arm.select_set(True); mesh.select_set(True)
if dst and dst != '-':
    bpy.ops.export_scene.fbx(filepath=dst, use_selection=True, object_types={'ARMATURE', 'MESH'}, apply_scale_options='FBX_SCALE_ALL',
                             axis_forward='-Z', axis_up='Y', add_leaf_bones=False, bake_anim=True, bake_anim_use_all_actions=True,
                             bake_anim_use_nla_strips=False, bake_anim_simplify_factor=0.0, path_mode='STRIP', mesh_smooth_type='FACE')
    bpy.ops.wm.save_as_mainfile(filepath=os.path.splitext(dst)[0] + '_rigged.blend')
    print('DINO: exported', dst)


# ------------------------------------------------------------------ previews (a strip of frames per clip)
# One picture per clip: side view on top, front view below, the move's key frames left to right
# (at most 10). DINO_CLOSE=1 frames the head instead (to check the bite and the jaw).
if preview:
    os.makedirs(preview, exist_ok=True)
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_WORKBENCH'; sc.display.shading.light = 'STUDIO'; sc.display.shading.color_type = 'TEXTURE'
    sc.render.resolution_x = sc.render.resolution_y = 300 if os.environ.get('DINO_CLOSE') != '1' else 400
    sc.display.shading.background_type = 'VIEWPORT'; sc.display.shading.background_color = (0.55, 0.6, 0.65)
    cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam')); sc.collection.objects.link(cam); sc.camera = cam
    cam.data.type = 'ORTHO'
    close = os.environ.get('DINO_CLOSE') == '1'
    cam.data.ortho_scale = 1.0 if close else 3.0
    cz = 1.45 if close else 1.0
    cy = -0.7 if close else -0.1
    views = {'side': (Vector((5, cy, cz)), Vector((-1, 0, 0)))} if close else \
            {'side': (Vector((5, -0.1, 1.0)), Vector((-1, 0, 0))), 'front': (Vector((0.0, -5, 1.0)), Vector((0, 1, 0)))}
    import numpy as np
    for name, act in CLIPS.items():
        arm.animation_data.action = act
        f0 = int(act.frame_range[0])
        ks = CLIP_KEYS.get(name, [])
        if len(ks) > 10:
            ks = [ks[round(i * (len(ks) - 1) / 9)] for i in range(10)]
        rows = []
        for vn, (pos, d) in views.items():
            cam.location = pos; cam.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
            row = []
            for i, k in enumerate(ks):
                sc.frame_set(k + 1)
                if close:
                    hp = arm.matrix_world @ arm.pose.bones['Jaw'].head
                    cam.location = Vector((5, hp.y - 0.15, hp.z + 0.05))
                p = os.path.join(preview, f'_{name}_{vn}_{i}.png')
                sc.render.filepath = p
                bpy.ops.render.render(write_still=True)
                img = bpy.data.images.load(p); w, h = img.size
                row.append(np.array(img.pixels[:]).reshape(h, w, 4)); bpy.data.images.remove(img); os.remove(p)
            rows.append(np.concatenate(row, axis=1))
        sheet = np.concatenate(rows[::-1], axis=0)  # pixel rows go bottom-up
        out = bpy.data.images.new(name + '_sheet', sheet.shape[1], sheet.shape[0])
        out.pixels[:] = sheet.ravel(); out.filepath_raw = os.path.join(preview, name + '.png'); out.file_format = 'PNG'; out.save()
    print('DINO: previews in', preview)
