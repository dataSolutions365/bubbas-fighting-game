# Step 2 for the dino: skeleton, skin weights, every move, and the game FBX.
#   blender -b --python 2_dino_rig_moves.py -- <dino_clean.blend from step 1> <out Dino.fbx> [preview folder] [clip,clip,...]
# Mixamo can't be used (he isn't shaped like a person), so the skeleton is made here and every move
# is keyframed below. Bones use the same names as the other fighters (Hips, Spine1, Spine2, Neck, Head,
# LeftArm, LeftForeArm, LeftHand, LeftUpLeg, LeftLeg, LeftFoot ...) so the game's aiming, reach and
# foot-on-floor code works unchanged. Extra bones: Jaw (lower jaw), Tail1-6, HornTip (where the beam
# starts, not skinned).
# With a preview folder, it also renders a few frames of each clip there (side view) to check the moves.
import bpy, sys, math, os
from mathutils import Vector, Euler, Quaternion, Matrix

args = sys.argv[sys.argv.index('--') + 1:]
src, dst = args[0], args[1]
preview = args[2] if len(args) > 2 else None
only = set(args[3].split(',')) if len(args) > 3 else None
bpy.ops.wm.open_mainfile(filepath=src)
mesh = bpy.data.objects['Dino']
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

# The lower jaw: everything under the mouth line in front of the jaw hinge goes with the Jaw bone only.
# (Heat weights blur it across the open mouth.)
hinge = Vector((0, -0.57, 1.16))
jg, hg = mesh.vertex_groups['Jaw'], mesh.vertex_groups['Head']
for v in mesh.data.vertices:
    p = v.co
    if p.y > -0.55 or p.z > 1.25 or p.z < 0.95 or abs(p.x) > 0.2: continue
    # mouth line: from the hinge down to the front of the snout (the lips are at about z 1.14 at the front)
    line = 1.16 + (p.y - hinge.y) * 0.05
    w = max(0.0, min(1.0, (line - p.z) / 0.03 + 0.5))
    if p.y > -0.62: w *= (-0.55 - p.y) / 0.07
    for g in list(v.groups):
        if mesh.vertex_groups[g.group].name not in ('Jaw', 'Head'):
            mesh.vertex_groups[g.group].remove([v.index])
    jg.add([v.index], w, 'REPLACE'); hg.add([v.index], 1 - w, 'REPLACE')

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
    out = {}
    for p in poses: out.update(expand(p))
    return out

def lerp(a, b, t):
    a, b = expand(a), expand(b)
    out = {}
    for k in set(a) | set(b):
        va, vb = a.get(k, (0, 0, 0)), b.get(k, (0, 0, 0))
        out[k] = tuple(x + (y - x) * t for x, y in zip(va, vb))
    return out

# He stands taller than the scan: legs straighter, chest and head up. Added on top of every pose
# (so each move keeps its own shape), and the hips go up so the feet stay on the floor.
import json as _json, os as _os
TALL = _json.loads(_os.environ['DINO_TALL']) if 'DINO_TALL' in _os.environ else {
    '_loc': (0, 0, 0.05), 'Hips': (-12, 0, 0), 'Spine1': (-5, 0, 0), 'Spine2': (-3, 0, 0), 'Neck': (-4, 0, 0), 'Head': (24, 0, 0),
    'UpLeg': (55, 0, 0), 'Leg': (-60, 0, 0), 'Foot': (5, 0, 0), 'Tail1': (12, 0, 0)}

def apply(pose, frame, last):
    pose = expand(pose)
    for k, v in expand(TALL).items():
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
        loc = Vector(pose.get('_loc', (0, 0, 0))) if pb.name == 'Hips' else Vector()
        pb.location = rq.inverted() @ loc
        pb.keyframe_insert('location', frame=frame)

CLIPS = {}
def clip(name, keys, loop=False):
    """keys: [(frame, pose)], frames at 30 per second. loop: the last key repeats the first."""
    if only and name not in only: return
    act = bpy.data.actions.new(name); act.use_fake_user = True
    arm.animation_data_create(); arm.animation_data.action = act
    last = {}
    for f, p in keys: apply(p, f + 1, last)
    CLIPS[name] = act

