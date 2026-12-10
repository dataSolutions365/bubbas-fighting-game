# Fixes the hedgehog's cape poking through his body. Hyper3D's auto-rig tied almost the whole
# cape to the LeftShoulder bone, so every punch with the left arm swung the cape through his chest.
# This hangs the cape from the spine and neck instead (it moves with the back, not the arm).
#   blender -b --python 7_hedgehog_cape.py -- in.fbx out.fbx Hedgehog_Color.png
import bpy, sys
import numpy as np
src, dst, tex = sys.argv[sys.argv.index('--') + 1:]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src)
G = [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]
mesh = [o for o in bpy.data.objects if o.type == 'MESH'][0]
for a in bpy.data.actions:
    a.name = a.name.split('|')[-1]
    a.use_fake_user = True
me = mesh.data

# The cape is the red cloth: red in the texture and hanging from the shoulders, neck or back
# (the red gloves and shoes hang from the hands and feet, so they're left alone).
img = bpy.data.images.load(tex)
W, H = img.size
px = np.array(img.pixels[:], dtype=np.float32).reshape(H, W, 4)
uv = me.uv_layers.active.data
red = set()
for poly in me.polygons:
    for li in poly.loop_indices:
        u, w = uv[li].uv
        c = px[int(w * H) % H, int(u * W) % W]
        if c[0] > 0.45 and c[1] < 0.25 and c[2] < 0.25:
            red.add(me.loops[li].vertex_index)
names = [g.name for g in mesh.vertex_groups]
upper = {'LeftShoulder', 'RightShoulder', 'Neck', 'Spine2', 'Spine1', 'Spine'}
cape = []
for v in red:
    gs = sorted(me.vertices[v].groups, key=lambda g: -g.weight)
    if gs and names[gs[0].group] in upper:
        cape.append(v)
print('CAPE verts', len(cape))
z = np.array([(mesh.matrix_world @ me.vertices[v].co).z for v in cape])
z0, z1 = z.min(), z.max()
grp = {n: mesh.vertex_groups[n] for n in ('Neck', 'Spine2', 'Spine1')}
for g in mesh.vertex_groups:
    g.remove(cape)
for v, zz in zip(cape, z):
    t = (zz - z0) / max(1e-6, z1 - z0)  # 1 at the collar, 0 at the hem
    w = {'Neck': 0.35 * t, 'Spine2': 0.65, 'Spine1': 0.35 * (1 - t)}
    s = sum(w.values())
    for n, x in w.items():
        if x > 1e-3:
            grp[n].add([v], x / s, 'REPLACE')

bpy.ops.object.select_all(action='DESELECT')
G.select_set(True); mesh.select_set(True)
bpy.context.view_layer.objects.active = G
bpy.ops.export_scene.fbx(filepath=dst, use_selection=True, object_types={'ARMATURE', 'MESH'}, apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
  add_leaf_bones=False, bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True,
  bake_anim_simplify_factor=0.3, path_mode='STRIP', mesh_smooth_type='FACE')
print('HAS', len(bpy.data.actions))
