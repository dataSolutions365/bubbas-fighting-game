# Preston's Hyper3D T-Rex, for Intaragias's Big Daddy finisher.
#   blender -b --python 11_trex.py -- <base.fbx> <texture folder> <out folder> [triangles=30000] [px=1024] [preview=folder]
# The model comes in a lunging stance facing -Y, mouth wide open, tail up behind, 1.9 m nose to tail, 1M triangles,
# 2k textures. This slims it, gives it a skeleton and weights it by hand (nearest bones, each region kept to its own
# bones: the legs to their own side, the little arms, the lower jaw only to Jaw), and writes
#   TRex.fbx, TRex_Color.png, TRex_Normal.png and TRex_Emission.png (only the yellow eyes glow).
# Bones: Root, Hips, Spine1, Spine2, Neck, Head, Jaw, Tail1-6, and per side (L = its left = +X):
# Thigh, Shin, Foot, Toe (the leg joints are found from the mesh: knee, ankle, ball and toe tip) and Arm, Hand.
# The FBX has no animation: GorillaFinisherTRex.cs walks it (legs step and plant), sways the tail, bobs the head and
# opens the jaw. With preview= it also saves pictures of the rest pose and a test pose to check the skinning.
import bpy, sys, os, bmesh, zlib, struct, math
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

def load_px(path, px):
    img = bpy.data.images.load(path); img.scale(px, px)
    return np.array(img.pixels[:], np.float32).reshape(px, px, 4)[::-1]

args = sys.argv[sys.argv.index('--') + 1:]
src, texdir, outdir = args[0], args[1], args[2]
opt = dict(a.split('=', 1) for a in args[3:] if '=' in a)
target = int(opt.get('triangles', 30000)); px = int(opt.get('px', 1024)); preview = opt.get('preview')
os.makedirs(outdir, exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src)
meshes = [o for o in bpy.data.objects if o.type == 'MESH']
for o in bpy.data.objects: o.select_set(o in meshes)
bpy.context.view_layer.objects.active = meshes[0]
if len(meshes) > 1: bpy.ops.object.join()
mesh = bpy.context.view_layer.objects.active; mesh.name = 'TRex'; mesh.data.name = 'TRex'
mw = mesh.matrix_world.copy(); mesh.parent = None; mesh.matrix_world = mw
for o in [o for o in bpy.data.objects if o is not mesh]: bpy.data.objects.remove(o, do_unlink=True)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
bm = bmesh.new(); bm.from_mesh(mesh.data)
bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5); bmesh.ops.triangulate(bm, faces=bm.faces)
bm.to_mesh(mesh.data); bm.free()
tris1 = len(mesh.data.polygons)
dec = mesh.modifiers.new('dec', 'DECIMATE'); dec.decimate_type = 'COLLAPSE'; dec.ratio = target / tris1; dec.use_collapse_triangulate = True
bpy.ops.object.modifier_apply(modifier='dec')
for p in mesh.data.polygons: p.use_smooth = True
print('triangles', tris1, '->', len(mesh.data.polygons), 'verts', len(mesh.data.vertices))

V = np.array([v.co[:] for v in mesh.data.vertices], np.float64)
x, y, z = V[:, 0], V[:, 1], V[:, 2]; ax = np.abs(x)

# ---- skeleton (Blender metres, Z up, head toward -Y; the body read off orthographic pictures of the model) ----
B = {}
def bone(name, head, tail, parent=None): B[name] = (Vector(head), Vector(tail), parent)
bone('Root', (0, 0.0, 0.0), (0, 0.0, 0.12))
bone('Hips', (0, 0.06, 0.54), (0, -0.12, 0.56), 'Root')
bone('Spine1', (0, -0.12, 0.56), (0, -0.30, 0.58), 'Hips')
bone('Spine2', (0, -0.30, 0.58), (0, -0.46, 0.62), 'Spine1')
bone('Neck', (0, -0.46, 0.62), (0, -0.60, 0.66), 'Spine2')
bone('Head', (0, -0.60, 0.66), (0, -0.94, 0.66), 'Neck')
bone('Jaw', (0, -0.62, 0.57), (0, -0.84, 0.42), 'Head')
tail = [(0, 0.10, 0.56), (0, 0.26, 0.57), (0, 0.42, 0.58), (0, 0.58, 0.60), (0, 0.72, 0.59), (0, 0.85, 0.56), (0, 0.96, 0.52)]
for i in range(6): bone(f'Tail{i+1}', tail[i], tail[i + 1], 'Hips' if i == 0 else f'Tail{i}')
legs = (z < 0.46) & (ax > 0.04) & (y > -0.34) & (y < 0.3)
def centroid(m):
    return Vector(V[m].mean(0)) if m.sum() > 0 else None
