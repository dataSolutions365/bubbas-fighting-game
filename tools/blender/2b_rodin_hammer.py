# Gives a Rodin fighter the gorilla's war hammer and its two swings, HammerSmash and HammerSide.
# Used for Jacke Nelson's pinstripe-suit model (JackeNelson2). Run it on the game FBX AFTER 9_fists.py: the hammer
# is placed by the finger bones that step adds, across the fist with the head on the thumb side.
#   blender -b --python 2b_rodin_hammer.py -- <ArmoredGorilla.fbx> <in.fbx> <out.fbx> [grip=0.18] [back=0.05]
# The hammer mesh and its colours are taken from the old gorilla (ArmoredGorilla.fbx, object "WarHammer"), scaled to
# the new fighter's height. grip: how far toward the palm the handle sits, from the knuckles (share of the hand length).
# back: how far back toward the wrist.
# The swings are made as in 2_gorilla_hammer_moves.py: an IK target for the right hand starting from the fight stance,
# with the offsets scaled to this fighter's arm, and the hand turned so the hammer head points where it should.
# The game finds the hammer by name (its renderer name has "Hammer" in it) and shows it only during the swings.
import bpy, sys, math
import numpy as np
from mathutils import Vector, Matrix
args = sys.argv[sys.argv.index('--') + 1:]
old, src, dst = args[:3]
opt = dict(a.split('=') for a in args[3:] if '=' in a)
GRIP = float(opt.get('grip', 0.18)); BACK = float(opt.get('back', 0.05))

def arm_of():
    return [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]
def height(o):
    zs = [(o.matrix_world @ v.co).z for v in o.data.vertices]
    return max(zs) - min(zs)
def pca(P):
    c = P.mean(0); w, V = np.linalg.eigh((P - c).T @ (P - c)); return c, V[:, ::-1]

# ---- the old gorilla's hammer: shape, grip point, which end is the head, which way its faces point ----
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=old)
A = arm_of(); A.data.pose_position = 'REST'; bpy.context.view_layer.update()
ham = bpy.data.objects['WarHammer']; body = [o for o in bpy.data.objects if o.type == 'MESH' and o is not ham][0]
H_old = height(body)
L_old = A.pose.bones['RightArm'].length + A.pose.bones['RightForeArm'].length
hb_old = A.pose.bones['RightHand']; HMo = A.matrix_world @ hb_old.matrix
grip_old = np.array(HMo @ Vector((0, hb_old.length * 0.5, 0)))   # 2_gorilla_hammer_moves.py put the grip mid-hand
hm = ham.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
P = np.array([tuple(ham.matrix_world @ v.co) for v in hm.vertices])
faces = [list(p.vertices) for p in hm.polygons]
uv = [tuple(hm.uv_layers.active.data[li].uv) for p in hm.polygons for li in p.loop_indices] if hm.uv_layers else None
mat_idx = [p.material_index for p in hm.polygons]
def _col(m):
    b = next((n for n in (m.node_tree.nodes if m.use_nodes and m.node_tree else []) if n.type == 'BSDF_PRINCIPLED'), None)
    return (tuple(b.inputs['Base Color'].default_value), b.inputs['Metallic'].default_value, b.inputs['Roughness'].default_value) if b else (tuple(m.diffuse_color), 0.5, 0.5)
mats = [(m.name, _col(m)) for m in ham.data.materials if m]
c, V = pca(P); ax = V[:, 0]
t = (P - c) @ ax; tg = (grip_old - c) @ ax
if t.max() - tg < tg - t.min(): ax = -ax; t = -t; tg = -tg       # ax now points from the grip to the head
g = c + ax * tg                                                  # the grip, on the handle's line
head = P[t > t.max() - 0.12 * (t.max() - t.min())]
hc, HV = pca(head - np.outer((head - head.mean(0)) @ ax, ax))
face = HV[:, 0]; face -= ax * (face @ ax); face /= np.linalg.norm(face)   # the head's long axis: the way its faces point
print('OLD height %.3f arm %.3f hammer length %.3f' % (H_old, L_old, t.max() - t.min()))

