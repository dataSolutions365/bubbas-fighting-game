# Gives the armored gorilla a jaw that opens (Preston: "when the gorilla roars he never opens his mouth").
# The Hyper3D scan has one closed face with no mouth inside. This:
#   1. adds a Jaw bone under Head (hinge just below and in front of the ear, tip at the chin);
#   2. cuts the lips apart along the mouth line;
#   3. weights the lower lip, chin and lower jaw to Jaw, fading out into the cheeks and throat;
#   4. adds a dark mouth inside, and teeth (gorilla canines), using plain black and plain white spots
#      of the gorilla's own texture, so the game still needs only one material.
# No clip moves the jaw (it stays shut), the game opens it in code (GorillaJaw.cs).
#   blender -b --python 8_gorilla_jaw.py -- in.fbx out.fbx [preview folder] [texture png]
# Run it on the game FBX (it refuses a model that already has a Jaw bone).
import bpy, bmesh, sys, os, math
from mathutils import Vector, Matrix

args = sys.argv[sys.argv.index('--') + 1:]
src, dst = args[0], args[1]
preview = args[2] if len(args) > 2 else None
texture = args[3] if len(args) > 3 else None

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src)
G = [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]
model = bpy.data.objects['model']
for a in bpy.data.actions:
    a.name = a.name.split('|')[-1]
    a.use_fake_user = True
if 'Jaw' in G.data.bones:
    sys.exit('This gorilla already has a jaw')

# Measured on the rest pose (front views with height guides): the face looks down -Y.
MOUTH_Z = 1.391          # the line between the lips
LIP_FRONT = -0.40        # the lips, front
CORNER_Y = -0.284        # how far back the mouth corners are
MOUTH_HALF = 0.112       # half the mouth's width
HINGE = Vector((0.0, -0.10, 1.44))
CHIN = Vector((0.0, -0.38, 1.33))

mw = model.matrix_world
inv = mw.inverted()


def smooth(e0, e1, x):
    t = min(1.0, max(0.0, (x - e0) / (e1 - e0)))
    return t * t * (3 - 2 * t)


def line_z(y):
    """Height of the mouth line, and the jaw line back to the hinge."""
    if y <= CORNER_Y:
        return MOUTH_Z
    return MOUTH_Z + (HINGE.z - MOUTH_Z) * min(1.0, (y - CORNER_Y) / (HINGE.y - CORNER_Y))


def in_mouth(p):
    return p.y < CORNER_Y + 0.015 and abs(p.x) < MOUTH_HALF and abs(p.z - MOUTH_Z) < 0.05


# ---- 1. the bone
bpy.context.view_layer.objects.active = G
bpy.ops.object.mode_set(mode='EDIT')
eb = G.data.edit_bones
gi = G.matrix_world.inverted()
jaw = eb.new('Jaw')
jaw.head = gi @ HINGE
jaw.tail = gi @ CHIN
jaw.roll = 0.0
jaw.parent = eb['Head']
jaw.use_connect = False
bpy.ops.object.mode_set(mode='OBJECT')

# ---- 2. cut the lips apart
bm = bmesh.new()
bm.from_mesh(model.data)
bm.faces.ensure_lookup_table()
side = {}
for f in bm.faces:
    c = mw @ f.calc_center_median()
    if in_mouth(c):
        side[f.index] = c.z < MOUTH_Z
cut = [e for e in bm.edges if len(e.link_faces) == 2
       and all(f.index in side for f in e.link_faces)
       and side[e.link_faces[0].index] != side[e.link_faces[1].index]]
bmesh.ops.split_edges(bm, edges=cut)
# After the cut each lip vertex belongs to one lip only: the lower lip goes with the jaw, all of it.
bm.verts.ensure_lookup_table()
lower_lip, upper_lip = set(), set()
for v in bm.verts:
    sides = {(mw @ f.calc_center_median()).z < MOUTH_Z for f in v.link_faces if in_mouth(mw @ f.calc_center_median())}
    if sides == {True}:
        lower_lip.add(v.index)
    elif True not in sides and sides:
        upper_lip.add(v.index)
bm.to_mesh(model.data)
bm.free()
print('CUT edges', len(cut))

