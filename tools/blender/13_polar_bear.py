# Preston's Hyper3D polar bear, standing on its hind legs, for the Ice Queen's summon.
#   blender -b --python 13_polar_bear.py -- <base_basic_pbr.glb> <out folder> [triangles=30000] [px=1024]
# The model comes standing upright facing -Y, front paws raised, mouth open in a snarl, 1.9 m tall, 500k triangles,
# 2k textures. This slims it, gives it a small skeleton (Root, Spine, Chest, Head, and a shoulder, upper arm and
# forearm on each side; the hind legs stay on the Root) weighted by nearest bone, and writes
#   PolarBear.fbx, PolarBear_Color.png and PolarBear_Normal.png.
# GorillaFighterBear.cs scales it to 9 feet and moves the bones (rising, the swipe, the roar); the FBX has no animation.
import bpy, sys, os, bmesh, zlib, struct
import numpy as np
from mathutils import Vector

def write_png(path, a):
    """a: h x w x c uint8, top row first. zlib 9 with the Up/Sub filters (small files)."""
    h, w, c = a.shape; rows = []
    up = a.astype(np.int16) - np.vstack([np.zeros((1, w, c), np.int16), a[:-1].astype(np.int16)])
    sub = a.astype(np.int16) - np.concatenate([np.zeros((h, 1, c), np.int16), a[:, :-1].astype(np.int16)], 1)
    for y in range(h):
        u = (up[y] % 256).astype(np.uint8); sb = (sub[y] % 256).astype(np.uint8)
        cost = lambda r: np.minimum(r, 256 - r.astype(np.int16)).sum()
        rows.append(b'\x02' + u.tobytes() if cost(u) <= cost(sb) else b'\x01' + sb.tobytes())
    raw = zlib.compress(b''.join(rows), 9)
    chunk = lambda t, d: struct.pack('>I', len(d)) + t + d + struct.pack('>I', zlib.crc32(t + d) & 0xffffffff)
    with open(path, 'wb') as f:
        f.write(b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', w, h, 8, 6 if c == 4 else 2, 0, 0, 0)) + chunk(b'IDAT', raw) + chunk(b'IEND', b''))

def image_px(img, px):
    img.scale(px, px)
    return np.array(img.pixels[:], np.float32).reshape(px, px, 4)[::-1]

args = sys.argv[sys.argv.index('--') + 1:]
src, outdir = args[0], args[1]
opt = dict(a.split('=', 1) for a in args[2:] if '=' in a)
target = int(opt.get('triangles', 30000)); px = int(opt.get('px', 1024))
os.makedirs(outdir, exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
meshes = [o for o in bpy.data.objects if o.type == 'MESH']
for o in bpy.data.objects: o.select_set(o in meshes)
bpy.context.view_layer.objects.active = meshes[0]
if len(meshes) > 1: bpy.ops.object.join()
mesh = bpy.context.view_layer.objects.active; mesh.name = 'PolarBear'; mesh.data.name = 'PolarBear'
mw = mesh.matrix_world.copy(); mesh.parent = None; mesh.matrix_world = mw
for o in [o for o in bpy.data.objects if o is not mesh]: bpy.data.objects.remove(o, do_unlink=True)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

# textures first (from the glb's own material), before the material is replaced
imgs = {}
for m in mesh.data.materials:
    if m and m.node_tree:
        for n in m.node_tree.nodes:
            if n.type == 'TEX_IMAGE' and n.image: imgs[n.image.name] = n.image
col = image_px(imgs['texture_diffuse'], px)
nrm = image_px(imgs['texture_normal'], px)
write_png(os.path.join(outdir, 'PolarBear_Color.png'), np.round(col[..., :3] * 255).clip(0, 255).astype(np.uint8))
write_png(os.path.join(outdir, 'PolarBear_Normal.png'), np.round(nrm[..., :3] * 255).clip(0, 255).astype(np.uint8))

bm = bmesh.new(); bm.from_mesh(mesh.data)
bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5); bmesh.ops.triangulate(bm, faces=bm.faces)
bm.to_mesh(mesh.data); bm.free()
tris1 = len(mesh.data.polygons)
dec = mesh.modifiers.new('dec', 'DECIMATE'); dec.decimate_type = 'COLLAPSE'; dec.ratio = target / tris1; dec.use_collapse_triangulate = True
bpy.ops.object.modifier_apply(modifier='dec')
for p in mesh.data.polygons: p.use_smooth = True
print('triangles', tris1, '->', len(mesh.data.polygons), 'verts', len(mesh.data.vertices))

# ---- skeleton (Blender metres, Z up, facing -Y; read off slices of the model) ----
B = {}
def bone(name, head, tail, parent=None): B[name] = (Vector(head), Vector(tail), parent)
bone('Root', (0, 0.12, 0.85), (0, 0.12, 1.0))
bone('Spine', (0, 0.12, 0.85), (0, 0.06, 1.2), 'Root')
bone('Chest', (0, 0.06, 1.2), (0, 0.0, 1.5), 'Spine')
bone('Head', (0, 0.0, 1.55), (0, -0.5, 1.65), 'Chest')
for s, side in ((1, 'Right'), (-1, 'Left')):
    bone(side + 'Shoulder', (0.12 * s, 0.02, 1.38), (0.34 * s, 0.0, 1.32), 'Chest')
    bone(side + 'Arm', (0.34 * s, 0.0, 1.32), (0.5 * s, -0.16, 1.22), side + 'Shoulder')
    bone(side + 'ForeArm', (0.5 * s, -0.16, 1.22), (0.52 * s, -0.5, 1.48), side + 'Arm')
    bone(side + 'Paw', (0.52 * s, -0.5, 1.48), (0.52 * s, -0.6, 1.52), side + 'ForeArm') # holds things (the fish): no skin on it
arm = bpy.data.armatures.new('BearRig'); rig = bpy.data.objects.new('BearRig', arm)
bpy.context.scene.collection.objects.link(rig)
bpy.context.view_layer.objects.active = rig
bpy.ops.object.mode_set(mode='EDIT')
for n, (h, t, p) in B.items():
    e = arm.edit_bones.new(n); e.head = h; e.tail = t
    if p: e.parent = arm.edit_bones[p]; e.use_connect = False
bpy.ops.object.mode_set(mode='OBJECT')

# ---- weights: nearest bone segment, falloff; the arms only take verts out at the side, high up ----
names = list(B)
V = np.array([v.co[:] for v in mesh.data.vertices])
def seg_dist(P, a, b):
    a = np.array(a); b = np.array(b); ab = b - a
    t = np.clip(((P - a) @ ab) / max(1e-9, ab @ ab), 0, 1)
    return np.linalg.norm(P - (a + t[:, None] * ab), axis=1)
D = np.stack([seg_dist(V, B[n][0], B[n][1]) for n in names], 1)
x, y, z = V[:, 0], V[:, 1], V[:, 2]
armzone = (np.abs(x) > 0.3) & (z > 1.0) & (z < 1.62)
for j, n in enumerate(names):
    if ('Arm' in n or 'Shoulder' in n) and not n.endswith('Paw'):
        right = n.startswith('Right')
        ok = armzone & ((x > 0) if right else (x < 0))
        if 'Shoulder' in n: ok = ok | ((np.abs(x) > 0.2) & (z > 1.15) & (z < 1.5) & ((x > 0) if right else (x < 0)))
        D[~ok, j] = np.inf
    if n == 'Head': D[(z < 1.45) | (np.abs(x) > 0.3), j] = np.inf
    if n.endswith('Paw'): D[:, j] = np.inf
legs = z < 0.8
D[legs, :] = np.inf; D[legs, names.index('Root')] = 0.0
W = np.where(np.isfinite(D), 1.0 / (D + 0.02) ** 4, 0)
s = W.sum(1, keepdims=True); s[s == 0] = 1; W /= s
groups = {n: mesh.vertex_groups.new(name=n) for n in names}
for j, n in enumerate(names):
    idx = np.nonzero(W[:, j] > 0.004)[0]
    for i in idx: groups[n].add([int(i)], float(W[i, j]), 'REPLACE')
mesh.parent = rig; mod = mesh.modifiers.new('rig', 'ARMATURE'); mod.object = rig
print('weighted', len(V), 'verts; arm verts', int(armzone.sum()))

mat = bpy.data.materials.new('PolarBear'); mesh.data.materials.clear(); mesh.data.materials.append(mat)
for o in bpy.data.objects: o.select_set(o in (mesh, rig))
dst = os.path.join(outdir, 'PolarBear.fbx')
bpy.ops.export_scene.fbx(filepath=dst, use_selection=True, object_types={'ARMATURE', 'MESH'}, apply_scale_options='FBX_SCALE_ALL',
                         axis_forward='-Z', axis_up='Y', add_leaf_bones=False, bake_anim=False, path_mode='STRIP', mesh_smooth_type='FACE')
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(outdir, 'PolarBear_rigged.blend'))
print('wrote', dst, os.path.getsize(dst))