leginfo = {}
for s, sx in (('L', 1), ('R', -1)):
    side = legs & (np.sign(x) == sx)
    low = side & (z < 0.045)
    toe = Vector(V[low][np.argmin(V[low][:, 1])]); toe.z = 0.02
    ball = centroid(low & (y < np.median(y[low]))); ball.z = 0.03
    ankle = centroid(side & (z > 0.09) & (z < 0.13)); ankle.z = 0.11
    knee = centroid(side & (z > 0.29) & (z < 0.33))
    hip = Vector((sx * 0.11, knee.y + 0.08, 0.50))
    leginfo[s] = (hip, knee, ankle, ball, toe)
    bone(f'Thigh{s}', hip, knee, 'Hips')
    bone(f'Shin{s}', knee, ankle, f'Thigh{s}')
    bone(f'Foot{s}', ankle, ball, f'Shin{s}')
    bone(f'Toe{s}', ball, toe, f'Foot{s}')
    bone(f'Arm{s}', (sx * 0.10, -0.38, 0.45), (sx * 0.13, -0.42, 0.36), 'Spine2')
    bone(f'Hand{s}', (sx * 0.13, -0.42, 0.36), (sx * 0.12, -0.45, 0.29), f'Arm{s}')
    print('leg', s, *(tuple(round(c, 3) for c in p) for p in leginfo[s]))

arm_data = bpy.data.armatures.new('TRexRig'); rig = bpy.data.objects.new('TRexRig', arm_data)
bpy.context.scene.collection.objects.link(rig)
bpy.context.view_layer.objects.active = rig; bpy.ops.object.mode_set(mode='EDIT')
for n, (h, t, p) in B.items():
    eb = arm_data.edit_bones.new(n); eb.head = h; eb.tail = t; eb.roll = 0
for n, (h, t, p) in B.items():
    if p: eb = arm_data.edit_bones[n]; eb.parent = arm_data.edit_bones[p]; eb.use_connect = False
bpy.ops.object.mode_set(mode='OBJECT')

# ---- weights: the nearest few allowed bones, 1/d^4, with regions kept to their own bones ----
names = list(B.keys())
def segdist(h, t):
    h = np.array(h[:]); t = np.array(t[:]); d = t - h
    k = np.clip(((V - h) @ d) / max(1e-9, d @ d), 0, 1)
    return np.linalg.norm(V - (h + k[:, None] * d), axis=1)
D = np.stack([segdist(B[n][0], B[n][1]) for n in names], 1)
# the lower jaw: in front of the hinge and under the line through the middle of the open mouth
jaw = (y < -0.63) & (z < 0.57 + (y + 0.62) * 0.25) & (ax < 0.16)
armzone = (y < -0.33) & (y > -0.5) & (z > 0.26) & (z < 0.47) & (ax > 0.07)
allow = np.ones_like(D, bool)
for j, n in enumerate(names):
    sx = 1 if n.endswith('L') and n[:-1] in ('Thigh', 'Shin', 'Foot', 'Toe', 'Arm', 'Hand') else -1 if n.endswith('R') and n[:-1] in ('Thigh', 'Shin', 'Foot', 'Toe', 'Arm', 'Hand') else 0
    if n == 'Root': a = np.zeros(len(V), bool)
    elif n.startswith(('Thigh', 'Shin', 'Foot', 'Toe')): a = legs & (np.sign(x) == sx) & (z < (0.5 if n.startswith('Thigh') else 0.36))
    elif n.startswith(('Arm', 'Hand')): a = armzone & (np.sign(x) == sx)
    elif n.startswith('Tail'): a = (y > 0.0) & ~legs
    elif n == 'Jaw': a = jaw
    elif n == 'Head': a = (y < -0.52) & ~jaw
    elif n == 'Neck': a = (y < -0.36) & (y > -0.72) & ~jaw & ~armzone
    else: a = ~jaw & ~armzone & ~(legs & (z < 0.36)) & (y < 0.4)
    allow[:, j] = a
Dm = np.where(allow, D, np.inf)
order = np.argsort(Dm, 1)[:, :3]
W = np.zeros_like(D)
for c in range(3):
    j = order[:, c]; d = Dm[np.arange(len(V)), j]
    W[np.arange(len(V)), j] = np.where(np.isfinite(d), 1.0 / (d + 0.015) ** 4, 0)
# the lower jaw goes all the way to Jaw a little in front of the hinge
ji = names.index('Jaw'); hi = names.index('Head')
jk = np.clip((-0.64 - y) / 0.05, 0, 1) * jaw
W[:, ji] = np.where(jaw, jk, 0); W[:, hi] = np.where(jaw, 1 - jk, W[:, hi])
s = W.sum(1, keepdims=True); s[s == 0] = 1; W /= s
print('verts with no bone', int((allow.sum(1) == 0).sum()), 'jaw verts', int(jaw.sum()), 'leg verts', int(legs.sum()), 'arm verts', int(armzone.sum()))
groups = {n: mesh.vertex_groups.new(name=n) for n in names}
for j, n in enumerate(names):
    for i in np.nonzero(W[:, j] > 0.004)[0]: groups[n].add([int(i)], float(W[i, j]), 'REPLACE')
