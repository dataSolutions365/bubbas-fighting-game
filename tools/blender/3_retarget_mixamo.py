import bpy, sys, math, os, json
from mathutils import Matrix, Vector, Quaternion
args=sys.argv[sys.argv.index('--')+1:]
gor, dst, jobs_json = args[0], args[1], args[2]
jobs=json.load(open(jobs_json))   # list of [name, fbx path]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=gor)
G=[o for o in bpy.data.objects if o.type=='ARMATURE'][0]; G.name='Gorilla'
for a in bpy.data.actions: a.name=a.name.split('|')[-1]; a.use_fake_user=True
gw=G.matrix_world.copy(); gwi=gw.inverted()
gbones=[b for b in G.data.bones]   # parents come before children in this list
def rest_world(arm,b): return arm.matrix_world @ b.matrix_local
def toe_fwd(arm, prefix, posed=False):
    v=Vector()
    for s in ('Left','Right'):
        if posed:
            f=arm.matrix_world@arm.pose.bones[prefix+s+'Foot'].head; t=arm.matrix_world@arm.pose.bones[prefix+s+'ToeBase'].head
        else:
            f=rest_world(arm,arm.data.bones[prefix+s+'Foot']).to_translation(); t=rest_world(arm,arm.data.bones[prefix+s+'ToeBase']).to_translation()
        v+=t-f
    v.z=0; return v.normalized()
g_fwd=toe_fwd(G,'')
g_hip_h=rest_world(G,G.data.bones['Hips']).to_translation().z
summary={}
for job in jobs:
    name, path = job[0], job[1]
    P = job[2] if len(job)>2 else "mixamorig:"
    before=set(bpy.data.objects); acts_before=set(bpy.data.actions)
    bpy.ops.import_scene.fbx(filepath=path)
    new=[o for o in bpy.data.objects if o not in before]
    M=[o for o in new if o.type=='ARMATURE'][0]
    mact=M.animation_data.action
    if len(job)>3:
        mact=[a for a in bpy.data.actions if a not in acts_before and a.name.split("|")[-1].split(".")[0]==job[3]][0]
        M.animation_data.action=mact
        try: M.animation_data.action_slot=mact.slots[0]
        except Exception: pass
    # face the same way as the gorilla
    m_fwd=toe_fwd(M,P)
    ang=math.atan2(g_fwd.y,g_fwd.x)-math.atan2(m_fwd.y,m_fwd.x)
    Rz=Matrix.Rotation(ang,4,'Z')
    m_hip_h=rest_world(M,M.data.bones[P+'Hips']).to_translation().z
    hs=g_hip_h/max(1e-4,m_hip_h)
    # per-bone alignment from gorilla rest direction to mixamo rest direction (after facing fix)
    align={}
    for b in gbones:
        mb=M.data.bones.get(P+b.name)
        if mb is None: continue
        gr=rest_world(G,b).to_quaternion(); mr=(Rz@rest_world(M,mb)).to_quaternion()
        gdir=gr@Vector((0,1,0)); mdir=mr@Vector((0,1,0))
        align[b.name]=(mr, gdir.rotation_difference(mdir), gr)
    act=bpy.data.actions.new(name); act.use_fake_user=True
    G.animation_data_create(); G.animation_data.action=act
    for pb in G.pose.bones: pb.rotation_mode='QUATERNION'
    f0,f1=map(int,mact.frame_range)
    m_hip_rest=(Rz@rest_world(M,M.data.bones[P+'Hips'])).to_translation()
    g_hip_rest=rest_world(G,G.data.bones['Hips']).to_translation()
    sc=bpy.context.scene
    mh_list=[]
    for f in range(f0,f1+1):
        sc.frame_set(f); mh_list.append((Rz@M.matrix_world@M.pose.bones[P+"Hips"].matrix).to_translation())
    drift=mh_list[-1]-mh_list[0]; drift.z=0
    travel=drift.dot(g_fwd)*hs
    for f in range(f0,f1+1):
        sc.frame_set(f)
        tt=(f-f0)/max(1,f1-f0)
        pose_arm={}
        for b in gbones:
            pb=G.pose.bones[b.name]
            R_b=b.matrix_local
            if b.parent: chain=pose_arm[b.parent.name] @ b.parent.matrix_local.inverted() @ R_b
            else: chain=R_b.copy()
            if b.name in align:
                mr_rest, A, gr = align[b.name]
                mp=(Rz@M.matrix_world@M.pose.bones[P+b.name].matrix).to_quaternion()
                want_world = mp @ mr_rest.inverted() @ A @ gr
                want_arm = (gwi.to_quaternion() @ want_world).to_matrix().to_4x4()
            else:
                want_arm = chain.to_3x3().normalized().to_4x4()
            pos=chain.to_translation()
            if b.parent is None:
                mh=(Rz@M.matrix_world@M.pose.bones[P+'Hips'].matrix).to_translation()
                pos=gwi@(g_hip_rest+(mh-drift*tt-m_hip_rest)*hs)
            desired=Matrix.Translation(pos)@want_arm
            basis=chain.inverted()@desired
            pose_arm[b.name]=desired
            loc,rot,_=basis.decompose()
            pb.rotation_quaternion=rot; pb.keyframe_insert('rotation_quaternion',frame=f-f0+1)
            if b.parent is None:
                pb.location=loc; pb.keyframe_insert('location',frame=f-f0+1)
    n=f1-f0
    summary[name]={'frames':n+1,'travel':round(travel,3)}
    print("RETARGET",name,n+1,"travel",round(travel,3),"facing_fix_deg",round(math.degrees(ang),1))
    for o in new: bpy.data.objects.remove(o, do_unlink=True)
    for a in [a for a in bpy.data.actions if a not in acts_before and a is not act and a!=act]: bpy.data.actions.remove(a)
for a in list(bpy.data.actions):
    if a.users==0 and not a.use_fake_user: bpy.data.actions.remove(a)
G.animation_data.action=bpy.data.actions.get('FightIdle') or bpy.data.actions.get('Idle')
json.dump(summary,open(dst+'.json','w'),indent=1)
for o in bpy.data.objects: o.select_set(o.type in ('ARMATURE','MESH'))
bpy.ops.export_scene.fbx(filepath=dst, use_selection=True, object_types={'ARMATURE','MESH'},
  apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', add_leaf_bones=False,
  bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
  bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.5, path_mode='STRIP', mesh_smooth_type='FACE')
print("ACTIONS",sorted(a.name for a in bpy.data.actions))
