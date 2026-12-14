# Preston's Hyper3D fire dragon, for Fire King's Dragon Form finisher.
#   blender -b --python 10_fire_dragon.py -- <base_basic_pbr.fbx> <texture folder> <out folder> [triangles=30000] [px=1024] [preview=folder]
# The model comes standing on all fours facing -Y, wings raised, mouth wide open, ~1M triangles, 2k textures.
# This slims it, gives it a skeleton (spine, neck, head, jaw, tail, two wings with three fingers each, four legs),
# weights it by hand (nearest bones, with the wings kept to their own bones and the lower jaw to the Jaw) and writes
#   FireDragon.fbx, FireDragon_Color.png, FireDragon_Normal.png and FireDragon_Emission.png (the glowing cracks).
# GorillaFinisherDragon.cs moves the bones (wingbeat, tail wave, neck, jaw); the FBX has no animation.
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
    a = np.array(img.pixels[:], np.float32).reshape(px, px, 4)[::-1]
    return a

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
mesh = bpy.context.view_layer.objects.active; mesh.name = 'FireDragon'; mesh.data.name = 'FireDragon'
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

# ---- skeleton (Blender metres, Z up, head toward -Y; read off orthographic pictures of the model) ----
B = {}
def bone(name, head, tail, parent=None): B[name] = (Vector(head), Vector(tail), parent)
bone('Root', (0, -0.25, 0.0), (0, -0.25, 0.12))
bone('Hips', (0, -0.02, 0.37), (0, -0.2, 0.42), 'Root')
bone('Spine1', (0, -0.2, 0.42), (0, -0.35, 0.45), 'Hips')
bone('Spine2', (0, -0.35, 0.45), (0, -0.5, 0.45), 'Spine1')
bone('Neck1', (0, -0.5, 0.45), (0, -0.57, 0.43), 'Spine2')
bone('Neck2', (0, -0.57, 0.43), (0, -0.63, 0.41), 'Neck1')
bone('Neck3', (0, -0.63, 0.41), (0, -0.69, 0.39), 'Neck2')
bone('Head', (0, -0.69, 0.39), (0, -0.93, 0.33), 'Neck3')
bone('Jaw', (0, -0.765, 0.31), (0, -0.86, 0.21), 'Head')
tail = [(0, 0.03, 0.35), (0, 0.18, 0.32), (0, 0.33, 0.25), (0, 0.48, 0.18), (0, 0.63, 0.15), (0, 0.78, 0.15), (0, 0.93, 0.14)]
for i in range(6): bone(f'Tail{i+1}', tail[i], tail[i + 1], 'Hips' if i == 0 else f'Tail{i}')
for s, sx in (('L', 1), ('R', -1)):   # L = its left = +X (it faces -Y)
    X = lambda p: (p[0] * sx, p[1], p[2])
    bone(f'Wing{s}Shoulder', X((0.12, -0.38, 0.50)), X((0.20, -0.41, 0.57)), 'Spine2')
    bone(f'Wing{s}Arm', X((0.20, -0.41, 0.57)), X((0.26, -0.45, 0.66)), f'Wing{s}Shoulder')
    bone(f'Wing{s}Forearm', X((0.26, -0.45, 0.66)), X((0.34, -0.50, 0.77)), f'Wing{s}Arm')
    bone(f'Wing{s}Finger1a', X((0.34, -0.50, 0.77)), X((0.62, -0.42, 0.66)), f'Wing{s}Forearm')
    bone(f'Wing{s}Finger1b', X((0.62, -0.42, 0.66)), X((0.95, -0.36, 0.46)), f'Wing{s}Finger1a')
    bone(f'Wing{s}Finger2a', X((0.34, -0.50, 0.77)), X((0.52, -0.40, 0.58)), f'Wing{s}Forearm')
    bone(f'Wing{s}Finger2b', X((0.52, -0.40, 0.58)), X((0.70, -0.32, 0.38)), f'Wing{s}Finger2a')
    bone(f'Wing{s}Finger3', X((0.34, -0.50, 0.77)), X((0.46, -0.30, 0.40)), f'Wing{s}Forearm')
    bone(f'Arm{s}', X((0.20, -0.42, 0.36)), X((0.22, -0.42, 0.17)), 'Spine2')
    bone(f'Hand{s}', X((0.22, -0.42, 0.17)), X((0.25, -0.54, 0.02)), f'Arm{s}')
    bone(f'Leg{s}', X((0.18, -0.10, 0.34)), X((0.20, -0.06, 0.19)), 'Hips')
    bone(f'Foot{s}', X((0.20, -0.06, 0.19)), X((0.20, -0.03, 0.02)), f'Leg{s}')

