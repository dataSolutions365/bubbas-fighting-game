# Metal Zinc: his forearm saw blades (and spikes) were skinned to the thigh bones, so they stayed with his legs
# when his arms moved. Each loose piece whose centre is nearest an arm bone but is weighted to a leg goes 100% on
# that arm bone (rigid); stray body vertices next to an arm that follow a leg are moved to the nearest arm bone.
import bpy, bmesh, sys
from mathutils import Vector
from mathutils.geometry import intersect_point_line
argv = sys.argv[sys.argv.index('--') + 1:]
src, dst = argv[0], argv[1]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src)
G = [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]
for a in bpy.data.actions:
    a.name = a.name.split('|')[-1]; a.use_fake_user = True
m = max((o for o in bpy.data.objects if o.type == 'MESH'), key=lambda o: len(o.data.vertices))
names = {g.index: g.name for g in m.vertex_groups}
segs = {b.name: (G.matrix_world @ b.head_local, G.matrix_world @ b.tail_local) for b in G.data.bones}
ARM = [n for n in segs if any(k in n for k in ('Arm', 'Hand')) and 'Index' not in n and 'Thumb' not in n and 'Middle' not in n and 'Ring' not in n and 'Pinky' not in n]
LEG = [n for n in segs if 'Leg' in n or 'Foot' in n or n == 'Hips']
def dist(p, n):
    h, t = segs[n]; q, f = intersect_point_line(p, h, t); f = min(1, max(0, f)); return (p - (h + (t - h) * f)).length
def group(n): return m.vertex_groups.get(n) or m.vertex_groups.new(name=n)
def rigid(idx, bone):
    for vg in m.vertex_groups:
        vg.remove([idx])
    group(bone).add([idx], 1.0, 'REPLACE')
me = m.data
bm = bmesh.new(); bm.from_mesh(me); bm.verts.ensure_lookup_table()
seen = set(); isl = []
for v in bm.verts:
    if v.index in seen: continue
    st = [v]; comp = []
    while st:
        x = st.pop()
        if x.index in seen: continue
        seen.add(x.index); comp.append(x.index)
        st += [e.other_vert(x) for e in x.link_edges if e.other_vert(x).index not in seen]
    isl.append(comp)
bm.free()
isl.sort(key=len, reverse=True)
def top(i):
    gs = sorted(((g.weight, m.vertex_groups[g.group].name) for g in me.vertices[i].groups if g.weight > 0.01), reverse=True)
    return gs[0][1] if gs else None
moved = 0
for comp in isl[1:]:
    c = sum((m.matrix_world @ me.vertices[i].co for i in comp), Vector()) / len(comp)
    near = min(segs, key=lambda n: dist(c, n))
    onleg = sum(1 for i in comp if top(i) in LEG) / len(comp)
    if near in ARM and onleg > 0.3:
        print(f'PIECE {len(comp)} verts at ({c.x:.2f},{c.y:.2f},{c.z:.2f}) was {onleg*100:.0f}% on legs -> 100% {near}')
        for i in comp: rigid(i, near)
        moved += len(comp)
# Small loose spikes beside the arms (outside the legs, which reach |x| 0.3) that were split between thigh and shin.
for comp in isl[1:]:
    if len(comp) > 60: continue
    c = sum((m.matrix_world @ me.vertices[i].co for i in comp), Vector()) / len(comp)
    if abs(c.x) < 0.38 or c.z < 0.35: continue
    if not any(top(i) in LEG for i in comp): continue
    near = min(ARM, key=lambda n: dist(c, n))
    print(f'CHIP {len(comp)} verts at ({c.x:.2f},{c.y:.2f},{c.z:.2f}) -> 100% {near}')
    for i in comp: rigid(i, near)
    moved += len(comp)
# Arm vertices anywhere (the scanned arms touch the hips and are joined to them): leg weight -> nearest arm bone.
LEGSEG = [n for n in LEG if n in segs]
side = {}
stray = 0
for v in me.vertices:
    p = m.matrix_world @ v.co
    na = min(ARM, key=lambda n: dist(p, n)); da = dist(p, na); dl = min(dist(p, n) for n in LEGSEG)
    if da + 0.02 >= dl: continue
    side[v.index] = na
    legw = sum(g.weight for g in v.groups if m.vertex_groups[g.group].name in LEG)
    if legw < 0.01: continue
    keep = [(m.vertex_groups[g.group].name, g.weight) for g in v.groups if m.vertex_groups[g.group].name not in LEG]
    for vg in m.vertex_groups: vg.remove([v.index])
    tot = sum(w for _, w in keep) + legw
    for n, w in keep: group(n).add([v.index], w / tot, 'REPLACE')
    group(na).add([v.index], legw / tot, 'ADD')
    stray += 1
# Cut the tiny faces that bridge an arm vertex to a vertex that follows a leg (they stretch into wedges).
def legheavy(i): return sum(g.weight for g in me.vertices[i].groups if m.vertex_groups[g.group].name in LEG) > 0.5
bm = bmesh.new(); bm.from_mesh(me)
cut = [f for f in bm.faces if any(v.index in side for v in f.verts) and any(legheavy(v.index) for v in f.verts)]
bmesh.ops.delete(bm, geom=cut, context='FACES_ONLY')
bm.to_mesh(me); bm.free()
print('CUT', len(cut), 'bridging faces')
print('MOVED', moved, 'piece verts,', stray, 'stray body verts')
bpy.ops.object.select_all(action='DESELECT')
G.select_set(True)
for o in bpy.data.objects:
    if o.type == 'MESH': o.select_set(True)
bpy.context.view_layer.objects.active = G
bpy.ops.export_scene.fbx(filepath=dst, use_selection=True, object_types={'ARMATURE', 'MESH'}, apply_scale_options='FBX_SCALE_ALL',
                         axis_forward='-Z', axis_up='Y', add_leaf_bones=False, bake_anim=True, bake_anim_use_all_actions=True,
                         bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.5,
                         path_mode='STRIP', mesh_smooth_type='FACE')
print('CLIPS', len(bpy.data.actions))
