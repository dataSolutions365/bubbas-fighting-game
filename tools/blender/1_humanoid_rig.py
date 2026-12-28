# Step 1 for any person-shaped model that came without bones (the Rodin fighters, after
# 0_slim_rodin.py). Finds the joints from the mesh itself (feet, hands, torso), builds the
# Mixamo-named skeleton the other fighters use, skins the body with heat weights and cleans them.
#   blender -b --python 1_humanoid_rig.py -- <slim.blend> <out.blend> [sword=1.1] [shoulder=0.10] [reach=0.065]
#        [hips=.535] [knee=.285] [neck=.815] [head=.862] [shz=.79] [hand=.105] [hipx=.052]   (share of the height)
#   sword: sword length in m (adds SwordTip and SwordGrip). shoulder: shoulder joint distance from the middle,
#   as a share of the height (0.10 for most, more for very broad fighters). reach: how far from the arm bones
#   (share of the height) the arms still pull the mesh; smaller keeps capes and coats still.
#   gown=1: a long dress down to the floor (Ice Queen). The feet are hidden, so they go under the hips instead of
#   being found, and the skirt follows the hips (with a little of each leg near the top) instead of tearing between the legs.
# Writes out.blend and out.fbx (the fbx is the input of 3_retarget_mixamo.py).
# The model must stand on z=0 facing -Y, in a T- or A-pose. With a sword length it also adds the
# SwordTip bone (no skin) to the right hand, held the way the hooded warrior holds his, and a
# SwordGrip bone where the separate sword model's grip goes.
import bpy, sys, os, math
import numpy as np
from mathutils import Vector, Matrix
args = sys.argv[sys.argv.index('--') + 1:]
src, dst = args[0], args[1]
opt = dict(a.split('=') for a in args[2:])
gown = opt.get('gown', '0') == '1'; sword_len = float(opt.get('sword', 0)); shoulder = float(opt.get('shoulder', 0.10)); reach = float(opt.get('reach', 0.065))
# joint heights as a share of the height (a person's; a big-headed or long-armed fighter needs others)
P = {'hips': .535, 'knee': .285, 'neck': .815, 'head': .862, 'shz': .79, 'hand': .105, 'hipx': .052}
P.update({k: float(v) for k, v in opt.items() if k in P})
bpy.ops.wm.open_mainfile(filepath=src)
mesh = bpy.data.objects['model']
for o in [o for o in bpy.data.objects if o is not mesh]: bpy.data.objects.remove(o, do_unlink=True)
# stray scraps the decimate leaves behind (a few loose triangles) make the heat-weight solve fail for
# the WHOLE body (every vertex empty, then torn faces in motion), so drop islands under 50 vertices first
import bmesh
bm = bmesh.new(); bm.from_mesh(mesh.data); bm.verts.ensure_lookup_table(); seen = set(); scraps = []
for v in bm.verts:
    if v in seen: continue
    stack = [v]; seen.add(v); isl = []
    while stack:
        x = stack.pop(); isl.append(x)
        for e in x.link_edges:
            o = e.other_vert(x)
            if o not in seen: seen.add(o); stack.append(o)
    if len(isl) < 50: scraps += isl
if scraps: bmesh.ops.delete(bm, geom=scraps, context='VERTS'); bm.to_mesh(mesh.data)
bm.free(); print('SCRAPS removed verts', len(scraps))
co = np.array([v.co[:] for v in mesh.data.vertices]); nv = len(co)
H = co[:, 2].max(); X, Y, Z = co[:, 0], co[:, 1], co[:, 2]
print('HEIGHT %.3f verts %d' % (H, nv))

def centroid(p, r, mask=None):
    """centre of the vertices within r of p (twice, so it settles inside the limb)"""
    p = np.array(p, float)
    for _ in range(2):
        m = np.linalg.norm(co - p, axis=1) < r
        if mask is not None: m &= mask
        if m.sum() < 5: break
        p = co[m].mean(0)
    return p

