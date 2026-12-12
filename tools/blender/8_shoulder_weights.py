# Smooths the skin weights round the shoulders of a finished fighter (run on the game FBX, after step 6).
# Heat weights on a bulky Rodin model (Megaton's steel shoulders) split the deltoid plates between the
# chest and the upper arm, so they tear and fold into the body when the arm comes up or across.
# This:
#   1. blends the weights of every vertex near a shoulder joint with its neighbours' (many passes, fading out
#      with distance), so a plate bends in one piece instead of tearing;
#   2. gives the top of the deltoid (above and beside the joint) part to the Shoulder bone, so it rides up
#      with the collarbone instead of diving into the neck and chest;
#   3. keeps at most 4 bones per vertex.
#   blender -b --python 8_shoulder_weights.py -- in.fbx out.fbx [radius=0.11] [passes=30] [cap=0.45]
#   radius: how far round the shoulder joint, as a share of the height. cap: how much of the deltoid top goes to Shoulder.
#   metal=<Name>_MetalRough.png (from 0_slim_rodin.py): the metal parts near the shoulder (steel armour) go to the Arm bone whole,
#   wherever they sit, so a pauldron moves as one piece with the arm; cloth and skin keep their weights.
import bpy, sys
import numpy as np
args = sys.argv[sys.argv.index('--') + 1:]
src, dst = args[:2]
opt = dict(a.split('=') for a in args[2:])
R = float(opt.get('radius', 0.11)); passes = int(opt.get('passes', 30)); cap = float(opt.get('cap', 0.0)); lat = float(opt.get('lateral', 0.03))
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src)
G = [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]
for a in bpy.data.actions: a.name = a.name.split('|')[-1]; a.use_fake_user = True
mesh = max((o for o in bpy.data.objects if o.type == 'MESH'), key=lambda o: len(o.data.vertices))
me = mesh.data; nv = len(me.vertices)
co = np.empty(nv * 3); me.vertices.foreach_get('co', co); co = co.reshape(-1, 3)
Mw = np.array(mesh.matrix_world); co = co @ Mw[:3, :3].T + Mw[:3, 3]           # world space, rest pose
H = co[:, 2].max() - co[:, 2].min()
names = [g.name for g in mesh.vertex_groups]
# which vertices are metal (glTF packing: blue = metallic), from the texture at their UVs
metal = np.zeros(nv, bool)
if opt.get('metal'):
    img = bpy.data.images.load(opt['metal']); w, h = img.size
    px = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)
    uv = np.empty(len(me.loops) * 2); me.uv_layers.active.data.foreach_get('uv', uv); uv = uv.reshape(-1, 2)
    lv = np.empty(len(me.loops), int); me.loops.foreach_get('vertex_index', lv)
    xs = np.clip((uv[:, 0] % 1) * w, 0, w - 1).astype(int); ys = np.clip((uv[:, 1] % 1) * h, 0, h - 1).astype(int)
    mv = np.zeros(nv); np.maximum.at(mv, lv, px[ys, xs, 2])
    metal = mv > 0.5
    print('METAL verts', int(metal.sum()), 'of', nv)
W = np.zeros((nv, len(names)))
for v in me.vertices:
    for g in v.groups: W[v.index, g.group] = g.weight
ed = np.empty(len(me.edges) * 2, int); me.edges.foreach_get('vertices', ed); ed = ed.reshape(-1, 2)
gw = G.matrix_world
def joint(n): return np.array(gw @ G.data.bones[n].head_local)

