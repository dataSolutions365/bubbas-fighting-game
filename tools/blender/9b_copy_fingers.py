# For a clip added to a finished game FBX after 9_fists.py (with 3_retarget_mixamo.py run on the game FBX):
# the new clip has its finger bones at rest (open hands). This copies the finger and thumb pose from another
# clip of the same fighter, held for the whole new clip.
#   blender -b --python 9b_copy_fingers.py -- in.fbx out.fbx NewClip=FromClip [NewClip2=FromClip2 ...]
# Example: MegaDrop=JumpAttack (fists), SpellCast=Grab (open hands).
import bpy, sys
args = sys.argv[sys.argv.index('--') + 1:]
src, dst = args[:2]
pairs = [a.split('=') for a in args[2:] if '=' in a]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src)
G = [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]
for a in bpy.data.actions: a.name = a.name.split('|')[-1]; a.use_fake_user = True
fingers = [b.name for b in G.pose.bones if 'Fingers' in b.name or b.name.endswith('Thumb')]
if G.animation_data is None: G.animation_data_create()

def setact(a):
    G.animation_data.action = a
    if hasattr(G.animation_data, 'action_slot') and a.slots: G.animation_data.action_slot = a.slots[0]

for new, ref in pairs:
    A, R = bpy.data.actions.get(new), bpy.data.actions.get(ref)
    if A is None or R is None: print('MISSING', new, ref); continue
    setact(R); bpy.context.scene.frame_set(int(R.frame_range[0]) + 1)
    pose = {n: G.pose.bones[n].rotation_quaternion.copy() for n in fingers}
    setact(A)
    f0, f1 = int(A.frame_range[0]), int(A.frame_range[1])
    for n in fingers:
        pb = G.pose.bones[n]; pb.rotation_mode = 'QUATERNION'; pb.rotation_quaternion = pose[n]
        for f in range(f0, f1 + 1, 5): pb.keyframe_insert('rotation_quaternion', frame=f)
        pb.keyframe_insert('rotation_quaternion', frame=f1)
    print('FINGERS', new, 'from', ref, len(fingers), 'bones', f0, f1)
setact(bpy.data.actions['FightIdle'] if 'FightIdle' in bpy.data.actions else bpy.data.actions[0])
for o in bpy.data.objects: o.select_set(o.type in ('ARMATURE', 'MESH'))
bpy.ops.export_scene.fbx(filepath=dst, use_selection=True, object_types={'ARMATURE', 'MESH'}, apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
  add_leaf_bones=False, bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True,
  bake_anim_simplify_factor=0.3, path_mode='STRIP', mesh_smooth_type='FACE')
print('WROTE', dst, 'clips', len(bpy.data.actions))
