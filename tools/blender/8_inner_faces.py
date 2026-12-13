# Lines the inside of open clothing on a finished fighter (run on the game FBX, last).
# Preston: Jacke Nelson's "arms look like they aren't fully there, see-through in the back". The Rodin suit is a
# shell: the torn sleeves and the vest's arm holes are open edges with nothing behind them, and the game draws
# only the front of each face, so through an opening you look straight through the arm.
# This finds the open edges (boundary loops of at least minloop edges), takes every face within radius of them,
# and adds a copy facing inward (same UVs and skin weights), so the inside of a sleeve shows as dark cloth.
# Only faces near openings are copied, to keep the model light for phones.
#   blender -b --python 8_inner_faces.py -- in.fbx out.fbx [radius=0.25] [minloop=20] [below=<z>] [simplify=0.5]
#   radius: metres round an opening (rest pose).  minloop: smaller holes are ignored.
#   below: only openings whose centre is lower than this (metres), to leave the mouth alone.
# Jacke Nelson: radius=0.18 below=1.4 (his sleeves and arm holes; the mouth from 8_gorilla_jaw.py is skipped).
import bpy, bmesh, sys, os
from mathutils import Vector, kdtree

argv = sys.argv[sys.argv.index('--') + 1:]
args = [a for a in argv if '=' not in a]
opt = dict(a.split('=', 1) for a in argv if '=' in a)
src, dst = args[0], args[1]
R = float(opt.get('radius', 0.25)); MINLOOP = int(opt.get('minloop', 20)); SIMPLIFY = float(opt.get('simplify', 0.5))
BELOW = float(opt.get("below", 99))

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src)
G = [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]
for a in bpy.data.actions:
    a.name = a.name.split('|')[-1]
    a.use_fake_user = True
model = max((o for o in bpy.data.objects if o.type == 'MESH'), key=lambda o: len(o.data.vertices))
if model.data.get('inner_faces'):
    sys.exit('This model already has inner faces')

bm = bmesh.new(); bm.from_mesh(model.data)
bm.verts.ensure_lookup_table(); bm.edges.ensure_lookup_table()
bnd = [e for e in bm.edges if e.is_boundary]
adj = {}
for e in bnd:
    for v in e.verts: adj.setdefault(v.index, []).append(e)
seen = set(); keep = []
for e in bnd:
    if e.index in seen: continue
    stack, grp = [e], []
    while stack:
        x = stack.pop()
        if x.index in seen: continue
        seen.add(x.index); grp.append(x)
        for v in x.verts:
            stack += [y for y in adj[v.index] if y.index not in seen]
    zc = sum((g.verts[0].co.z + g.verts[1].co.z) / 2 for g in grp) / len(grp)
    if len(grp) >= MINLOOP and zc < BELOW:
        keep.append(grp)
        c = sum(((g.verts[0].co + g.verts[1].co) / 2 for g in grp), Vector()) / len(grp)
        print('OPENING', len(grp), 'edges at', tuple(round(x, 3) for x in c))
pts = {v.index: v.co.copy() for g in keep for e in g for v in e.verts}
kd = kdtree.KDTree(len(pts))
for i, (k, co) in enumerate(pts.items()): kd.insert(co, i)
kd.balance()
faces = [f for f in bm.faces if any(kd.find(v.co)[2] <= R for v in f.verts)]
print('COPYING', len(faces), 'of', len(bm.faces), 'faces')
res = bmesh.ops.duplicate(bm, geom=faces)
new = [g for g in res['geom'] if isinstance(g, bmesh.types.BMFace)]
bmesh.ops.reverse_faces(bm, faces=new)
bm.to_mesh(model.data); bm.free()
model.data['inner_faces'] = 1
print('FACES NOW', len(model.data.polygons))

bpy.ops.object.select_all(action='DESELECT')
G.select_set(True)
for o in bpy.data.objects:
    if o.type == 'MESH': o.select_set(True)
bpy.context.view_layer.objects.active = G
bpy.ops.export_scene.fbx(filepath=dst, use_selection=True, object_types={'ARMATURE', 'MESH'}, apply_scale_options='FBX_SCALE_ALL',
                         axis_forward='-Z', axis_up='Y', add_leaf_bones=False, bake_anim=True, bake_anim_use_all_actions=True,
                         bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=SIMPLIFY,
                         path_mode='STRIP', mesh_smooth_type='FACE')
print('CLIPS', len(bpy.data.actions))
