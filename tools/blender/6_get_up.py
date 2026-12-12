# Adds Roll, the get-up the game plays after a knockdown (KnockDown played backwards, kept on one spot),
# to fighters that don't get it from 6_sword_moves.py (run after step 5, or after 6_flip_moves.py).
#   blender -b --python 6_get_up.py -- in.fbx out.fbx
import bpy, sys
from mathutils import Matrix
src, dst = sys.argv[sys.argv.index('--') + 1:]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src)
G = [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]; sc = bpy.context.scene
for a in bpy.data.actions: a.name = a.name.split('|')[-1]; a.use_fake_user = True
def setact(a):
    G.animation_data.action = a
    try: G.animation_data.action_slot = a.slots[0]
    except Exception: pass
bones = list(G.data.bones); gw = G.matrix_world.copy(); rest = {b.name: b.matrix_local.copy() for b in bones}
def capture(name, f):
    a = bpy.data.actions[name]; setact(a); sc.frame_set(int(a.frame_range[0]) + f); bpy.context.view_layer.update()
    return {pb.name: (gw @ pb.matrix).copy() for pb in G.pose.bones}
HOME = capture('BoxIdle', 0)['Hips'].to_translation()
src_act = bpy.data.actions['KnockDown']; n = int(src_act.frame_range[1] - src_act.frame_range[0])
fr = [capture('KnockDown', f) for f in range(0, n + 1)][::-1]
p0 = fr[0]['Hips'].to_translation(); p1 = fr[-1]['Hips'].to_translation()
if 'Roll' in bpy.data.actions: bpy.data.actions.remove(bpy.data.actions['Roll'])
act = bpy.data.actions.new('Roll'); act.use_fake_user = True; G.animation_data.action = act
prev = {}
for i, M in enumerate(fr):
    d = HOME - p0 - (p1 - p0) * (i / max(1, len(fr) - 1)); d.z = 0; T = Matrix.Translation(d)   # stays on one spot
    M = {k: T @ v for k, v in M.items()}
    for b in bones:
        pb = G.pose.bones[b.name]; pb.rotation_mode = 'QUATERNION'
        ch = M[b.parent.name] @ rest[b.parent.name].inverted() @ rest[b.name] if b.parent else gw @ rest[b.name]
        loc, rot, _ = (ch.inverted() @ M[b.name]).decompose()
        if b.name in prev: rot.make_compatible(prev[b.name])
        prev[b.name] = rot.copy(); pb.rotation_quaternion = rot; pb.keyframe_insert('rotation_quaternion', frame=i + 1)
        if not b.parent: pb.location = loc; pb.keyframe_insert('location', frame=i + 1)
setact(bpy.data.actions['FightIdle'])
print('ROLL frames', len(fr), 'HAS', len(bpy.data.actions))
for o in bpy.data.objects: o.select_set(o.type in ('ARMATURE', 'MESH'))
bpy.ops.export_scene.fbx(filepath=dst, use_selection=True, object_types={'ARMATURE', 'MESH'}, apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
  add_leaf_bones=False, bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True,
  bake_anim_simplify_factor=0.3, path_mode='STRIP', mesh_smooth_type='FACE')