arm_data = bpy.data.armatures.new('FireDragonRig'); rig = bpy.data.objects.new('FireDragonRig', arm_data)
bpy.context.scene.collection.objects.link(rig)
bpy.context.view_layer.objects.active = rig; bpy.ops.object.mode_set(mode='EDIT')
for n, (h, t, p) in B.items():
    eb = arm_data.edit_bones.new(n); eb.head = h; eb.tail = t; eb.roll = 0
for n, (h, t, p) in B.items():
    if p: eb = arm_data.edit_bones[n]; eb.parent = arm_data.edit_bones[p]; eb.use_connect = False
bpy.ops.object.mode_set(mode='OBJECT')

# ---- weights: the nearest few allowed bones, 1/d^4, with regions kept to their own bones ----
V = np.array([v.co[:] for v in mesh.data.vertices], np.float64)
x, y, z = V[:, 0], V[:, 1], V[:, 2]; ax = np.abs(x)
names = list(B.keys())
def segdist(h, t):
    h = np.array(h[:]); t = np.array(t[:]); d = t - h
    k = np.clip(((V - h) @ d) / max(1e-9, d @ d), 0, 1)
    return np.linalg.norm(V - (h + k[:, None] * d), axis=1)
D = np.stack([segdist(B[n][0], B[n][1]) for n in names], 1)
wing = (ax > 0.3) & (z > np.where(ax < 0.4, 0.42, 0.33)) & (y > -0.6) & (y < -0.1)
wingish = (ax > 0.12) & (z > 0.45) & (y > -0.6) & (y < -0.1)
# the lower jaw: in front of the hinge and under the line through the middle of the open mouth
mouthline = 0.32 + (y + 0.78) * 0.61
jaw = (y < -0.755) & (z < mouthline) & (ax < 0.12)
headzone = (y < -0.68)
allow = np.ones_like(D, bool)
for j, n in enumerate(names):
    side = 1 if n.startswith(('WingL', 'ArmL', 'HandL', 'LegL', 'FootL')) else -1 if n.startswith(('WingR', 'ArmR', 'HandR', 'LegR', 'FootR')) else 0
    a = np.ones(len(V), bool)
    if n == 'Root': a[:] = False
    elif n.startswith('Wing'):
        a = (np.sign(x) == side) & (wing | wingish) & (n.endswith(('Shoulder', 'Arm', 'Forearm')) | wing)
    elif n.startswith(('Arm', 'Hand')): a = (np.sign(x) == side) & (ax > 0.08) & (z < 0.4) & (y < -0.28) & ~wing
    elif n.startswith(('Leg', 'Foot')): a = (np.sign(x) == side) & (ax > 0.08) & (z < 0.38) & (y > -0.3) & (y < 0.12)
    elif n.startswith('Tail'): a = (y > -0.08)
    elif n.startswith('Neck'): a = (y < -0.4) & ~jaw & ~wing
    elif n == 'Head': a = (y < -0.6) & ~(jaw & (y < -0.79))
    elif n == 'Jaw': a = jaw
    else: a = ~wing & ~(headzone & (y < -0.72))
    allow[:, j] = a
Dm = np.where(allow, D, np.inf)
order = np.argsort(Dm, 1)[:, :3]
W = np.zeros_like(D)
for c in range(3):
    j = order[:, c]; d = Dm[np.arange(len(V)), j]
    W[np.arange(len(V)), j] = np.where(np.isfinite(d), 1.0 / (d + 0.012) ** 4, 0)
