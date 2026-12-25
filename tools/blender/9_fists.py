# Closed fists for the Rodin fighters (their hands come without finger bones, so every punch was open-handed).
# Run on the game FBX (after step 6, and after 8_shoulder_weights.py for Megaton).
# Adds three curl bones to each hand, <Side>Fingers1 at the knuckles, <Side>Fingers2 at the middle of the
# fingers and <Side>Thumb, skins the finger part of the hand mesh to them (the vertices past the knuckles, measured along
# the hand), and keys them:
#   a full fist in the punch, strike and guard clips,
#   closed round the grip in the sword and hammer clips (right hand; the left makes a fist),
#   a loose half-curl everywhere else, and open hands for grabs and throws.
#   blender -b --python 9_fists.py -- in.fbx out.fbx [knuckle=0.5] [fist=78] [thumb=40] [thumbmin=20]
#   knuckle: where the knuckles are, as a share of the hand from the wrist to the finger tips. fist: degrees per joint.
#   thumb: how far the thumb folds across, in degrees. (The thumb is the edge of the hand on the palm-and-inside,
#   short of the finger tips; it stays on the hand bone in the curl.)
import bpy, sys, math, os
import numpy as np
from mathutils import Vector, Matrix, Quaternion
args = sys.argv[sys.argv.index('--') + 1:]
src, dst = args[:2]
opt = dict(a.split('=') for a in args[2:] if '=' in a)
KN = float(opt.get('knuckle', 0.5)); FIST = math.radians(float(opt.get('fist', 78))); THUMB = math.radians(float(opt.get('thumb', 40)))
THUMB_MIN = int(opt.get('thumbmin', 20))  # thumb verts needed for a thumb bone (Ice Queen needs 15)
FIST_CLIPS = {'BoxIdle', 'FightIdle', 'Jab', 'Cross', 'Hook', 'BodyJab', 'BodyCross', 'PowerPunch', 'Uppercut', 'GuardBlock',
              'Speedbag', 'GroundPunch', 'JumpAttack', 'Flex', 'RoarMutant', 'Knee', 'FlyingKnee', 'HighKick', 'FrontKick', 'SpinKick',
              'KickBack', 'KickFront', 'KickSide', 'DropKick', 'FlipKick', 'Sweep', 'Capoeira', 'GorillaRun', 'GorillaWalk', 'RunArc',
              'HammerSmash', 'JumpSlam', 'Whirlwind', 'Spin', 'Victory'}
OPEN_CLIPS = {'Grab', 'ChokeLift', 'ThrowA', 'ThrowV', 'Fling', 'Thrown', 'Dying', 'KnockDown', 'Roll', 'GroundRise'}
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src)
G = [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]
for a in bpy.data.actions: a.name = a.name.split('|')[-1]; a.use_fake_user = True
mesh = max((o for o in bpy.data.objects if o.type == 'MESH'), key=lambda o: len(o.data.vertices))
me = mesh.data; nv = len(me.vertices)
co = np.empty(nv * 3); me.vertices.foreach_get('co', co); co = co.reshape(-1, 3)
Mm = np.array(G.matrix_world.inverted() @ mesh.matrix_world)
co = co @ Mm[:3, :3].T + Mm[:3, 3]                   # in the armature's space (where the bones' rest matrices are)
names = [g.name for g in mesh.vertex_groups]
W = np.zeros((nv, len(names) + 6))
for v in me.vertices:
    for g in v.groups: W[v.index, g.group] = g.weight
SWORD_CLIPS = {a.name for a in bpy.data.actions if a.name.startswith(('Sword', 'Hammer')) or a.name in ('FlipSlash', 'SlideSlash', 'SkyCutter', 'BladeSpin')}
H = co[:, 2].max() - co[:, 2].min() if (co[:, 2].max() - co[:, 2].min()) > 0.3 else co[:, 1].max() - co[:, 1].min()

def setact(a):
    G.animation_data.action = a
    try: G.animation_data.action_slot = a.slots[0]
    except Exception: pass

