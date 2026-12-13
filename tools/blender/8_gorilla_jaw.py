# Gives the armored gorilla a jaw that opens (Preston: "when the gorilla roars he never opens his mouth").
# The Hyper3D scan has one closed face with no mouth inside. This:
#   1. adds a Jaw bone under Head (hinge just below and in front of the ear, tip at the chin);
#   2. cuts the lips apart along the mouth line;
#   3. weights the lower lip, chin and lower jaw to Jaw, fading out into the cheeks and throat;
#   4. lines the cut lips with gum-red skin, and adds the inside of the mouth: a near-black throat, a pink
#      tongue, dark red gums and ivory teeth (big upper and lower canines like a real gorilla). The colours
#      are small swatches 8_gorilla_mouth_colors.py paints into an unused corner of the gorilla's texture,
#      so the game still needs only one material.
# No clip moves the jaw (it stays shut), the game opens it in code (GorillaJaw.cs).
#   blender -b --python 8_gorilla_jaw.py -- in.fbx out.fbx [preview folder] [texture png] [key=value ...]
# Run it on the game FBX (it refuses a model that already has a Jaw bone).
# With no options it fits the armored gorilla (ArmoredGorilla.fbx). Other heads give their own mouth (metres,
# rest pose, face looking down -Y):
#   mouth_z=  the line between the lips     lip_front=  the lips, front     corner_y=  mouth corners, depth
#   half=     half the mouth's width        hinge=y,z   the jaw hinge       chin=y,z   the chin (bone tip)
#   size=     scale of the inside of the mouth (teeth, tongue, throat) and of the weight fades, from the gorilla's
#   deep=     the same front-to-back (default = size)
#   fade=     how far below the jaw line the cheeks fade into the jaw, before size (default 0.05)
#   cut=plane cuts the lips with a straight plane at mouth_z (for coarse meshes; default follows the mesh's edges)
#   uv=col,row  the free texture block 8_gorilla_mouth_colors.py painted (default the gorilla's 171,174)
#   simplify= the FBX export's animation simplify (default 0.5)
# Jacke Nelson's suit (JackeNelson2), after 2b_rodin_hammer.py: see the README.
import bpy, bmesh, sys, os, math
from mathutils import Vector, Matrix

argv = sys.argv[sys.argv.index('--') + 1:]
args = [a for a in argv if '=' not in a]
opt = dict(a.split('=', 1) for a in argv if '=' in a)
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

# The armored gorilla, measured on the rest pose (front views with height guides): the face looks down -Y.
# The inside of the mouth is built for these and then scaled onto the head being fitted.
G_MOUTH_Z, G_LIP_FRONT, G_CORNER_Y, G_MOUTH_HALF = 1.391, -0.40, -0.284, 0.112


def vec2(key, default):
    if key not in opt:
        return default
    y, z = (float(s) for s in opt[key].split(','))
    return Vector((0.0, y, z))


