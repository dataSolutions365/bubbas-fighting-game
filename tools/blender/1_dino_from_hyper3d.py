# Step 1 for the dino: clean up the Hyper3D (Rodin) download.
#   blender -b --python 1_dino_from_hyper3d.py -- <base_basic_pbr.fbx> <out.blend> <texture folder>
# - deletes the stray floating red hourglass (a separate little piece next to the head)
# - slims the mesh down to about 60k triangles
# - paints a flat red black-widow hourglass in the middle of his back, onto the colour texture,
#   and a bigger one on each side so the side camera can see it
# - saves Dino_Color.png and Dino_Normal.png into <texture folder>, and the cleaned model as <out.blend>
# The model faces -Y in Blender (like the other fighters), 1.75 m tall including the horn.
import bpy, sys, bmesh, mathutils, math, os
import numpy as np

src, dst, texdir = sys.argv[sys.argv.index('--') + 1:][:3]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src)
mesh = [o for o in bpy.data.objects if o.type == 'MESH'][0]
mesh.name = 'Dino'
mesh.data.name = 'Dino'

# --- 1. delete loose pieces that aren't part of the body (the floating hourglass) ---
bm = bmesh.new(); bm.from_mesh(mesh.data)
bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
bm.verts.ensure_lookup_table()
seen = set(); parts = []
for v in bm.verts:
    if v.index in seen: continue
    stack = [v]; comp = []; seen.add(v.index)
    while stack:
        x = stack.pop(); comp.append(x)
        for e in x.link_edges:
            y = e.other_vert(x)
            if y.index not in seen: seen.add(y.index); stack.append(y)
    parts.append(comp)
parts.sort(key=len, reverse=True)
junk = [v for p in parts[1:] if len(p) < 0.05 * len(parts[0]) for v in p]
print('DINO: deleting', len(parts) - 1, 'loose piece(s),', len(junk), 'verts')
bmesh.ops.delete(bm, geom=junk, context='VERTS')
bm.to_mesh(mesh.data); bm.free()

# --- 2. slim it down ---
bpy.context.view_layer.objects.active = mesh
dec = mesh.modifiers.new('dec', 'DECIMATE')
dec.ratio = min(1.0, 60000.0 / max(1, sum(len(p.vertices) - 2 for p in mesh.data.polygons)))
bpy.ops.object.modifier_apply(modifier='dec')
print('DINO: triangles now', sum(len(p.vertices) - 2 for p in mesh.data.polygons), 'size', [round(v, 3) for v in mesh.dimensions])

# --- 3. the hourglass on his back ---
diffuse = next(i for i in bpy.data.images if i.name.startswith('texture_diffuse'))
normal = next(i for i in bpy.data.images if i.name.startswith('texture_normal'))
W, H = diffuse.size
px = np.array(diffuse.pixels[:], dtype=np.float32).reshape(H, W, 4)

centre = mathutils.Vector((0.0, 0.16, 0.95))     # middle of the back, between the spike rows
look = mathutils.Vector((0.0, 0.6, 1.0)).normalized()  # painted as if seen from above and a bit behind
across = mathutils.Vector((1.0, 0.0, 0.0))
along = look.cross(across).normalized()           # down the spine
half_len, half_wide, waist = 0.2, 0.13, 0.008   # metres
red = (0.86, 0.02, 0.03, 1.0)

def in_hourglass(p):
    d = p - centre
    u, v = d.dot(across), d.dot(along)
    if abs(v) > half_len: return False
    return abs(u) <= waist + half_wide * abs(v) / half_len

deps = bpy.context.evaluated_depsgraph_get()
bvh = mathutils.bvhtree.BVHTree.FromObject(mesh, deps)
me = mesh.data
uvl = me.uv_layers.active.data
me.calc_loop_triangles()
painted = 0
for tri in me.loop_triangles:
    ps = [me.vertices[i].co for i in tri.vertices]
    c = (ps[0] + ps[1] + ps[2]) / 3
    if (c - centre).length > 0.45: continue
    d = c - centre
    if abs(d.dot(along)) > half_len + 0.05 or abs(d.dot(across)) > half_wide + 0.05: continue
    uvs = [mathutils.Vector(uvl[l].uv) * mathutils.Vector((W, H)) for l in tri.loops]
    x0, x1 = int(min(u.x for u in uvs)), int(max(u.x for u in uvs)) + 1
    y0, y1 = int(min(u.y for u in uvs)), int(max(u.y for u in uvs)) + 1
    a, b, cc = uvs
    den = (b.y - cc.y) * (a.x - cc.x) + (cc.x - b.x) * (a.y - cc.y)
    if abs(den) < 1e-9: continue
    for y in range(max(0, y0), min(H, y1 + 1)):
        for x in range(max(0, x0), min(W, x1 + 1)):
            qx, qy = x + 0.5, y + 0.5
            w0 = ((b.y - cc.y) * (qx - cc.x) + (cc.x - b.x) * (qy - cc.y)) / den
            w1 = ((cc.y - a.y) * (qx - cc.x) + (a.x - cc.x) * (qy - cc.y)) / den
            w2 = 1 - w0 - w1
            if min(w0, w1, w2) < -0.08: continue   # a little past the edge, so seams don't show a gap
            p = ps[0] * w0 + ps[1] * w1 + ps[2] * w2
            if not in_hourglass(p): continue
            # the skin and the spikes on it, not whatever is far below
            if abs((p - centre).dot(look)) > 0.2: continue
            px[y, x] = red
            painted += 1
