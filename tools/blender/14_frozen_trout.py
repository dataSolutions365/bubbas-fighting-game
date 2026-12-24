# Preston's Hyper3D frozen trout, for the polar bear's Fish Slap Flurry.
#   blender -b --python 14_frozen_trout.py -- <base_basic_pbr.glb> <out folder> [triangles=6000] [px=512]
# The model lies along Y, head toward -Y, 1.9 m long. This slims it, centres it on its middle and writes
# FrozenTrout.fbx (no bones), FrozenTrout_Color.png and FrozenTrout_Normal.png. GorillaPolarBear.cs sizes it.
import bpy, sys, os, bmesh
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
args = sys.argv[sys.argv.index('--') + 1:]
src, outdir = args[0], args[1]
opt = dict(a.split('=', 1) for a in args[2:] if '=' in a)
target = int(opt.get('triangles', 6000)); px = int(opt.get('px', 512))
os.makedirs(outdir, exist_ok=True)
exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), '13_polar_bear.py')).read().split('args = sys.argv')[0])  # write_png, image_px
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
meshes = [o for o in bpy.data.objects if o.type == 'MESH']
for o in bpy.data.objects: o.select_set(o in meshes)
bpy.context.view_layer.objects.active = meshes[0]
if len(meshes) > 1: bpy.ops.object.join()
mesh = bpy.context.view_layer.objects.active; mesh.name = 'FrozenTrout'; mesh.data.name = 'FrozenTrout'
mw = mesh.matrix_world.copy(); mesh.parent = None; mesh.matrix_world = mw
for o in [o for o in bpy.data.objects if o is not mesh]: bpy.data.objects.remove(o, do_unlink=True)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
imgs = {n.image.name: n.image for m in mesh.data.materials if m and m.node_tree for n in m.node_tree.nodes if n.type == 'TEX_IMAGE' and n.image}
col = image_px(imgs['texture_diffuse'], px); nrm = image_px(imgs['texture_normal'], px)
write_png(os.path.join(outdir, 'FrozenTrout_Color.png'), np.round(col[..., :3] * 255).clip(0, 255).astype(np.uint8))
write_png(os.path.join(outdir, 'FrozenTrout_Normal.png'), np.round(nrm[..., :3] * 255).clip(0, 255).astype(np.uint8))
bm = bmesh.new(); bm.from_mesh(mesh.data)
bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5); bmesh.ops.triangulate(bm, faces=bm.faces)
bm.to_mesh(mesh.data); bm.free()
tris1 = len(mesh.data.polygons)
dec = mesh.modifiers.new('dec', 'DECIMATE'); dec.decimate_type = 'COLLAPSE'; dec.ratio = target / tris1; dec.use_collapse_triangulate = True
bpy.ops.object.modifier_apply(modifier='dec')
for p in mesh.data.polygons: p.use_smooth = True
V = np.array([v.co[:] for v in mesh.data.vertices]); c = (V.min(0) + V.max(0)) / 2
for v in mesh.data.vertices: v.co = (v.co[0] - c[0], v.co[1] - c[1], v.co[2] - c[2])
print('triangles', tris1, '->', len(mesh.data.polygons))
mat = bpy.data.materials.new('FrozenTrout'); mesh.data.materials.clear(); mesh.data.materials.append(mat)
mesh.select_set(True)
dst = os.path.join(outdir, 'FrozenTrout.fbx')
bpy.ops.export_scene.fbx(filepath=dst, use_selection=True, object_types={'MESH'}, apply_scale_options='FBX_SCALE_ALL',
                         axis_forward='-Z', axis_up='Y', bake_anim=False, path_mode='STRIP', mesh_smooth_type='FACE')
print('wrote', dst, os.path.getsize(dst))