MOUTH_Z = float(opt.get('mouth_z', G_MOUTH_Z))        # the line between the lips
LIP_FRONT = float(opt.get('lip_front', G_LIP_FRONT))  # the lips, front
CORNER_Y = float(opt.get('corner_y', G_CORNER_Y))     # how far back the mouth corners are
MOUTH_HALF = float(opt.get('half', G_MOUTH_HALF))     # half the mouth's width
HINGE = vec2('hinge', Vector((0.0, -0.10, 1.44)))
CHIN = vec2('chin', Vector((0.0, -0.38, 1.33)))
S = float(opt.get('size', 1.0))
D = float(opt.get('deep', S))
# How far back the hinge sits, against the gorilla's (0.30 m behind the lips): the jaw fades use it.
H = (HINGE.y - LIP_FRONT) / (-0.10 - G_LIP_FRONT)
CUT_PLANE = opt.get('cut') == 'plane'
FADE = float(opt.get('fade', 0.05)) * S
UV_CELL = tuple(int(s) for s in opt.get('uv', '171,174').split(','))
SIMPLIFY = float(opt.get('simplify', 0.5))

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
    return p.y < CORNER_Y + 0.015 * S and abs(p.x) < MOUTH_HALF and abs(p.z - MOUTH_Z) < 0.05 * S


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
if CUT_PLANE:
    # A coarse mesh has no edges along the mouth: slice the lips with a flat plane first, so the cut is a
    # straight line instead of a zigzag along whatever triangles happen to be there.
    region = [f for f in bm.faces if in_mouth(mw @ f.calc_center_median())]
    geom = list({e for f in region for e in f.edges}) + list({v for f in region for v in f.verts}) + region
    bmesh.ops.bisect_plane(bm, geom=geom, dist=1e-5, plane_co=inv @ Vector((0, 0, MOUTH_Z)),
                           plane_no=(mw.to_3x3().inverted().transposed() @ Vector((0, 0, 1))).normalized())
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
# Line the cut: each lip's open edge is pulled back into the mouth as a strip of gum-red skin, so an
# open mouth shows lips with an inside, not the stretched edge of the scan. With the mouth shut the
# strips sit between the lips, out of sight.
# The swatches 8_gorilla_mouth_colors.py paints: 6x6 cells of 8 px on a 2048 texture, 2 by 2.
MOUTH_UV = {name: ((UV_CELL[0] + cx * 6 + 3) * 8 / 2048, (UV_CELL[1] + cy * 6 + 3) * 8 / 2048)
            for name, (cx, cy) in (('teeth', (0, 0)), ('gums', (1, 0)), ('tongue', (0, 1)), ('throat', (1, 1)))}
uvl = bm.loops.layers.uv.active
edge_open = [e for e in bm.edges if len(e.link_faces) == 1 and e.link_faces[0].index in side]
open_upper = {e: not side[e.link_faces[0].index] for e in edge_open}
lined = 0
for upper in (True, False):
    edges = [e for e in edge_open if open_upper[e] == upper]
    ext = bmesh.ops.extrude_edge_only(bm, edges=edges)
    for v in [g for g in ext['geom'] if isinstance(g, bmesh.types.BMVert)]:
        # back toward the throat, and up into the upper lip / down into the lower one
        # Shorter toward the corners, where the lips meet the cheeks, so it never shows outside them.
        p = mw @ v.co
        k = 1.0 - smooth(0.45, 0.95, abs(p.x) / MOUTH_HALF)
        v.co = inv @ (p + Vector((0.0, 0.022 * D, (0.010 if upper else -0.010) * S)) * k)
    for f in [g for g in ext['geom'] if isinstance(g, bmesh.types.BMFace)]:
        for l in f.loops:
            l[uvl].uv = MOUTH_UV['gums']
        f.normal_update()
        # face the opening (the front), not back into the head
        if (mw.to_3x3() @ f.normal).y > 0:
            f.normal_flip()
        lined += 1
bm.normal_update()
print('LINED faces', lined)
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
# Around the lips the neck's share goes to the head first. The jaw below takes the head's and the neck's share
# together, so without this the cut lips follow different bones (lower: jaw only, upper: head and some neck) and
# part as soon as the head tips on the neck, even with the mouth shut. Fades out a few cm from the mouth line.
for v in model.data.vertices:
    p = mw @ v.co
    if p.y > CORNER_Y + 0.03 * S:
        continue
    f = (1.0 - smooth(0.012 * S, 0.06 * S, abs(p.z - MOUTH_Z))) * (1.0 - smooth(MOUTH_HALF, MOUTH_HALF + 0.04 * S, abs(p.x)))
    gs = {names[g.group]: g.weight for g in v.groups}
    if f < 0.001 or gs.get('Neck', 0.0) < 0.001:
        continue
    vg_head.add([v.index], gs.get('Head', 0.0) + gs['Neck'] * f, 'REPLACE')
    vg_neck.add([v.index], gs['Neck'] * (1.0 - f), 'REPLACE')