# ---- the new fighter (with finger bones from 9_fists.py) ----
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src)
arm = arm_of(); body = max((o for o in bpy.data.objects if o.type == 'MESH'), key=lambda o: len(o.data.vertices))
sc = bpy.context.scene
for a in bpy.data.actions: a.name = a.name.split('|')[-1]; a.use_fake_user = True
if 'RightFingers1' not in arm.data.bones: sys.exit('run 9_fists.py first: no RightFingers1 bone')
H_new = height(body); k = H_new / H_old
L_new = arm.pose.bones['RightArm'].length + arm.pose.bones['RightForeArm'].length
print('NEW height %.3f arm %.3f  size %.3f  arm ratio %.3f' % (H_new, L_new, k, L_new / L_old))
W = arm.matrix_world
bh = arm.data.bones['RightHand']; bf1 = arm.data.bones['RightFingers1']; bf2 = arm.data.bones['RightFingers2']
wrist = np.array(W @ bh.head_local); j1 = np.array(W @ bf1.head_local)
u = np.array(W.to_3x3() @ (bh.tail_local - bh.head_local)); u /= np.linalg.norm(u)
n = np.array(W.to_3x3() @ bf1.matrix_local.to_3x3().col[2]); n -= u * (n @ u); n /= np.linalg.norm(n)   # out of the palm
a = np.cross(n, u); a /= np.linalg.norm(a)
tl = (np.array(W @ bf2.tail_local) - wrist) @ u
if 'RightThumb' in arm.data.bones and (np.array(W @ arm.data.bones['RightThumb'].head_local) - wrist) @ a < 0: a = -a   # head on the thumb side
G = j1 + n * GRIP * tl - u * BACK * tl
# turn the hammer: handle (grip to head) along a, faces along u (the way the knuckles punch)
src_m = np.column_stack([ax, face, np.cross(ax, face)])
dst_m = np.column_stack([a, u, np.cross(a, u)])
Rm = dst_m @ src_m.T
verts = (P - g) @ Rm.T * k + G
# the head's direction in the hand bone's own frame, for aiming the swings
HMr = (W @ bh.matrix_local).to_3x3()
loc_a = HMr.inverted() @ Vector(a); loc_a.normalize()
axes = {'TRACK_X': Vector((1, 0, 0)), 'TRACK_NEGATIVE_X': Vector((-1, 0, 0)), 'TRACK_Z': Vector((0, 0, 1)), 'TRACK_NEGATIVE_Z': Vector((0, 0, -1))}
track = max(axes, key=lambda kk: axes[kk].dot(loc_a))
print('head in hand frame', [round(x, 2) for x in loc_a], 'aiming', track, 'off by %.1f deg' % math.degrees(axes[track].angle(loc_a)))

def fcurves(act):
    try: return list(act.layers[0].strips[0].channelbags[0].fcurves)
    except Exception: return list(act.fcurves)
def setact(act):
    arm.animation_data.action = act
    try: arm.animation_data.action_slot = act.slots[0]
    except Exception: pass
stance = bpy.data.actions['BoxIdle']; f0 = stance.frame_range[0]
def static_copy(name, length):
    b = stance.copy(); b.name = name; b.use_fake_user = True
    for fc in fcurves(b):
        v = fc.evaluate(f0)
        while len(fc.keyframe_points): fc.keyframe_points.remove(fc.keyframe_points[0])
        fc.keyframe_points.insert(1, v); fc.keyframe_points.insert(length, v)
    return b

# ---- the swings ----
R = L_new / L_old
tgt = bpy.data.objects.new('IKTarget', None); sc.collection.objects.link(tgt)
pole = bpy.data.objects.new('IKPole', None); sc.collection.objects.link(pole)
fa = arm.pose.bones['RightForeArm']
ik = fa.constraints.new('IK'); ik.target = tgt; ik.chain_count = 2; ik.pole_target = pole; ik.pole_angle = math.radians(-90)
aim = bpy.data.objects.new('Aim', None); sc.collection.objects.link(aim)
hb = arm.pose.bones['RightHand']
dt = hb.constraints.new('DAMPED_TRACK'); dt.target = aim; dt.track_axis = track
def swing(name, keys, length, spine_keys, aims):
    base = static_copy(name + '_base', length)
    setact(base); sc.frame_set(1); bpy.context.view_layer.update()
    S = arm.matrix_world @ arm.pose.bones['RightArm'].head
    H0 = (arm.matrix_world @ hb.head).copy()
    L = L_new * 0.97
    pole.location = S + Vector((-0.6, 0.5, -0.2)) * R
    for f, dv in aims:
        aim.location = S + Vector(dv).normalized() * 10; aim.keyframe_insert('location', frame=f)
    for f, off in keys:
        p = H0 if off is None else S + Vector(off) * R
        d = p - S
        if d.length > L: p = S + d.normalized() * L
        tgt.location = p; tgt.keyframe_insert('location', frame=f)
    sp = arm.pose.bones['Spine1']
    for f, deg in spine_keys:
        sc.frame_set(f)
        sp.rotation_mode = 'QUATERNION'
        Rx = Matrix.Rotation(math.radians(deg), 4, 'X')
        bm = arm.matrix_world @ sp.matrix
        sp.matrix = arm.matrix_world.inverted() @ (Matrix.Translation(bm.to_translation()) @ Rx @ Matrix.Translation(-bm.to_translation())) @ bm
        bpy.context.view_layer.update()
        sp.keyframe_insert('rotation_quaternion', frame=f)
    bpy.context.view_layer.objects.active = arm; arm.select_set(True)
    bpy.ops.object.mode_set(mode='POSE'); bpy.ops.pose.select_all(action='SELECT')
    bpy.ops.nla.bake(frame_start=1, frame_end=length, only_selected=False, visual_keying=True, clear_constraints=False,
                     use_current_action=False, bake_types={'POSE'})
    bpy.ops.object.mode_set(mode='OBJECT')
    act = arm.animation_data.action; act.name = name; act.use_fake_user = True
    bpy.data.actions.remove(base)
    tgt.animation_data_clear(); aim.animation_data_clear()
    print('BAKED', name, act.frame_range[:])
