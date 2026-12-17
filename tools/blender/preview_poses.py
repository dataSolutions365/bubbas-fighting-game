# A picture sheet of a fighter in some poses, to check a fix (shoulders, fists...): one column per pose,
# one row per view. Workbench render with the colour texture.
#   blender -b --python preview_poses.py -- <in.fbx> <out.png> <Color.png or -> "Clip@0.5,Clip@0.3,..." [frame=full|upper|hand] [views=front,side,q]
#   frame: full = the whole fighter, upper = chest, shoulders and arms, hand = follows the right hand (both hands for "hands").
#   A pose's number is how far into the clip (0 to 1).
import bpy, sys, os
import numpy as np
from mathutils import Vector
args = sys.argv[sys.argv.index('--') + 1:]
src, dst, tex, poses = args[:4]
opt = dict(a.split('=') for a in args[4:])
frame = opt.get('frame', 'full'); views = opt.get('views', 'front,side').split(',')
size = int(opt.get('px', 320))
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src)
G = [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]
meshes = [o for o in bpy.data.objects if o.type == 'MESH']
for a in bpy.data.actions: a.name = a.name.split('|')[-1]
if tex != '-' and os.path.exists(tex):
    img = bpy.data.images.load(tex)
    for m in meshes:
        for slot in m.material_slots:
            mat = slot.material
            if mat is None: continue
            mat.use_nodes = True
            nt = mat.node_tree; bsdf = next((n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'), None)
            t = nt.nodes.new('ShaderNodeTexImage'); t.image = img
            if bsdf: nt.links.new(t.outputs['Color'], bsdf.inputs['Base Color'])
            nt.nodes.active = t
sc = bpy.context.scene
sc.render.engine = 'BLENDER_WORKBENCH'; sc.display.shading.light = 'STUDIO'
sc.display.shading.color_type = 'TEXTURE' if tex != '-' else 'MATERIAL'
sc.display.shading.show_cavity = True
sc.render.resolution_x = sc.render.resolution_y = size
sc.display.shading.background_type = 'VIEWPORT'; sc.display.shading.background_color = (0.55, 0.6, 0.65)
cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam')); sc.collection.objects.link(cam); sc.camera = cam
cam.data.type = 'ORTHO'; cam.data.clip_end = 100

def setact(a):
    G.animation_data.action = a
    try: G.animation_data.action_slot = a.slots[0]
    except Exception: pass

def bounds():
    dg = bpy.context.evaluated_depsgraph_get(); pts = []
    for m in meshes:
        e = m.evaluated_get(dg); me = e.to_mesh()
        co = np.empty(len(me.vertices) * 3); me.vertices.foreach_get('co', co)
        co = co.reshape(-1, 3)[::7]; M = np.array(e.matrix_world)
        pts.append(co @ M[:3, :3].T + M[:3, 3]); e.to_mesh_clear()
    p = np.concatenate(pts); return p.min(0), p.max(0)

DIRS = {'front': Vector((0, -1, 0)), 'side': Vector((1, 0, 0)), 'q': Vector((0.75, -0.75, 0.25)).normalized(), 'back': Vector((0, 1, 0)), 'top': Vector((0.2, -0.5, 1)).normalized()}
rows = []
for vn in views:
    row = []
    for ps in poses.split(','):
        clip, frac = (ps.split('@') + ['0.5'])[:2]
        if clip not in bpy.data.actions: print('NO CLIP', clip); continue
        a = bpy.data.actions[clip]; setact(a)
        f0, f1 = a.frame_range; sc.frame_set(int(round(f0 + (f1 - f0) * float(frac)))); bpy.context.view_layer.update()
        lo, hi = bounds(); H = hi[2] - max(0.0, lo[2]) if hi[2] > 0.3 else 1.8
        if frame == 'upper':
            c = Vector(((lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2, lo[2] + (hi[2] - lo[2]) * 0.72)); scale = 0.62 * (hi[2] - lo[2])
        elif frame.startswith('hand'):
            hb = G.pose.bones.get('RightHand'); lb = G.pose.bones.get('LeftHand')
            p = G.matrix_world @ hb.head
            if frame == 'hands' and lb: p = (p + G.matrix_world @ lb.head) / 2
            c = Vector(p); scale = 0.22 * (hi[2] - lo[2]) * (2.2 if frame == 'hands' else 1)
        else:
            c = Vector(((lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2, (lo[2] + hi[2]) / 2)); scale = 1.1 * max(hi[2] - lo[2], hi[0] - lo[0], hi[1] - lo[1])
        d = DIRS[vn]; cam.location = c + d * 10; cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()
        cam.data.ortho_scale = scale
        p = os.path.join(os.path.dirname(dst) or '.', f'_tmp_{os.path.basename(dst)}_{vn}_{len(row)}.png')
        sc.render.filepath = p; bpy.ops.render.render(write_still=True)
        img = bpy.data.images.load(p); w, h = img.size
        row.append(np.array(img.pixels[:]).reshape(h, w, 4)); bpy.data.images.remove(img); os.remove(p)
    if row: rows.append(np.concatenate(row, axis=1))
sheet = np.concatenate(rows[::-1], axis=0)
out = bpy.data.images.new('sheet', sheet.shape[1], sheet.shape[0])
out.pixels[:] = sheet.ravel(); out.filepath_raw = dst; out.file_format = 'PNG'; out.save()
print('PREVIEW', dst, sheet.shape)