vg_jaw = model.vertex_groups.new(name='Jaw')
moved = 0
for v in model.data.vertices:
    gs = {names[g.group]: g.weight for g in v.groups}
    hn = gs.get('Head', 0.0) + gs.get('Neck', 0.0)
    if hn < 0.25:
        continue  # armour straps, shoulders
    p = mw @ v.co
    if p.y > HINGE.y + 0.03 * H or p.z < MOUTH_Z - 0.211 * S or p.z > HINGE.z + 0.03 * S:
        continue
    d = line_z(p.y) - p.z  # how far below the mouth / jaw line
    front = smooth(HINGE.y + 0.04 * H, HINGE.y - 0.05 * H, p.y)
    if v.index in lower_lip:
        below = 1.0
    elif v.index in upper_lip:
        below = 0.0
    else:
        below = smooth(-0.002 * S, 0.010 * S, d) if in_mouth(p) else smooth(0.0, FADE, d)
        if FADE > 0.05 * S and p.y < CORNER_Y + 0.015 * S:
            # A wide cheek fade must not reach under the lips: the chin below the mouth goes with the jaw whole
            # (else the lower lip, which does, tears away from it).
            below = max(below, smooth(-0.002 * S, 0.010 * S, d) * (1.0 - smooth(0.8 * MOUTH_HALF, 1.3 * MOUTH_HALF, abs(p.x))))
    # Under the chin it fades into the throat (which stays with the neck).
    zc = MOUTH_Z - 0.141 * S + 0.06 * S * smooth(LIP_FRONT, HINGE.y, p.y)
    throat = smooth(zc - 0.09 * S, zc, p.z)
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
uvname = model.data.uv_layers.active.name


def fit(p):
    """The gorilla's mouth (where the parts below are built) onto this head."""
    return Vector((p.x * S, LIP_FRONT + (p.y - G_LIP_FRONT) * D, MOUTH_Z + (p.z - G_MOUTH_Z) * S))


def add_part(make, uv, group_of, smooth_shade=True):
    """make(bm) builds the shape in the gorilla's world space; group_of(p) -> {'Head': w, 'Jaw': w}."""
    me = bpy.data.meshes.new('part')
    b = bmesh.new()
    make(b)
    for v in b.verts:
        v.co = fit(v.co)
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
    for poly in me.polygons:
        poly.use_smooth = smooth_shade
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
            v.co = Vector((v.co.x * 0.085, -0.305 + v.co.y * 0.065, G_MOUTH_Z + v.co.z * (0.03 if top else 0.022)))
        # Seen from inside the mouth: the game draws only front faces, so they must face in, not out.
        bmesh.ops.reverse_faces(b, faces=b.faces)
    return make


def tooth(b, at, w, h, down, depth=0.7, sharp=0.3):
    """A rounded, tapered tooth; down=True hangs from the gum above."""
    r = bmesh.ops.create_cone(b, cap_ends=True, segments=12, radius1=w, radius2=w * sharp, depth=h)
    for v in r['verts']:
        z = v.co.z if not down else -v.co.z
        v.co = Vector((at.x + v.co.x, at.y + v.co.y * depth, at.z + z + (h / 2 if not down else -h / 2)))


def arch(u, inset):
    """Where a tooth sits across the mouth: u -1..1, following the curve of the lips."""
    x = u * (G_MOUTH_HALF - 0.022)
    y = G_LIP_FRONT + inset + (G_CORNER_Y - G_LIP_FRONT - 0.012) * u * u
    return x, y


# A gorilla's teeth: four incisors in front, a big canine each side, two premolars behind it.
# (u across the mouth, width, height, sharpness)
UPPER = [(-0.17, 0.014, 0.034, 0.6), (0.17, 0.014, 0.034, 0.6), (-0.46, 0.013, 0.030, 0.6), (0.46, 0.013, 0.030, 0.6),
         (-0.74, 0.017, 0.058, 0.18), (0.74, 0.017, 0.058, 0.18),
         (-0.90, 0.012, 0.020, 0.5), (0.90, 0.012, 0.020, 0.5)]