# --- torso: depth centre ---
sp = lambda t: P['hips'] + (P['neck'] - P['hips']) * t   # a height along the spine, 0 = hips, 1 = neck
torso = (Z > sp(.05) * H) & (Z < sp(.65) * H) & (np.abs(X) < 0.08 * H)
y0 = float((Y[torso].min() + Y[torso].max()) / 2)   # middle of the chest's depth (the front has more detail than the back)
print('TORSO y0 %.3f' % y0)

# --- feet ---
J = {}
for s, sg in (('Left', 1), ('Right', -1)):
    f = (Z < 0.045 * H) & (sg * X > 0.01 * H)
    if gown: f &= (np.abs(X) < 0.13 * H) & (np.abs(Y - y0) < 0.13 * H)   # the feet under the skirt, not its hem
    fx = float(np.median(X[f])) if f.sum() > 20 else sg * 0.06 * H
    toe = float(Y[f].min()) if f.sum() > 20 else y0 - 0.075 * H; heel = float(Y[f].max()) if f.sum() > 20 else y0 + 0.06 * H; L = heel - toe
    if gown: print('GOWN %s foot verts %d x %.3f toe %.3f heel %.3f' % (s, int(f.sum()), fx, toe, heel))
    J[s + 'Foot'] = np.array((fx, heel - 0.27 * L, 0.06 * H))
    J[s + 'ToeBase'] = np.array((fx, toe + 0.28 * L, 0.022 * H))
    J[s + 'Toe_End'] = np.array((fx, toe + 0.02 * L, 0.018 * H))
    hipx = sg * P['hipx'] * H
    J[s + 'UpLeg'] = np.array((hipx, y0, (P['hips'] - .02) * H))
    knee = J[s + 'UpLeg'] + (J[s + 'Foot'] - J[s + 'UpLeg']) * 0.5; knee[2] = P['knee'] * H
    kc = centroid(knee, 0.07 * H, (sg * X > 0) & (np.abs(Z - knee[2]) < 0.03 * H))
    knee[0] = kc[0]; knee[1] = kc[1] - 0.005 * H   # bones a little in front of the leg centre at the knee
    J[s + 'Leg'] = knee
    if gown:   # the knee from the leg inside the skirt (the skirt itself is much wider)
        kc = centroid(knee, 0.05 * H, (sg * X > 0) & (np.abs(Z - knee[2]) < 0.03 * H) & (np.abs(X) < 0.13 * H) & (np.abs(Y - y0) < 0.13 * H))
        knee[0] = kc[0]; knee[1] = kc[1] - 0.005 * H
        print('GOWN %s knee %s' % (s, np.round(knee, 3)))
    else: J[s + 'Foot'][0] = centroid(J[s + 'Foot'], 0.05 * H, sg * X > 0)[0]

# --- spine and head ---
def mid_y(z0, z1, xw):
    m = (Z > z0 * H) & (Z < z1 * H) & (np.abs(X) < xw * H)
    return float((Y[m].min() + Y[m].max()) / 2) if m.sum() > 10 else y0
J['Hips'] = np.array((0, mid_y(sp(-.12), sp(.09), .08), sp(0) * H))
J['Spine'] = np.array((0, mid_y(sp(.09), sp(.27), .08), sp(.18) * H))
J['Spine1'] = np.array((0, mid_y(sp(.27), sp(.45), .08), sp(.36) * H))
J['Spine2'] = np.array((0, mid_y(sp(.45), sp(.66), .08), sp(.55) * H))
J['Neck'] = np.array((0, mid_y(P['neck'] - .015, P['neck'] + .025, .035), P['neck'] * H))
J['Head'] = np.array((0, mid_y(P['head'] - .01, P['head'] + .04, .04), P['head'] * H))
J['HeadTop_End'] = np.array((0, J['Head'][1], 0.985 * H))
for k in ('Hips', 'Spine', 'Spine1', 'Spine2'): J[k][1] = J[k][1] + 0.005 * H   # spine sits a little behind the middle