# the lower jaw goes all the way to the Jaw a little in front of the hinge
ji = names.index('Jaw'); hi = names.index('Head')
jk = np.clip((-0.765 - y) / 0.03, 0, 1) * jaw
W[:, ji] = np.where(jaw, jk, W[:, ji] * 0); W[:, hi] = np.where(jaw, 1 - jk, W[:, hi])
s = W.sum(1, keepdims=True); s[s == 0] = 1; W /= s
bad = (allow.sum(1) == 0).sum()
groups = {n: mesh.vertex_groups.new(name=n) for n in names}
for j, n in enumerate(names):
    idx = np.nonzero(W[:, j] > 0.004)[0]
    for i in idx: groups[n].add([int(i)], float(W[i, j]), 'REPLACE')
mesh.parent = rig; mod = mesh.modifiers.new('rig', 'ARMATURE'); mod.object = rig
print('verts with no bone', bad, 'jaw verts', int(jaw.sum()), 'wing verts', int(wing.sum()))

# ---- textures ----
col = load_px(os.path.join(texdir, 'texture_diffuse.png'), px)
nrm = load_px(os.path.join(texdir, 'texture_normal.png'), px)
write_png(os.path.join(outdir, 'FireDragon_Color.png'), np.round(col[..., :3] * 255).clip(0, 255).astype(np.uint8))
write_png(os.path.join(outdir, 'FireDragon_Normal.png'), np.round(nrm[..., :3] * 255).clip(0, 255).astype(np.uint8))
# what glows: the orange-red of the cracks, the wing skin, belly and mouth (red well above blue), as if lit
# from inside by fire; the black scales stay dark. The material scales it down (EmissionColor).
r, g, b = col[..., 0], col[..., 1], col[..., 2]
mask = np.clip((r - b - 0.12) / 0.2, 0, 1) * np.clip((r - 0.25) / 0.2, 0, 1)
em = col[..., :3] * mask[..., None]
write_png(os.path.join(outdir, 'FireDragon_Emission.png'), np.round(em * 255).clip(0, 255).astype(np.uint8))
print('emission coverage', float((mask > 0.2).mean()))

mat = bpy.data.materials.new('FireDragon'); mesh.data.materials.clear(); mesh.data.materials.append(mat)
for o in bpy.data.objects: o.select_set(o in (mesh, rig))
dst = os.path.join(outdir, 'FireDragon.fbx')
bpy.ops.export_scene.fbx(filepath=dst, use_selection=True, object_types={'ARMATURE', 'MESH'}, apply_scale_options='FBX_SCALE_ALL',
                         axis_forward='-Z', axis_up='Y', add_leaf_bones=False, bake_anim=False, path_mode='STRIP', mesh_smooth_type='FACE')
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(outdir, 'FireDragon_rigged.blend'))
print('wrote', dst, os.path.getsize(dst))

# ---- preview: rest pose, and a test pose (wings down, jaw shut, tail curled, neck bent) from two sides ----
if preview:
    os.makedirs(preview, exist_ok=True)
    img = bpy.data.images.load(os.path.join(outdir, 'FireDragon_Color.png'))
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
    for s, sx in (('L', 1), ('R', -1)):
        pb[f'Wing{s}Arm'].rotation_mode = 'XYZ'; pb[f'Wing{s}Arm'].rotation_euler = (0, 0.9 * sx, 0)
        pb[f'Wing{s}Forearm'].rotation_mode = 'XYZ'; pb[f'Wing{s}Forearm'].rotation_euler = (0, 0.4 * sx, 0)
    pb['Jaw'].rotation_mode = 'XYZ'; pb['Jaw'].rotation_euler = (-0.5, 0, 0)
    for i in range(6): pb[f'Tail{i+1}'].rotation_mode = 'XYZ'; pb[f'Tail{i+1}'].rotation_euler = (0, 0, 0.25)
    pb['Neck2'].rotation_mode = 'XYZ'; pb['Neck2'].rotation_euler = (0.3, 0, 0)
    shoot('pose')