# ---- 3. weights
names = [g.name for g in model.vertex_groups]
vg_head, vg_neck = model.vertex_groups['Head'], model.vertex_groups['Neck']
vg_jaw = model.vertex_groups.new(name='Jaw')
moved = 0
for v in model.data.vertices:
    gs = {names[g.group]: g.weight for g in v.groups}
    hn = gs.get('Head', 0.0) + gs.get('Neck', 0.0)
    if hn < 0.25:
        continue  # armour straps, shoulders
    p = mw @ v.co
    if p.y > HINGE.y + 0.03 or p.z < 1.18 or p.z > HINGE.z + 0.03:
        continue
    d = line_z(p.y) - p.z  # how far below the mouth / jaw line
    front = smooth(-0.06, -0.15, p.y)
    if v.index in lower_lip:
        below = 1.0
    elif v.index in upper_lip:
        below = 0.0
    else:
        below = smooth(-0.002, 0.010, d) if in_mouth(p) else smooth(0.0, 0.05, d)
    # Under the chin it fades into the throat (which stays with the neck).
    zc = 1.25 + (1.31 - 1.25) * smooth(-0.40, -0.10, p.y)
    throat = smooth(zc - 0.09, zc, p.z)
    w = front * below * throat
    if w < 0.01:
        continue
    # The jaw takes over only the head's and neck's share. The scan tied the chin partly to the
    # shoulders too; that part stays, so with the mouth shut the chin and throat move as before
    # (taking all of it made the throat stretch whenever he throws his head back).
    vg_jaw.add([v.index], w * hn, 'REPLACE')
    for gname in ('Head', 'Neck'):
        if gname in gs:
            model.vertex_groups[gname].add([v.index], gs[gname] * (1 - w), 'REPLACE')
    moved += 1
print('JAW verts', moved)

# ---- 4. inside the mouth: a dark cave and teeth, mapped to plain spots of the texture
DARK_UV, WHITE_UV = (0.2383, 0.168), (0.4648, 0.8867)
uvname = model.data.uv_layers.active.name


def add_part(make, uv, group_of):
    """make(bm) builds the shape in world space; group_of(p) -> {'Head': w, 'Jaw': w}."""
    me = bpy.data.meshes.new('part')
    b = bmesh.new()
    make(b)
    b.to_mesh(me)
    b.free()
    me.uv_layers.new(name=uvname)
    for l in me.uv_layers[0].data:
        l.uv = uv
    o = bpy.data.objects.new('part', me)
    bpy.context.scene.collection.objects.link(o)
    o.matrix_world = Matrix.Identity(4)
    for gname in ('Head', 'Jaw'):
        o.vertex_groups.new(name=gname)
    for v in me.vertices:
        for gname, w in group_of(v.co).items():
            if w > 0.001:
                o.vertex_groups[gname].add([v.index], w, 'REPLACE')
    for mat in model.data.materials:
        me.materials.append(mat)
    return o


def cave(top):
    """Half of the inside of the mouth: the roof (dark) or the floor and tongue (dark red)."""
    def make(b):
        bmesh.ops.create_uvsphere(b, u_segments=20, v_segments=12, radius=1.0)
        gone = [v for v in b.verts if (v.co.z < -1e-4 if top else v.co.z > 1e-4)]
        bmesh.ops.delete(b, geom=gone, context='VERTS')
        for v in b.verts:
            v.co = Vector((v.co.x * 0.085, -0.305 + v.co.y * 0.065, MOUTH_Z + v.co.z * (0.03 if top else 0.022)))
    return make


def tooth(b, at, w, h, down):
    """A small tapered tooth; down=True hangs from the top."""
    r = bmesh.ops.create_cone(b, cap_ends=True, segments=6, radius1=w, radius2=w * 0.35, depth=h)
    for v in r['verts']:
        z = v.co.z if not down else -v.co.z
        v.co = Vector((at.x + v.co.x, at.y + v.co.y * 0.7, at.z + z + (h / 2 if not down else -h / 2)))


def row(top):
    def make(b):
        n = 8
        for i in range(n):
            u = (i + 0.5) / n * 2 - 1  # -1..1 across the mouth
            x = u * (MOUTH_HALF - 0.025)
            y = LIP_FRONT + 0.035 + (CORNER_Y - LIP_FRONT - 0.015) * u * u
            canine = abs(abs(u) - 0.625) < 0.2
            if top:
                h = 0.036 if canine else 0.02
                tooth(b, Vector((x, y, MOUTH_Z + 0.016)), 0.013, h, True)
            else:
                h = 0.036 if canine else 0.022
                tooth(b, Vector((x, y + 0.006, MOUTH_Z - 0.008)), 0.012, h, False)
    return make


RED_UV = (0.1836, 0.8867)


def throat(b):
    """A dark wall at the back of the mouth, so an open mouth never shows the inside of the head.
    It faces forward (the game draws only front faces) and curves back at the sides."""
    xs = [-0.115, -0.06, 0.0, 0.06, 0.115]
    rows = []
    for z in (MOUTH_Z + 0.025, MOUTH_Z - 0.065):
        # The bottom rises at the sides so it stays inside the cheeks with the mouth shut.
        rows.append([b.verts.new((x, -0.275 + 0.03 * (x / 0.115) ** 2, z + (0.03 * (x / 0.115) ** 2 if z < MOUTH_Z else 0))) for x in xs])
    top, bot = rows
    for i in range(len(xs) - 1):
        b.faces.new((top[i], bot[i], bot[i + 1], top[i + 1]))  # normal toward -Y (the front)


