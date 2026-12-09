# Last step for every fighter: cleans the mesh, cuts the long Mixamo combos into
# single strikes that chain together, and makes the fists-up idle.
#   blender -b --python 4_fight_moves.py -- in.fbx out.fbx
import bpy, sys, math, bmesh
import numpy as np
from mathutils import Matrix, Vector
args = sys.argv[sys.argv.index('--')+1:]; src, dst = args[0], args[1]
# new clip: (source clip, first frame, last frame). Frames count from 0.
CUTS={'Jab':('PowerJabCross',5,18),'Cross':('PowerJabCross',14,36),'BodyJab':('BodyJabCross',6,19),'BodyCross':('BodyJabCross',15,36),
      'Hook':('PowerHook',27,54),'PowerPunch':('PowerHook',14,58),'Uppercut':('SurpriseUppercut',22,62),
      'Knee':('KneeKickLead',12,54),'FrontKick':('StandingMeleeKick',6,42),'HighKick':('MmaHighRoundhouseKick',8,54),'Sweep':('LegSweep',18,74),
      'SpinKick':('ChapaGiratoria',40,90),'FlyingKnee':('FlyingKneePunchCombo',4,80),'KnockDown':('HitBody',24,77)}
KEEP=set(CUTS)|{'BoxIdle','FightIdle','Idle','GorillaWalk','GorillaRun','RunArc','GuardBlock','KickSide','KickFront','KickBack','FlipKick','DropKick','JumpAttack',
      'HitHead','HitStomach','HitRib','HitBody','Roll','Dying','Dizzy','RoarMutant','Flex','Taunt','Capoeira','Victory','Speedbag','HammerSmash','HammerSide'}
if len(args) > 2: KEEP |= set(args[2].split(','))
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src)
G=[o for o in bpy.data.objects if o.type=='ARMATURE'][0]
mesh=[o for o in bpy.data.objects if o.type=='MESH' and 'Hammer' not in o.name][0]
sc=bpy.context.scene
for a in bpy.data.actions: a.name=a.name.split('|')[-1]; a.use_fake_user=True
def setact(a):
    G.animation_data.action=a
    try: G.animation_data.action_slot=a.slots[0]
    except Exception: pass

# --- 1. cut faces that stretch into spikes (the gorilla's fingertips came fused to its toes) ---
def pos():
    d=bpy.context.evaluated_depsgraph_get(); e=mesh.evaluated_get(d); t=e.to_mesh(); a=np.empty(len(t.vertices)*3,np.float32)
    t.vertices.foreach_get('co',a); e.to_mesh_clear(); return a.reshape(-1,3)
E=np.array([e.vertices[:] for e in mesh.data.edges]); ln=lambda p: np.linalg.norm(p[E[:,0]]-p[E[:,1]],axis=1)
G.data.pose_position='REST'; bpy.context.view_layer.update(); rp=pos(); r=ln(rp); H=np.ptp(rp,axis=0).max()
G.data.pose_position='POSE'; worst=np.zeros(len(E))
for a in bpy.data.actions:
    setact(a); f0,f1=a.frame_range
    for t in (0.15,0.4,0.6,0.85): sc.frame_set(int(f0+t*(f1-f0))); worst=np.maximum(worst,ln(pos()))
bad=np.nonzero((worst>0.06*H)&(worst>4*r))[0].tolist()
bm=bmesh.new(); bm.from_mesh(mesh.data); bm.edges.ensure_lookup_table()
faces={f for i in bad for f in bm.edges[i].link_faces}; bmesh.ops.delete(bm,geom=list(faces),context='FACES')
bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context='VERTS'); bm.to_mesh(mesh.data); bm.free()
print("CLEAN cut faces",len(faces),"faces left",len(mesh.data.polygons))

# --- 2. moves ---
bones=list(G.data.bones); gw=G.matrix_world.copy(); gwi=gw.inverted(); rest={b.name:b.matrix_local.copy() for b in bones}
def capture(name,f):
    a=bpy.data.actions[name]; setact(a); sc.frame_set(int(a.frame_range[0])+f); bpy.context.view_layer.update()
    return {pb.name:(gw@pb.matrix).copy() for pb in G.pose.bones}
STANCE=capture('JabCross',0); HOME=STANCE['Hips'].to_translation()
def write(name,frames):
    if name in bpy.data.actions: bpy.data.actions.remove(bpy.data.actions[name])
    act=bpy.data.actions.new(name); act.use_fake_user=True; G.animation_data.action=act
    prev={}
    for i,M in enumerate(frames):
        for b in bones:
            pb=G.pose.bones[b.name]; pb.rotation_mode='QUATERNION'
            ch=M[b.parent.name]@rest[b.parent.name].inverted()@rest[b.name] if b.parent else gw@rest[b.name]
            loc,rot,_=(ch.inverted()@M[b.name]).decompose()
            if b.name in prev: rot.make_compatible(prev[b.name])
            prev[b.name]=rot.copy(); pb.rotation_quaternion=rot; pb.keyframe_insert('rotation_quaternion',frame=i+1)
            if not b.parent: pb.location=loc; pb.keyframe_insert('location',frame=i+1)