print('DINO: hourglass texels painted', painted)

# --- 3b. a bigger hourglass on each side, for the side camera (the back one hides behind his spikes) ---
# Upright on his flank, behind the arms. Only skin that can be seen straight from that side is painted.
side_centre_y, side_centre_z = 0.08, 0.76
side_half_len, side_half_wide, side_waist = 0.15, 0.1, 0.012
side_painted = 0
for sign in (1.0, -1.0):
    def in_side(p):
        if p.x * sign <= 0: return False
        v, u = p.z - side_centre_z, p.y - side_centre_y
        if abs(v) > side_half_len: return False
        if abs(u) > side_waist + side_half_wide * abs(v) / side_half_len: return False
        hit = bvh.ray_cast(mathutils.Vector((sign * 2.0, p.y, p.z)), mathutils.Vector((-sign, 0.0, 0.0)))
        return hit[0] is not None and abs(hit[0].x - p.x) < 0.03
    for tri in me.loop_triangles:
        ps = [me.vertices[i].co for i in tri.vertices]
        c = (ps[0] + ps[1] + ps[2]) / 3
        if c.x * sign <= 0 or abs(c.z - side_centre_z) > side_half_len + 0.05 or abs(c.y - side_centre_y) > side_half_wide + 0.05: continue
        uvs = [mathutils.Vector(uvl[l].uv) * mathutils.Vector((W, H)) for l in tri.loops]
        x0, x1 = int(min(u.x for u in uvs)), int(max(u.x for u in uvs)) + 1
        y0, y1 = int(min(u.y for u in uvs)), int(max(u.y for u in uvs)) + 1
        a, b, cc = uvs
        den = (b.y - cc.y) * (a.x - cc.x) + (cc.x - b.x) * (a.y - cc.y)
        if abs(den) < 1e-9: continue
        for y in range(max(0, y0), min(H, y1 + 1)):
            for x in range(max(0, x0), min(W, x1 + 1)):
                qx, qy = x + 0.5, y + 0.5
                w0 = ((b.y - cc.y) * (qx - cc.x) + (cc.x - b.x) * (qy - cc.y)) / den
                w1 = ((cc.y - a.y) * (qx - cc.x) + (a.x - cc.x) * (qy - cc.y)) / den
                w2 = 1 - w0 - w1
                if min(w0, w1, w2) < -0.08: continue
                if not in_side(ps[0] * w0 + ps[1] * w1 + ps[2] * w2): continue
                px[y, x] = red
                side_painted += 1
print('DINO: side hourglass texels painted', side_painted)
diffuse.pixels[:] = px.ravel()

os.makedirs(texdir, exist_ok=True)
diffuse.filepath_raw = os.path.join(texdir, 'Dino_Color.png'); diffuse.file_format = 'PNG'; diffuse.save()
normal.filepath_raw = os.path.join(texdir, 'Dino_Normal.png'); normal.file_format = 'PNG'; normal.save()
for img, name in ((diffuse, 'Dino_Color.png'), (normal, 'Dino_Normal.png')):
    # swap the download's packed copy for the saved one, so the .blend shows the hourglass too
    if img.packed_file: img.unpack(method='REMOVE')
    img.filepath = os.path.join(texdir, name); img.reload(); img.pack()
# keep only the colour texture on the material, for the previews
mat = mesh.data.materials[0]
for n in mat.node_tree.nodes:
    if n.type == 'TEX_IMAGE' and n.image not in (diffuse, normal): n.image = None
for img in list(bpy.data.images):
    if img not in (diffuse, normal) and img.users == 0: bpy.data.images.remove(img)
bpy.ops.wm.save_as_mainfile(filepath=dst)
print('DINO: saved', dst)
