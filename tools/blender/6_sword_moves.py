# Hooded warrior only (run after step 5): cuts the Mixamo sword, kick and flip moves into the warrior's ninja moves.
# The sword is part of his right hand, so any big right-arm swing is a sword cut.
#   blender -b --python 6_sword_moves.py -- in.fbx out.fbx
# Step 4 must keep its source clips: pass it this third argument:
#   MutantSwipe,MutantPunch,FrontFlipKick,ButterflyTwirl,BackFlipUppercut,SS_Slash,SS_Attack,SS_PowerUp,MammothSlash,StableOutward,GS_SlideAttack,FrontTwistFlip,RunningFlip,Backflip,MacacoSide,TwoHandDeath,HurricaneKick,GS_Turn180
# Then run 6_flip_moves.py on the result, so he flips when he jumps (over them, backflip away, twist flip).
import bpy, sys
from mathutils import Matrix
src, dst = sys.argv[sys.argv.index('--')+1:]
# new clip: (source clip, first frame, last frame, backwards). Frames count from 0.
# Most come from the Mixamo sword and flip moves in art/moves/Sword and art/moves/Flipping.
CUTS = {'SwordChop': ('SS_Slash', 22, 62, False),            # Sword And Shield Slash: overhead chop
        'SwordOutward': ('StableOutward', 16, 48, False),    # Stable Sword Outward Slash
        'SwordHeavy': ('MammothSlash', 6, 34, False),        # MammothSword And Shield Slash: big cut
        'SlideSlash': ('GS_SlideAttack', 0, 64, False),      # Great Sword Slide Attack: the charge
        'FlipSlash': ('FrontTwistFlip', 0, 66, False),       # the flipping sword attack
        'RunFlipSlash': ('RunningFlip', 0, 33, False),       # quick flip (end of the Blade Storm)
        'BackflipCut': ('Backflip', 10, 80, False),          # Sky Cutter: a backflip that cuts upward
        'Whirlwind': ('ButterflyTwirl', 0, 92, False),       # spinning blade
        'Hurricane': ('HurricaneKick', 0, 999, False),       # Hurricane Kick special: spinning kicks in the air
        'SwordPowerUp': ('SS_PowerUp', 0, 71, False),        # taunt
        'Cartwheel': ('MacacoSide', 0, 99, False),           # taunt
        'Dying': ('TwoHandDeath', 0, 72, False),
        'Roll': ('KnockDown', 0, 53, True)}                  # get up = the fall played backwards
# ninja stance, blade held low: first frame of Great Sword 180 Turn, held still
STILL = {'SwordGuard': ('GS_Turn180', 0, 40)}
SOURCES = {v[0] for v in CUTS.values()} | {v[0] for v in STILL.values()} | {'SS_Attack', 'SS_Casting', 'GS_Slash', 'GS_JumpAttack', 'GS_Kick', 'GS_Turn180',
           'TwoHandCombo', 'SpellCast', 'MutantSwipe', 'MutantPunch', 'FrontFlipKick', 'BackFlipUppercut', 'HurricaneKick', 'SpinFlipKick', 'JabElbow', 'Running'}
DROP = SOURCES - {'KnockDown'}
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src)
G = [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]
sc = bpy.context.scene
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
def write(name, frames):
    if name in bpy.data.actions: bpy.data.actions.remove(bpy.data.actions[name])
    act = bpy.data.actions.new(name); act.use_fake_user = True; G.animation_data.action = act
    prev = {}
    for i, M in enumerate(frames):
        for b in bones:
            pb = G.pose.bones[b.name]; pb.rotation_mode = 'QUATERNION'
            ch = M[b.parent.name] @ rest[b.parent.name].inverted() @ rest[b.name] if b.parent else gw @ rest[b.name]
            loc, rot, _ = (ch.inverted() @ M[b.name]).decompose()
            if b.name in prev: rot.make_compatible(prev[b.name])
            prev[b.name] = rot.copy(); pb.rotation_quaternion = rot; pb.keyframe_insert('rotation_quaternion', frame=i + 1)
            if not b.parent: pb.location = loc; pb.keyframe_insert('location', frame=i + 1)
for name, (source, a, b, back) in CUTS.items():
    n = int(bpy.data.actions[source].frame_range[1] - bpy.data.actions[source].frame_range[0])
    fr = [capture(source, f) for f in range(a, min(b, n) + 1)]
    if back: fr.reverse()
    p0 = fr[0]['Hips'].to_translation(); p1 = fr[-1]['Hips'].to_translation(); out = []
    for i, M in enumerate(fr):
        # start and end over the same spot; the game moves the fighter
        d = HOME - p0 - (p1 - p0) * (i / max(1, len(fr) - 1)); d.z = 0; T = Matrix.Translation(d); out.append({k: T @ v for k, v in M.items()})
    write(name, out); print("CUT", name, len(out))
for name, (source, f, n) in STILL.items():
    M = capture(source, f); d = HOME - M['Hips'].to_translation(); d.z = 0; T = Matrix.Translation(d)
    write(name, [{k: T @ v for k, v in M.items()}] * n); print("STILL", name)
for a in list(bpy.data.actions):
    if a.name in DROP: bpy.data.actions.remove(a)
setact(bpy.data.actions['FightIdle'])
print("HAS", len(bpy.data.actions), sorted(a.name for a in bpy.data.actions))
for o in bpy.data.objects: o.select_set(o.type in ('ARMATURE', 'MESH'))
bpy.ops.export_scene.fbx(filepath=dst, use_selection=True, object_types={'ARMATURE', 'MESH'}, apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
  add_leaf_bones=False, bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True,
  bake_anim_simplify_factor=0.3, path_mode='STRIP', mesh_smooth_type='FACE')