for name,(source,a,b) in CUTS.items():
    fr=[capture(source,f) for f in range(a,b+1)]; p0=fr[0]['Hips'].to_translation(); p1=fr[-1]['Hips'].to_translation(); out=[]
    for i,M in enumerate(fr):
        # start and end over the same spot; the game moves the fighter
        d=HOME-p0-(p1-p0)*(i/max(1,len(fr)-1)); d.z=0; T=Matrix.Translation(d); out.append({k:T@v for k,v in M.items()})
    write(name,out); print("CUT",name,len(out))
# fists-up idle: the boxing stance, breathing, with a light bounce on planted feet
kids={b.name:[c.name for c in b.children_recursive] for b in bones}; P=lambda M,b:M[b].to_translation()
def turn(M,b,R):
    p=P(M,b); T=Matrix.Translation(p)@R@Matrix.Translation(-p)
    for n in [b]+kids[b]: M[n]=T@M[n]
def aim(M,b,tip,t): turn(M,b,(P(M,tip)-P(M,b)).rotation_difference(t-P(M,b)).to_matrix().to_4x4())
def leg(M,s):
    A,B,C=P(M,s+'UpLeg'),P(M,s+'Leg'),P(M,s+'Foot'); t=P(STANCE,s+'Foot'); l1=(B-A).length; l2=(C-B).length; d=t-A; L=min(d.length,(l1+l2)*.998); d.normalize()
    n=(B-A)-d*(B-A).dot(d); n.normalize(); x=(l1*l1-l2*l2+L*L)/(2*L); aim(M,s+'UpLeg',s+'Leg',A+d*x+n*math.sqrt(max(0,l1*l1-x*x))); aim(M,s+'Leg',s+'Foot',A+d*L)
    turn(M,s+'Foot',(STANCE[s+'Foot'].to_quaternion()@M[s+'Foot'].to_quaternion().inverted()).to_matrix().to_4x4())
LEG=P(STANCE,'Hips').z; fr=[]
for f in range(41):
    t=2*math.pi*f/40; M={k:v.copy() for k,v in STANCE.items()}; T=Matrix.Translation(Vector((.012*LEG*math.sin(t),0,.018*LEG*(math.cos(2*t)-1))))
    for n in ['Hips']+kids['Hips']: M[n]=T@M[n]
    for s in ('Spine','Spine1'): turn(M,s,Matrix.Rotation(math.radians(1.2*math.sin(t)),4,'Z')@Matrix.Rotation(math.radians(.8*math.sin(2*t)),4,'X'))
    leg(M,'Left'); leg(M,'Right'); fr.append(M)
write('BoxIdle',fr)
for a in list(bpy.data.actions):
    if a.name not in KEEP: bpy.data.actions.remove(a)
setact(bpy.data.actions['FightIdle'])
print("HAS",len(bpy.data.actions),"missing",sorted(KEEP-{a.name for a in bpy.data.actions}))
# where each strike lands (fraction of the clip), for the game's hitAt numbers
F=-Vector((0,1,0)); 
for n,k in {'Jab':'LeftHand','Cross':'RightHand','BodyJab':'LeftHand','BodyCross':'RightHand','Hook':'LeftHand','PowerPunch':'LeftHand','Uppercut':'RightHand','Knee':'LeftLeg','FrontKick':'RightFoot','HighKick':'RightFoot','Sweep':'RightFoot','SpinKick':'LeftFoot','KickSide':'RightFoot','KickFront':'RightFoot','KickBack':'RightFoot'}.items():
    a=bpy.data.actions[n]; setact(a); f0,f1=map(int,a.frame_range); v=[]
    for f in range(f0,f1+1): sc.frame_set(f); p=gw@G.pose.bones[k].head; v.append(((p-HOME).dot(F),p.z))
    i=max(range(len(v)),key=lambda q:v[q][0]); print("LAND %s %s at %.2f reach %.2f height %.2f | hips height %.2f"%(n,k,i/max(1,len(v)-1),v[i][0],v[i][1],HOME.z))
setact(bpy.data.actions['FightIdle'])
for o in bpy.data.objects: o.select_set(o.type in ('ARMATURE','MESH'))
bpy.ops.export_scene.fbx(filepath=dst,use_selection=True,object_types={'ARMATURE','MESH'},apply_scale_options='FBX_SCALE_ALL',axis_forward='-Z',axis_up='Y',
  add_leaf_bones=False,bake_anim=True,bake_anim_use_all_actions=True,bake_anim_use_nla_strips=False,bake_anim_force_startend_keying=True,
  bake_anim_simplify_factor=0.3,path_mode='STRIP',mesh_smooth_type='FACE')