LOWER = [(-0.15, 0.012, 0.028, 0.6), (0.15, 0.012, 0.028, 0.6), (-0.40, 0.012, 0.028, 0.6), (0.40, 0.012, 0.028, 0.6),
         (-0.60, 0.016, 0.050, 0.18), (0.60, 0.016, 0.050, 0.18),
         (-0.84, 0.012, 0.018, 0.5), (0.84, 0.012, 0.018, 0.5)]


def row(top):
    def make(b):
        for u, w, h, sharp in (UPPER if top else LOWER):
            x, y = arch(u, 0.040 if top else 0.046)
            if top:
                tooth(b, Vector((x, y, G_MOUTH_Z + 0.018)), w, h, True, sharp=sharp)
            else:
                tooth(b, Vector((x, y, G_MOUTH_Z - 0.012)), w, h, False, sharp=sharp)
    return make


def gum(top):
    """The gum the teeth grow from: a rounded ridge following the arch."""
    def make(b):
        n = 16
        prev = None
        for i in range(n + 1):
            u = i / n * 2 - 1
            x, y = arch(u, 0.034 if top else 0.040)
            z0 = G_MOUTH_Z + (0.016 if top else -0.010)
            z1 = z0 + (0.016 if top else -0.016)
            ring = [b.verts.new((x, y - 0.008, z0)), b.verts.new((x, y + 0.012, z1))]
            if prev:
                f = b.faces.new((prev[0], ring[0], ring[1], prev[1]) if top else (prev[0], prev[1], ring[1], ring[0]))
            prev = ring
        bmesh.ops.recalc_face_normals(b, faces=b.faces)
        for f in b.faces:
            if f.normal.y > 0:
                f.normal_flip()
    return make


def throat(b):
    """A dark wall at the back of the mouth, so an open mouth never shows the inside of the head.
    It faces forward (the game draws only front faces) and curves back at the sides."""
    xs = [-0.115, -0.06, 0.0, 0.06, 0.115]
    rows = []
    for z in (G_MOUTH_Z + 0.025, G_MOUTH_Z - 0.065):
        # The bottom rises at the sides so it stays inside the cheeks with the mouth shut.
        rows.append([b.verts.new((x, -0.275 + 0.03 * (x / 0.115) ** 2, z + (0.03 * (x / 0.115) ** 2 if z < G_MOUTH_Z else 0))) for x in xs])
    top, bot = rows
    for i in range(len(xs) - 1):
        b.faces.new((top[i], bot[i], bot[i + 1], top[i + 1]))  # normal toward -Y (the front)


parts = [
    add_part(cave(True), MOUTH_UV['throat'], lambda p: {'Head': 1.0}),
    # Its bottom edge goes down with the jaw, so a wide-open mouth never shows a gap under it.
    add_part(throat, MOUTH_UV['throat'], lambda p: {'Head': 1.0} if p.z > MOUTH_Z else {'Jaw': 1.0}),
    add_part(cave(False), MOUTH_UV['tongue'], lambda p: {'Jaw': 1.0}),
    add_part(gum(True), MOUTH_UV['gums'], lambda p: {'Head': 1.0}),
    add_part(gum(False), MOUTH_UV['gums'], lambda p: {'Jaw': 1.0}),
    add_part(row(True), MOUTH_UV['teeth'], lambda p: {'Head': 1.0}),
    add_part(row(False), MOUTH_UV['teeth'], lambda p: {'Jaw': 1.0}),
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
    cam.data.ortho_scale = 0.5 * S
    G.data.pose_position = 'POSE'
    if G.animation_data:
        G.animation_data.action = None
    for pb in G.pose.bones:
        pb.rotation_mode = 'QUATERNION'
        pb.rotation_quaternion = (1, 0, 0, 0)
        pb.location = (0, 0, 0)
    c = fit(Vector((0, -0.25, 1.40)))
    for deg in (0, -14, -28):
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
                probe = fit(probe)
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
                         bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=SIMPLIFY,
                         path_mode='STRIP', mesh_smooth_type='FACE')
print('CLIPS', len(bpy.data.actions))
