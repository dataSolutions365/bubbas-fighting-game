# The hooded warrior came from Hyper3D without a skeleton. This builds one with the
# Mixamo bone names the game and step 3 use, skins the body to it, and binds the
# sword fully to the right hand.
#   blender -b --python 1_warrior_rig.py -- base_basic_pbr.fbx out.fbx <texture folder> <zip folder>
import bpy, sys, bmesh
import numpy as np
from mathutils import Vector
src, dst, texdir, zipdir = sys.argv[sys.argv.index('--')+1:]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src)
mesh = [o for o in bpy.data.objects if o.type == 'MESH'][0]; mesh.name = 'model'
bpy.context.view_layer.objects.active = mesh
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

# 1. lighter mesh (500k -> ~50k faces)
bm = bmesh.new(); bm.from_mesh(mesh.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5); bm.to_mesh(mesh.data); bm.free()
dec = mesh.modifiers.new('dec', 'DECIMATE'); dec.ratio = 50000.0 / len(mesh.data.polygons)
bpy.ops.object.modifier_apply(modifier='dec')
print("FACES", len(mesh.data.polygons))

# 2. skeleton. Measured from the model: he faces -Y, his right side is -X, feet on z=0.
J = {
 'Hips':(0,.19,.95),'Spine':(0,.19,1.04),'Spine1':(0,.19,1.13),'Spine2':(0,.19,1.23),'Neck':(0,.17,1.42),'Head':(0,.14,1.50),'HeadTop_End':(0,.12,1.74),
 'LeftShoulder':(.05,.18,1.36),'LeftArm':(.19,.19,1.36),'LeftForeArm':(.255,.20,1.10),'LeftHand':(.31,.155,.92),'LeftHandEnd':(.33,.13,.80),
 'RightShoulder':(-.05,.18,1.36),'RightArm':(-.20,.19,1.36),'RightForeArm':(-.28,.20,1.10),'RightHand':(-.33,.155,.92),'RightHandEnd':(-.37,.13,.80),
 'LeftUpLeg':(.11,.19,.92),'LeftLeg':(.20,.18,.50),'LeftFoot':(.21,.21,.11),'LeftToeBase':(.245,.05,.04),'LeftToe_End':(.26,-.03,.03),
 'RightUpLeg':(-.11,.19,.92),'RightLeg':(-.20,.18,.50),'RightFoot':(-.22,.21,.11),'RightToeBase':(-.255,.05,.04),'RightToe_End':(-.27,-.03,.03),
}
CHAIN = {  # bone: (parent, tail joint)
 'Hips':(None,'Spine'),'Spine':('Hips','Spine1'),'Spine1':('Spine','Spine2'),'Spine2':('Spine1','Neck'),'Neck':('Spine2','Head'),'Head':('Neck','HeadTop_End'),
}
for s in ('Left', 'Right'):
    CHAIN.update({s+'Shoulder':('Spine2',s+'Arm'), s+'Arm':(s+'Shoulder',s+'ForeArm'), s+'ForeArm':(s+'Arm',s+'Hand'), s+'Hand':(s+'ForeArm',s+'HandEnd'),
                  s+'UpLeg':('Hips',s+'Leg'), s+'Leg':(s+'UpLeg',s+'Foot'), s+'Foot':(s+'Leg',s+'ToeBase'), s+'ToeBase':(s+'Foot',s+'Toe_End')})
ad = bpy.data.armatures.new('Armature'); arm = bpy.data.objects.new('Armature', ad)
bpy.context.scene.collection.objects.link(arm)
bpy.context.view_layer.objects.active = arm; bpy.ops.object.mode_set(mode='EDIT')
for name, (par, tail) in CHAIN.items():
    eb = ad.edit_bones.new(name); eb.head = J[name]; eb.tail = J[tail]
    eb.align_roll(Vector((0, -1, 0)) if 'Foot' not in name and 'Toe' not in name else Vector((0, 0, 1)))
for name, (par, tail) in CHAIN.items():
    if par: ad.edit_bones[name].parent = ad.edit_bones[par]; ad.edit_bones[name].use_connect = False
# a marker at the sword's point (no skin): the game hangs the sword trail on it and measures reach from it
tip = ad.edit_bones.new('SwordTip'); tip.head = (-0.953, -0.287, 0.233); tip.tail = (-1.014, -0.331, 0.168)
tip.parent = ad.edit_bones['RightHand']; tip.use_deform = False
bpy.ops.object.mode_set(mode='OBJECT')

