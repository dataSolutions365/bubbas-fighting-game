# Turns a slim Rodin sword (0_slim_rodin.py) into the game's separate sword model.
#   blender -b --python 1_sword_prop.py -- <sword_slim.blend> <out.fbx> <length in m> [Name]
# The sword stands along its longest axis in the Rodin file; the cross-guard is its widest slice and
# the handle is the short end past the guard. The FBX has the grip (middle of the handle) at its
# origin, the blade along +Z and the edges along +Y as Unity sees it (axes baked, no root turn), so
# the game puts it on the fighter's SwordGrip bone and turns it to look at the SwordTip bone.
# Writes <Name>_Color.png and <Name>_Normal.png next to the FBX (1024 px, from the slim folder).
import bpy, sys, os, shutil
import numpy as np
from mathutils import Matrix, Vector
args = sys.argv[sys.argv.index('--') + 1:]
src, dst, length = args[0], args[1], float(args[2])
name = args[3] if len(args) > 3 else os.path.splitext(os.path.basename(dst))[0]
bpy.ops.wm.open_mainfile(filepath=src)
o = bpy.data.objects['model']
co = np.array([v.co[:] for v in o.data.vertices])
ax = int(np.ptp(co, 0).argmax())                        # long axis
other = [i for i in range(3) if i != ax]
lo, hi = co[:, ax].min(), co[:, ax].max()
cuts = np.linspace(lo, hi, 60); width = []
for c in cuts:
    m = np.abs(co[:, ax] - c) < (hi - lo) / 60
    width.append(np.ptp(co[m][:, other], 0).max() if m.sum() > 2 else 0)
width = np.array(width); g = cuts[width.argmax()]       # the cross-guard
end = lo if g - lo < hi - g else hi                     # the handle end
grip_at = g + (end - g) * 0.5
wide = other[int(np.ptp(co[np.abs(co[:, ax] - g) < (hi - lo) / 60][:, other], 0).argmax())]   # the guard (and edges) spread this way
blade = Vector([0, 0, 0]); blade[ax] = -1 if end == hi else 1
edge = Vector([0, 0, 0]); edge[wide] = 1
centre = Vector(co.mean(0)); centre[ax] = grip_at
# sword frame (Blender): blade +Y, edges +Z, grip at the origin; FBX axes then give Unity blade +Z, edges +Y
R = Matrix((blade.cross(edge), blade, edge)).to_4x4()  # rows: new x, y, z (x = y × z, so no mirror)
s = length / (hi - lo)
o.data.transform(Matrix.Scale(s, 4) @ R @ Matrix.Translation(-centre))
o.data.update(); o.matrix_world = Matrix(); o.name = name; o.data.name = name
c2 = np.array([v.co[:] for v in o.data.vertices])
print('SWORD %s long axis %s, guard at %.2f, handle end %.2f, length %.2f m, blade %.2f..%.2f along +Y' % (
    name, 'xyz'[ax], g, end, length, c2[:, 1].min(), c2[:, 1].max()))
srcdir = os.path.dirname(os.path.abspath(src)); outdir = os.path.dirname(os.path.abspath(dst)); base = os.path.basename(srcdir)
for r in ('Color', 'Normal'):
    p = os.path.join(srcdir, '%s_%s.png' % (base, r))
    if os.path.exists(p): shutil.copy(p, os.path.join(outdir, '%s_%s.png' % (name, r)))
for x in bpy.data.objects: x.select_set(x is o)
bpy.ops.export_scene.fbx(filepath=dst, use_selection=True, object_types={'MESH'}, apply_scale_options='FBX_SCALE_ALL',
  axis_forward='-Z', axis_up='Y', bake_space_transform=True, path_mode='STRIP', mesh_smooth_type='FACE')
print('WROTE', dst, '%.2f MB' % (os.path.getsize(dst) / 1e6))