def alias(new, old):
    if old in CLIPS and (not only or new in only):
        a = CLIPS[old].copy(); a.name = new; a.use_fake_user = True; CLIPS[new] = a

def spin(deg_from, deg_to, f0, f1, base, step=45, extra=None):
    """Turn the whole body (Hips) about the vertical, keyed every step degrees."""
    n = max(1, int(abs(deg_to - deg_from) / step))
    out = []
    for i in range(n + 1):
        t = i / n
        p = dict(expand(base))
        hx, hy, hz = p.get('Hips', (0, 0, 0))
        p['Hips'] = (hx, hy, hz + deg_from + (deg_to - deg_from) * t)
        if extra: p.update(expand(extra(t)))
        out.append((round(f0 + (f1 - f0) * t), p))
    return out

# ------------------------------------------------------------------ poses
TAIL_UP = {'Tail1': (8, 0, 0), 'Tail2': (6, 0, 0), 'Tail3': (5, 0, 0), 'Tail4': (5, 0, 0)}
def tail_sway(a, up=0):
    return {'Tail1': (up, 0, a * 0.4), 'Tail2': (up * 0.6, 0, a * 0.6), 'Tail3': (0, 0, a * 0.8), 'Tail4': (0, 0, a), 'Tail5': (0, 0, a * 1.1), 'Tail6': (0, 0, a * 1.2)}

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

# ------------------------------------------------------------------ the moves
# Standing still
clip('Idle', [(0, STAND), (30, mix(STAND, {'Spine2': (-6, 0, 0), 'Head': (2, 0, 0), 'Jaw': (10, 0, 0)}, tail_sway(6, 4))),
              (60, mix(STAND, tail_sway(-6, 4))), (90, STAND)], loop=True)
alias('FightIdle', 'Idle')
clip('BoxIdle', [(0, GUARD), (20, mix(GUARD, {'_loc': (0, 0, -0.07), 'Spine2': (-2, 0, 0), 'Jaw': (16, 0, 0)}, tail_sway(8, 2))),
                 (40, mix(GUARD, tail_sway(-8, 2))), (60, GUARD)], loop=True)

# Walk: 32 frames, two steps. Run: 20 frames.
def walk(name, frames, a, lean, bob, lift, arms):
    q = frames // 4
    base = mix(GUARD, {'Hips': (lean, 0, 0), 'Neck': (-lean * 0.6, 0, 0), 'Head': (-lean * 0.4, 0, 0)})
    def k(i, s, hz, liftl, liftr, sway):
        return (i, mix(base, legs(s, liftl, liftr), {'_loc': (0, 0, -0.05 + hz), 'Hips': (lean, 0, -s * 0.25)},
                       {'L_Arm': (-35 + s * arms, 10, 0), 'R_Arm': (-35 - s * arms, -10, 0)}, tail_sway(sway, 4)))
    clip(name, [k(0, a, -bob, 0, 0, 6), k(q, 0, bob, 0, lift, 0), k(2 * q, -a, -bob, 0, 0, -6),
                k(3 * q, 0, bob, lift, 0, 0), k(4 * q, a, -bob, 0, 0, 6)], loop=True)
walk('GorillaWalk', 32, 24, 4, 0.025, 30, 0.3)
alias('Walk', 'GorillaWalk')
walk('GorillaRun', 20, 38, 14, 0.06, 45, 0.6)
alias('RunArc', 'GorillaRun')

DIZZY = mix(STAND, {'Arm': (-5, 15, 0), 'ForeArm': (-5, 0, 0), 'Jaw': (25, 0, 0)})
clip('Dizzy', [(0, mix(DIZZY, {'Spine1': (0, 8, 0), 'Head': (0, 15, 10)})),
               (20, mix(DIZZY, {'Spine1': (4, 0, 6), 'Head': (12, 0, 15)})),
               (40, mix(DIZZY, {'Spine1': (0, -8, 0), 'Head': (0, -15, -10)})),
               (60, mix(DIZZY, {'Spine1': (4, 0, -6), 'Head': (12, 0, -15)})),
               (80, mix(DIZZY, {'Spine1': (0, 8, 0), 'Head': (0, 15, 10)}))], loop=True)

clip('GuardBlock', [(0, GUARD), (6, BLOCK), (24, mix(BLOCK, {'_loc': (0, 0, -0.07)}))])

