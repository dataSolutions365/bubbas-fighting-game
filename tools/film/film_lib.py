"""Blender film kit for the CHAMPIONS OF THE REALM trailer.

Builds each shot from the game's own fighter models and animation clips (game/Assets/Resources), Preston's
backdrop pictures, film lighting and a moving camera, and renders it with Eevee (or Cycles for hero shots).

Run a shot:   blender -b -P tools/film/shots.py -- <shot name> <out dir> [eevee|cycles] [still|frames] [quality]
"""
import bpy, bmesh, math, os, mathutils
from mathutils import Vector, Euler, Quaternion

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
RES = os.path.join(ROOT, "game", "Assets", "Resources")
FPS = 30

# Who's who: model folder and height in metres (the game's heights; the intro's for the newest fighters).
FIGHTERS = {
    "jacke":     ("JackeNelson2", 2.74),
    "speedzinc": ("Hedgehog", 1.55),
    "dino":      ("Dino", 2.74),
    "phantom":   ("PhantomMask", 1.73),
    "fireking":  ("FireKing", 1.85),
    "chromesea": ("ChromeSea", 1.68),
    "megaton":   ("Megaton", 2.74),
    "icequeen":  ("IceQueen", 1.8),
    "metalzinc": ("MetalZinc", 1.89),
    "aurelius":  ("SirAurelius", 1.95),
}
SWORDS = {"fireking": "FireKing/FireKingSword", "phantom": "PhantomMask/PhantomMaskSword", "aurelius": "SirAurelius/SirAureliusSword"}


# ------------------------------------------------------------------ scene

def reset(engine="eevee", quality="final", res=(1920, 1080)):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.render.fps = FPS
    sc.render.resolution_x, sc.render.resolution_y = res
    sc.render.resolution_percentage = 100
    sc.view_settings.view_transform = "AgX"
    try: sc.view_settings.look = "AgX - Medium High Contrast"
    except Exception: pass
    sc.render.film_transparent = False
    sc.render.use_motion_blur = quality != "draft"
    sc.render.motion_blur_shutter = 0.5
    if engine == "cycles":
        sc.render.engine = "CYCLES"
        sc.cycles.device = "CPU"
        sc.cycles.samples = 16 if quality == "draft" else 32
        sc.cycles.use_denoising = True
        sc.cycles.max_bounces = 6
    else:
        sc.render.engine = "BLENDER_EEVEE"
        e = sc.eevee
        for k, v in (("taa_render_samples", 16 if quality == "draft" else 32), ("use_raytracing", True), ("use_shadows", True),
                     ("shadow_ray_count", 2), ("shadow_step_count", 8), ("use_volumetric_shadows", True), ("volumetric_tile_size", "4"),
                     ("use_fast_gi", True), ("fast_gi_method", "GLOBAL_ILLUMINATION")):
            try: setattr(e, k, v)
            except Exception: pass
        try:
            e.ray_tracing_options.resolution_scale = "2"
            e.ray_tracing_options.use_denoise = True
        except Exception: pass
    w = bpy.data.worlds.new("World"); sc.world = w
    w.use_nodes = True
    w.node_tree.nodes["Background"].inputs[0].default_value = (0.01, 0.01, 0.015, 1)
    return sc


def glare(strength=0.35, threshold=1.0, streaks=False):
    """Bloom (and optional lens streaks) in the compositor."""
    sc = bpy.context.scene
    sc.use_nodes = True
    nt = sc.node_tree if hasattr(sc, "node_tree") and sc.node_tree else None
    if nt is None:
        try:
            ng = bpy.data.node_groups.new("Film comp", "CompositorNodeTree"); sc.compositing_node_group = ng; nt = ng
            nt.interface.new_socket("Image", in_out="OUTPUT", socket_type="NodeSocketColor")
        except Exception:
            return
    for n in list(nt.nodes): nt.nodes.remove(n)
    rl = nt.nodes.new("CompositorNodeRLayers")
    try:
        out = nt.nodes.new("CompositorNodeComposite")
    except Exception:
        out = nt.nodes.new("NodeGroupOutput")
    def glare_node(kind, thr, strength, size=0.6, streaks=2):
        n = nt.nodes.new("CompositorNodeGlare")
        try:  # Blender 5: settings are inputs
            n.inputs["Type"].default_value = kind; n.inputs["Threshold"].default_value = thr
            n.inputs["Strength"].default_value = strength; n.inputs["Size"].default_value = size
            n.inputs["Streaks"].default_value = streaks; n.inputs["Quality"].default_value = "High"
        except Exception:
            n.glare_type = kind.upper(); n.threshold = thr; n.mix = strength - 1.0
        return n
    g = glare_node("Bloom", threshold, strength * 0.6)
    nt.links.new(rl.outputs[0], g.inputs[0])
    last = g
    if streaks:
        s2 = glare_node("Streaks", threshold * 3, 0.15, 0.5, 2)
        nt.links.new(last.outputs[0], s2.inputs[0]); last = s2
    lens = nt.nodes.new("CompositorNodeLensdist")
    try: lens.inputs["Dispersion"].default_value = 0.012; lens.inputs["Distortion"].default_value = 0.0
    except Exception: pass
    nt.links.new(last.outputs[0], lens.inputs[0])
    nt.links.new(lens.outputs[0], out.inputs[0])