# --- arms: shoulder from the height, hand from the farthest point ---
sh_z = P['shz'] * H
for s, sg in (('Left', 1), ('Right', -1)):
    shx = sg * shoulder * H
    sh = np.array((shx, y0, sh_z))
    # the hand is the part that reaches farthest out to the side (a cape or coat hangs closer in)
    side = (sg * X > abs(shx) + 0.05 * H) & (Z > 0.4 * H)
    far = co[side][(sg * X[side]).argmax()]
    near = co[side][np.linalg.norm(co[side] - far, axis=1) < 0.12 * H]
    tip = near[np.linalg.norm(near - sh, axis=1).argmax()]
    L = np.linalg.norm(tip - sh); u = (tip - sh) / L
    wrist = sh + u * (L - P['hand'] * H)
    # centre the wrist and elbow inside the arm (a slab across the arm)
    def slab(p, r):
        t = (co - p) @ u; perp = np.linalg.norm((co - p) - np.outer(t, u), axis=1)
        m = (np.abs(t) < 0.012 * H) & (perp < r) & (sg * X > 0)
        return co[m].mean(0) if m.sum() > 5 else p
    wrist = slab(wrist, 0.05 * H)
    elbow = slab(sh + (wrist - sh) * 0.53, 0.045 * H)
    J[s + 'Shoulder'] = np.array((sg * 0.025 * H, y0 - 0.005 * H, sh_z - 0.01 * H))
    J[s + 'Arm'] = sh; J[s + 'ForeArm'] = elbow; J[s + 'Hand'] = wrist
    J[s + 'HandEnd'] = wrist + (tip - wrist) * 0.8
    print('%s arm: shoulder %s elbow %s wrist %s tip %s' % (s, np.round(sh, 3), np.round(elbow, 3), np.round(wrist, 3), np.round(tip, 3)))
for k in sorted(J): print('J %-14s %s' % (k, np.round(J[k], 3)))

CHAIN = {'Hips': (None, 'Spine'), 'Spine': ('Hips', 'Spine1'), 'Spine1': ('Spine', 'Spine2'), 'Spine2': ('Spine1', 'Neck'),
         'Neck': ('Spine2', 'Head'), 'Head': ('Neck', 'HeadTop_End')}
for s in ('Left', 'Right'):
    CHAIN.update({s + 'Shoulder': ('Spine2', s + 'Arm'), s + 'Arm': (s + 'Shoulder', s + 'ForeArm'), s + 'ForeArm': (s + 'Arm', s + 'Hand'),
                  s + 'Hand': (s + 'ForeArm', s + 'HandEnd'), s + 'UpLeg': ('Hips', s + 'Leg'), s + 'Leg': (s + 'UpLeg', s + 'Foot'),
                  s + 'Foot': (s + 'Leg', s + 'ToeBase'), s + 'ToeBase': (s + 'Foot', s + 'Toe_End')})
ad = bpy.data.armatures.new('Armature'); arm = bpy.data.objects.new('Armature', ad)
bpy.context.scene.collection.objects.link(arm)
bpy.context.view_layer.objects.active = arm; bpy.ops.object.mode_set(mode='EDIT')
def roll_for(name): return Vector((0, -1, 0)) if 'Foot' not in name and 'Toe' not in name else Vector((0, 0, 1))
for name, (par, tail) in CHAIN.items():
    eb = ad.edit_bones.new(name); eb.head = Vector(J[name]); eb.tail = Vector(J[tail]); eb.align_roll(roll_for(name))
for name, (par, tail) in CHAIN.items():
    if par: ad.edit_bones[name].parent = ad.edit_bones[par]; ad.edit_bones[name].use_connect = False
