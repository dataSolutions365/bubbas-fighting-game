# Adds the grapple moves to a finished fighter (run after step 4).
#   blender -b --python 5_grapple_moves.py -- in.fbx out.fbx <art/moves/Grapple folder>
# Every clip stays on one spot and starts and ends facing the way the game expects. The walking
# path and turn taken out of the paired throw are printed as tables for GorillaFighterGrapple.cs.
import bpy, sys, math
from mathutils import Matrix, Vector
src, dst, folder = sys.argv[sys.argv.index('--')+1:]
P='mixamorig:'
# clip: (file, first frame, last frame, degrees to turn the whole move so it goes "forward")
CLIPS={'Grab':('Grab And Slam',34,50,0),'Fling':('Grab And Slam',48,86,0),'Thrown':('Getting Thrown',30,84,-33),
       'ThrowA':('Shoulder Throw, Aggressor',58,120,90),'ThrowV':('Shoulder Throw, Victim',58,120,90),
       'GroundPunch':('Double Leg Takedown Punching - Attacker',22,136,0),'GroundRise':('Double Leg Takedown - Attacker',64,104,0),
       'ChokeLift':('Superhuman Choke Lift',36,140,0)}
START={'ThrowV':180.0}      # facing at the start (degrees), if not forward
LIES={'ThrowV','Thrown'}    # ends lying on its back, feet toward where the game thinks it faces
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src)
G=[o for o in bpy.data.objects if o.type=='ARMATURE'][0]; sc=bpy.context.scene
for a in bpy.data.actions: a.name=a.name.split('|')[-1]; a.use_fake_user=True
def setact(o,a):
    o.animation_data.action=a
    try: o.animation_data.action_slot=a.slots[0]
    except Exception: pass
setact(G,bpy.data.actions['BoxIdle']); sc.frame_set(1); bpy.context.view_layer.update()
HOME=(G.matrix_world@G.pose.bones['Hips'].matrix).to_translation()
gw=G.matrix_world.copy(); gwi=gw.inverted(); bones=list(G.data.bones)
def rest(o,b): return o.matrix_world@b.matrix_local
def toes(o,p):
    v=Vector()
    for s in ('Left','Right'): v+=rest(o,o.data.bones[p+s+'ToeBase']).to_translation()-rest(o,o.data.bones[p+s+'Foot']).to_translation()
    return math.atan2(v.y,v.x)
ghip=rest(G,G.data.bones['Hips']).to_translation()
rot=lambda deg: Matrix.Rotation(math.radians(deg),4,'Z')
face=lambda v: math.degrees(math.atan2(v.x,-v.y))   # 0 = forward (-Y)
paths={}
for name,(file,a,b,turn) in CLIPS.items():
    old=set(bpy.data.objects); olda=set(bpy.data.actions)
    bpy.ops.import_scene.fbx(filepath=f'{folder}/X Bot@{file}.fbx')
    new=[o for o in bpy.data.objects if o not in old]; M=[o for o in new if o.type=='ARMATURE'][0]
    f0=int(M.animation_data.action.frame_range[0])
    Rz=Matrix.Rotation(toes(G,'')-toes(M,P),4,'Z')
    mhip=(Rz@rest(M,M.data.bones[P+'Hips'])).to_translation(); hs=ghip.z/mhip.z
    align={}
    for x in bones:
        m=M.data.bones.get(P+x.name)
        if m is None: continue
        gr=rest(G,x).to_quaternion(); mr=(Rz@rest(M,m)).to_quaternion()
        align[x.name]=mr.inverted()@((gr@Vector((0,1,0))).rotation_difference(mr@Vector((0,1,0))))@gr
    W=rot(turn)@Rz@M.matrix_world
    at=lambda f,n: (sc.frame_set(f0+f),(W@M.pose.bones[P+n].matrix).copy())[1]
    n=b-a
    y0=START.get(name,0.0); y1=y0
    if name in LIES: y1=face(at(b,'Hips').to_translation()-at(b,'Head').to_translation())
    if name=='ThrowA': y1=170.0   # ends facing the fighter it threw
    while y1-y0>180: y1-=360
    while y1-y0<-180: y1+=360
    act=bpy.data.actions.new(name); act.use_fake_user=True; G.animation_data.action=act
    prev={}; path=[]
    for f in range(a,b+1):
        sc.frame_set(f0+f); t=(f-a)/n; t=t*t*(3-2*t); E=(rot(-(y0+(y1-y0)*t))@W).to_quaternion()
        h=(W@M.pose.bones[P+'Hips'].matrix).to_translation(); path.append(h)
        pose={}
        for x in bones:
            pb=G.pose.bones[x.name]; pb.rotation_mode='QUATERNION'
            ch=pose[x.parent.name]@x.parent.matrix_local.inverted()@x.matrix_local if x.parent else x.matrix_local.copy()
            if x.name in align: q=gwi.to_quaternion()@E@M.pose.bones[P+x.name].matrix.to_quaternion()@align[x.name]
            else: q=ch.to_quaternion()
            p=ch.to_translation() if x.parent else gwi@Vector((HOME.x,HOME.y,ghip.z+(h.z-mhip.z)*hs))
            pose[x.name]=Matrix.Translation(p)@q.to_matrix().to_4x4()
            loc,r,_=(ch.inverted()@pose[x.name]).decompose()
            if x.name in prev: r.make_compatible(prev[x.name])
            prev[x.name]=r.copy(); pb.rotation_quaternion=r; pb.keyframe_insert('rotation_quaternion',frame=f-a+1)
            if not x.parent: pb.location=loc; pb.keyframe_insert('location',frame=f-a+1)
    paths[name]=path
    print('GRAP',name,'frames',n+1,'turn %.0f to %.0f'%(-y0,-y1))
    for o in new: bpy.data.objects.remove(o,do_unlink=True)
    for x in [x for x in bpy.data.actions if x not in olda and x!=act]: bpy.data.actions.remove(x)
O=paths['ThrowA'][0]
for k in ('ThrowA','ThrowV','GroundPunch'):
    o=O if k!='GroundPunch' else paths[k][0]
    print('TABLE',k,', '.join('%.2ff, %.2ff, %.2ff'%(-(h.x-o.x),h.z,-(h.y-o.y)) for h in paths[k][::3]))
setact(G,bpy.data.actions['FightIdle'])
for o in bpy.data.objects: o.select_set(o.type in ('ARMATURE','MESH'))
bpy.ops.export_scene.fbx(filepath=dst,use_selection=True,object_types={'ARMATURE','MESH'},apply_scale_options='FBX_SCALE_ALL',axis_forward='-Z',axis_up='Y',
  add_leaf_bones=False,bake_anim=True,bake_anim_use_all_actions=True,bake_anim_use_nla_strips=False,bake_anim_force_startend_keying=True,
  bake_anim_simplify_factor=0.3,path_mode='STRIP',mesh_smooth_type='FACE')
print('HAS',len(bpy.data.actions))
