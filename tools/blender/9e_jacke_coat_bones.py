# Jacke Nelson's suit (JackeNelson2): a coat front that can swing open, for his tommy gun finisher.
# The Rodin suit is one shell (the jacket front is painted on the vest, with nothing underneath), so the
# fronts can't simply be bent open. This copies each jacket front panel (lapel to side seam, hem to chest)
# as a thin flap just outside the coat, with a lining behind it, skinned 100% to a new bone:
#   LeftCoat / RightCoat: parented to Spine1, standing up along the side seam, so turning one about its own
#   length swings that front open like a door.
# Every clip keys both bones at scale 0.001, so in a normal fight the flaps are folded away to a point inside
# his side and he looks exactly as before. GorillaFinisherShow scales the left one up and turns it while his
# left hand pulls the coat open and his right hand reaches inside for the gun.
#   blender -b --python 9e_jacke_coat_bones.py -- in.fbx out.fbx Color.png [out=0.006] [lapel=0.10] [side=0.27]
# Run after 8_shoulder_weights.py JackeNelson2.fbx JackeNelson2.fbx radius=0.16 (the shoulder skin of the arm
# holes was 100% on the collarbone bones, so it stayed out in T-pose "wings" whenever his arms came down).
import bpy, bmesh, sys
import numpy as np
from mathutils import Vector
args = sys.argv[sys.argv.index('--') + 1:]
src, dst, tex = args[:3]
opt = dict(a.split('=') for a in args[3:])
OUT = float(opt.get('out', 0.006)); LAPEL = float(opt.get('lapel', 0.10)); SIDE = float(opt.get('side', 0.27))
TOP, HEM = float(opt.get('top', 1.22)), float(opt.get('hem', 0.70))
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src)
G = [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]
for a in bpy.data.actions: a.name = a.name.split('|')[-1]; a.use_fake_user = True
m = max((o for o in bpy.data.objects if o.type == 'MESH'), key=lambda o: len(o.data.vertices))
me = m.data
Mw = m.matrix_world; Mi = Mw.inverted(); N3 = Mw.to_3x3()

# The colour under each vertex, to keep the vest (darker, between the lapels) and the red shirt out of the flaps.
img = bpy.data.images.load(tex); w, h = img.size
px = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)
nv = len(me.vertices)
uv = np.empty(len(me.loops) * 2); me.uv_layers.active.data.foreach_get('uv', uv); uv = uv.reshape(-1, 2)
lv = np.empty(len(me.loops), int); me.loops.foreach_get('vertex_index', lv)
xs = np.clip((uv[:, 0] % 1) * w, 0, w - 1).astype(int); ys = np.clip((uv[:, 1] % 1) * h, 0, h - 1).astype(int)
col = np.zeros((nv, 3)); cnt = np.zeros(nv)
np.add.at(col, lv, px[ys, xs, :3]); np.add.at(cnt, lv, 1); col /= np.maximum(cnt, 1)[:, None]
co = np.array([(Mw @ v.co)[:] for v in me.vertices])
nrm = np.array([(N3 @ v.normal).normalized()[:] for v in me.vertices])
red = (col[:, 0] > col[:, 2] * 1.6) & (col[:, 0] > 0.12)

# 1. The bones, standing along each side seam (armature space).
Gi = G.matrix_world.inverted()
bpy.context.view_layer.objects.active = G
bpy.ops.object.mode_set(mode='EDIT')
eb = G.data.edit_bones
heads = {}
for side, sg in (('Left', 1), ('Right', -1)):
    sel = (sg * co[:, 0] > SIDE - 0.04) & (sg * co[:, 0] < SIDE + 0.02) & (co[:, 2] > HEM) & (co[:, 2] < TOP) & (nrm[:, 1] < -0.15)
    y = float(np.median(co[sel, 1])) if sel.any() else -0.02
    head = Vector((sg * SIDE, y, TOP)); tail = Vector((sg * SIDE, y, HEM))
    b = eb.new(side + 'Coat'); b.head = Gi @ head; b.tail = Gi @ tail; b.parent = eb['Spine1']; b.use_connect = False
    b.roll = 0.0
    heads[side] = head
    print('BONE', side + 'Coat', tuple(round(c, 3) for c in head), '->', tuple(round(c, 3) for c in tail))