if sword_len > 0:
    # the hooded warrior's hand and sword point (1_warrior_rig.py), in his hand's own frame
    wh = ad.edit_bones.new('tmp'); wh.head = (-.33, .155, .92); wh.tail = (-.37, .13, .80); wh.align_roll(Vector((0, -1, 0)))
    Mw = wh.matrix.copy(); ad.edit_bones.remove(wh)
    w_tip = Mw.inverted() @ Vector((-0.953, -0.287, 0.233)); w_tail = Mw.inverted() @ Vector((-1.014, -0.331, 0.168))
    c0 = Vector((-0.749, -0.123, 0.429)); dl = Vector((0.612, 0.443, 0.655)).normalized(); fist = Vector((-0.35, 0.14, 0.86))
    w_grip = Mw.inverted() @ (c0 + dl * (fist - c0).dot(dl))   # his sword line where it passes through his fist
    hand = ad.edit_bones['RightHand']; Mh = hand.matrix.copy()
    sc = sword_len / 1.10                                      # his blade: ~1.1 m from the pommel to the point
    g = Mh @ (w_grip * 1.0); t = Mh @ (w_grip + (w_tip - w_grip) * sc)
    tip = ad.edit_bones.new('SwordTip'); tip.head = t; tip.tail = t + (t - g).normalized() * 0.08 * sc
    tip.parent = hand; tip.use_deform = False
    grip = ad.edit_bones.new('SwordGrip'); grip.head = g; grip.tail = g + (t - g).normalized() * 0.1
    grip.align_roll(Mh.to_3x3() @ Vector((0, 0, 1))); grip.parent = hand; grip.use_deform = False
    print('SWORD grip %s tip %s' % (np.round(g[:], 3), np.round(t[:], 3)))
bpy.ops.object.mode_set(mode='OBJECT')

# --- skin: heat weights, then clean-up (as for the hooded warrior) ---
for o in bpy.data.objects: o.select_set(o in (mesh, arm))
bpy.context.view_layer.objects.active = arm
bpy.ops.object.parent_set(type='ARMATURE_AUTO')
names = list(CHAIN)
W = np.zeros((nv, len(names)))
for v in mesh.data.vertices:
    for g in v.groups:
        n = mesh.vertex_groups[g.group].name
        if n in names: W[v.index, names.index(n)] = g.weight
def segdist(p, a, b):
    a = np.array(a); b = np.array(b); d = b - a; t = np.clip(((p - a) @ d) / (d @ d), 0, 1)
    return np.linalg.norm(p - (a + np.outer(t, d)), axis=1)
D = np.stack([segdist(co, J[n], J[CHAIN[n][1]]) for n in names], 1)
# arms only move what is close to the arm (so a coat or cape doesn't lift with a punch)
for n in names:
    if any(k in n for k in ('Arm', 'Hand')) and 'Shoulder' not in n:
        i = names.index(n); W[D[:, i] > reach * H, i] = 0
# legs don't pull the other leg, the arms or the head
for n in names:
    i = names.index(n)
    if n.startswith('Left') and ('Leg' in n or 'Foot' in n or 'Toe' in n): W[X < -0.01 * H, i] = 0
    if n.startswith('Right') and ('Leg' in n or 'Foot' in n or 'Toe' in n): W[X > 0.01 * H, i] = 0
empty = W.sum(1) < 1e-4
print('EMPTY before fill', int(empty.sum()))
if empty.any():
    near = np.argsort(D[empty], 1)[:, :2]; dd = np.take_along_axis(D[empty], near, 1) + 1e-3; ww = 1 / dd; ww /= ww.sum(1, keepdims=True)
    rows = np.nonzero(empty)[0]
    for k in range(2): W[rows, near[:, k]] = ww[:, k]