# ------------------------------------------------------------------ materials

def mat_principled(name, color=(0.5, 0.5, 0.5), rough=0.5, metal=0.0, emit=None, emit_strength=0.0):
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*color, 1)
    b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal
    if emit:
        b.inputs["Emission Color"].default_value = (*emit, 1); b.inputs["Emission Strength"].default_value = emit_strength
    return m


def fix_fighter_materials(objs, folder):
    """The FBX brings colour and normal maps. Make the skin/cloth read as real: sensible roughness, a touch of
    sheen, and metal for the chrome/steel/gold fighters."""
    metallic = {"Megaton": 0.0, "MetalZinc": 0.85, "SirAurelius": 0.75, "ChromeSea": 0.35}
    for o in objs:
        for slot in o.material_slots:
            m = slot.material
            if not m or not m.use_nodes: continue
            b = next((n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
            if not b: continue
            for n in m.node_tree.nodes:  # relink pictures that point elsewhere
                if n.type == "TEX_IMAGE" and n.image and not os.path.exists(bpy.path.abspath(n.image.filepath)):
                    cand = os.path.join(RES, folder, os.path.basename(n.image.filepath))
                    if os.path.exists(cand): n.image.filepath = cand
            if not b.inputs["Roughness"].is_linked: b.inputs["Roughness"].default_value = 0.55 if folder not in metallic else 0.32
            if not b.inputs["Metallic"].is_linked: b.inputs["Metallic"].default_value = metallic.get(folder, 0.0)
            try: b.inputs["Specular IOR Level"].default_value = 0.5
            except Exception: pass


def lava_material(src, glow):
    """Fire King's blade: charred dark steel (the model's own relief) split by thin glowing lava cracks."""
    m = src.copy(); m.name = "lava_blade"; nt = m.node_tree
    b = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    img = next((l.from_node for l in nt.links if l.to_socket == b.inputs["Base Color"] and l.from_node.type == "TEX_IMAGE"), None)
    dark = nt.nodes.new("ShaderNodeMix"); dark.data_type = "RGBA"; dark.blend_type = "MULTIPLY"; dark.inputs[0].default_value = 1.0
    dark.inputs[7].default_value = (0.09, 0.07, 0.065, 1)
    if img: nt.links.new(img.outputs[0], dark.inputs[6])
    else: dark.inputs[6].default_value = (1, 1, 1, 1)
    nt.links.new(dark.outputs[2], b.inputs["Base Color"])
    b.inputs["Metallic"].default_value = 0.7; b.inputs["Roughness"].default_value = 0.42
    tc = nt.nodes.new("ShaderNodeTexCoord")
    warp = nt.nodes.new("ShaderNodeTexNoise"); warp.inputs["Scale"].default_value = 6; warp.inputs["Detail"].default_value = 4
    add = nt.nodes.new("ShaderNodeVectorMath"); add.operation = "MULTIPLY_ADD"; add.inputs[1].default_value = (0.06, 0.06, 0.06)
    nt.links.new(warp.outputs["Color"], add.inputs[0]); nt.links.new(tc.outputs["Object"], add.inputs[2])
    vo = nt.nodes.new("ShaderNodeTexVoronoi"); vo.feature = "DISTANCE_TO_EDGE"; vo.inputs["Scale"].default_value = 22
    nt.links.new(add.outputs[0], vo.inputs["Vector"])
    cr = nt.nodes.new("ShaderNodeValToRGB")  # thin bright cracks, dark elsewhere
    cr.color_ramp.elements[0].position = 0.0; cr.color_ramp.elements[0].color = (1.0, 0.75, 0.3, 1)
    cr.color_ramp.elements[1].position = 0.045; cr.color_ramp.elements[1].color = (0, 0, 0, 1)
    mid = cr.color_ramp.elements.new(0.018); mid.color = (1.0, 0.28, 0.03, 1)
    nt.links.new(vo.outputs["Distance"], cr.inputs[0])
    flick = nt.nodes.new("ShaderNodeTexNoise"); flick.inputs["Scale"].default_value = 3
    fr = nt.nodes.new("ShaderNodeMapRange"); fr.inputs["To Min"].default_value = 0.45; fr.inputs["To Max"].default_value = 1.0
    nt.links.new(flick.outputs[0], fr.inputs[0])
    mul = nt.nodes.new("ShaderNodeMix"); mul.data_type = "RGBA"; mul.blend_type = "MULTIPLY"
    nt.links.new(fr.outputs[0], mul.inputs[0]); nt.links.new(cr.outputs[0], mul.inputs[6]); mul.inputs[7].default_value = (0, 0, 0, 1)
    mul.blend_type = "MIX"
    nt.links.new(mul.outputs[2], b.inputs["Emission Color"])
    b.inputs["Emission Strength"].default_value = 9.0
    return m


# ------------------------------------------------------------------ fighters

class Fighter:
    def __init__(self, key, loc=(0, 0, 0), yaw=0.0, height=None):
        folder, h = FIGHTERS[key]
        self.key, self.folder = key, folder
        before_objs, before_acts = set(bpy.data.objects), set(bpy.data.actions)
        bpy.ops.import_scene.fbx(filepath=os.path.join(RES, folder, folder + ".fbx"), use_anim=True, automatic_bone_orientation=False)
        self.objs = [o for o in bpy.data.objects if o not in before_objs]
        self.actions = {a.name.split("|")[-1].split(".")[0]: a for a in bpy.data.actions if a not in before_acts}
        self.arm = next(o for o in self.objs if o.type == "ARMATURE")
        # The clips also key the armature object itself (Unity's root transform): drop those, so placing and turning
        # the fighter is ours; bone motion stays.
        for a in self.actions.values(): strip_object_curves(a)
        self.meshes = [o for o in self.objs if o.type == "MESH"]
        fix_fighter_materials(self.meshes, folder)
        for o in self.objs: o.name = key + "_" + o.name
        self.arm.animation_data_create()
        self.arm.animation_data.action = None
        bpy.context.view_layer.update()
        zs = [(o.matrix_world @ Vector(c)).z for o in self.meshes for c in o.bound_box]
        cur = max(zs) - min(zs)
        k = (height or h) / max(cur, 1e-3)
        self.arm.scale = self.arm.scale * k
        self.height = height or h
        self.arm.location = loc
        self.arm.rotation_mode = "XYZ"
        self.arm.rotation_euler = (self.arm.rotation_euler.x, self.arm.rotation_euler.y, math.radians(yaw))
        self.base_rot = self.arm.rotation_euler.copy()
        self.tracks = []
        self.props = []

    # clips: a list of (clip, start frame, speed, blend frames, from part, to part, hold)
    def play(self, clip, start, speed=1.0, blend=6, part=(0.0, 1.0), repeat=1.0):
        a = self.actions.get(clip)
        if a is None:
            print("FILM missing clip", self.key, clip); return None
        ad = self.arm.animation_data
        tr = ad.nla_tracks.new(); tr.name = f"{clip}@{start}"
        f0, f1 = a.frame_range
        lo, hi = f0 + (f1 - f0) * part[0], f0 + (f1 - f0) * part[1]
        st = tr.strips.new(clip, int(start), a)
        try:
            if a.slots: st.action_slot = a.slots[0]
        except Exception: pass
        st.action_frame_start, st.action_frame_end = lo, max(lo + 1, hi)
        st.scale = 1.0 / speed
        st.repeat = repeat
        st.blend_in = blend if self.tracks else 0
        st.extrapolation = "HOLD_FORWARD"
        st.blend_type = "REPLACE"
        st.use_auto_blend = False
        # let earlier strips stop holding once this one has fully blended in
        if self.tracks:
            prev = self.tracks[-1]
            prev.extrapolation = "HOLD_FORWARD"
        self.tracks.append(st)
        return st

    def length(self, clip, speed=1.0, part=(0.0, 1.0)):
        a = self.actions[clip]; f0, f1 = a.frame_range
        return (f1 - f0) * (part[1] - part[0]) / speed

    def key_loc(self, frame, loc, interp="BEZIER"):
        self.arm.location = loc
        self.arm.keyframe_insert("location", frame=frame)
        for fc in self.arm.animation_data.action.fcurves if self.arm.animation_data.action else []:
            for kp in fc.keyframe_points: kp.interpolation = interp

    def key_yaw(self, frame, yaw):
        self.arm.rotation_euler = (self.base_rot.x, self.base_rot.y, math.radians(yaw))
        self.arm.keyframe_insert("rotation_euler", frame=frame)

    def bone_world(self, name, frame=None):
        if frame is not None: bpy.context.scene.frame_set(frame)
        pb = self.find_bone(name)
        if pb is None: return self.arm.matrix_world.translation + Vector((0, 0, self.height * 0.6))
        return self.arm.matrix_world @ pb.head

    def find_bone(self, name):
        for pb in self.arm.pose.bones:
            n = pb.name.split(":")[-1]
            if n == name or n.endswith(name): return pb
        return None

    def head(self, frame=None): return self.bone_world("Head", frame)
    def chest(self, frame=None): return self.bone_world("Spine2", frame)

    def sword(self, glow=None):
        """The fighter's sword model in the right hand, blade toward the SwordTip bone (as the game holds it)."""
        path = SWORDS.get(self.key)
        if not path: return None
        before = set(bpy.data.objects)
        bpy.ops.import_scene.fbx(filepath=os.path.join(RES, path + ".fbx"))
        new = [o for o in bpy.data.objects if o not in before]
        # the sword files carry stray scene objects (a default cube, camera, lamp): keep the biggest mesh, the sword
        meshes = sorted([o for o in new if o.type == "MESH"], key=lambda o: len(o.data.vertices))[-1:]
        for o in new:
            if o not in meshes: bpy.data.objects.remove(o, do_unlink=True)
        new = list(meshes)
        for o in new: o.name = self.key + "_sword_" + o.name
        bpy.context.view_layer.update()
        pts = [o.matrix_world @ Vector(c) for o in meshes for c in o.bound_box]
        lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
        hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
        size = hi - lo; axis = max(range(3), key=lambda i: size[i])
        # one empty holds the sword: its local +Z is the blade, its origin the grip
        holder = bpy.data.objects.new(self.key + "_sword", None); bpy.context.scene.collection.objects.link(holder)
        c = (lo + hi) / 2; grip = c.copy(); grip[axis] = lo[axis] + size[axis] * 0.09
        tipv = c.copy(); tipv[axis] = hi[axis]
        # which end is the handle: the wider end (crossguard)
        verts = [o.matrix_world @ v.co for o in meshes for v in o.data.vertices]
        span = size[axis]
        wlo = max(((v - c) - (v - c).project(Vector([1 if i == axis else 0 for i in range(3)]))).length for v in verts if (v[axis] - lo[axis]) / span < 0.35)
        whi = max(((v - c) - (v - c).project(Vector([1 if i == axis else 0 for i in range(3)]))).length for v in verts if (v[axis] - lo[axis]) / span > 0.65)
        if whi > wlo: grip, tipv = tipv.copy(), grip.copy(); grip[axis] = hi[axis] - size[axis] * 0.09; tipv[axis] = lo[axis]
        along = (tipv - grip)
        want = 1.15 * max(0.5, self.height / 1.85)
        k = want / max(1e-3, along.length * 1.1)
        rot = along.normalized().to_track_quat("Z", "Y")
        to_local = (mathutils.Matrix.Translation(grip) @ rot.to_matrix().to_4x4()).inverted()
        for o in meshes:
            # bake the import's own hierarchy and scale into the mesh, in the holder's frame (grip at 0, blade +Z)
            mw = o.matrix_world.copy(); o.parent = None
            o.data.transform(to_local @ mw); o.matrix_world = mathutils.Matrix.Identity(4)
            o.parent = holder; o.matrix_parent_inverse = mathutils.Matrix.Identity(4)
        for o in new:
            if o.type != "MESH": bpy.data.objects.remove(o, do_unlink=True)
        holder.scale = (k, k, k)
        # As the game does every frame: grip in the fist, blade aimed at the SwordTip bone (the sword clips move it).
        hand = self.find_bone("RightHand"); tip = self.find_bone("SwordTip")
        c1 = holder.constraints.new("COPY_LOCATION"); c1.target = self.arm; c1.subtarget = hand.name
        if tip:
            c2 = holder.constraints.new("DAMPED_TRACK"); c2.target = self.arm; c2.subtarget = tip.name; c2.track_axis = "TRACK_Z"
        else:
            c2 = holder.constraints.new("COPY_ROTATION"); c2.target = self.arm; c2.subtarget = hand.name
        if glow:
            for o in meshes:
                for sl in o.material_slots:
                    if sl.material: sl.material = lava_material(sl.material, glow)
                # embers drifting up off the hot blade
                ps = o.modifiers.new("embers", "PARTICLE_SYSTEM").particle_system.settings
                ps.count = 900; ps.frame_start = -40; ps.frame_end = 400; ps.lifetime = 26; ps.lifetime_random = 0.6
                ps.normal_factor = 0.04; ps.factor_random = 0.12; ps.effector_weights.gravity = -0.06
                ps.render_type = "OBJECT"; ps.particle_size = 0.0045; ps.size_random = 0.6
                bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1, radius=1, location=(0, 0, -60)); dot = bpy.context.object
                dot.name = self.key + "_ember"; dot.data.materials.append(mat_principled("ember", (1, 0.4, 0.1), 0.5, 0, (1, 0.42, 0.08), 30))
                ps.instance_object = dot
            L = point_light(self.key + "_blade_light", (0, 0, 0), 110, (1.0, 0.42, 0.12), 0.25)
            L.parent = holder; L.location = (0, 0, 0.5 / k)
        self.props.append(holder)
        return holder


# ------------------------------------------------------------------ sets

SETS = {
    # picture, horizon (0-1 from the bottom), floor colour, floor roughness, wet, world/fog colour, fog density
    "alley":   ("alley.jpg", 0.52, (0.05, 0.05, 0.06), 0.12, True, (0.03, 0.025, 0.05), 0.02),
    "pit":     ("fight_pit.jpg", 0.38, (0.16, 0.15, 0.13), 0.55, False, (0.05, 0.045, 0.04), 0.02),
    "factory": ("robot_factory.jpg", 0.38, (0.08, 0.085, 0.095), 0.2, True, (0.03, 0.03, 0.045), 0.015),
    "shrine":  ("shrine.jpg", 0.34, (0.035, 0.04, 0.05), 0.3, True, (0.04, 0.05, 0.09), 0.015),
    "castle":  ("castle_tournament.jpg", 0.45, (0.3, 0.23, 0.14), 0.8, False, (0.25, 0.22, 0.18), 0.006),
    "volcano": ("volcano.jpg", 0.6, (0.1, 0.08, 0.07), 0.7, False, (0.2, 0.07, 0.03), 0.015),
    "temple":  ("jungle_temple.jpg", 0.4, (0.25, 0.23, 0.17), 0.7, False, (0.2, 0.18, 0.12), 0.008),
}


def build_set(kind, exposure=1.0, radius=26.0, fog=True):
    pic, horizon, floor_col, rough, wet, fogc, dens = SETS[kind]
    # The picture on a big curved wall behind the action (the far view), lit by itself.
    img = bpy.data.images.load(os.path.join(RES, "Backdrops", pic))
    aspect = img.size[0] / max(1, img.size[1])
    arc = math.radians(150)
    width = radius * arc; height = width / aspect * 0.55 * 1.8
    bm = bmesh.new()
    segs = 64
    for i in range(segs + 1):
        a = -arc / 2 + arc * i / segs
        x, y = math.sin(a) * radius, math.cos(a) * radius
        # four rows: the picture itself (rows 1-2), and above it a tall band that smears the picture's top edge
        # into the sky so a low camera never sees past the wall
        for z in (-height * horizon, height * (1 - horizon), height * (1 - horizon) + height * 2.5):
            bm.verts.new((x, y, z))
    bm.verts.ensure_lookup_table(); bm.verts.index_update()
    uv_list = []
    for i in range(segs):
        for r in range(2):
            v = [bm.verts[i * 3 + r], bm.verts[i * 3 + 3 + r], bm.verts[i * 3 + 4 + r], bm.verts[i * 3 + 1 + r]]
            f = bm.faces.new(v); uv_list.append((f, i))
    uvl = bm.loops.layers.uv.new()
    for f, i in uv_list:
        for loop in f.loops:
            vi = loop.vert.index; col = vi // 3; row = vi % 3
            loop[uvl].uv = (col / segs, min(row, 1) - (0.002 if row == 2 else 0))
    me = bpy.data.meshes.new(kind + "_wall"); bm.to_mesh(me); bm.free()
    wall = bpy.data.objects.new(kind + "_wall", me); bpy.context.scene.collection.objects.link(wall)
    m = bpy.data.materials.new(kind + "_picture"); m.use_nodes = True; nt = m.node_tree
    for n in list(nt.nodes): nt.nodes.remove(n)
    tex = nt.nodes.new("ShaderNodeTexImage"); tex.image = img; tex.extension = "EXTEND"
    em = nt.nodes.new("ShaderNodeEmission"); em.inputs[1].default_value = exposure
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    nt.links.new(tex.outputs[0], em.inputs[0]); nt.links.new(em.outputs[0], out.inputs[0])
    wall.data.materials.append(m)
    try: wall.visible_shadow = False
    except Exception: pass
    # The floor: a wide disc that fades into the picture's own ground at the wall.
    bpy.ops.mesh.primitive_circle_add(vertices=96, radius=radius * 0.98, fill_type="TRIFAN", location=(0, 0, 0))
    fl = bpy.context.object; fl.name = kind + "_floor"
    fm = bpy.data.materials.new(kind + "_floor"); fm.use_nodes = True; fnt = fm.node_tree
    b = fnt.nodes["Principled BSDF"]
    noise = fnt.nodes.new("ShaderNodeTexNoise"); noise.inputs["Scale"].default_value = 1.2; noise.inputs["Detail"].default_value = 8
    ramp = fnt.nodes.new("ShaderNodeValToRGB"); ramp.color_ramp.elements[0].color = (*[c * 0.25 for c in floor_col], 1); ramp.color_ramp.elements[1].color = (*[c * 0.7 for c in floor_col], 1)
    fnt.links.new(noise.outputs[0], ramp.inputs[0]); fnt.links.new(ramp.outputs[0], b.inputs["Base Color"])
    bump = fnt.nodes.new("ShaderNodeBump"); bump.inputs["Strength"].default_value = 0.25
    n2 = fnt.nodes.new("ShaderNodeTexNoise"); n2.inputs["Scale"].default_value = 40; n2.inputs["Detail"].default_value = 10
    fnt.links.new(n2.outputs[0], bump.inputs["Height"]); fnt.links.new(bump.outputs[0], b.inputs["Normal"])
    if wet:
        # puddles: glossy where a large noise is low
        n3 = fnt.nodes.new("ShaderNodeTexNoise"); n3.inputs["Scale"].default_value = 0.35
        r2 = fnt.nodes.new("ShaderNodeValToRGB"); r2.color_ramp.elements[0].position = 0.45; r2.color_ramp.elements[1].position = 0.55
        r2.color_ramp.elements[0].color = (0.04, 0.04, 0.04, 1); r2.color_ramp.elements[1].color = (rough + 0.1, rough + 0.1, rough + 0.1, 1)
        fnt.links.new(n3.outputs[0], r2.inputs[0]); fnt.links.new(r2.outputs[0], b.inputs["Roughness"])
    else:
        b.inputs["Roughness"].default_value = rough
    fl.data.materials.append(fm)
    w = bpy.context.scene.world.node_tree.nodes["Background"]; w.inputs[0].default_value = (*fogc, 1); w.inputs[1].default_value = 1.0
    if fog and dens > 0:
        # Volumetric haze in the air: light shafts from the lamps.
        bpy.ops.mesh.primitive_cube_add(size=1, location=(0, 0, 6)); vol = bpy.context.object; vol.name = kind + "_haze"
        vol.scale = (radius * 1.6, radius * 1.6, 12)
        vm = bpy.data.materials.new(kind + "_haze"); vm.use_nodes = True; vnt = vm.node_tree
        for n in list(vnt.nodes): vnt.nodes.remove(n)
        pv = vnt.nodes.new("ShaderNodeVolumePrincipled"); pv.inputs["Density"].default_value = dens * (0.08 if bpy.context.scene.render.engine == "CYCLES" else 0.2); pv.inputs["Color"].default_value = (*[min(1, c * 4 + 0.5) for c in fogc], 1)
        pv.inputs["Anisotropy"].default_value = 0.4
        o = vnt.nodes.new("ShaderNodeOutputMaterial"); vnt.links.new(pv.outputs[0], o.inputs["Volume"])
        vol.data.materials.append(vm)
        try: vol.visible_shadow = False
        except Exception: pass
    return wall, fl


# ------------------------------------------------------------------ lights and camera

def _aim(o, at):
    d = Vector(at) - o.location
    o.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()


def area_light(name, loc, at, energy, color=(1, 1, 1), size=2.0, shadow=True):
    L = bpy.data.lights.new(name, "AREA"); L.energy = energy; L.color = color; L.size = size
    try: L.use_shadow = shadow
    except Exception: pass
    L.volume_factor = 0.0; L.specular_factor = 0.0 if size < 2.0 else 0.15
    o = bpy.data.objects.new(name, L); bpy.context.scene.collection.objects.link(o); o.location = loc; _aim(o, at)
    return o


def spot_light(name, loc, at, energy, color=(1, 1, 1), angle=40, blend=0.4, radius=0.1):
    L = bpy.data.lights.new(name, "SPOT"); L.energy = energy; L.color = color; L.spot_size = math.radians(angle); L.spot_blend = blend
    L.shadow_soft_size = radius
    o = bpy.data.objects.new(name, L); bpy.context.scene.collection.objects.link(o); o.location = loc; _aim(o, at)
    return o


def point_light(name, loc, energy, color=(1, 1, 1), radius=0.1):
    L = bpy.data.lights.new(name, "POINT"); L.energy = energy; L.color = color; L.shadow_soft_size = radius
    o = bpy.data.objects.new(name, L); bpy.context.scene.collection.objects.link(o); o.location = loc
    return o


def sun(name, rot_deg, energy, color=(1, 1, 1), angle=2.0):
    L = bpy.data.lights.new(name, "SUN"); L.energy = energy; L.color = color; L.angle = math.radians(angle)
    o = bpy.data.objects.new(name, L); bpy.context.scene.collection.objects.link(o); o.rotation_euler = [math.radians(a) for a in rot_deg]
    return o


def three_point(at, key_col=(1, 0.88, 0.75), rim_a=(1, 0.5, 0.3), rim_b=(0.4, 0.6, 1), k=1.0, scale=1.0):
    at = Vector(at)
    area_light("key", at + Vector((3, -4, 3)) * scale, at, 700 * k * scale * scale, key_col, 2.5 * scale)
    area_light("rimA", at + Vector((-3, 3, 3)) * scale, at, 1400 * k * scale * scale, rim_a, 1.2 * scale)
    area_light("rimB", at + Vector((3.5, 3, 2.2)) * scale, at, 1100 * k * scale * scale, rim_b, 1.2 * scale)
    area_light("fill", at + Vector((-2, -4, 0.6)) * scale, at, 120 * k * scale * scale, (0.6, 0.65, 0.8), 4 * scale, shadow=False)


class Cam:
    def __init__(self, lens=35, fstop=2.8, sensor=36):
        c = bpy.data.cameras.new("cam"); c.lens = lens; c.sensor_width = sensor
        c.dof.use_dof = True; c.dof.aperture_fstop = fstop; c.clip_start = 0.05; c.clip_end = 400
        self.o = bpy.data.objects.new("cam", c); bpy.context.scene.collection.objects.link(self.o); bpy.context.scene.camera = self.o
        self.target = bpy.data.objects.new("cam_target", None); bpy.context.scene.collection.objects.link(self.target)
        t = self.o.constraints.new("TRACK_TO"); t.target = self.target; t.track_axis = "TRACK_NEGATIVE_Z"; t.up_axis = "UP_Y"
        c.dof.focus_object = self.target

    def key(self, frame, pos, look, lens=None, roll=0.0, interp="BEZIER"):
        self.o.location = pos; self.o.keyframe_insert("location", frame=frame)
        self.target.location = look; self.target.keyframe_insert("location", frame=frame)
        if lens: self.o.data.lens = lens; self.o.data.keyframe_insert("lens", frame=frame)
        self.o.rotation_euler = (0, 0, 0)
        for ob in (self.o, self.target, self.o.data):
            ad = ob.animation_data
            if ad and ad.action:
                for fc in _fcurves(ad.action):
                    for kp in fc.keyframe_points: kp.interpolation = interp

    def shake(self, frame0, frame1, amount=0.02, freq=0.35):
        """Hand-held drift / impact shake via noise modifiers on the camera location."""
        ad = self.o.animation_data
        if not ad or not ad.action: return
        for fc in _fcurves(ad.action):
            mod = fc.modifiers.new("NOISE"); mod.scale = 1.0 / max(0.01, freq) ; mod.strength = amount; mod.phase = fc.array_index * 13.7
            mod.use_restricted_range = True; mod.frame_start = frame0; mod.frame_end = frame1; mod.blend_in = 3; mod.blend_out = 3


def strip_object_curves(action):
    try:
        bags = [cb for layer in action.layers for strip in layer.strips for cb in strip.channelbags]
    except Exception:
        bags = []
    if bags:
        for cb in bags:
            for fc in list(cb.fcurves):
                if not fc.data_path.startswith("pose.bones"): cb.fcurves.remove(fc)
    else:
        for fc in list(action.fcurves):
            if not fc.data_path.startswith("pose.bones"): action.fcurves.remove(fc)


def _fcurves(action):
    try:
        return list(action.fcurves)
    except Exception:
        out = []
        for layer in action.layers:
            for strip in layer.strips:
                for cb in strip.channelbags: out.extend(cb.fcurves)
        return out


# ------------------------------------------------------------------ effects

def emissive_streak(name, a, b, color, thick=0.05, strength=20):
    a, b = Vector(a), Vector(b)
    d = b - a
    bpy.ops.mesh.primitive_cylinder_add(radius=thick, depth=d.length, location=(a + b) / 2)
    o = bpy.context.object; o.name = name
    o.rotation_euler = d.to_track_quat("Z", "Y").to_euler()
    m = mat_principled(name + "_m", color, 0.5, 0, color, strength); o.data.materials.append(m)
    try: o.visible_shadow = False
    except Exception: pass
    return o


def beam_between(name, arm, bone, target_loc, color, thick=0.012, strength=5):
    """A glowing beam from a bone (her hand) to a point, following the hand as it moves."""
    bpy.ops.mesh.primitive_cylinder_add(vertices=12, radius=thick, depth=1, location=(0, 0, 0))
    o = bpy.context.object; o.name = name
    import mathutils as mu
    o.data.transform(mu.Matrix.Translation((0, 0.5, 0)) @ mu.Matrix.Rotation(math.radians(-90), 4, "X"))
    o.data.materials.append(mat_principled(name + "_m", color, 0.5, 0, color, strength))
    tgt = bpy.data.objects.new(name + "_end", None); bpy.context.scene.collection.objects.link(tgt); tgt.location = target_loc
    c = o.constraints.new("COPY_LOCATION"); c.target = arm; c.subtarget = bone
    st = o.constraints.new("STRETCH_TO"); st.target = tgt; st.rest_length = 1.0; st.volume = "NO_VOLUME"; st.keep_axis = "PLANE_Z"
    try: o.visible_shadow = False
    except Exception: pass
    return o


def particles_sparks(name, emitter_obj, frame0, frame1, count, color, size=0.012, velocity=3.0, gravity=1.0):
    """Hot sparks off an emitter object: small emissive spheres from a particle system."""
    ps_mod = emitter_obj.modifiers.new(name, "PARTICLE_SYSTEM")
    p = ps_mod.particle_system.settings
    p.count = count; p.frame_start = frame0; p.frame_end = frame1; p.lifetime = 12; p.lifetime_random = 0.6
    p.normal_factor = velocity; p.factor_random = velocity * 0.6; p.effector_weights.gravity = gravity
    p.render_type = "OBJECT"
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1, radius=1, location=(0, 0, -50)); dot = bpy.context.object; dot.name = name + "_dot"
    dot.data.materials.append(mat_principled(name + "_dm", color, 0.5, 0, color, 40))
    p.instance_object = dot; p.particle_size = size; p.size_random = 0.5
    return p