made = {}
bpy.context.view_layer.objects.active = G
bpy.ops.object.mode_set(mode='EDIT')
eb = G.data.edit_bones
for side, sg in (('Left', 1), ('Right', -1)):
    hand = eb[side + 'Hand']; hi = names.index(side + 'Hand')
    w0 = np.array(hand.head); u = np.array(hand.tail - hand.head); u /= np.linalg.norm(u)
    # the hand: vertices mostly on the hand bone (or the hand plus forearm near the wrist) and past the wrist
    t = (co - w0) @ u
    m = (W[:, hi] > 0.5) & (t > 0)
    if m.sum() < 30: print(side, 'HAND too few verts', int(m.sum())); continue
    # the hand's own frame: along the fingers (u), across the knuckles (a), out of the palm (n), by PCA
    P = co[m] - co[m].mean(0); P -= np.outer(P @ u, u)
    ev, evec = np.linalg.eigh(P.T @ P)
    n = evec[:, np.argsort(ev)[1]]   # the thinnest direction across the hand (index 0 is u itself, ~zero spread)
    n -= u * (n @ u); n /= np.linalg.norm(n)
    # palm side: the thumb is on it, and in a T/A pose the palm faces down and in toward the body
    want = np.array((-sg * 0.6, 0.0, -1.0)); want /= np.linalg.norm(want)
    if n @ want < 0: n = -n
    a = np.cross(n, u); a /= np.linalg.norm(a)
    tl = np.percentile(t[m], 99.5)                  # wrist to finger tips
    k1, k2 = KN * tl, (KN + (1 - KN) * 0.45) * tl
    # the finger joints sit a little toward the palm side of the hand's middle
    mid = co[m].mean(0); mid = mid - u * ((mid - w0) @ u)
    j1 = mid + u * k1; j2 = mid + u * k2
    b1 = eb.new(side + 'Fingers1'); b1.head = Vector(j1); b1.tail = Vector(j2); b1.parent = hand
    b2 = eb.new(side + 'Fingers2'); b2.head = Vector(j2); b2.tail = Vector(mid + u * tl); b2.parent = b1
    for b in (b1, b2): b.align_roll(Vector(n))
    # the thumb: far to the thumb side across the knuckles and short of the finger tips
    across = (co - w0) @ a; widths = across[m]
    lo_, hi_ = np.percentile(widths, 3), np.percentile(widths, 97)
    # which edge the thumb is on: it sticks out sideways from the palm, near the wrist, further than the little finger does
    palm = m & (t < k1 * 0.9); cen = np.median(across[palm])
    sgn = 1 if np.percentile(across[palm], 99) - cen > cen - np.percentile(across[palm], 1) else -1
    edge = (across - (lo_ if sgn < 0 else hi_)) * sgn   # 0 at that edge, negative inside
    thumb = m & (edge > -0.18 * (hi_ - lo_)) & (t < k2)
    print(side, 'thumb on the', 'a+' if sgn > 0 else 'a-', 'side, a =', np.round(a, 2))
    tb = None
    if thumb.sum() > THUMB_MIN:
        tt = t[thumb]; base_t = np.percentile(tt, 15)
        p0 = co[thumb & (t < np.percentile(tt, 30))].mean(0); p1 = co[thumb & (t > np.percentile(tt, 80))].mean(0)
        tb = eb.new(side + 'Thumb'); tb.head = Vector(p0); tb.tail = Vector(p1); tb.parent = hand; tb.align_roll(Vector(n))
    made[side] = dict(u=u, n=n, a=a, k1=k1, k2=k2, tl=tl, w0=w0, m=m, t=t, thumb=thumb, thumb_base=(np.percentile(t[thumb], 15) if tb else None),
                      thumb_dir=(np.array(tb.tail - tb.head) if tb else None))
    print(side, 'hand verts', int(m.sum()), 'length %.3f knuckles %.3f mid %.3f' % (tl, k1, k2), 'palm', np.round(n, 2))
bpy.ops.object.mode_set(mode='OBJECT')