mesh.parent = rig; mod = mesh.modifiers.new('rig', 'ARMATURE'); mod.object = rig

# ---- textures: colour and normal resized; emission only where the yellow eyes are ----
col = load_px(os.path.join(texdir, 'texture_diffuse.png'), px)
nrm = load_px(os.path.join(texdir, 'texture_normal.png'), px)
write_png(os.path.join(outdir, 'TRex_Color.png'), np.round(col[..., :3] * 255).clip(0, 255).astype(np.uint8))
write_png(os.path.join(outdir, 'TRex_Normal.png'), np.round(nrm[..., :3] * 255).clip(0, 255).astype(np.uint8))
eye = (y < -0.68) & (y > -0.80) & (z > 0.66) & (z < 0.78) & (ax > 0.05) & (ax < 0.16)
mask = np.zeros((px, px), np.float32)
uvl = mesh.data.uv_layers.active.data
for p in mesh.data.polygons:
    for li, vi in zip(p.loop_indices, p.vertices):
        if eye[vi]:
            u, v = uvl[li].uv; cx, cy = int(u * px), int((1 - v) * px)
            mask[max(0, cy - 4):cy + 5, max(0, cx - 4):cx + 5] = 1
r, g, b = col[..., 0], col[..., 1], col[..., 2]
yellow = np.clip((r - b - 0.15) / 0.2, 0, 1) * np.clip((g - b - 0.08) / 0.15, 0, 1)
m = mask * yellow
em = np.stack([m * 1.0, m * 0.62, m * 0.12], -1)
write_png(os.path.join(outdir, 'TRex_Emission.png'), np.round(em * 255).clip(0, 255).astype(np.uint8))
print('eye verts', int(eye.sum()), 'emission px', int((m > 0.2).sum()))

mat = bpy.data.materials.new('TRex'); mesh.data.materials.clear(); mesh.data.materials.append(mat)
for o in bpy.data.objects: o.select_set(o in (mesh, rig))
dst = os.path.join(outdir, 'TRex.fbx')
bpy.ops.export_scene.fbx(filepath=dst, use_selection=True, object_types={'ARMATURE', 'MESH'}, apply_scale_options='FBX_SCALE_ALL',
                         axis_forward='-Z', axis_up='Y', add_leaf_bones=False, bake_anim=False, path_mode='STRIP', mesh_smooth_type='FACE')
print('wrote', dst, os.path.getsize(dst))

# ---- preview: rest pose, and a test pose (a step, jaw shut, tail swung, head down) from three sides ----
if preview:
    os.makedirs(preview, exist_ok=True)
    img = bpy.data.images.load(os.path.join(outdir, 'TRex_Color.png'))
    mat.use_nodes = True; nt = mat.node_tree; t = nt.nodes.new('ShaderNodeTexImage'); t.image = img
    nt.links.new(t.outputs[0], nt.nodes['Principled BSDF'].inputs['Base Color'])
    sc = bpy.context.scene; sc.render.engine = 'BLENDER_WORKBENCH'; sc.display.shading.light = 'STUDIO'; sc.display.shading.color_type = 'TEXTURE'
    sc.render.resolution_x = 800; sc.render.resolution_y = 600
    cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam')); sc.collection.objects.link(cam); sc.camera = cam
    cam.data.type = 'ORTHO'; cam.data.ortho_scale = 2.2
    def shoot(tag):
        for nm, loc, rot in (('front', (0, -3, 0.45), (90, 0, 0)), ('side', (3, -0.0, 0.45), (90, 0, 90)), ('q', (2.2, -2.2, 1.6), (65, 0, 45))):
            cam.location = loc; cam.rotation_euler = [math.radians(v) for v in rot]
            sc.render.filepath = os.path.join(preview, f'{tag}_{nm}.png'); bpy.ops.render.render(write_still=True)
    shoot('rest')
    pb = rig.pose.bones
    def rot(n, e): pb[n].rotation_mode = 'XYZ'; pb[n].rotation_euler = e
    rot('ThighL', (0.5, 0, 0)); rot('ShinL', (-0.6, 0, 0)); rot('ThighR', (-0.4, 0, 0)); rot('ShinR', (0.2, 0, 0))
    rot('Jaw', (0.45, 0, 0)); rot('Neck', (-0.25, 0, 0)); rot('ArmL', (0.6, 0, 0))
    for i in range(6): rot(f'Tail{i+1}', (0, 0, 0.18))
    shoot('pose')