def title_text(text, frame_in, frame_out, cam, color=(1, 1, 1), size=0.05, y=-0.3, x=0.0, align="CENTER", emit=6.0, font=None):
    """Words fixed in front of the camera (titles, lower-thirds), fading in and out."""
    cu = bpy.data.curves.new("txt", "FONT"); cu.body = text; cu.align_x = align; cu.size = size
    for fp in (r"C:\Windows\Fonts\impact.ttf", r"C:\Windows\Fonts\arialbi.ttf", r"C:\Windows\Fonts\arialbd.ttf"):
        if os.path.exists(fp): cu.font = bpy.data.fonts.load(fp); break
    cu.extrude = 0.0; cu.offset_x = 0
    o = bpy.data.objects.new("txt_" + text[:10], cu); o["title"] = True; bpy.context.scene.collection.objects.link(o)
    o.parent = cam.o; o.location = (x, y, -1.0)
    # The words sit in the focus plane (so depth of field never blurs them), scaled so x, y and size stay in
    # frame widths: at distance D the frame is D*sensor/lens wide.
    sw = cam.o.data.sensor_width
    def drv(path, i, expr):
        d = o.driver_add(path, i).driver; d.type = "SCRIPTED"
        v = d.variables.new(); v.name = "lens"; v.targets[0].id_type = "CAMERA"; v.targets[0].id = cam.o.data; v.targets[0].data_path = "lens"
        v2 = d.variables.new(); v2.name = "dist"; v2.type = "LOC_DIFF"; v2.targets[0].id = cam.o; v2.targets[1].id = cam.target
        d.expression = expr
    k = f"(dist*0.97*{sw}/lens)"
    drv("location", 0, f"{x}*{k}"); drv("location", 1, f"{y}*{k}"); drv("location", 2, "-dist*0.97")
    for i in range(3): drv("scale", i, k)
    m = bpy.data.materials.new("txt_m"); m.use_nodes = True; nt = m.node_tree
    for n in list(nt.nodes): nt.nodes.remove(n)
    em = nt.nodes.new("ShaderNodeEmission"); em.inputs[0].default_value = (*color, 1); em.inputs[1].default_value = emit
    tr = nt.nodes.new("ShaderNodeBsdfTransparent"); mix = nt.nodes.new("ShaderNodeMixShader"); out = nt.nodes.new("ShaderNodeOutputMaterial")
    nt.links.new(tr.outputs[0], mix.inputs[1]); nt.links.new(em.outputs[0], mix.inputs[2]); nt.links.new(mix.outputs[0], out.inputs[0])
    try: m.blend_method = "BLEND"; m.surface_render_method = "BLENDED"
    except Exception: pass
    fac = mix.inputs[0]
    for f, v in ((frame_in - 1, 0), (frame_in + 6, 1), (frame_out - 6, 1), (frame_out, 0)):
        fac.default_value = v; fac.keyframe_insert("default_value", frame=f)
    o.data.materials.append(m)
    try: o.visible_shadow = False
    except Exception: pass
    return o


