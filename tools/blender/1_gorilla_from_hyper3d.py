import bpy, sys, math
src, dst = sys.argv[sys.argv.index('--')+1:]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src)
arm = bpy.data.objects['Armature']; mesh = bpy.data.objects['model']
# 1. lighter mesh for a phone game (~250k -> ~25k verts)
bpy.context.view_layer.objects.active = mesh
dec = mesh.modifiers.new('dec', 'DECIMATE'); dec.ratio = 0.1
while mesh.modifiers[0] != dec: bpy.ops.object.modifier_move_up(modifier='dec')
bpy.ops.object.modifier_apply(modifier='dec')
print("VERTS", len(mesh.data.vertices), "POLYS", len(mesh.data.polygons))
# 2. friendly names + in-place moves (game code moves the gorilla instead)
names = {'human_000093':'Idle','human_000089':'Walk','human_000026':'Punch','human_000032':'StaffSmash',
         'human_000034':'Roll','human_000038':'Jump','human_000043':'StepBack','human_000047':'Leap'}
inplace = {'Walk','Jump','StepBack','Leap'}
sc = bpy.context.scene
for a in list(bpy.data.actions):
    key = a.name.split('|')[-1]
    if key not in names: continue
    n = names[key]; a.name = n
    arm.animation_data.action = a
    try: arm.animation_data.action_slot = a.slots[0]
    except: pass
    f0, f1 = a.frame_range
    sc.frame_set(int(f0)); p0 = (arm.matrix_world @ arm.pose.bones['Hips'].head).copy()
    sc.frame_set(int(f1)); p1 = (arm.matrix_world @ arm.pose.bones['Hips'].head).copy()
    if n in inplace:
        curves = [fc for fc in (a.layers[0].strips[0].channelbags[0].fcurves if hasattr(a,'layers') and a.layers else a.fcurves)
                  if fc.data_path == 'pose.bones["Hips"].location']
        for fc in curves:
            v0 = fc.evaluate(f0); v1 = fc.evaluate(f1)
            for k in fc.keyframe_points:
                t = (k.co.x - f0) / (f1 - f0)
                d = (v1 - v0) * t
                k.co.y -= d; k.handle_left.y -= d; k.handle_right.y -= d
            fc.update()
    print("CLIP %s frames=%d travel_forward=%.3f" % (n, f1 - f0, -(p1.y - p0.y)))
    a.use_fake_user = True
arm.animation_data.action = bpy.data.actions['Idle']
for o in list(bpy.data.objects):
    o.select_set(o in (arm, mesh))
bpy.ops.export_scene.fbx(filepath=dst, use_selection=True, object_types={'ARMATURE','MESH'},
    apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', add_leaf_bones=False,
    bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
    bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.5, path_mode='STRIP', embed_textures=False, mesh_smooth_type='FACE')