parts = [
    add_part(cave(True), DARK_UV, lambda p: {'Head': 1.0}),
    add_part(throat, DARK_UV, lambda p: {'Head': 1.0}),
    add_part(cave(False), RED_UV, lambda p: {'Jaw': 1.0}),
    add_part(row(True), WHITE_UV, lambda p: {'Head': 1.0}),
    add_part(row(False), WHITE_UV, lambda p: {'Jaw': 1.0}),
]
bpy.ops.object.select_all(action='DESELECT')
for o in parts:
    o.select_set(True)
model.select_set(True)
bpy.context.view_layer.objects.active = model
bpy.ops.object.join()
print('MODEL verts', len(model.data.vertices))

# ---- check pictures: the jaw shut and wide open, side and front
if preview:
    os.makedirs(preview, exist_ok=True)
    G.data.pose_position = 'REST'
    for o in bpy.data.objects:
        if o.name == 'WarHammer':
            o.hide_render = True
    if texture:
        nt = model.active_material.node_tree
        bsdf = [n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'][0]
        if not bsdf.inputs['Base Color'].is_linked:
            t = nt.nodes.new('ShaderNodeTexImage')
            t.image = bpy.data.images.load(texture)
            nt.links.new(t.outputs[0], bsdf.inputs['Base Color'])
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_WORKBENCH'
    sc.display.shading.light = 'STUDIO'
    sc.display.shading.color_type = 'TEXTURE'
    sc.render.resolution_x = sc.render.resolution_y = 600
    cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam'))
    sc.collection.objects.link(cam)
    sc.camera = cam
    cam.data.type = 'ORTHO'
    cam.data.ortho_scale = 0.5
    G.data.pose_position = 'POSE'
    G.animation_data_clear() if G.animation_data and False else None
    if G.animation_data:
        G.animation_data.action = None
    for pb in G.pose.bones:
        pb.rotation_mode = 'QUATERNION'
        pb.rotation_quaternion = (1, 0, 0, 0)
        pb.location = (0, 0, 0)
    c = Vector((0, -0.25, 1.40))
    for deg in (0, -14, -28):
        # Open: turn the jaw down about the gorilla's left-right axis.
        # Open: turn the jaw about the world left-right axis through the hinge (+ = chin down).
        pb = G.pose.bones['Jaw']
        pb.rotation_quaternion = (1, 0, 0, 0)
        bpy.context.view_layer.update()
        h = G.matrix_world.inverted() @ HINGE
        turn = Matrix.Translation(h) @ Matrix.Rotation(math.radians(-deg), 4, 'X') @ Matrix.Translation(-h)
        pb.matrix = turn @ pb.matrix
        bpy.context.view_layer.update()
        if os.environ.get('JAW_DEBUG'):
            ev = model.evaluated_get(bpy.context.evaluated_depsgraph_get()).data
            ji = model.vertex_groups['Jaw'].index
            for probe in (Vector((0, -0.40, 1.385)), Vector((0, -0.40, 1.397)), Vector((0, -0.36, 1.30)), Vector((0, -0.30, 1.39))):
                best = min(range(len(model.data.vertices)), key=lambda i: ((mw @ model.data.vertices[i].co) - probe).length)
                v = model.data.vertices[best]
                jw = sum(g.weight for g in v.groups if g.group == ji)
                print('PROBE', deg, tuple(round(c, 3) for c in probe), 'rest', tuple(round(c, 3) for c in mw @ v.co), 'now', tuple(round(c, 3) for c in mw @ ev.vertices[best].co), 'jaw', round(jw, 2), [(model.vertex_groups[g.group].name, round(g.weight, 2)) for g in v.groups])
        for name, off in (('front', Vector((0.0, -2.0, 0.0))), ('side', Vector((-2.0, 0.0, 0.0))), ('three', Vector((-1.2, -1.6, -0.3)))):
            cam.location = c + off
            cam.rotation_euler = (c - cam.location).to_track_quat('-Z', 'Y').to_euler()
            sc.render.filepath = os.path.join(preview, f'jaw_{abs(deg):02d}_{name}.png')
            bpy.ops.render.render(write_still=True)
    G.pose.bones['Jaw'].rotation_quaternion = (1, 0, 0, 0)

bpy.ops.object.select_all(action='DESELECT')
G.select_set(True)
for o in bpy.data.objects:
    if o.type == 'MESH':
        o.select_set(True)
bpy.context.view_layer.objects.active = G
bpy.ops.export_scene.fbx(filepath=dst, use_selection=True, object_types={'ARMATURE', 'MESH'}, apply_scale_options='FBX_SCALE_ALL',
                         axis_forward='-Z', axis_up='Y', add_leaf_bones=False, bake_anim=True, bake_anim_use_all_actions=True,
                         bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.5,
                         path_mode='STRIP', mesh_smooth_type='FACE')
print('CLIPS', len(bpy.data.actions))