# skin: past the knuckles moves with Fingers1, the outer half with Fingers2, blended over a short stretch.
# The thumb (out to the palm-and-side of the hand, nearer the wrist) stays on the hand.
for side, d in made.items():
    names += [side + 'Fingers1', side + 'Fingers2'] + ([side + 'Thumb'] if d['thumb_base'] is not None else [])
    i1, i2 = names.index(side + 'Fingers1'), names.index(side + 'Fingers2')
    hi = names.index(side + 'Hand')
    t, m, tl, thumb = d['t'], d['m'], d['tl'], d['thumb']
    band = 0.08 * tl
    f1 = np.clip((t - d['k1'] + band) / (2 * band), 0, 1)
    f2 = np.clip((t - d['k2'] + band) / (2 * band), 0, 1)
    f1[thumb] = 0; f2[thumb] = 0
    ft = np.zeros(nv)
    if d['thumb_base'] is not None:
        ft[thumb] = np.clip((t[thumb] - d['thumb_base']) / (0.12 * tl), 0, 1)
    mm = m.copy()
    hand_w = W[mm, hi].copy()
    W[mm, i2] = hand_w * f2[mm]
    W[mm, i1] = hand_w * (f1[mm] - f2[mm])
    if d['thumb_base'] is not None: W[mm, names.index(side + 'Thumb')] = hand_w * ft[mm]
    W[mm, hi] = hand_w * (1 - f1[mm] - ft[mm])
    print(side, 'finger verts', int((f1[mm] > 0.5).sum()), 'thumb verts', int(thumb.sum()))
W = W[:, :len(names)]
for i, nme in enumerate(names):
    g = mesh.vertex_groups.get(nme) or mesh.vertex_groups.new(name=nme)
    g.remove(list(range(nv)))
    col = W[:, i]; idx = np.nonzero(col > 0.005)[0]
    for val in np.unique(np.round(col[idx], 3)):
        g.add(idx[np.round(col[idx], 3) == val].tolist(), float(val), 'REPLACE')

# curl keys: the same curl for the whole clip (a rotation round the knuckle line, tips toward the palm)
def curl_q(side, amount):
    d = made[side]
    pb = G.pose.bones[side + 'Fingers1']
    # the knuckle axis in the bone's own space
    R = pb.bone.matrix_local.to_3x3().inverted()
    ax = R @ Vector(d['a']); ax.normalize()
    # tips go toward the palm (n): turn round a so that u goes toward n
    test = Quaternion(ax, 0.3) @ (R @ Vector(d['u']))
    s = 1 if test.dot(R @ Vector(d['n'])) > 0 else -1
    return Quaternion(ax, s * amount)
def thumb_q(side, amount):
    # the thumb folds across in front of the curled fingers: round the hand's long axis, its tip toward the palm side
    d = made[side]; pb = G.pose.bones[side + 'Thumb']
    R = pb.bone.matrix_local.to_3x3().inverted()
    ax = R @ Vector(d['u']); ax.normalize()
    tip = R @ Vector(d['thumb_dir'])
    s = 1 if (Quaternion(ax, 0.3) @ tip).dot(R @ Vector(d['n'])) > tip.dot(R @ Vector(d['n'])) else -1
    return Quaternion(ax, s * amount)
for act in bpy.data.actions:
    if act.name in OPEN_CLIPS: amt = {'Left': 0.15, 'Right': 0.15}
    elif act.name in SWORD_CLIPS: amt = {'Left': 1.0, 'Right': 0.75}
    elif act.name in FIST_CLIPS: amt = {'Left': 1.0, 'Right': 1.0}
    else: amt = {'Left': 0.45, 'Right': 0.45}
    setact(act)
    f0, f1 = int(act.frame_range[0]), int(act.frame_range[1])
    for side in made:
        q1 = curl_q(side, FIST * amt[side]); q2 = curl_q(side, FIST * amt[side])
        keys = [(side + 'Fingers1', q1), (side + 'Fingers2', q2)]
        if side + 'Thumb' in G.pose.bones: keys.append((side + 'Thumb', thumb_q(side, THUMB * amt[side])))
        for bn, q in keys:
            pb = G.pose.bones[bn]; pb.rotation_mode = 'QUATERNION'; pb.rotation_quaternion = q
            for f in (f0, f1): pb.keyframe_insert('rotation_quaternion', frame=f)
setact(bpy.data.actions['FightIdle'] if 'FightIdle' in bpy.data.actions else bpy.data.actions[0])
for o in bpy.data.objects: o.select_set(o.type in ('ARMATURE', 'MESH'))
bpy.ops.export_scene.fbx(filepath=dst, use_selection=True, object_types={'ARMATURE', 'MESH'}, apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
  add_leaf_bones=False, bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True,
  bake_anim_simplify_factor=0.3, path_mode='STRIP', mesh_smooth_type='FACE')
print('FISTS', dst, 'clips', len(bpy.data.actions))
