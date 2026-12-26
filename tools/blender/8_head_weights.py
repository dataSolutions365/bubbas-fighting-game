# Gives a finished fighter's whole face to the Head bone (run on the game FBX, after 9_fists.py).
# Heat weights on a Rodin model can split the face between Head and Neck when the Head bone sits high (Ice Queen:
# Head at eye level, cheeks and jaw ~60% Neck), so when the head turns the lower face stays with the neck and the
# face twists: narrow, nose pushed over, mouth lopsided. This ramps every vertex near the middle of the body from
# its own weights to all Head between z0 and z1 (metres, rest pose, world height), so the face moves in one piece and
# the bend happens in the neck below the chin. At most 4 bones per vertex.
#   blender -b --python 8_head_weights.py -- in.fbx out.fbx z0=<under the chin> z1=<at the chin> [width=0.14] [back=0.14] [front=<width>] [pose=FightIdle]
#   width: half-width (metres, left-right and front-back from the Head bone) of the column that is changed (fading out
#   over another half width), so the
#   shoulders, collar and arms keep their weights. back: below z1, how far behind the Head bone (Blender +Y = behind)
#   the ramp reaches; 0 leaves the back of the neck and a high collar on the neck. Above z1 the whole column is Head.
#   front: how far in front of the Head bone (-Y) the column reaches, for a face that sits well forward of the bone. Print-out: the Head/Neck share of the changed vertices before and after.
import bpy, sys
import numpy as np
args = sys.argv[sys.argv.index('--') + 1:]
src, dst = args[:2]
opt = dict(a.split('=') for a in args[2:])
z0 = float(opt['z0']); z1 = float(opt['z1']); width = float(opt.get('width', 0.14)); back = float(opt.get('back', width)); front = float(opt.get('front', width))
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src)
G = [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]
for a in bpy.data.actions: a.name = a.name.split('|')[-1]; a.use_fake_user = True
mesh = max((o for o in bpy.data.objects if o.type == 'MESH'), key=lambda o: len(o.data.vertices))
me = mesh.data; nv = len(me.vertices)
co = np.empty(nv * 3); me.vertices.foreach_get('co', co); co = co.reshape(-1, 3)
Mw = np.array(mesh.matrix_world); co = co @ Mw[:3, :3].T + Mw[:3, 3]
names = [g.name for g in mesh.vertex_groups]; hi = names.index('Head')
ni = names.index('Neck') if 'Neck' in names else None
head = np.array(G.matrix_world @ G.data.bones['Head'].head_local)
W = np.zeros((nv, len(names)))
for v in me.vertices:
    for g in v.groups: W[v.index, g.group] = g.weight
W /= np.maximum(W.sum(1, keepdims=True), 1e-6)
t = np.clip((co[:, 2] - z0) / (z1 - z0), 0, 1)
t = t * t * (3 - 2 * t)
# fade out over another half width round the column, so a collar or hair that crosses its edge bends instead of tearing
dy = co[:, 1] - head[1]; dy = np.where(dy < 0, dy * width / front, dy)  # in front (-Y) the column reaches 'front' (a nose sits well forward)
r = np.maximum(np.abs(co[:, 0] - head[0]), np.abs(dy))
f = np.clip((1.5 * width - r) / (0.5 * width), 0, 1); f = f * f * (3 - 2 * f)
t *= f * ((co[:, 2] >= z1) | (co[:, 1] - head[1] < back))
sel = t > 0
def share(M):
    s = M[sel].sum(0); s = s / max(s.sum(), 1e-6)
    return 'Head %.2f Neck %.2f' % (s[hi], s[ni] if ni is not None else 0)
before = share(W)
other = W.copy(); other[:, hi] = 0
hw = np.maximum(W[:, hi], t)
W2 = other * ((1 - hw) / np.maximum(other.sum(1), 1e-6))[:, None]; W2[:, hi] = hw
W2[other.sum(1) < 1e-6, hi] = 1.0
W = np.where(sel[:, None], W2, W)
order = np.argsort(-W, 1); keep = np.zeros_like(W, bool); np.put_along_axis(keep, order[:, :4], True, 1)
W[~keep] = 0; W[W < 0.02] = 0; W /= np.maximum(W.sum(1, keepdims=True), 1e-6)
print('HEAD weights', int(sel.sum()), 'verts;', 'before', before, '| after', share(W))
for i, n in enumerate(names):
    g = mesh.vertex_groups[n]; g.remove(list(range(nv)))
    col = W[:, i]; idx = np.nonzero(col > 0)[0]
    for val in np.unique(np.round(col[idx], 3)):
        g.add(idx[np.round(col[idx], 3) == val].tolist(), float(val), 'REPLACE')
pose = opt.get('pose', 'FightIdle')
if pose in bpy.data.actions:
    G.animation_data.action = bpy.data.actions[pose]
    try: G.animation_data.action_slot = bpy.data.actions[pose].slots[0]
    except Exception: pass
for o in bpy.data.objects: o.select_set(o.type in ('ARMATURE', 'MESH'))
bpy.ops.export_scene.fbx(filepath=dst, use_selection=True, object_types={'ARMATURE', 'MESH'}, apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
  add_leaf_bones=False, bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True,
  bake_anim_simplify_factor=0.3, path_mode='STRIP', mesh_smooth_type='FACE')
print('WROTE', dst)
