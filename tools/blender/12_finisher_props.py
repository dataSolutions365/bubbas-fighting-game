# Preston's Hyper3D finisher props: the chrome wave (Chrome Sea's Mind Tide), the golden royal crest (Sir Aurelius's
# Royal Decree) and the tornado junk (Speed Zinc's F5): a wooden crate, an oil barrel and a tyre.
#   blender -b --python 12_finisher_props.py -- <folder with the unzipped downloads> <out folder> [only=Name,Name]
# The folder holds one sub-folder per download (the zip's base.fbx and texture_*.png files):
#   LiquidWave, GoldenCrest, WoodenCrate, OilBarrel, Tire.
# Each comes at 1M triangles with 2k textures. This merges doubled vertices, decimates (Collapse keeps the UVs, so the
# textures need no re-bake, only resizing) and writes, for each prop, <Name>.fbx, <Name>_Color.png and <Name>_Normal.png.
# Sizes: the largest side is 1 m (the game scales them). Origins: the wave sits on the floor (origin under the middle of
# its base), the crest and the junk are centred (they spin). The game turns and stretches them as it needs.
import bpy, sys, os, bmesh, zlib, struct, math
import numpy as np
from mathutils import Vector, Matrix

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
    bpy.data.images.remove(img)
    return np.round(a[..., :3] * 255).clip(0, 255).astype(np.uint8)

# name in the game, download folder, triangles, texture px, origin ('floor' or 'centre'),
# and a turn (degrees about Z, in Blender) applied first so the prop faces the way the game expects.
PROPS = [
    # The wave's profile (the curl) is in the Blender Y-Z plane, breaking toward -Y; it is only 0.4 as wide (X) as it
    # is long, so the game stretches it sideways.
    ('ChromeWave', 'LiquidWave', 10000, 1024, 'floor', 0),
    # Standing up, its face toward Blender -Y; the game lays it flat.
    ('RoyalCrest', 'GoldenCrest', 8000, 1024, 'centre', 0),
    ('Junk_Crate', 'WoodenCrate', 3000, 512, 'centre', 0),
    ('Junk_Barrel', 'OilBarrel', 4000, 512, 'centre', 0),
    ('Junk_Tire', 'Tire', 6000, 512, 'centre', 0),
]

args = sys.argv[sys.argv.index('--') + 1:]
src_root, outdir = args[0], args[1]
opt = dict(a.split('=', 1) for a in args[2:] if '=' in a)
only = set(opt['only'].split(',')) if 'only' in opt else None
os.makedirs(outdir, exist_ok=True)

for name, folder, target, px, origin, turn in PROPS:
    if only and name not in only: continue
    d = os.path.join(src_root, folder)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=os.path.join(d, 'base.fbx'))
    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    for o in bpy.data.objects: o.select_set(o in meshes)
    bpy.context.view_layer.objects.active = meshes[0]
    if len(meshes) > 1: bpy.ops.object.join()
    mesh = bpy.context.view_layer.objects.active; mesh.name = name; mesh.data.name = name
    mw = mesh.matrix_world.copy(); mesh.parent = None; mesh.matrix_world = mw
    for o in [o for o in bpy.data.objects if o is not mesh]: bpy.data.objects.remove(o, do_unlink=True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    bm = bmesh.new(); bm.from_mesh(mesh.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5); bmesh.ops.triangulate(bm, faces=bm.faces)
    bm.to_mesh(mesh.data); bm.free()
    tris1 = len(mesh.data.polygons)
    dec = mesh.modifiers.new('dec', 'DECIMATE'); dec.decimate_type = 'COLLAPSE'; dec.ratio = min(1.0, target / tris1); dec.use_collapse_triangulate = True
    bpy.ops.object.modifier_apply(modifier='dec')
    for p in mesh.data.polygons: p.use_smooth = True
    # Turn, then size (largest side 1 m) and origin.
    mesh.data.transform(Matrix.Rotation(math.radians(turn), 4, 'Z'))
    V = np.array([v.co[:] for v in mesh.data.vertices]); lo, hi = V.min(0), V.max(0)
    k = 1.0 / max(hi - lo)
    c = (lo + hi) / 2
    o = Vector((c[0], c[1], lo[2] if origin == 'floor' else c[2]))
    mesh.data.transform(Matrix.Scale(k, 4) @ Matrix.Translation(-o))
    mesh.data.update()
    V = np.array([v.co[:] for v in mesh.data.vertices]); lo, hi = V.min(0), V.max(0)
    mat = bpy.data.materials.new(name); mesh.data.materials.clear(); mesh.data.materials.append(mat)
    write_png(os.path.join(outdir, f'{name}_Color.png'), load_px(os.path.join(d, 'texture_diffuse.png'), px))
    write_png(os.path.join(outdir, f'{name}_Normal.png'), load_px(os.path.join(d, 'texture_normal.png'), px))
    for ob in bpy.data.objects: ob.select_set(ob is mesh)
    dst = os.path.join(outdir, f'{name}.fbx')
    bpy.ops.export_scene.fbx(filepath=dst, use_selection=True, object_types={'MESH'}, apply_scale_options='FBX_SCALE_ALL',
                             axis_forward='-Z', axis_up='Y', bake_anim=False, path_mode='STRIP', mesh_smooth_type='FACE')
    print('PROP', name, 'triangles', tris1, '->', len(mesh.data.polygons), 'size', tuple(round(float(x), 3) for x in hi - lo),
          'fbx', os.path.getsize(dst), 'color', os.path.getsize(os.path.join(outdir, f'{name}_Color.png')),
          'normal', os.path.getsize(os.path.join(outdir, f'{name}_Normal.png')))
