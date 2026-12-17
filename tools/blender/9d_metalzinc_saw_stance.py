# Metal Zinc's own guard: saws held out at his sides, a little forward, waist-to-chest height, instead of up at his chin.
# Makes SawGuard (from BoxIdle) and SawIdle (from FightIdle) with a two-bone IK on each arm, keeping the clip's bob.
import bpy, sys, os
from mathutils import Vector
argv = sys.argv[sys.argv.index('--') + 1:]
src, dst = argv[0], argv[1]
TGT = {'Left': Vector((float(argv[2]), float(argv[3]), float(argv[4]))), 'Right': Vector((-float(argv[2]), float(argv[3]), float(argv[4])))}
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src)
G = [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]
for a in bpy.data.actions:
    a.name = a.name.split('|')[-1]; a.use_fake_user = True
sc = bpy.context.scene
G.animation_data_create()
bpy.context.view_layer.objects.active = G
def make(srcname, newname):
    a = bpy.data.actions[srcname]; G.animation_data.action = a
    f0, f1 = int(a.frame_range[0]), int(a.frame_range[1])
    hands = {}
    for s in ('Left', 'Right'):
        pts = []
        for f in range(f0, f1 + 1):
            sc.frame_set(f); pts.append((G.matrix_world @ G.pose.bones[s + 'Hand'].head).copy())
        hands[s] = pts
    cons = []
    for s in ('Left', 'Right'):
        mean = sum(hands[s], Vector()) / len(hands[s]); off = TGT[s] - mean
        t = bpy.data.objects.new(f'ik_{s}', None); sc.collection.objects.link(t)
        p = bpy.data.objects.new(f'pole_{s}', None); sc.collection.objects.link(p)
        p.location = Vector((TGT[s].x * 1.8, 0.25, 0.55))  # elbows down and out
        for i, f in enumerate(range(f0, f1 + 1)):
            t.location = hands[s][i] + off; t.keyframe_insert('location', frame=f)
        pb = G.pose.bones[s + 'ForeArm']
        c = pb.constraints.new('IK'); c.target = t; c.pole_target = p; c.chain_count = 2; import os, math; c.pole_angle = math.radians(float(os.environ.get("POLE", "-90")))
        cons.append((pb, c, t, p))
        # hand keeps the clip's rotation relative to the chest, so the saw still faces forward
    bpy.ops.object.mode_set(mode='POSE')
    bpy.ops.nla.bake(frame_start=f0, frame_end=f1, only_selected=False, visual_keying=True, clear_constraints=False,
                     use_current_action=False, bake_types={'POSE'})
    new = G.animation_data.action; new.name = newname; new.use_fake_user = True
    for pb, c, t, p in cons:
        pb.constraints.remove(c); bpy.data.objects.remove(t); bpy.data.objects.remove(p)
    bpy.ops.object.mode_set(mode='OBJECT')
    print('MADE', newname, f0, f1)
make('BoxIdle', 'SawGuard')
if os.environ.get('TEST'):
    sc.frame_set(1); G.animation_data.action = bpy.data.actions['SawGuard']; sc.frame_set(1); print('ELBOW', os.environ['POLE'], tuple(round(x,2) for x in G.matrix_world @ G.pose.bones['LeftForeArm'].head), tuple(round(x,2) for x in G.matrix_world @ G.pose.bones['LeftHand'].tail)); sys.exit()
make('FightIdle', 'SawIdle')
G.animation_data.action = bpy.data.actions['BoxIdle']
for a in [a for a in bpy.data.actions if a.name.startswith('ik_')]: bpy.data.actions.remove(a)
bpy.ops.object.select_all(action='DESELECT'); G.select_set(True)
for o in bpy.data.objects:
    if o.type == 'MESH': o.select_set(True)
bpy.ops.export_scene.fbx(filepath=dst, use_selection=True, object_types={'ARMATURE', 'MESH'}, apply_scale_options='FBX_SCALE_ALL',
                         axis_forward='-Z', axis_up='Y', add_leaf_bones=False, bake_anim=True, bake_anim_use_all_actions=True,
                         bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.5,
                         path_mode='STRIP', mesh_smooth_type='FACE')
print('CLIPS', len(bpy.data.actions), sorted(a.name for a in bpy.data.actions if a.name.startswith('Saw')))