# Claw swipes. hit = the frame the claw passes in front of him.
def swipe(name, side, frames, hit, low=False, big=False):
    S, O = ('L_', 'R_') if side == 'L' else ('R_', 'L_')
    turn = 1 if side == 'L' else -1          # winding up turns the shoulders away from the swiping arm
    dip = 14 if low else 0
    wind = mix(GUARD, {'Spine1': (dip * 0.5, 0, 12 * turn), 'Spine2': (dip * 0.5, 0, 10 * turn),
                       S + 'Arm': (-80 if not low else -40, -55 if big else -40, 10), S + 'ForeArm': (-30, 0, 0), S + 'Hand': (-35, 0, 0),
                       'Head': (-4, 0, -6 * turn)})
    strike = mix(GUARD, {'Spine1': (dip, 0, -18 * turn), 'Spine2': (dip * 0.6, 0, -14 * turn), 'Hips': (dip * 0.4, 0, -6 * turn),
                         S + 'Arm': (-70 if not low else -35, 25, -35 * turn), S + 'ForeArm': (-30 if not low else -10, 0, -20 * turn), S + 'Hand': (10, 0, 0),
                         O + 'Arm': (-20, 15, 0), 'Head': (4, 0, 8 * turn), 'Jaw': (22, 0, 0)})
    follow = mix(GUARD, {'Spine1': (dip, 0, -24 * turn), 'Spine2': (dip * 0.6, 0, -16 * turn), 'Hips': (dip * 0.4, 0, -8 * turn),
                         S + 'Arm': (-30 if not low else -10, 45, -55 * turn), S + 'ForeArm': (-15, 0, -10 * turn), S + 'Hand': (20, 0, 0)})
    w = max(2, int(hit * 0.65))
    clip(name, [(0, GUARD), (w, wind), (hit, strike), (hit + max(2, frames // 8), follow), (frames, GUARD)])

swipe('Jab', 'L', 18, 9)
swipe('Cross', 'R', 18, 5)
swipe('ClawSwipe', 'R', 26, 9, big=True)
swipe('Hook', 'L', 24, 8, big=True)
swipe('BodyJab', 'L', 18, 10, low=True)
swipe('BodyCross', 'R', 20, 5, low=True)

# Both claws rake upward
RAKE_LOW = mix(GUARD, {'_loc': (0, 0, -0.1), 'Spine1': (14, 0, 0), 'Spine2': (10, 0, 0), 'Arm': (-5, -10, 0), 'ForeArm': (10, 0, 0), 'Hand': (10, 0, 0), 'Head': (8, 0, 0)})
RAKE_HIGH = mix(GUARD, {'_loc': (0, 0, 0.04), 'Spine1': (-10, 0, 0), 'Spine2': (-12, 0, 0), 'Arm': (-120, 20, 0), 'ForeArm': (-30, 0, 0), 'Hand': (-30, 0, 0), 'Head': (-15, 0, 0), 'Jaw': (30, 0, 0)})
clip('Uppercut', [(0, GUARD), (6, RAKE_LOW), (9, RAKE_HIGH), (14, mix(RAKE_HIGH, {'Arm': (-130, 25, 0)})), (30, GUARD)])

# Bites. PowerPunch is a lunging bite; JawClampSpin bites, holds on (the game spins him round), and flings.
BITE_OPEN = mix(GUARD, {'Hips': (6, 0, 0), 'Spine1': (8, 0, 0), 'Spine2': (6, 0, 0), 'Neck': (-12, 0, 0), 'Head': (-14, 0, 0), 'Jaw': (40, 0, 0),
                        'Arm': (-50, 20, 0), 'ForeArm': (-50, 0, 0)})
BITE_SHUT = mix(GUARD, {'_loc': (0, -0.15, -0.06), 'Hips': (12, 0, 0), 'Spine1': (12, 0, 0), 'Spine2': (10, 0, 0), 'Neck': (14, 0, 0), 'Head': (6, 0, 0), 'Jaw': (2, 0, 0),
                        'Arm': (-60, 25, 0), 'ForeArm': (-55, 0, 0), 'UpLeg': (-25, 0, 0), 'Leg': (25, 0, 0)})
clip('PowerPunch', [(0, GUARD), (8, BITE_OPEN), (12, BITE_SHUT), (18, BITE_SHUT), (32, GUARD)])
HOLD = mix(BITE_SHUT, {'_loc': (0, -0.05, -0.08), 'Hips': (2, 0, 0), 'Spine1': (0, 0, 0), 'Neck': (6, 0, 0), 'Head': (4, 0, 0), 'Arm': (-40, 30, 0), 'ForeArm': (-30, 0, 0)}, TAIL_UP)
clip('JawClampSpin', [(0, GUARD), (7, BITE_OPEN), (11, BITE_SHUT), (16, mix(HOLD, {'Head': (4, 0, 12), 'Neck': (6, 0, 8)})),
                      (22, mix(HOLD, {'Head': (4, 0, -12), 'Neck': (6, 0, -8)})), (28, mix(HOLD, {'Head': (4, 0, 12), 'Neck': (6, 0, 8)})),
                      (34, mix(HOLD, {'Head': (4, 0, -12), 'Neck': (6, 0, -8)})), (40, mix(HOLD, {'Head': (4, 0, 10), 'Neck': (6, 0, 8)})),
                      (46, mix(HOLD, {'Neck': (-25, 0, -30), 'Head': (-20, 0, -25), 'Jaw': (40, 0, 0), 'Spine2': (-10, 0, -20)})),
                      (52, mix(GUARD, {'Neck': (-10, 0, -15), 'Jaw': (30, 0, 0)})), (66, GUARD)])

# Stomps and kicks with the big feet
def stomp(name, side, frames, hit, high=False):
    S, O = ('L_', 'R_') if side == 'L' else ('R_', 'L_')
    lift = mix(GUARD, {'_loc': (0, 0.04, 0.02), 'Hips': (-6, 0, 0), S + 'UpLeg': (-75 if high else -60, 0, 0), S + 'Leg': (60, 0, 0), S + 'Foot': (-20, 0, 0),
                       O + 'UpLeg': (-4, 0, 0), 'Spine1': (-4, 0, 0), 'Arm': (-45, 25, 0), 'Jaw': (20, 0, 0)}, TAIL_UP)
    down = mix(GUARD, {'_loc': (0, -0.12, -0.08), 'Hips': (8, 0, 0), S + 'UpLeg': (-55 if high else -40, 0, 0), S + 'Leg': (-5 if high else 8, 0, 0), S + 'Foot': (10, 0, 0),
                       O + 'UpLeg': (10, 0, 0), O + 'Leg': (20, 0, 0), 'Spine1': (8, 0, 0), 'Neck': (10, 0, 0), 'Arm': (-30, 20, 0), 'Jaw': (30, 0, 0)}, TAIL_UP)
    clip(name, [(0, GUARD), (int(hit * 0.6), lift), (hit, down), (hit + 6, down), (frames, GUARD)])
stomp('FootStomp', 'R', 30, 13)
alias('FrontKick', 'FootStomp')
stomp('HighKick', 'L', 30, 13, high=True)
stomp('KickFront', 'R', 22, 10)

# Headbutt (used when chest to chest)
clip('Knee', [(0, GUARD), (7, mix(GUARD, {'Neck': (-25, 0, 0), 'Head': (-20, 0, 0), 'Spine2': (-10, 0, 0), 'Jaw': (5, 0, 0)})),
              (11, mix(GUARD, {'_loc': (0, -0.12, 0), 'Neck': (25, 0, 0), 'Head': (25, 0, 0), 'Spine1': (10, 0, 0), 'Jaw': (0, 0, 0)})),
              (16, mix(GUARD, {'Neck': (15, 0, 0), 'Head': (15, 0, 0)})), (30, GUARD)])

# Tail Smack: turn his back, tail goes up, then slams down on them, and turn back round.
TAIL_HIGH = {'Tail1': (25, 0, 0), 'Tail2': (25, 0, 0), 'Tail3': (20, 0, 0), 'Tail4': (15, 0, 0), 'Tail5': (10, 0, 0), 'Tail6': (10, 0, 0)}
TAIL_SLAM = {'Tail1': (-15, 0, 0), 'Tail2': (-20, 0, 0), 'Tail3': (-20, 0, 0), 'Tail4': (-15, 0, 0), 'Tail5': (-10, 0, 0), 'Tail6': (-5, 0, 0)}
SPINNING = mix(GUARD, {'Arm': (-20, 30, 0), 'Spine1': (4, 0, 0), 'Jaw': (25, 0, 0)})
tail_keys = [(0, GUARD)] + spin(0, 180, 4, 17, SPINNING, extra=lambda t: TAIL_HIGH if t > 0.4 else {})
tail_keys += [(20, mix(SPINNING, {'Hips': (6, 0, 180), '_loc': (0, 0, -0.06)}, TAIL_SLAM)), (24, mix(SPINNING, {'Hips': (6, 0, 180), '_loc': (0, 0, -0.06)}, TAIL_SLAM))]
tail_keys += spin(180, 360, 26, 38, SPINNING)[1:] + [(46, mix(GUARD, {'Hips': (0, 0, 360)}))]
clip('TailSmack', tail_keys)
alias('SpinKick', 'TailSmack')
# Low tail sweep that takes the legs out: a full low spin.
LOWSPIN = mix(GUARD, {'_loc': (0, 0, -0.14), 'Spine1': (10, 0, 0), 'UpLeg': (-25, 0, 0), 'Leg': (35, 0, 0), 'Arm': (-30, 35, 0),
                      'Tail1': (-12, 0, 0), 'Tail2': (-10, 0, 0), 'Tail3': (-6, 0, 0)})
clip('Sweep', [(0, GUARD)] + spin(0, 360, 4, 26, LOWSPIN) + [(34, mix(GUARD, {'Hips': (0, 0, 360)}))])

# Jumps
CROUCH = mix(GUARD, {'_loc': (0, 0, -0.18), 'Hips': (12, 0, 0), 'UpLeg': (-40, 0, 0), 'Leg': (50, 0, 0), 'Foot': (-10, 0, 0), 'Arm': (-10, 20, 0), 'Spine1': (8, 0, 0)})
AIR = mix(GUARD, {'_loc': (0, 0, 0.7), 'Hips': (-8, 0, 0), 'UpLeg': (-45, 0, 0), 'Leg': (55, 0, 0), 'Foot': (10, 0, 0),
                  'Arm': (-110, 25, 0), 'ForeArm': (-30, 0, 0), 'Jaw': (35, 0, 0), 'Head': (-10, 0, 0)}, TAIL_UP)
SLAM = mix(GUARD, {'_loc': (0, -0.1, -0.2), 'Hips': (18, 0, 0), 'Spine1': (14, 0, 0), 'Spine2': (10, 0, 0), 'UpLeg': (-45, 0, 0), 'Leg': (55, 0, 0),
                   'Arm': (-30, 10, 0), 'ForeArm': (10, 0, 0), 'Hand': (20, 0, 0), 'Neck': (10, 0, 0), 'Jaw': (35, 0, 0)}, TAIL_SLAM)
# A front flip in the air (timed like the Mixamo flips in art/moves/Flip), then the slam.
TUCK = mix(AIR, {'UpLeg': (-75, 0, 0), 'Leg': (80, 0, 0), 'Arm': (-60, 10, 0), 'ForeArm': (-70, 0, 0), 'Neck': (20, 0, 0), 'Head': (15, 0, 0),
                 'Tail1': (-20, 0, 0), 'Tail2': (-20, 0, 0), 'Tail3': (-15, 0, 0), 'Tail4': (-15, 0, 0)})
flip = [(8 + 3 * i, mix(TUCK, {'Hips': (90 * i, 0, 0), '_loc': (0, 0, (0.35, 0.8, 0.95, 0.8, 0.5)[i])})) for i in range(5)]
clip('JumpSlam', [(0, GUARD), (6, CROUCH)] + flip + [(24, mix(AIR, {'_loc': (0, 0, 0.35), 'Arm': (-140, 25, 0)})),
                  (29, SLAM), (36, SLAM), (48, GUARD)])
alias('FlipKick', 'JumpSlam')
alias('DropKick', 'JumpSlam')
# Space: a jump (the game plays the first 42% over the jump), then the same slam for Sky Pound.
clip('JumpAttack', [(0, GUARD), (3, CROUCH), (7, mix(AIR, {'_loc': (0, 0, 0.3)})), (13, AIR), (18, mix(AIR, {'_loc': (0, 0, 0.3)})), (20, CROUCH),
                    (30, mix(AIR, {'Arm': (-140, 25, 0)})), (37, SLAM), (40, SLAM), (48, GUARD)])

# Horn Charge: head down, horn first, running (a loop the game plays while he charges)
HORN_DOWN = {'Spine2': (6, 0, 0), 'Neck': (35, 0, 0), 'Head': (40, 0, 0), 'Jaw': (8, 0, 0), 'Arm': (-20, 30, 0), 'ForeArm': (-40, 0, 0)}
def horn_run():
    q = 5
    base = mix(GUARD, {'Hips': (16, 0, 0)}, HORN_DOWN, TAIL_UP)
    def k(i, s, hz, liftl, liftr):
        return (i, mix(base, legs(s, liftl, liftr), {'_loc': (0, 0, -0.06 + hz)}))
    clip('HornCharge', [k(0, 40, -0.05, 0, 0), k(q, 0, 0.05, 0, 45), k(2 * q, -40, -0.05, 0, 0), k(3 * q, 0, 0.05, 45, 0), k(4 * q, 40, -0.05, 0, 0)], loop=True)
horn_run()
# Horn Beam: rears up, horn glowing, then lowers the head and points the horn at them (ends aiming)
REAR = mix(GUARD, {'_loc': (0, 0.05, 0.04), 'Hips': (-5, 0, 0), 'Spine1': (-5, 0, 0), 'Spine2': (-6, 0, 0), 'Neck': (-18, 0, 0), 'Head': (-20, 0, 0), 'Jaw': (40, 0, 0),
                   'Arm': (-60, 50, 0), 'ForeArm': (-40, 0, 0), 'Hand': (-20, 0, 0)}, TAIL_UP)
AIM = mix(GUARD, {'_loc': (0, -0.05, -0.1), 'Hips': (10, 0, 0), 'Spine1': (6, 0, 0), 'Neck': (25, 0, 0), 'Head': (45, 0, 0), 'Jaw': (20, 0, 0),
                  'Arm': (-30, 35, 0), 'ForeArm': (-30, 0, 0), 'UpLeg': (-25, 0, 0), 'Leg': (30, 0, 0), 'R_UpLeg': (5, 0, 0)}, TAIL_SLAM)
clip('HornBeam', [(0, GUARD), (12, REAR), (16, mix(REAR, {'Head': (-25, 0, 5)})), (20, mix(REAR, {'Head': (-25, 0, -5)})), (24, mix(REAR, {'Head': (-25, 0, 5)})),
                  (28, REAR), (36, AIM), (40, mix(AIM, {'_loc': (0, 0.04, -0.1)}))])
clip('HornBeamHold', [(0, mix(AIM, {'_loc': (0, 0.04, -0.1)})), (3, mix(AIM, {'_loc': (0, 0.05, -0.11), 'Head': (44, 0, 1)})),
                      (6, mix(AIM, {'_loc': (0, 0.04, -0.1)}))], loop=True)

# Roars
ROAR = mix(GUARD, {'_loc': (0, 0.04, 0.05), 'Hips': (-10, 0, 0), 'Spine1': (-8, 0, 0), 'Spine2': (-10, 0, 0), 'Neck': (-25, 0, 0), 'Head': (-25, 0, 0), 'Jaw': (55, 0, 0),
                   'Arm': (-50, 60, 0), 'ForeArm': (-30, 0, 0), 'Hand': (-30, 0, 0)}, TAIL_UP)
clip('RoarMutant', [(0, GUARD), (8, mix(GUARD, {'Neck': (15, 0, 0), 'Head': (10, 0, 0), 'Arm': (-20, 20, 0)})), (14, ROAR),
                    (18, mix(ROAR, {'Head': (-25, 0, 6)})), (22, mix(ROAR, {'Head': (-25, 0, -6)})), (26, mix(ROAR, {'Head': (-25, 0, 6)})),
                    (30, mix(ROAR, {'Head': (-25, 0, -6)})), (36, ROAR), (52, GUARD)])
clip('Flex', [(0, GUARD), (10, mix(ROAR, {'Arm': (-30, 70, 0), 'ForeArm': (-90, 0, 0), 'Jaw': (35, 0, 0)})), (24, mix(ROAR, {'Arm': (-30, 70, 0), 'ForeArm': (-95, 0, 0), 'Jaw': (40, 0, 0)})), (36, GUARD)])
clip('Victory', [(0, mix(ROAR, {'Arm': (-130, 40, 0)})), (20, mix(ROAR, {'Arm': (-140, 45, 0), 'Head': (-30, 0, 8)}, tail_sway(10, 10))),
                 (40, mix(ROAR, {'Arm': (-120, 35, 0), 'Head': (-30, 0, -8)}, tail_sway(-10, 10))), (60, mix(ROAR, {'Arm': (-130, 40, 0)}))], loop=True)
clip('Taunt', [(0, GUARD), (10, mix(GUARD, {'Arm': (-40, 60, 0), 'ForeArm': (-20, 0, 0), 'Jaw': (40, 0, 0), 'Head': (-10, 0, 0)})),
               (16, mix(GUARD, {'Jaw': (0, 0, 0), 'Head': (6, 0, 0), 'Arm': (-40, 60, 0)})), (22, mix(GUARD, {'Jaw': (40, 0, 0), 'Head': (-10, 0, 0), 'Arm': (-40, 60, 0)})),
               (28, mix(GUARD, {'Jaw': (0, 0, 0), 'Head': (6, 0, 0), 'Arm': (-40, 60, 0)})), (44, GUARD)])
# a stomping dance with the tail swishing
clip('Capoeira', [(0, GUARD), (8, mix(GUARD, legs(0, 40, 0), tail_sway(20, 6))), (14, mix(GUARD, {'_loc': (0, 0, -0.08)}, tail_sway(10))),
                  (22, mix(GUARD, legs(0, 0, 40), tail_sway(-20, 6))), (28, mix(GUARD, {'_loc': (0, 0, -0.08)}, tail_sway(-10))), (40, GUARD)])

# Getting hit
clip('HitHead', [(0, GUARD), (4, mix(GUARD, {'_loc': (0, 0.08, 0.02), 'Neck': (-30, 0, 10), 'Head': (-25, 0, 10), 'Spine2': (-10, 0, 0), 'Jaw': (35, 0, 0), 'Arm': (-10, 30, 0)})), (20, GUARD)])
clip('HitStomach', [(0, GUARD), (4, mix(GUARD, {'_loc': (0, 0.1, -0.06), 'Hips': (10, 0, 0), 'Spine1': (18, 0, 0), 'Spine2': (12, 0, 0), 'Neck': (10, 0, 0), 'Jaw': (30, 0, 0), 'Arm': (-10, 10, 0)})), (20, GUARD)])
clip('HitRib', [(0, GUARD), (4, mix(GUARD, {'_loc': (0, 0.08, -0.04), 'Spine1': (8, 12, -12), 'Spine2': (6, 10, -10), 'Neck': (0, 0, -10), 'Jaw': (25, 0, 0), 'R_Arm': (-5, -20, 0)})), (20, GUARD)])
# Knocked down: over onto his side, lying there at the end
DOWN = mix(STAND, {'_loc': (0, 0.2, -0.45), 'Hips': (-10, -85, 0), 'Neck': (-10, 0, 10), 'Head': (-10, 0, 10), 'Jaw': (25, 0, 0),
                   'Arm': (-30, 30, 0), 'ForeArm': (-20, 0, 0), 'UpLeg': (-35, 0, 0), 'Leg': (40, 0, 0), 'Tail1': (0, 0, -10), 'Tail3': (0, 0, -10)})
clip('KnockDown', [(0, GUARD), (5, mix(GUARD, {'_loc': (0, 0.15, -0.02), 'Hips': (-15, -20, 0), 'Neck': (-25, 0, 0), 'Jaw': (35, 0, 0), 'Arm': (-40, 50, 0)})),
                   (14, mix(DOWN, {'_loc': (0, 0.2, -0.35), 'Hips': (-10, -95, 0)})), (20, DOWN), (30, DOWN)])
clip('Dying', [(0, GUARD), (8, mix(GUARD, {'_loc': (0, 0.1, -0.05), 'Hips': (-10, -15, 0), 'Neck': (-30, 0, 0), 'Jaw': (45, 0, 0), 'Arm': (-50, 60, 0)})),
               (22, mix(DOWN, {'_loc': (0, 0.2, -0.4), 'Hips': (-10, -95, 0)})), (30, mix(DOWN, {'Jaw': (35, 0, 0), 'Neck': (5, 0, 10)})), (45, mix(DOWN, {'Jaw': (35, 0, 0), 'Neck': (5, 0, 10)}))])
clip('Roll', [(0, DOWN), (10, mix(DOWN, {'Hips': (-5, -60, 0), '_loc': (0, 0.15, -0.35), 'Arm': (-80, 20, 0)})),
              (20, mix(CROUCH, {'Hips': (10, -15, 0)})), (32, GUARD)])
# Grabbed by the other fighter: thrown over onto his back, and flying through the air
BACK = mix(STAND, {'_loc': (0, 0.1, -0.5), 'Hips': (-15, 175, 0), 'UpLeg': (-30, 0, 0), 'Leg': (40, 0, 0), 'Arm': (-20, 40, 0), 'Jaw': (30, 0, 0), 'Neck': (-15, 0, 0)})
clip('ThrowV', [(0, GUARD), (10, mix(GUARD, {'Hips': (-40, 60, 0), '_loc': (0, 0, -0.1), 'Arm': (-90, 40, 0), 'Jaw': (40, 0, 0)})), (22, mix(BACK, {'_loc': (0, 0.1, -0.4)})), (30, BACK)])
clip('Thrown', [(0, mix(GUARD, {'Arm': (-120, 50, 0), 'Jaw': (45, 0, 0), 'UpLeg': (-50, 0, 0)}, tail_sway(20, 20))),
                (10, mix(GUARD, {'Arm': (-60, 70, 0), 'Jaw': (35, 0, 0), 'UpLeg': (-20, 0, 0), 'Leg': (50, 0, 0)}, tail_sway(-20, 10))),
                (20, mix(GUARD, {'Arm': (-120, 50, 0), 'Jaw': (45, 0, 0), 'UpLeg': (-50, 0, 0)}, tail_sway(20, 20)))], loop=True)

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

# ------------------------------------------------------------------ previews (side view, a strip of frames per clip)
if preview:
    os.makedirs(preview, exist_ok=True)
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_WORKBENCH'; sc.display.shading.light = 'STUDIO'; sc.display.shading.color_type = 'TEXTURE'
    sc.render.resolution_x = sc.render.resolution_y = 360
    cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam')); sc.collection.objects.link(cam); sc.camera = cam
    cam.data.type = 'ORTHO'; cam.data.ortho_scale = 3.0
    views = {'side': (Vector((5, -0.1, 1.0)), Vector((-1, 0, 0))), 'front': (Vector((0.0, -5, 1.0)), Vector((0, 1, 0)))}
    for name, act in CLIPS.items():
        arm.animation_data.action = act
        f0, f1 = [int(x) for x in act.frame_range]
        for vn, (pos, d) in views.items():
            cam.location = pos; cam.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
            for i in range(5):
                f = round(f0 + (f1 - f0) * i / 4)
                sc.frame_set(f)
                sc.render.filepath = os.path.join(preview, f'{name}_{vn}_{i}.png')
                bpy.ops.render.render(write_still=True)
    print('DINO: previews in', preview)
    # one picture per clip: side view on top, front view below, five moments left to right
    import numpy as np
    for name in CLIPS:
        rows = []
        for vn in views:
            row = []
            for i in range(5):
                p = os.path.join(preview, f'{name}_{vn}_{i}.png')
                img = bpy.data.images.load(p); w, h = img.size
                row.append(np.array(img.pixels[:]).reshape(h, w, 4)); bpy.data.images.remove(img); os.remove(p)
            rows.append(np.concatenate(row, axis=1))
        sheet = np.concatenate(rows[::-1], axis=0)  # pixel rows go bottom-up
        out = bpy.data.images.new(name + '_sheet', sheet.shape[1], sheet.shape[0])
        out.pixels[:] = sheet.ravel(); out.filepath_raw = os.path.join(preview, name + '.png'); out.file_format = 'PNG'; out.save()
