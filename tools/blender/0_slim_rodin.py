# Step 0 for the Rodin (Hyper3D) models: they come at ~500k triangles with 2k textures.
# This merges doubled vertices, decimates (Collapse) to a target triangle count and writes
# the textures at the game size, named like the other fighters.
#   blender -b --python 0_slim_rodin.py -- <in.glb> <out.blend> <Name> <target triangles> [texture px] [texture folder]
# The texture folder is for downloads whose glb has no textures inside (texture_diffuse.png, texture_normal.png ... from the zip).
# Writes next to out.blend: <Name>_Color.png, <Name>_Normal.png and, when the model has one,
# <Name>_MetalRough.png (glTF packing: G = roughness, B = metallic).
# Decimating keeps the UVs, so the textures don't need a re-bake: they are only resized.
import bpy, sys, os, bmesh, zlib, struct
import numpy as np
def write_png(path, img):
    """8-bit PNG with zlib level 9 and the Up/Sub filters (Blender's own writer packs loosely)"""
    w, h = img.size; a = np.array(img.pixels[:], np.float32).reshape(h, w, 4)[::-1]
    a = np.round(a * 255).clip(0, 255).astype(np.uint8)
    if a[..., 3].min() == 255: a = a[..., :3]
    c = a.shape[2]; rows = []
    up = a.astype(np.int16) - np.vstack([np.zeros((1, w, c), np.int16), a[:-1].astype(np.int16)])
    sub = a.astype(np.int16) - np.concatenate([np.zeros((h, 1, c), np.int16), a[:, :-1].astype(np.int16)], 1)
    for y in range(h):   # pick the filter that leaves the smaller numbers in each row
        u = (up[y] % 256).astype(np.uint8); sb = (sub[y] % 256).astype(np.uint8)
        cost = lambda r: np.minimum(r, 256 - r.astype(np.int16)).sum()
        rows.append(b'\x02' + u.tobytes() if cost(u) <= cost(sb) else b'\x01' + sb.tobytes())
    raw = zlib.compress(b''.join(rows), 9)
    chunk = lambda t, d: struct.pack('>I', len(d)) + t + d + struct.pack('>I', zlib.crc32(t + d) & 0xffffffff)
    with open(path, 'wb') as f:
        f.write(b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', w, h, 8, 6 if c == 4 else 2, 0, 0, 0)) + chunk(b'IDAT', raw) + chunk(b'IEND', b''))
args = sys.argv[sys.argv.index('--') + 1:]
src, dst, name, target = args[0], args[1], args[2], int(args[3])
px = int(args[4]) if len(args) > 4 else 2048
texdir = args[5] if len(args) > 5 else None
outdir = os.path.dirname(os.path.abspath(dst))
os.makedirs(outdir, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
if src.lower().endswith(('.glb', '.gltf')): bpy.ops.import_scene.gltf(filepath=src)
else: bpy.ops.import_scene.fbx(filepath=src)
meshes = [o for o in bpy.data.objects if o.type == 'MESH']
for o in bpy.data.objects: o.select_set(o in meshes)
bpy.context.view_layer.objects.active = meshes[0]
if len(meshes) > 1: bpy.ops.object.join()
mesh = bpy.context.view_layer.objects.active; mesh.name = 'model'; mesh.data.name = 'model'
# drop the empties the importer adds, keeping the mesh where it is
mw = mesh.matrix_world.copy(); mesh.parent = None; mesh.matrix_world = mw
for o in [o for o in bpy.data.objects if o is not mesh]: bpy.data.objects.remove(o, do_unlink=True)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
tris0 = sum(len(p.vertices) - 2 for p in mesh.data.polygons)

bm = bmesh.new(); bm.from_mesh(mesh.data)
n0 = len(bm.verts); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5); merged = n0 - len(bm.verts)
bmesh.ops.triangulate(bm, faces=bm.faces)
bm.to_mesh(mesh.data); bm.free()
tris1 = len(mesh.data.polygons)
if tris1 > target:
    dec = mesh.modifiers.new('dec', 'DECIMATE'); dec.decimate_type = 'COLLAPSE'; dec.ratio = target / tris1
    dec.use_collapse_triangulate = True
    bpy.ops.object.modifier_apply(modifier='dec')
tris2 = sum(len(p.vertices) - 2 for p in mesh.data.polygons)
for p in mesh.data.polygons: p.use_smooth = True

# textures: find them through the material's links
role = {}
for m in mesh.data.materials:
    if not (m and m.node_tree): continue
    for n in m.node_tree.nodes:
        if n.type != 'TEX_IMAGE' or not n.image: continue
        for l in n.outputs[0].links:
            to = l.to_node
            if to.type == 'BSDF_PRINCIPLED' and l.to_socket.name == 'Base Color': role['Color'] = n
            elif to.type == 'NORMAL_MAP': role['Normal'] = n
            elif to.type in ('SEPRGB', 'SEPARATE_COLOR') or 'Metal' in l.to_socket.name or 'Rough' in l.to_socket.name: role['MetalRough'] = n
if not role and texdir:   # textures beside the model instead of inside it
    mat = bpy.data.materials.new(name); mat.use_nodes = True; nt = mat.node_tree; bsdf = nt.nodes['Principled BSDF']
    for r, f in (('Color', 'texture_diffuse.png'), ('Normal', 'texture_normal.png')):
        if not os.path.exists(os.path.join(texdir, f)): continue
        n = nt.nodes.new('ShaderNodeTexImage'); n.image = bpy.data.images.load(os.path.join(texdir, f)); role[r] = n
        if r == 'Color': nt.links.new(n.outputs[0], bsdf.inputs['Base Color'])
        else:
            n.image.colorspace_settings.name = 'Non-Color'; nm = nt.nodes.new('ShaderNodeNormalMap')
            nt.links.new(n.outputs[0], nm.inputs['Color']); nt.links.new(nm.outputs[0], bsdf.inputs['Normal'])
    mesh.data.materials.clear(); mesh.data.materials.append(mat)
written = {}
for r, node in role.items():
    img = node.image
    if tuple(img.size) != (px, px): img.scale(px, px)
    path = os.path.join(outdir, '%s_%s.png' % (name, r))
    write_png(path, img)
    while os.path.getsize(path) > 6e6 and img.size[0] > 1024:   # noisy normal maps: keep every PNG under 6 MB
        img.scale(img.size[0] * 3 // 4, img.size[1] * 3 // 4); write_png(path, img)
    new = bpy.data.images.load(path); new.name = '%s_%s' % (name, r)
    if r != 'Color': new.colorspace_settings.name = 'Non-Color'
    node.image = new
    written[r] = os.path.getsize(path)
bpy.ops.wm.save_as_mainfile(filepath=dst)
d = mesh.dimensions
print('SLIM %s tris %d -> %d (merged %d verts) -> %d | size %.3f x %.3f x %.3f | blend %.1f MB | %s' % (
    name, tris0, tris1, merged, tris2, d.x, d.y, d.z, os.path.getsize(dst) / 1e6,
    ', '.join('%s %.1f MB' % (k, v / 1e6) for k, v in written.items())))