def gi(n): return names.index(n) if n in names else None
total = 0
for side in ('Left', 'Right'):
    sh = joint(side + 'Arm'); r = R * H
    d = np.linalg.norm(co - sh, axis=1)
    region = d < r
    # how strongly each vertex is blended: all the way inside 60% of the radius, fading to nothing at the edge
    a = np.clip((r - d) / (0.4 * r), 0, 1) * 0.6
    sel = np.nonzero(region)[0]; total += len(sel)
    # past the shoulder joint (out along the arm) the armour belongs to the arm: the chest's share moves to the Arm bone,
    # so the plates come down with the arm instead of staying out where the T-pose had them and flaring
    a_i = gi(side + 'Arm'); sg = 1 if side == 'Left' else -1
    if a_i is not None and lat > 0:
        out = sg * (co[:, 0] - sh[0])
        f = np.clip((out + lat * H) / (2 * lat * H), 0, 1) * (d < r * 1.4) * (co[:, 2] > sh[2] - 0.07 * H)
        f = np.maximum(f, (metal & (d < r * 1.6) & (co[:, 2] > sh[2] - 0.12 * H) & (sg * co[:, 0] > 0.02 * H)).astype(float))
        torso = [gi(n) for n in ('Spine', 'Spine1', 'Spine2', 'Neck', side + 'Shoulder') if gi(n) is not None]
        moved = W[:, torso].sum(1) * f
        W[:, torso] *= (1 - f)[:, None]; W[:, a_i] += moved
        print(side, 'armour verts moved to the arm', int((moved > 0.05).sum()))
    # neighbour sums over edges (both ways)
    for _ in range(passes):
        S = np.zeros_like(W); C = np.zeros(nv)
        np.add.at(S, ed[:, 0], W[ed[:, 1]]); np.add.at(S, ed[:, 1], W[ed[:, 0]])
        np.add.at(C, ed[:, 0], 1); np.add.at(C, ed[:, 1], 1)
        avg = S[sel] / np.maximum(C[sel], 1)[:, None]
        W[sel] = W[sel] * (1 - a[sel, None]) + avg * a[sel, None]
    # the smoothing pulled a little chest back into the armour next to the shirt: give it back to the arm
    if a_i is not None and metal.any():
        f2 = metal & (d < r * 1.6) & (co[:, 2] > sh[2] - 0.12 * H) & (sg * co[:, 0] > 0.02 * H)
        moved = W[np.ix_(f2, torso)].sum(1); W[np.ix_(f2, torso)] = 0; W[f2, a_i] += moved
    # the deltoid top: above the joint and out past the collarbone, part rides on the Shoulder bone
    s_i, a_i = gi(side + 'Shoulder'), gi(side + 'Arm')
    if s_i is not None and a_i is not None:
        sg = 1 if side == 'Left' else -1
        out = sg * (co[:, 0] - sh[0])
        up = co[:, 2] - sh[2]
        top = region & (up > -0.01 * H) & (out > -0.05 * H) & (out < 0.06 * H)
        k = cap * np.clip(up / (0.04 * H), 0, 1) * np.clip((r - d) / (0.5 * r), 0, 1)
        move = np.minimum(W[top, a_i], k[top] * (W[top, a_i] + W[top, s_i]))
        W[top, a_i] -= move; W[top, s_i] += move
        print(side, 'deltoid verts moved to Shoulder', int(top.sum()), 'mean', float(move.mean()) if top.any() else 0)
# the steel down the arms: a few gentle passes so the plates at the elbow bend together instead of splitting into shards
if metal.any():
    armg = [gi(s + n) for s in ('Left', 'Right') for n in ('Arm', 'ForeArm', 'Hand') if gi(s + n) is not None]
    sel = np.nonzero(metal & (W[:, armg].sum(1) > 0.9))[0]
    for _ in range(int(opt.get('armpasses', 8))):
        S = np.zeros_like(W); C = np.zeros(nv)
        np.add.at(S, ed[:, 0], W[ed[:, 1]]); np.add.at(S, ed[:, 1], W[ed[:, 0]])
        np.add.at(C, ed[:, 0], 1); np.add.at(C, ed[:, 1], 1)
        W[sel] = W[sel] * 0.5 + S[sel] / np.maximum(C[sel], 1)[:, None] * 0.5
    print('ARM steel smoothed', len(sel))
# at most 4 bones a vertex, nothing under 2%
order = np.argsort(-W, 1)
keep = np.zeros_like(W, bool); np.put_along_axis(keep, order[:, :4], True, 1)
W[~keep] = 0; W[W < 0.02] = 0; W /= np.maximum(W.sum(1, keepdims=True), 1e-6)
print('SHOULDERS smoothed', total, 'verts')
for i, n in enumerate(names):
    g = mesh.vertex_groups[n]
    g.remove(list(range(nv)))
    col = W[:, i]; idx = np.nonzero(col > 0)[0]
    for val in np.unique(np.round(col[idx], 3)):
        g.add(idx[np.round(col[idx], 3) == val].tolist(), float(val), 'REPLACE')
def setact(a):
    G.animation_data.action = a
    try: G.animation_data.action_slot = a.slots[0]
    except Exception: pass
if 'FightIdle' in bpy.data.actions: setact(bpy.data.actions['FightIdle'])
for o in bpy.data.objects: o.select_set(o.type in ('ARMATURE', 'MESH'))
bpy.ops.export_scene.fbx(filepath=dst, use_selection=True, object_types={'ARMATURE', 'MESH'}, apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
  add_leaf_bones=False, bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True,
  bake_anim_simplify_factor=0.3, path_mode='STRIP', mesh_smooth_type='FACE')
print('WROTE', dst)