# offsets from the right shoulder (old gorilla metres); faces -Y, right side is -X, up is +Z. aims: where the head points
swing('HammerSmash', [(1, None), (8, (-0.05, 0.35, 0.55)), (13, (0.12, -0.85, -0.25)), (17, (0.15, -0.6, -0.6)), (27, None)], 27,
      [(1, 0), (8, 8), (13, -28), (17, -30), (27, 0)],
      [(1, (0, 0.9, 0.4)), (8, (0, 0.5, 1)), (13, (0, -1, -0.4)), (17, (0, -0.3, -1)), (27, (0, 0.9, 0.4))])
swing('HammerSide', [(1, None), (7, (-0.55, 0.25, 0.15)), (12, (0.3, -0.75, -0.05)), (16, (0.6, -0.3, -0.15)), (25, None)], 25,
      [(1, 0), (7, 0), (12, -12), (16, -10), (25, 0)],
      [(1, (0, 0.9, 0.4)), (7, (-1, 0.6, 0.3)), (12, (0.4, -1, 0)), (16, (1, -0.2, 0)), (25, (0, 0.9, 0.4))])
fa.constraints.remove(ik); hb.constraints.remove(dt)
for o in (tgt, pole, aim): bpy.data.objects.remove(o)
for act in [x for x in bpy.data.actions if x.name.startswith(('IKTarget', 'Aim'))]: bpy.data.actions.remove(act)

# ---- the hammer mesh, skinned to the right hand ----
me = bpy.data.meshes.new('WarHammer')
me.from_pydata([tuple(v) for v in verts], [], faces)
if uv:
    ul = me.uv_layers.new(name='UVMap')
    for i, cc in enumerate(uv): ul.data[i].uv = cc
for nm, (col, met, rough) in mats:
    m = bpy.data.materials.new(nm); m.use_nodes = True; m.diffuse_color = col
    b = next(x for x in m.node_tree.nodes if x.type == 'BSDF_PRINCIPLED')
    b.inputs['Base Color'].default_value = col; b.inputs['Metallic'].default_value = met; b.inputs['Roughness'].default_value = rough
    me.materials.append(m)
for p, mi in zip(me.polygons, mat_idx): p.material_index = mi
me.update()
h = bpy.data.objects.new('WarHammer', me); sc.collection.objects.link(h)
h.parent = arm; h.matrix_parent_inverse = arm.matrix_world.inverted()
vg = h.vertex_groups.new(name='RightHand'); vg.add(list(range(len(me.vertices))), 1.0, 'REPLACE')
md = h.modifiers.new('Armature', 'ARMATURE'); md.object = arm
print('ACTIONS', len(bpy.data.actions), sorted(x.name for x in bpy.data.actions))
setact(bpy.data.actions['FightIdle'])
for o in bpy.data.objects: o.select_set(o.type in ('ARMATURE', 'MESH'))
bpy.ops.export_scene.fbx(filepath=dst, use_selection=True, object_types={'ARMATURE', 'MESH'},
  apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', add_leaf_bones=False,
  bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
  bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.3, path_mode='STRIP', mesh_smooth_type='FACE')
