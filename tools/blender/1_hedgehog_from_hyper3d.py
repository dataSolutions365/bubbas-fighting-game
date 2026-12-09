import bpy,sys,mathutils
src,dst,texdir=sys.argv[sys.argv.index('--')+1:]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
for o in list(bpy.data.objects):
    if o.name.startswith('Icosphere'): bpy.data.objects.remove(o)
arm=[o for o in bpy.data.objects if o.type=='ARMATURE'][0]; mesh=bpy.data.objects['model']
arm.name='Armature'
# Hyper3D rigged it like a four-legged animal; rename to the human bone names the game and retargeting use.
ren={'LeftFrontFoot':'LeftHand','RightFrontFoot':'RightHand','LeftFrontToeBase':'LeftHandEnd','RightFrontToeBase':'RightHandEnd',
     'LeftHindFoot':'LeftFoot','RightHindFoot':'RightFoot','LeftHindToeBase':'LeftToeBase','RightHindToeBase':'RightToeBase'}
for b in arm.data.bones:
    if b.name in ren: b.name=ren[b.name]
for a in list(bpy.data.actions): bpy.data.actions.remove(a)
arm.animation_data_clear()
# save textures
for img in bpy.data.images:
    if img.name.startswith('texture_diffuse'): img.filepath_raw=texdir+'/Hedgehog_Color.png'; img.file_format='PNG'; img.save()
    if img.name.startswith('texture_normal'): img.filepath_raw=texdir+'/Hedgehog_Normal.png'; img.file_format='PNG'; img.save()
bpy.context.view_layer.objects.active=mesh
import bmesh
bm=bmesh.new(); bm.from_mesh(mesh.data); bmesh.ops.remove_doubles(bm,verts=bm.verts,dist=1e-5); bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context="VERTS"); bm.to_mesh(mesh.data); bm.free()
dec=mesh.modifiers.new("dec","DECIMATE"); dec.ratio=min(1.0,50000.0/max(1,len(mesh.data.polygons)))
while mesh.modifiers[0]!=dec: bpy.ops.object.modifier_move_up(modifier='dec')
bpy.ops.object.modifier_apply(modifier='dec')
print("VERTS",len(mesh.data.vertices),"DIMS",[round(v,2) for v in mesh.dimensions],"ARMROT",arm.rotation_euler[:],arm.scale[:])
# a dummy Idle so later steps have a rest action
idle=bpy.data.actions.new('Idle'); idle.use_fake_user=True
arm.animation_data_create(); arm.animation_data.action=idle
for pb in arm.pose.bones: pb.keyframe_insert('rotation_quaternion' if pb.rotation_mode=='QUATERNION' else 'rotation_euler',frame=1)
for o in bpy.data.objects: o.select_set(o in (arm,mesh))
bpy.ops.export_scene.fbx(filepath=dst, use_selection=True, object_types={'ARMATURE','MESH'}, apply_scale_options='FBX_SCALE_ALL',
  axis_forward='-Z', axis_up='Y', add_leaf_bones=False, bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
  path_mode='STRIP', mesh_smooth_type='FACE')
