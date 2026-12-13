# Turns a slim Rodin horse (0_slim_rodin.py) into the game's static horse prop, with the four legs as child objects.
#   blender -b --python 1_horse_prop.py -- <Horse_slim.blend> <Horse.fbx> [head=2.4] [cut=0.5]
# Rodin animals stand on z=0 along their longest floor axis. This finds the head end (the high end), turns the horse to
# face +Z in Unity, scales it so the top of the head is `head` metres up, puts the hooves on y=0 and centres it.
# The legs: every face below the belly line (`cut` x the height at the withers, where the body is) goes to the nearest
# of four legs (front/back by which half of the length, left/right by side). Each leg is its own object, a child of
# the body, with its pivot at the top of the leg at the body (the shoulder or hip), so the game can swing them.
# Children are named FrontLeft, FrontRight, BackLeft, BackRight; the body is Horse. Textures: Horse_Color/_Normal.
import bpy, sys, os, shutil
import numpy as np
from mathutils import Matrix, Vector
args = sys.argv[sys.argv.index('--') + 1:]
src, dst = args[0], args[1]
opt = dict(a.split('=', 1) for a in args[2:] if '=' in a)
HEAD = float(opt.get('head', 2.4)); CUT = float(opt.get('cut', 0.5))
bpy.ops.wm.open_mainfile(filepath=src)
o = bpy.data.objects['model']
for x in list(bpy.data.objects):
    if x is not o: bpy.data.objects.remove(x)
me = o.data
co = np.array([v.co[:] for v in me.vertices])
ax = 0 if np.ptp(co[:, 0]) > np.ptp(co[:, 1]) else 1          # long floor axis
lo, hi = co[:, ax].min(), co[:, ax].max(); mid = (lo + hi) / 2
# head end: the end whose quarter reaches higher
q = (hi - lo) / 4
head_hi = co[co[:, ax] > hi - q][:, 2].max() > co[co[:, ax] < lo + q][:, 2].max()
fwd = Vector([0, 0, 0]); fwd[ax] = 1 if head_hi else -1
s = HEAD / co[:, 2].max()
# Exported with axes baked, Blender (x, y, z) arrives in Unity as (-x, z, -y): so the head goes to Blender -Y.
side = fwd.cross(Vector((0, 0, 1)))                              # to the horse's right
R = Matrix((-side, -fwd, Vector((0, 0, 1)))).to_4x4()            # head toward Blender -Y, right toward Blender -X: Unity +Z forward, +X right
c = Vector(co.mean(0)); c.z = 0
me.transform(Matrix.Scale(s, 4) @ R @ Matrix.Translation(-c)); me.update()
co = np.array([v.co[:] for v in me.vertices])
co[:, 1] -= (co[:, 1].max() + co[:, 1].min()) / 2; co[:, 0] -= (co[:, 0].max() + co[:, 0].min()) / 2
me.vertices.foreach_set('co', co.ravel()); me.update()
L = np.ptp(co[:, 1])
# withers / belly: under the middle third of the body, the lowest point of the body is the belly
midband = np.abs(co[:, 1]) < L * 0.12
belly = np.percentile(co[midband][:, 2], 3)
cut = max(belly, CUT * co[:, 2].max() * 0.55)
print('HORSE scale %.3f, length %.2f m, head %.2f m, belly %.2f m, leg cut %.2f m' % (s, L, co[:, 2].max(), belly, cut))

# split the legs: each face below the cut goes to a leg by position (front/back, right/left), except the tail
hoof = co[co[:, 2] < 0.2]
tail_y = hoof[:, 1].max() + 0.05   # anything hanging behind the back hooves is the tail, which stays on the body
def leg_of(p): return None if p.center.z >= cut or p.center.y > tail_y else ("Front" if p.center.y < 0 else "Back") + ("Right" if p.center.x < 0 else "Left")
legs = {}
for name in ('FrontLeft', 'FrontRight', 'BackLeft', 'BackRight'):
    for x in bpy.data.objects: x.select_set(False)
    bpy.context.view_layer.objects.active = o; o.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='DESELECT'); bpy.ops.object.mode_set(mode='OBJECT')
    n = 0
    for p in o.data.polygons:
        p.select = leg_of(p) == name; n += p.select   # by position (indices change after each split)
    if not n: continue
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.separate(type='SELECTED'); bpy.ops.object.mode_set(mode='OBJECT')
    leg = [x for x in bpy.context.selected_objects if x is not o][0]
    leg.name = name; leg.data.name = name
    lc = np.array([v.co[:] for v in leg.data.vertices])
    top = lc[lc[:, 2] > lc[:, 2].max() - 0.05]
    pivot = Vector((top[:, 0].mean(), top[:, 1].mean(), lc[:, 2].max()))
    leg.data.transform(Matrix.Translation(-pivot)); leg.location = pivot
    legs[name] = leg
    print('LEG %s: %d faces, pivot %s, foot at %.2f' % (name, n, tuple(round(p, 2) for p in pivot), lc[:, 2].min()))

o.name = 'Horse'; o.data.name = 'Horse'
for leg in legs.values():
    leg.parent = o; leg.matrix_parent_inverse = Matrix()
srcdir = os.path.dirname(os.path.abspath(src)); outdir = os.path.dirname(os.path.abspath(dst)); base = os.path.basename(srcdir)
for r in ('Color', 'Normal'):
    p = os.path.join(srcdir, '%s_%s.png' % (base, r))
    if os.path.exists(p) and os.path.abspath(p) != os.path.abspath(os.path.join(outdir, 'Horse_%s.png' % r)):
        shutil.copy(p, os.path.join(outdir, 'Horse_%s.png' % r))
for x in bpy.data.objects: x.select_set(True)
bpy.ops.export_scene.fbx(filepath=dst, use_selection=True, object_types={'MESH'}, apply_scale_options='FBX_SCALE_ALL',
  axis_forward='-Z', axis_up='Y', bake_space_transform=True, path_mode='STRIP', mesh_smooth_type='FACE')
tris = sum(len(p.vertices) - 2 for x in bpy.data.objects for p in x.data.polygons)
print('WROTE', dst, '%.2f MB, %d triangles' % (os.path.getsize(dst) / 1e6, tris))
