# Turns Jacke's slim Rodin tommy gun (0_slim_rodin.py, 8k triangles) into the game's gun model.
#   blender -b --python 1_gun_prop.py -- <TommyGun_slim.blend> <TommyGun.fbx> [muzzle=0.72]
# Adapted from 1_sword_prop.py. In the Rodin file the gun lies along Y with the muzzle at -Y and its
# top at +Z. The FBX has the rear pistol grip at the origin, the barrel along +Z and its top along +Y
# as Unity sees it (axes baked), scaled so the muzzle sits at z = muzzle, where
# GorillaFinisherShow.MakeGun puts the flash and the tracer.
# Writes TommyGun_Color.png, _Normal.png and _MetalRough.png next to the FBX (1024 px, from the slim folder).
import bpy, sys, os, shutil
import numpy as np
from mathutils import Matrix, Vector
args = sys.argv[sys.argv.index('--') + 1:]
src, dst = args[0], args[1]
opt = dict(a.split('=') for a in args[2:] if '=' in a)
muzzle = float(opt.get('muzzle', 0.72))
name = os.path.splitext(os.path.basename(dst))[0]
bpy.ops.wm.open_mainfile(filepath=src)
o = bpy.data.objects['model']
co = np.array([v.co[:] for v in o.data.vertices])
lo, hi = co[:, 1].min(), co[:, 1].max()
L = hi - lo
# The rear pistol grip: below the receiver, between the magazine and the stock (0.55-0.7 of the way from the muzzle).
yr = lo + L * np.array([0.56, 0.70])
m = (co[:, 1] > yr[0]) & (co[:, 1] < yr[1]) & (co[:, 2] < co[:, 2].max() * 0.62)
g = co[m]
grip = Vector((0.0, g[:, 1].mean(), g[:, 2].min() + (g[:, 2].max() - g[:, 2].min()) * 0.55))
s = muzzle / (grip.y - lo)
# Blender frame for export: barrel (old -Y) to +Y, top stays +Z, so x = y x z (a half turn about Z: no mirror).
R = Matrix(((-1, 0, 0), (0, -1, 0), (0, 0, 1))).to_4x4()
o.data.transform(Matrix.Scale(s, 4) @ R @ Matrix.Translation(-grip))
o.data.update(); o.matrix_world = Matrix(); o.name = name; o.data.name = name
c2 = np.array([v.co[:] for v in o.data.vertices])
print('GUN %s: %d grip verts, grip at %.3f of the length, scale %.3f, length %.2f m, barrel %.2f..%.2f, height %.2f..%.2f, width %.2f' % (
    name, int(m.sum()), (grip.y - lo) / L, s, L * s, c2[:, 1].min(), c2[:, 1].max(), c2[:, 2].min(), c2[:, 2].max(), np.ptp(c2[:, 0])))
srcdir = os.path.dirname(os.path.abspath(src)); outdir = os.path.dirname(os.path.abspath(dst)); base = os.path.basename(srcdir)
for r in ('Color', 'Normal', 'MetalRough'):
    p = os.path.join(srcdir, '%s_%s.png' % (base, r))
    if os.path.exists(p): shutil.copy(p, os.path.join(outdir, '%s_%s.png' % (name, r)))
for x in bpy.data.objects: x.select_set(x is o)
bpy.ops.export_scene.fbx(filepath=dst, use_selection=True, object_types={'MESH'}, apply_scale_options='FBX_SCALE_ALL',
  axis_forward='-Z', axis_up='Y', bake_space_transform=True, path_mode='STRIP', mesh_smooth_type='FACE')
print('WROTE', dst, '%.2f MB' % (os.path.getsize(dst) / 1e6))
