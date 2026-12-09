import bpy,sys,math,mathutils
from mathutils import Vector, Matrix, Euler
gor,ham,dst=sys.argv[sys.argv.index('--')+1:]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=gor)
arm=[o for o in bpy.data.objects if o.type=='ARMATURE'][0]; body=[o for o in bpy.data.objects if o.type=='MESH'][0]
sc=bpy.context.scene
def fcurves(a):
    try: return list(a.layers[0].strips[0].channelbags[0].fcurves)
    except Exception: return list(a.fcurves)
def setact(a):
    arm.animation_data.action=a
    try: arm.animation_data.action_slot=a.slots[0]
    except: pass
for a in bpy.data.actions: a.name=a.name.split('|')[-1]; a.use_fake_user=True
punch=bpy.data.actions['Punch']; f0=punch.frame_range[0]
def static_copy(name, length):
    b=punch.copy(); b.name=name; b.use_fake_user=True
    for fc in fcurves(b):
        v=fc.evaluate(f0)
        while len(fc.keyframe_points): fc.keyframe_points.remove(fc.keyframe_points[0])
        fc.keyframe_points.insert(1,v); fc.keyframe_points.insert(length,v)
    return b
static_copy('Block',31)

# ---- IK rig for the right arm ----
tgt=bpy.data.objects.new('IKTarget',None); sc.collection.objects.link(tgt)
pole=bpy.data.objects.new('IKPole',None); sc.collection.objects.link(pole)
fa=arm.pose.bones['RightForeArm']
ik=fa.constraints.new("IK"); ik.target=tgt; ik.chain_count=2; ik.pole_target=pole; ik.pole_angle=math.radians(-90)
aim=bpy.data.objects.new("Aim",None); sc.collection.objects.link(aim)
hb=arm.pose.bones["RightHand"]
dt=hb.constraints.new("DAMPED_TRACK"); dt.target=aim; dt.track_axis="TRACK_X"
def swing(name, keys, length, spine_keys, aims):
    base=static_copy(name+'_base', length)
    setact(base); sc.frame_set(1); bpy.context.view_layer.update()
    S=arm.matrix_world@arm.pose.bones['RightArm'].head
    H0=(arm.matrix_world@arm.pose.bones['RightHand'].head).copy()
    L=(arm.pose.bones['RightArm'].length+fa.length)*0.97
    pole.location=S+Vector((-0.6,0.5,-0.2)); 
    print("REACH",name,"L",round(L,3),"S",[round(c,2) for c in S],"H0",[round(c,2) for c in H0])
    for f,dv in aims:
        aim.location=S+Vector(dv).normalized()*10
        aim.keyframe_insert("location",frame=f)
    for f,off in keys:
        p=H0 if off is None else S+Vector(off)
        d=p-S
        if d.length>L: p=S+d.normalized()*L
        tgt.location=p; tgt.keyframe_insert('location',frame=f)
    # spine lean (world-space rotation about X axis = forward bend) added on Spine1
    sp=arm.pose.bones['Spine1']
    for f,deg in spine_keys:
        sc.frame_set(f)
        sp.rotation_mode='QUATERNION'
        # rotation about world X expressed in bone local space
        R=Matrix.Rotation(math.radians(deg),4,'X')
        bm=(arm.matrix_world@sp.matrix)
        newm=arm.matrix_world.inverted()@ (Matrix.Translation(bm.to_translation()) @ R @ Matrix.Translation(-bm.to_translation())) @ bm
        sp.matrix=newm; bpy.context.view_layer.update()
        sp.keyframe_insert('rotation_quaternion',frame=f)
    bpy.context.view_layer.objects.active=arm; arm.select_set(True)
    bpy.ops.object.mode_set(mode='POSE'); bpy.ops.pose.select_all(action='SELECT')
    bpy.ops.nla.bake(frame_start=1, frame_end=length, only_selected=False, visual_keying=True, clear_constraints=False, use_current_action=False, bake_types={'POSE'})
    bpy.ops.object.mode_set(mode='OBJECT')
    act=arm.animation_data.action; act.name=name; act.use_fake_user=True
    bpy.data.actions.remove(base)
    tgt.animation_data_clear(); aim.animation_data_clear()
    sc.frame_set(keys[2][0]); print("IMPACT hand",[round(c,2) for c in (arm.matrix_world@arm.pose.bones["RightHand"].head)])
    print("BAKED",name,act.frame_range[:])
# offsets relative to right shoulder; gorilla faces -Y, its right side is -X, up is +Z
swing('HammerSmash', [(1,None),(8,(-0.05,0.35,0.55)),(13,(0.12,-0.85,-0.25)),(17,(0.15,-0.6,-0.6)),(27,None)], 27, [(1,0),(8,8),(13,-28),(17,-30),(27,0)], [(1,(0,0.9,0.4)),(8,(0,0.5,1)),(13,(0,-1,-0.4)),(17,(0,-0.3,-1)),(27,(0,0.9,0.4))])
swing('HammerSide', [(1,None),(7,(-0.55,0.25,0.15)),(12,(0.3,-0.75,-0.05)),(16,(0.6,-0.3,-0.15)),(25,None)], 25, [(1,0),(7,0),(12,-12),(16,-10),(25,0)], [(1,(0,0.9,0.4)),(7,(-1,0.6,0.3)),(12,(0.4,-1,0)),(16,(1,-0.2,0)),(25,(0,0.9,0.4))])
fa.constraints.remove(ik); hb.constraints.remove(dt); bpy.data.objects.remove(tgt); bpy.data.objects.remove(pole); bpy.data.objects.remove(aim)

# ---- hammer: grip near the handle end, handle across the fist (hand X axis) ----
bpy.ops.import_scene.gltf(filepath=ham)
h=bpy.data.objects['Hammer_Double']; bpy.context.view_layer.update()
mw=h.matrix_world.copy(); h.parent=None; h.matrix_world=Matrix.Identity(4); h.data.transform(mw)
for o in list(bpy.data.objects):
    if o.type=='EMPTY': bpy.data.objects.remove(o)
zs=[v.co.z for v in h.data.vertices]; ln=max(zs)-min(zs)
h.data.transform(Matrix.Scale(1.1/ln,4)@Matrix.Translation((0,0,-(min(zs)+0.12*ln)))); h.name='WarHammer'
setact(bpy.data.actions['Idle']); arm.data.pose_position='REST'; bpy.context.view_layer.update()
pb=arm.pose.bones['RightHand']; M=arm.matrix_world@pb.matrix; loc,rot,_=M.decompose()
HM=Matrix.Translation(loc+rot@Vector((0,pb.length*0.5,0)))@rot.to_matrix().to_4x4()@Euler((0,math.radians(90),0)).to_matrix().to_4x4()
h.data.transform(HM); h.parent=arm; h.matrix_parent_inverse=arm.matrix_world.inverted()
vg=h.vertex_groups.new(name='RightHand'); vg.add(list(range(len(h.data.vertices))),1.0,'REPLACE')
md=h.modifiers.new('Armature','ARMATURE'); md.object=arm
arm.data.pose_position='POSE'
for a in [a for a in bpy.data.actions if a.name.startswith(("IKTarget","Aim"))]: bpy.data.actions.remove(a)
print("ACTIONS",sorted(a.name for a in bpy.data.actions))
for o in bpy.data.objects: o.select_set(o.type in ('ARMATURE','MESH'))
bpy.ops.export_scene.fbx(filepath=dst, use_selection=True, object_types={'ARMATURE','MESH'},
  apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', add_leaf_bones=False,
  bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
  bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.5, path_mode='STRIP', mesh_smooth_type='FACE')
