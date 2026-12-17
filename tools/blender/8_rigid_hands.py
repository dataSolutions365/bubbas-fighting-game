# Makes whatever a fighter holds in each hand (Metal Zinc's saw blades) move rigidly with the hand bone, so the
# heat weights from 1_humanoid_rig.py can't bend or stretch it with the forearm. Run on the game FBX.
#   blender -b --python 8_rigid_hands.py -- in.fbx out.fbx [radius=0.2] [back=0.35] [reach=0.09] [hub=0]
# 1. A vertex goes wholly to <Side>Hand when it is within `radius` of the hand's middle (between Hand and HandEnd)
#    and lies past `back` of the forearm (0 = elbow, 1 = wrist), or when it is in a loose mesh piece whose middle
#    is within 0.3 m of the hand.
# 2. Heat weights leak the forearm and hand onto nearby body parts (hip and leg spikes beside the saws), so those
#    weights are taken off vertices more than `reach` m from the bones. The ring just inside goes half and half,
#    so the wrist doesn't crease.
# hub: body vertices within this share of a held piece's radius from its middle (the fingers round it) go to the
#    hand too. 0 (off) for Metal Zinc, whose hips are close to the saws.
import bpy, sys
import numpy as np
from mathutils import Vector
args = sys.argv[sys.argv.index('--') + 1:]
src, dst = args[:2]
opt = dict(a.split('=', 1) for a in args[2:] if '=' in a)
RAD = float(opt.get('radius', 0.2)); BACK = float(opt.get('back', 0.35)); REACH = float(opt.get('reach', 0.09)); HUB = float(opt.get('hub', 0))
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src)
G = [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]
for a in bpy.data.actions: a.name = a.name.split('|')[-1]; a.use_fake_user = True
mesh = max((o for o in bpy.data.objects if o.type == 'MESH'), key=lambda o: len(o.data.vertices))
me = mesh.data; nv = len(me.vertices)
co = np.array([(mesh.matrix_world @ v.co)[:] for v in me.vertices])
def head(n): return np.array((G.matrix_world @ G.data.bones[n].head_local)[:])
def seg(n):
    b = G.data.bones[n]; return np.array((G.matrix_world @ b.head_local)[:]), np.array((G.matrix_world @ b.tail_local)[:])
def dseg(p, a, b):
    ab = b - a; t = min(1.0, max(0.0, float((p - a) @ ab / max(ab @ ab, 1e-9)))); return float(np.linalg.norm(p - (a + t * ab)))

# loose pieces (union-find over edges)
par = np.arange(nv)
def find(i):
    while par[i] != i: par[i] = par[par[i]]; i = par[i]
    return i
for e in me.edges:
    a, b = find(e.vertices[0]), find(e.vertices[1])
    if a != b: par[a] = b
root = np.array([find(i) for i in range(nv)])

for side in ('Left', 'Right'):
    elbow, wrist = head(side + 'ForeArm'), head(side + 'Hand')
    end_name = side + 'HandEnd' if side + 'HandEnd' in G.data.bones else None
    tip = head(end_name) if end_name else np.array((G.matrix_world @ G.data.bones[side + 'Hand'].tail_local)[:])
    mid = (wrist + tip) / 2
    arm = wrist - elbow; L = np.linalg.norm(arm); arm /= L
    t = (co - elbow) @ arm / L                         # 0 at the elbow, 1 at the wrist
    d = np.linalg.norm(co - mid, axis=1)
    hard = (d < RAD) & (t > BACK)
    for r in np.unique(root):
        m = root == r
        if m.sum() < nv * 0.5 and np.linalg.norm(co[m].mean(0) - mid) < 0.3:
            # the piece, and the fingers round its hub (the body inside the middle of its outline)
            c = co[m].mean(0); pr = np.linalg.norm(co[m] - c, axis=1).max()
            hub = np.linalg.norm(co - c, axis=1) < pr * HUB
            hard |= m | hub
            print('HELD PIECE %s: %d vertices, middle %s, radius %.3f, %d hub vertices' % (side, m.sum(), np.round(c, 3), pr, (hub & ~m).sum()))
    # Heat weights also leak the arm onto body parts that sit near it in the rest pose (Metal Zinc's leg and hip spikes
    # beside his saws): those tear into long needles when the arm moves. Take the forearm and hand off anything that
    # isn't near them, and give it to its other bones (or the nearest body bone).
    segs = {n: seg(n) for n in (side + 'ForeArm', side + 'Hand')}
    reach = {side + 'ForeArm': REACH, side + 'Hand': REACH}
    body = [b.name for b in G.data.bones if not b.name.startswith(tuple(side + p for p in ('Shoulder', 'Arm', 'ForeArm', 'Hand', 'Fingers', 'Thumb')))]
    bsegs = {n: seg(n) for n in body if n in mesh.vertex_groups}
    freed = 0
    for i in np.nonzero(~hard)[0]:
        v = me.vertices[int(i)]
        for n, (a, b) in segs.items():
            g = mesh.vertex_groups.get(n)
            if g is None: continue
            w = next((x.weight for x in v.groups if x.group == g.index), 0)
            if w > 0 and dseg(co[i], a, b) > reach[n]:
                g.remove([int(i)]); freed += 1
        if sum(x.weight for x in v.groups) < 1e-4:
            near = min(bsegs, key=lambda n: dseg(co[i], *bsegs[n]))
            mesh.vertex_groups[near].add([int(i)], 1.0, 'REPLACE')
    print('CLEAN %s: took the forearm/hand off %d far vertex weights' % (side, freed))
    near_arm = np.array([min(dseg(p, *segs[side + 'ForeArm']), dseg(p, *segs[side + 'Hand'])) < REACH for p in co])
    soft = ~hard & near_arm & (d < RAD * 1.25) & (t > BACK - 0.15)
    hand = mesh.vertex_groups.get(side + 'Hand') or mesh.vertex_groups.new(name=side + 'Hand')
    for idx, w in ((np.nonzero(hard)[0], 1.0), (np.nonzero(soft)[0], 0.5)):
        for i in idx:
            v = me.vertices[int(i)]
            for g in list(v.groups):
                if g.group != hand.index: mesh.vertex_groups[g.group].add([int(i)], g.weight * (1 - w), 'REPLACE')
            hand.add([int(i)], w if w == 1.0 else max(w, next((g.weight for g in v.groups if g.group == hand.index), 0)), 'REPLACE')
    print('RIGID %s: %d vertices wholly on the hand, %d blended (hand middle %s)' % (side, hard.sum(), soft.sum(), np.round(mid, 3)))

for o in bpy.data.objects: o.select_set(o.type in ('ARMATURE', 'MESH'))
G.animation_data.action = bpy.data.actions.get('FightIdle') or bpy.data.actions[0]
bpy.ops.export_scene.fbx(filepath=dst, use_selection=True, object_types={'ARMATURE', 'MESH'}, apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
  add_leaf_bones=False, bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True,
  bake_anim_simplify_factor=0.3, path_mode='STRIP', mesh_smooth_type='FACE')
print('WROTE', dst, 'clips', len(bpy.data.actions))