def layer_titles():
    """Titles are drawn on top of the picture (a view layer of their own, laid over after the bloom), so a fighter
    standing nearer the camera never covers them and they never pick up the depth-of-field blur."""
    sc = bpy.context.scene
    titles = [o for o in sc.collection.objects if o.get("title")]
    if not titles: return
    cam = sc.camera
    keep = {cam, cam.data and None} | {o for o in sc.collection.objects if o.name == "cam_target"}
    stage = bpy.data.collections.new("Stage"); sc.collection.children.link(stage)
    tcol = bpy.data.collections.new("Titles"); sc.collection.children.link(tcol)
    for o in list(sc.collection.objects):
        if o in keep: continue
        (tcol if o.get("title") else stage).objects.link(o); sc.collection.objects.unlink(o)
    main = sc.view_layers[0]
    main.layer_collection.children["Titles"].exclude = True
    tl = sc.view_layers.new("titles")
    tl.layer_collection.children["Stage"].exclude = True
    sc.render.film_transparent = True
    nt = sc.compositing_node_group if getattr(sc, "compositing_node_group", None) else sc.node_tree
    out = next(n for n in nt.nodes if n.type in ("COMPOSITE", "GROUP_OUTPUT"))
    last = out.inputs[0].links[0].from_socket
    rl2 = nt.nodes.new("CompositorNodeRLayers"); rl2.layer = "titles"
    ov = nt.nodes.new("CompositorNodeAlphaOver")
    nt.links.new(last, ov.inputs["Background"] if "Background" in ov.inputs else ov.inputs[1])
    nt.links.new(rl2.outputs[0], ov.inputs["Foreground"] if "Foreground" in ov.inputs else ov.inputs[2])
    nt.links.new(ov.outputs[0], out.inputs[0])


def render(out_path, frame0, frame1=None, still=False):
    sc = bpy.context.scene
    if not sc.get("layered"):
        layer_titles(); sc["layered"] = True
    if still:
        sc.frame_set(frame0); sc.render.filepath = out_path; sc.render.image_settings.file_format = "JPEG"; sc.render.image_settings.quality = 92
        bpy.ops.render.render(write_still=True)
    else:
        sc.frame_start, sc.frame_end = frame0, frame1
        sc.render.image_settings.file_format = "JPEG"; sc.render.image_settings.quality = 94
        sc.render.filepath = out_path
        bpy.ops.render.render(animation=True)