# 3. skin: Blender's heat weights, then clean-up
for o in bpy.data.objects: o.select_set(o in (mesh, arm))
bpy.context.view_layer.objects.active = arm
bpy.ops.object.parent_set(type='ARMATURE_AUTO')
names = list(CHAIN)
co = np.array([v.co[:] for v in mesh.data.vertices]); nv = len(co)
W = np.zeros((nv, len(names)))
for v in mesh.data.vertices:
    for g in v.groups:
        n = mesh.vertex_groups[g.group].name
        if n in names: W[v.index, names.index(n)] = g.weight
def segdist(p, a, b):
    a = np.array(a); b = np.array(b); d = b - a; t = np.clip(((p - a) @ d) / (d @ d), 0, 1)
    return np.linalg.norm(p - (a + np.outer(t, d)), axis=1)
D = np.stack([segdist(co, J[n], J[CHAIN[n][1]]) for n in names], 1)
# arms only move what is close to the arm (so the coat doesn't lift with a punch)
for n in names:
    if any(k in n for k in ('Arm', 'Hand')):
        i = names.index(n); W[D[:, i] > 0.11, i] = 0
# anything left without weights (loose drips, cut-off islands) follows its nearest bones
empty = W.sum(1) < 1e-4
print("EMPTY before fill", int(empty.sum()))
near = np.argsort(D[empty], 1)[:, :2]; dd = np.take_along_axis(D[empty], near, 1) + 1e-3; ww = 1 / dd; ww /= ww.sum(1, keepdims=True)
rows = np.nonzero(empty)[0]
for k in range(2): W[rows, near[:, k]] = ww[:, k]
# the sword: a straight blade from the tip through the fist to the pommel
tip = np.array((-0.953, -0.287, 0.233)); c0 = np.array((-0.749, -0.123, 0.429)); d = np.array((0.612, 0.443, 0.655)); d /= np.linalg.norm(d)
t = (co - c0) @ d; perp = np.linalg.norm((co - c0) - np.outer(t, d), axis=1)
# (the coat is at least 0.13 m from this line; the cross-guard reaches 0.11)
sword = ((t > -0.36) & (t < 0.38) & (perp < 0.065)) | ((t >= 0.38) & (t < 0.55) & (perp < 0.12)) | ((t >= 0.55) & (t < 0.74) & (perp < 0.06)) | (segdist(co, (-0.33, 0.145, 0.88), (-0.222, 0.205, 1.012)) < 0.03)  # grip and pommel above the fist
# small loose pieces of the cross-guard
par = np.arange(nv)
def find(x):
    while par[x] != x: par[x] = par[par[x]]; x = par[x]
    return x
for e in mesh.data.edges:
    a, b = find(e.vertices[0]), find(e.vertices[1])
    if a != b: par[a] = b
root = np.array([find(i) for i in range(nv)])
for r in np.unique(root[(perp < 0.1) & (t > -0.4) & (t < 0.8)]):
    m = root == r
    if m.sum() < 500: sword |= m
W[sword] = 0; W[sword, names.index('RightHand')] = 1
print("SWORD verts", int(sword.sum()))
W /= W.sum(1, keepdims=True)
for g in list(mesh.vertex_groups): mesh.vertex_groups.remove(g)
for i, n in enumerate(names):
    g = mesh.vertex_groups.new(name=n); col = W[:, i]
    for val in np.unique(np.round(col[col > 0.01], 3)):
        g.add(np.nonzero(np.round(col, 3) == val)[0].tolist(), float(val), 'REPLACE')
# remember which vertices are the sword (for a sword glow later)
sg = mesh.vertex_groups.new(name='Sword'); sg.add(np.nonzero(sword)[0].tolist(), 1.0, 'REPLACE')

# 4. textures
import os, shutil
for a, b in (('texture_diffuse.png', 'Warrior_Color.png'), ('texture_normal.png', 'Warrior_Normal.png')):
    shutil.copy(os.path.join(zipdir, a), os.path.join(texdir, b))

# a dummy Idle so later steps have a rest action
idle = bpy.data.actions.new('Idle'); idle.use_fake_user = True
arm.animation_data_create(); arm.animation_data.action = idle
for pb in arm.pose.bones: pb.rotation_mode = 'QUATERNION'; pb.keyframe_insert('rotation_quaternion', frame=1)
for o in bpy.data.objects: o.select_set(o in (arm, mesh))
bpy.ops.export_scene.fbx(filepath=dst, use_selection=True, object_types={'ARMATURE', 'MESH'}, apply_scale_options='FBX_SCALE_ALL',
  axis_forward='-Z', axis_up='Y', add_leaf_bones=False, bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
  path_mode='STRIP', mesh_smooth_type='FACE')
bpy.ops.wm.save_as_mainfile(filepath=dst.replace('.fbx', '.blend'))