bpy.ops.object.mode_set(mode='OBJECT')

# 2. The flaps: the front panel faces of each side, copied just outside the coat, plus a lining facing in.
for side in ('Left', 'Right'):
    if m.vertex_groups.get(side + 'Coat') is None: m.vertex_groups.new(name=side + 'Coat')
gidx = {s: m.vertex_groups[s + 'Coat'].index for s in ('Left', 'Right')}
bm = bmesh.new(); bm.from_mesh(me); bm.verts.ensure_lookup_table(); bm.faces.ensure_lookup_table()
dl = bm.verts.layers.deform.verify()
made = 0
for side, sg in (('Left', 1), ('Right', -1)):
    x = sg * co[:, 0]
    lapel = np.where(co[:, 2] > 0.86, LAPEL, LAPEL - 0.05)
    inside = (x > lapel) & (x < SIDE) & (co[:, 2] > HEM) & (co[:, 2] < TOP) & (nrm[:, 1] < -0.15) & ~red
    faces = [f for f in bm.faces if all(v.index < nv and inside[v.index] for v in f.verts)]
    # the biggest connected piece only (stray specks of matching colour elsewhere are left alone)
    fs = set(faces); seen = set(); best = []
    for f in faces:
        if f in seen: continue
        st = [f]; comp = []
        while st:
            g = st.pop()
            if g in seen: continue
            seen.add(g); comp.append(g)
            for e in g.edges:
                for o in e.link_faces:
                    if o in fs and o not in seen: st.append(o)
        if len(comp) > len(best): best = comp
    for lining in (False, True):
        dup = bmesh.ops.duplicate(bm, geom=best)
        nverts = [e for e in dup['geom'] if isinstance(e, bmesh.types.BMVert)]
        nfaces = [e for e in dup['geom'] if isinstance(e, bmesh.types.BMFace)]
        off = OUT - (0.0015 if lining else 0.0)
        for v in nverts:
            n = (N3 @ v.normal).normalized()
            v.co = Mi @ ((Mw @ v.co) + n * off)
            v[dl].clear(); v[dl][gidx[side]] = 1.0
        if lining: bmesh.ops.reverse_faces(bm, faces=nfaces)
        made += len(nfaces)
    print('FLAP', side, len(best), 'faces')
bm.to_mesh(me); bm.free(); me.update()
print('FLAPS', made, 'faces added (flap + lining)')

# 3. Folded away in every clip: both coat bones at scale 0.001 (the finisher opens them in the game).
for a in bpy.data.actions:
    f0, f1 = a.frame_range
    for side in ('Left', 'Right'):
        path = f'pose.bones["{side}Coat"].scale'
        for i in range(3):
            fc = None
            try: fc = a.fcurves.new(path, index=i, action_group=side + 'Coat')
            except Exception:
                try:
                    lay = a.layers[0] if a.layers else a.layers.new('Layer')
                    strip = lay.strips[0] if lay.strips else lay.strips.new(type='KEYFRAME')
                    bag = strip.channelbag(a.slots[0], ensure=True)
                    fc = bag.fcurves.new(path, index=i)
                except Exception as e: print('NO CURVE', a.name, e)
            if fc is None: continue
            fc.keyframe_points.insert(f0, 0.001); fc.keyframe_points.insert(f1, 0.001)
print('KEYED', len(bpy.data.actions), 'clips')

def setact(a):
    G.animation_data.action = a
    try: G.animation_data.action_slot = a.slots[0]
    except Exception: pass
if G.animation_data is None: G.animation_data_create()
if 'FightIdle' in bpy.data.actions: setact(bpy.data.actions['FightIdle'])
for o in bpy.data.objects: o.select_set(o.type in ('ARMATURE', 'MESH'))
bpy.context.view_layer.objects.active = G
bpy.ops.export_scene.fbx(filepath=dst, use_selection=True, object_types={'ARMATURE', 'MESH'}, apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
  add_leaf_bones=False, bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True,
  bake_anim_simplify_factor=0.3, path_mode='STRIP', mesh_smooth_type='FACE')
print('WROTE', dst)