W /= W.sum(1, keepdims=True)
if gown:
    # the skirt: below the waist it follows the hips, with a share of the leg on its own side that grows to
    # 12% down at the knees and fades to 50/50 across the middle, so a kick swings it a little without tearing it.
    # The legs inside it go with the skirt too: given their own weights (gownlegs=1) they kick out from under it,
    # but in a wide stance (Cross, Flex) they poke through the front of the dress.
    waist = J['Hips'][2] + 0.03 * H
    armw = W[:, [names.index(s + b) for s in ('Left', 'Right') for b in ('Arm', 'ForeArm', 'Hand')]].sum(1)
    armd = np.min(D[:, [names.index(s + b) for s in ('Left', 'Right') for b in ('ForeArm', 'Hand')]], 1)
    armd[armw > 0.3] = 0.0  # spread fingers reach past the hand bone: anything the heat weights gave the arms stays on them
    legd = np.min(D[:, [names.index(s + b) for s in ('Left', 'Right') for b in ('UpLeg', 'Leg', 'Foot', 'ToeBase')]], 1)
    legs = (legd < 0.045 * H) & (Z < J['Hips'][2] - 0.12 * H) & (opt.get('gownlegs', '0') == '1')
    m = (Z < waist) & (armd > 0.035 * H) & ~legs   # the hands hang below the waist in her A-pose: leave them on the arms
    print('GOWN legs inside the skirt', int(legs.sum()))
    k = np.clip((waist - Z) / (waist - P['knee'] * H), 0, 1) * 0.12
    side = np.clip(0.5 + X / (0.12 * H), 0, 1)   # 1 = all left, 0 = all right
    W[m] = 0; W[m, names.index('Hips')] = 1 - k[m]
    W[m, names.index('LeftUpLeg')] = k[m] * side[m]; W[m, names.index('RightUpLeg')] = k[m] * (1 - side[m])
    print('GOWN skirt verts', int(m.sum()), 'below', round(float(waist), 3))
# loose pieces worn on the head (a feather or clip tied into the hair) move with the head as one piece,
# otherwise the neck and shoulders pull them apart and bits fly off with the arms
bm = bmesh.new(); bm.from_mesh(mesh.data); bm.verts.ensure_lookup_table(); seen = set(); hi = names.index('Head')
for v in bm.verts:
    if v in seen: continue
    stack = [v]; seen.add(v); isl = []
    while stack:
        x = stack.pop(); isl.append(x.index)
        for e in x.link_edges:
            o = e.other_vert(x)
            if o not in seen: seen.add(o); stack.append(o)
    if len(isl) < 0.1 * nv and co[isl, 2].mean() > J['Neck'][2]:
        W[isl] = 0; W[isl, hi] = 1; print('HEAD PIECE verts', len(isl), 'at', np.round(co[isl].mean(0), 3))
bm.free()
for g in list(mesh.vertex_groups): mesh.vertex_groups.remove(g)
for i, n in enumerate(names):
    g = mesh.vertex_groups.new(name=n); col = W[:, i]
    for val in np.unique(np.round(col[col > 0.01], 3)):
        g.add(np.nonzero(np.round(col, 3) == val)[0].tolist(), float(val), 'REPLACE')

# a dummy Idle so later steps have a rest action
idle = bpy.data.actions.new('Idle'); idle.use_fake_user = True
arm.animation_data_create(); arm.animation_data.action = idle
for pb in arm.pose.bones: pb.rotation_mode = 'QUATERNION'; pb.keyframe_insert('rotation_quaternion', frame=1)
for o in bpy.data.objects: o.select_set(o in (arm, mesh))
bpy.ops.wm.save_as_mainfile(filepath=dst)
bpy.ops.export_scene.fbx(filepath=os.path.splitext(dst)[0] + '.fbx', use_selection=True, object_types={'ARMATURE', 'MESH'}, apply_scale_options='FBX_SCALE_ALL',
  axis_forward='-Z', axis_up='Y', add_leaf_bones=False, bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
  path_mode='STRIP', mesh_smooth_type='FACE')
print('RIGGED', dst)
