# Turns a slim Rodin javelin or spear (0_slim_rodin.py) into the game's two javelin models.
#   blender -b --python 1_javelin_prop.py -- <javelin_slim.blend> <out folder> <Fighter> [length=2.0] [grip=0.4]
# Writes into <out folder>:
#   <Fighter>Sword.fbx  held weapon, like 1_sword_prop.py: grip at the origin, point toward Unity -Z (as
#                       FireKingSword.fbx), the flat of the head along Unity Y (axes baked). The grip is `grip` of the way up from the
#                       butt, so the game puts it on the SwordGrip bone and aims it at SwordTip.
#   Javelin.fbx         thrown javelin: point along +Z, middle of the shaft at the origin.
# Both are `length` metres long. Textures are copied as <Fighter>Sword_*.png and Javelin_*.png (1024 px).
# The head is found as the end whose last quarter has the widest slice (a javelin's butt is thin).
import bpy, sys, os, shutil, math
import numpy as np
from mathutils import Matrix, Vector
args = sys.argv[sys.argv.index('--') + 1:]
src, outdir, fighter = args[0], args[1], args[2]
opt = dict(a.split('=', 1) for a in args[3:] if '=' in a)
length = float(opt.get('length', 2.0)); grip = float(opt.get('grip', 0.4))

bpy.ops.wm.open_mainfile(filepath=src)
o = bpy.data.objects['model']
co = np.array([v.co[:] for v in o.data.vertices])
ax = int(np.ptp(co, 0).argmax())
other = [i for i in range(3) if i != ax]
lo, hi = co[:, ax].min(), co[:, ax].max(); L = hi - lo
cuts = np.linspace(lo, hi, 80)
width = np.array([np.ptp(co[np.abs(co[:, ax] - c) < L / 80][:, other], 0).max() if (np.abs(co[:, ax] - c) < L / 80).sum() > 2 else 0 for c in cuts])
q = len(cuts) // 4
tip_hi = width[-q:].max() >= width[:q].max()
head = cuts[-q:][width[-q:].argmax()] if tip_hi else cuts[:q][width[:q].argmax()]
m = np.abs(co[:, ax] - head) < L / 80
wide = other[int(np.ptp(co[m][:, other], 0).argmax())]
point = Vector([0, 0, 0]); point[ax] = 1 if tip_hi else -1
edge = Vector([0, 0, 0]); edge[wide] = 1
R = Matrix((point.cross(edge), point, edge)).to_4x4()   # Blender: point +Y, flat +Z -> Unity point +Z, flat +Y
s = length / L
butt = lo if tip_hi else hi
print('JAVELIN long axis %s, raw length %.3f, head at %.3f (%s end), widest head %.3f m' % ('xyz'[ax], L, head, 'high' if tip_hi else 'low', width.max() * s))

srcdir = os.path.dirname(os.path.abspath(src)); base = os.path.basename(srcdir)
os.makedirs(outdir, exist_ok=True)
orig = o.data.copy()
# The measured wide side lands on Unity X, so turn it 90 degrees about the shaft to get the flat on Unity Y (as in
# FireKingSword). The held sword keeps the game's sword convention, point toward Unity -Z like FireKingSword; the thrown
# javelin is turned round to point +Z.
TURN = {fighter + 'Sword': Matrix.Rotation(math.pi / 2, 4, 'Y'), 'Javelin': Matrix.Rotation(math.pi, 4, 'Z') @ Matrix.Rotation(math.pi / 2, 4, 'Y')}
for name, along in ((fighter + 'Sword', grip), ('Javelin', 0.5)):
    centre = Vector(co.mean(0)); centre[ax] = butt + (hi - lo) * along * (1 if tip_hi else -1)
    o.data = orig.copy(); o.data.name = name; o.name = name
    o.data.transform(TURN[name] @ Matrix.Scale(s, 4) @ R @ Matrix.Translation(-centre)); o.data.update(); o.matrix_world = Matrix()
    c2 = np.array([v.co[:] for v in o.data.vertices])
    print('%s: Unity z from %.2f to %.2f, flat (Unity y) %.3f, thin (Unity x) %.3f' % (name, -c2[:, 1].max(), -c2[:, 1].min(), np.ptp(c2[:, 2]), np.ptp(c2[:, 0])))
    for r in ('Color', 'Normal', 'MetalRough'):
        p = os.path.join(srcdir, '%s_%s.png' % (base, r))
        if os.path.exists(p): shutil.copy(p, os.path.join(outdir, '%s_%s.png' % (name, r)))
    for x in bpy.data.objects: x.select_set(x is o)
    dst = os.path.join(outdir, name + '.fbx')
    bpy.ops.export_scene.fbx(filepath=dst, use_selection=True, object_types={'MESH'}, apply_scale_options='FBX_SCALE_ALL',
      axis_forward='-Z', axis_up='Y', bake_space_transform=True, path_mode='STRIP', mesh_smooth_type='FACE')
    print('WROTE', dst, '%.2f MB' % (os.path.getsize(dst) / 1e6))
