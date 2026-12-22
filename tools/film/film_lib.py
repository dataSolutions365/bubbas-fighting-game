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
    "speedzinc": ("Hedgehog", 1.85),
    "dino":      ("Dino", 2.74),
    "phantom":   ("PhantomMask", 1.73),
    "fireking":  ("FireKing", 1.95),
    "chromesea": ("ChromeSea", 1.65),
    "megaton":   ("Megaton", 2.74),
    "icequeen":  ("IceQueen", 1.8),
    "metalzinc": ("MetalZinc", 1.89),
    "aurelius":  ("SirAurelius", 1.95),
}
SWORDS = {"fireking": "FireKing/FireKingSword", "phantom": "PhantomMask/PhantomMaskSword", "aurelius": "SirAurelius/SirAureliusSword"}


# ------------------------------------------------------------------ scene

def reset(engine="eevee", quality="final", res=(1920, 1080)):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    ROSTER.clear()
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
        sc.render.use_overwrite = False; sc.render.use_placeholder = True
        sc.cycles.device = "CPU"
        cy = sc.cycles
        cy.samples = 16 if quality == "draft" else int(os.environ.get("FILM_SAMPLES", 64))
        cy.use_adaptive_sampling = True; cy.adaptive_threshold = 0.05 if quality != "draft" else 0.1; cy.adaptive_min_samples = 12
        if quality != "draft" and os.environ.get("FILM_THRESH"): cy.adaptive_threshold = float(os.environ["FILM_THRESH"])
        cy.use_denoising = True
        for k, v in (("denoiser", "OPENIMAGEDENOISE"), ("denoising_input_passes", "RGB_ALBEDO_NORMAL"), ("denoising_prefilter", "ACCURATE"),
                     ("use_light_tree", True), ("max_bounces", 8), ("diffuse_bounces", 2), ("glossy_bounces", 3), ("transmission_bounces", 6),
                     ("volume_bounces", 0), ("transparent_max_bounces", 8), ("caustics_reflective", False), ("caustics_refractive", False),
                     ("sample_clamp_indirect", 8.0), ("blur_glossy", 1.0), ("volume_step_rate", 2.0), ("volume_max_steps", 256)):
            try: setattr(cy, k, v)
            except Exception: pass
        sc.render.use_persistent_data = True
    else:
        sc.render.engine = "BLENDER_EEVEE"
        e = sc.eevee
        for k, v in (("taa_render_samples", 16 if quality == "draft" else int(os.environ.get("FILM_TAA", "16"))), ("use_raytracing", True), ("use_shadows", True),
                     ("shadow_ray_count", 2), ("shadow_step_count", 8), ("use_volumetric_shadows", True), ("volumetric_tile_size", "4"),
                     ("use_fast_gi", True), ("fast_gi_method", "GLOBAL_ILLUMINATION")):
            try: setattr(e, k, v)
            except Exception: pass
        try:
            e.ray_tracing_options.resolution_scale = os.environ.get("FILM_RT_SCALE", "2")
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
    src = rl.outputs[0]
    fog = sc.get("fog")
    if fog:
        # depth haze from the mist pass: picture -> fog colour with distance
        vl = sc.view_layers[0]; vl.use_pass_mist = True
        ms = sc.world.mist_settings; ms.start = 2.5; ms.depth = 40; ms.falloff = "QUADRATIC"
        col, amt = tuple(fog[:3]), fog[3]
        try: mul = nt.nodes.new("CompositorNodeMath")
        except Exception: mul = nt.nodes.new("ShaderNodeMath")
        mul.operation = "MULTIPLY"; mul.inputs[1].default_value = amt
        nt.links.new(rl.outputs["Mist"], mul.inputs[0])
        try:
            mx = nt.nodes.new("CompositorNodeMixRGB"); mx.inputs[2].default_value = (*col, 1)
            nt.links.new(mul.outputs[0], mx.inputs[0]); nt.links.new(src, mx.inputs[1]); src = mx.outputs[0]
        except Exception:
            mx = nt.nodes.new("ShaderNodeMix"); mx.data_type = "RGBA"; mx.inputs[7].default_value = (*col, 1)
            nt.links.new(mul.outputs[0], mx.inputs["Factor"]); nt.links.new(src, mx.inputs[6]); src = mx.outputs[2]
    nt.links.new(src, g.inputs[0])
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


# Weapon parts that come in as flat colours: (colour, metallic, roughness, wood grain)
# forged steel: dark, scuffed metal (the edges catch the light by reflection)
PROP_LOOKS = {"Steel": ((0.1, 0.1, 0.105), 1.0, 0.48, False), "LightSteel": ((0.22, 0.22, 0.23), 1.0, 0.34, False),
              "DarkWood": ((0.09, 0.045, 0.022), 0.0, 0.55, True), "LightWood": ((0.28, 0.16, 0.08), 0.0, 0.5, True)}


def prop_look(m, b, look):
    col, met, rough, wood = look; nt = m.node_tree; N = nt.nodes; L = nt.links.new
    for i in ("Base Color", "Roughness", "Metallic"):
        for l in list(b.inputs[i].links): nt.links.remove(l)
    tc = N.new("ShaderNodeTexCoord")
    nz = N.new("ShaderNodeTexNoise"); nz.inputs["Scale"].default_value = 60 if not wood else 8; nz.inputs["Detail"].default_value = 8
    L(tc.outputs["Object"], nz.inputs["Vector"])
    if wood:
        wv = N.new("ShaderNodeTexWave"); wv.inputs["Scale"].default_value = 6; wv.inputs["Distortion"].default_value = 6; wv.inputs["Detail"].default_value = 4
        L(tc.outputs["Object"], wv.inputs["Vector"])
        r = N.new("ShaderNodeValToRGB"); e = r.color_ramp.elements
        e[0].color = (*[c * 0.55 for c in col], 1); e[1].color = (*col, 1); L(wv.outputs[1], r.inputs[0]); L(r.outputs[0], b.inputs["Base Color"])
    else:
        b.inputs["Base Color"].default_value = (*col, 1)
    rr = N.new("ShaderNodeMapRange"); rr.inputs["To Min"].default_value = rough * 0.7; rr.inputs["To Max"].default_value = min(1, rough * 1.5)
    L(nz.outputs[0], rr.inputs["Value"]); L(rr.outputs[0], b.inputs["Roughness"])
    b.inputs["Metallic"].default_value = met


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
            if m.name.split(".")[0] in PROP_LOOKS:
                prop_look(m, b, PROP_LOOKS[m.name.split(".")[0]]); continue
            if not b.inputs["Roughness"].is_linked: b.inputs["Roughness"].default_value = 0.55 if folder not in metallic else 0.32
            if not b.inputs["Metallic"].is_linked: b.inputs["Metallic"].default_value = metallic.get(folder, 0.0)
            try: b.inputs["Specular IOR Level"].default_value = 0.5
            except Exception: pass
            if folder == "PhantomMask": phantom_cloth(m, b)
            if not os.environ.get("FILM_NODETAIL"):
                hd_textures(m); micro_detail(m, b, folder)


# --- film-only detail: sharper textures and fine surface relief -----------------------------------------------
HD_DIR = os.path.join(ROOT, ".film_cache", "tex2x")
MICRO = {   # folder: (bump from the colour map, procedural relief, its scale across the UV square, kind)
    "Dino": (0.45, 0.35, 260.0, "scales"), "JackeNelson2": (0.35, 0.3, 700.0, "fur"), "ArmoredGorilla": (0.35, 0.3, 700.0, "fur"),
    "Megaton": (0.3, 0.2, 500.0, "skin"), "SpeedZinc": (0.3, 0.25, 650.0, "fur"), "PhantomMask": (0.35, 0.25, 900.0, "weave"),
    "IceQueen": (0.2, 0.15, 900.0, "weave"), "FireKing": (0.3, 0.2, 500.0, "skin"), "ChromeSea": (0.2, 0.12, 600.0, "skin"),
    "MetalZinc": (0.15, 0.1, 400.0, "metal"), "SirAurelius": (0.15, 0.1, 400.0, "metal"),
}


def _hd_path(path, normal):
    """A 2x copy of a texture: Lanczos up, then a light unsharp mask on colour maps so the painted detail stays
    crisp (normal maps are only resampled, so their vectors stay valid). Made once, kept in .film_cache."""
    import subprocess
    os.makedirs(HD_DIR, exist_ok=True)
    out = os.path.join(HD_DIR, os.path.basename(os.path.dirname(path)) + "_" + os.path.basename(path))
    if not os.path.exists(out):
        vf = "scale=iw*2:ih*2:flags=lanczos" + ("" if normal else ",unsharp=5:5:0.55:5:5:0.0")
        subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", path, "-vf", vf, out], check=False)
    return out if os.path.exists(out) else path


def hd_textures(m):
    for n in m.node_tree.nodes:
        if n.type != "TEX_IMAGE" or not n.image or n.image.get("hd"): continue
        src = bpy.path.abspath(n.image.filepath)
        if not os.path.exists(src) or max(n.image.size) > 2048: continue
        hd = _hd_path(src, "normal" in os.path.basename(src).lower())
        if hd != src:
            n.image.filepath = hd; n.image.reload(); n.image["hd"] = True


def micro_detail(m, b, folder):
    """Fine relief the game can't afford: a bump from the colour map's own painted detail plus a procedural
    pattern by material kind (scales, fur strands, skin pores, cloth weave, brushed metal), on top of the
    model's normal map."""
    if folder not in MICRO or m.get("micro"): return
    nt = m.node_tree; N = nt.nodes; L = nt.links
    col = next((n for n in N if n.type == "TEX_IMAGE" and n.image and "color" in n.image.name.lower()), None)
    k_col, k_pat, scale, kind = MICRO[folder]
    uv = N.new("ShaderNodeTexCoord")
    vec = N.new("ShaderNodeMapping"); vec.inputs["Scale"].default_value = (scale, scale, scale)
    L.new(uv.outputs["UV"], vec.inputs["Vector"])
    if kind == "scales":
        p = N.new("ShaderNodeTexVoronoi"); p.feature = "DISTANCE_TO_EDGE"; L.new(vec.outputs[0], p.inputs["Vector"]); pat = p.outputs["Distance"]
    elif kind == "fur":
        p = N.new("ShaderNodeTexWave"); p.wave_type = "BANDS"; p.inputs["Distortion"].default_value = 6; p.inputs["Detail"].default_value = 8
        L.new(vec.outputs[0], p.inputs["Vector"]); pat = p.outputs["Fac"]
    elif kind == "weave":
        p = N.new("ShaderNodeTexBrick"); p.inputs["Mortar Size"].default_value = 0.08; L.new(vec.outputs[0], p.inputs["Vector"]); pat = p.outputs["Fac"]
    else:
        p = N.new("ShaderNodeTexNoise"); p.inputs["Detail"].default_value = 12; p.inputs["Roughness"].default_value = 0.65
        L.new(vec.outputs[0], p.inputs["Vector"]); pat = p.outputs["Fac"]
    mix = N.new("ShaderNodeMath"); mix.operation = "MULTIPLY_ADD"; mix.inputs[1].default_value = k_pat / max(k_col, 1e-3)
    L.new(pat, mix.inputs[0])
    if col: L.new(col.outputs["Color"], mix.inputs[2])
    else: mix.inputs[2].default_value = 0.5
    bump = N.new("ShaderNodeBump"); bump.inputs["Strength"].default_value = k_col
    try: bump.inputs["Distance"].default_value = 0.004
    except Exception: pass
    L.new(mix.outputs[0], bump.inputs["Height"])
    if b.inputs["Normal"].is_linked: L.new(b.inputs["Normal"].links[0].from_socket, bump.inputs["Normal"])
    L.new(bump.outputs["Normal"], b.inputs["Normal"])
    m["micro"] = True


def phantom_cloth(m, b):
    """The Phantom's texture is near black (1% linear): lift it a little (more in the darks, so the weave, trim
    and mask detail show) and give the cloth a sheen that catches rim light. He stays dark, never a hole."""
    nt = m.node_tree; src = b.inputs["Base Color"].links[0].from_socket if b.inputs["Base Color"].is_linked else None
    if src is None: return
    g = nt.nodes.new("ShaderNodeGamma"); g.inputs["Gamma"].default_value = 0.9
    sc = nt.nodes.new("ShaderNodeVectorMath"); sc.operation = "SCALE"; sc.inputs["Scale"].default_value = 1.2
    nt.links.new(src, g.inputs["Color"]); nt.links.new(g.outputs[0], sc.inputs[0]); nt.links.new(sc.outputs[0], b.inputs["Base Color"])
    b.inputs["Roughness"].default_value = 0.6
    for k, v in (("Sheen Weight", 0.1), ("Sheen Roughness", 0.5), ("Sheen Tint", (0.45, 0.48, 0.55, 1)), ("Coat Weight", 0.0)):
        try: b.inputs[k].default_value = v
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

ROSTER = []   # every fighter built since the last reset (the flow checker reads it)


class Fighter:
    def __init__(self, key, loc=(0, 0, 0), yaw=0.0, height=None, fix=True):
        ROSTER.append(self)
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
        self.fix_report = fix_fighter_mesh(self.meshes, self.arm, height or h) if fix and os.environ.get("FILM_NOFIX") != "1" else {}
        for o in self.objs: o.name = key + "_" + o.name
        self.arm.animation_data_create()
        self.arm.animation_data.action = None
        bpy.context.view_layer.update()
        zs = [(o.matrix_world @ Vector(c)).z for o in self.meshes for c in o.bound_box]
        cur = max(zs) - min(zs)
        k = (height or h) / max(cur, 1e-3)
        self.arm.scale = self.arm.scale * k
        self.height = height or h
        if fix and key in CLOAKED and os.environ.get("FILM_NOFIX") != "1":
            bpy.context.view_layer.update(); cloak_weights(self, **CLOAKED[key])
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
        st.extrapolation = "HOLD_FORWARD"
        st.blend_type = "REPLACE"
        st.use_auto_blend = False
        # (set after auto-blend is off: switching it resets blend_in to 0, which made every clip change a pop)
        # a clip change blends over at least 4 frames; hit reactions snap in over 2 on purpose
        snap = clip.startswith(("Hit", "GuardBlock", "SwordGuard"))
        st.blend_in = max(blend, 2 if snap else 4) if self.tracks else 0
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
        for fc in _fcurves(self.arm.animation_data.action) if self.arm.animation_data.action else []:
            if fc.data_path == "location":
                for kp in fc.keyframe_points:
                    if abs(kp.co.x - frame) < 0.01: kp.interpolation = interp

    def key_yaw(self, frame, yaw):
        self.arm.rotation_euler = (self.base_rot.x, self.base_rot.y, math.radians(yaw))
        self.arm.keyframe_insert("rotation_euler", frame=frame)

    def walk(self, clip, f0, f1, p0, p1, speed=None, blend=6, ease=False):
        """Walk/run in place (the clips have no root motion) while moving from p0 to p1 between f0 and f1. The clip's
        speed is matched to the ground covered (its own stride: how fast a planted foot travels back under the body),
        so the feet don't slide; give speed to force one."""
        d = (Vector(p1) - Vector(p0)); d.z = 0
        if speed is None:
            v = self.stride(clip)
            speed = max(0.4, min(2.5, (d.length / max(1, f1 - f0)) / v)) if v > 1e-4 else 1.0
        n = self.length(clip, speed)
        self.play(clip, f0, speed, blend, repeat=max(1.0, (f1 - f0) / max(1, n)))
        if ease:     # speeds up out of the start and slows into the end (keyed every 2 frames, smoothstep)
            P0, P1 = Vector(p0), Vector(p1)
            for t in range(f0, f1 + 1, 2):
                u = (t - f0) / max(1, f1 - f0); u = u * u * (3 - 2 * u); self.key_loc(t, P0.lerp(P1, u), "LINEAR")
            self.key_loc(f1, p1, "LINEAR")
        else:
            self.key_loc(f0, p0, "LINEAR"); self.key_loc(f1, p1, "LINEAR")
        return speed

    def stride(self, clip):
        """Ground speed of the clip at speed 1 (m per frame): the planted foot's backward speed, measured once."""
        if not hasattr(self, "_strides"): self._strides = {}
        if clip in self._strides: return self._strides[clip]
        a = self.actions.get(clip); ad = self.arm.animation_data
        if a is None: return 0.0
        mute = [(t, t.mute) for t in ad.nla_tracks]
        for t, _ in mute: t.mute = True
        old = ad.action; ad.action = a
        try:
            if a.slots: ad.action_slot = a.slots[0]
        except Exception: pass
        f0, f1 = [int(x) for x in a.frame_range]; sc = bpy.context.scene; keep = sc.frame_current
        loc, rot = self.arm.location.copy(), self.arm.rotation_euler.copy(); dl = self.arm.delta_location.copy()
        feet = [self.find_bone(s + "Foot") for s in ("Left", "Right")]
        speeds = []; prev = None
        for t in range(f0, f1 + 1):
            sc.frame_set(t)
            cur = [(self.arm.matrix_world @ pb.head) - self.arm.matrix_world.translation for pb in feet if pb]
            if prev:
                for c, p_ in zip(cur, prev):
                    low = min(c.z, p_.z)
                    mv = (c - p_); mv.z = 0
                    speeds.append((low, mv.length))
            prev = cur
        ad.action = old
        for t, m in mute: t.mute = m
        sc.frame_set(keep)
        if not speeds: self._strides[clip] = 0.0; return 0.0
        zmin = min(s[0] for s in speeds)
        planted = sorted(v for z, v in speeds if z < zmin + 0.03)
        v = planted[len(planted) // 2] if planted else 0.0
        self._strides[clip] = v
        print("STRIDE", self.key, clip, round(v * 100, 2), "cm/frame", flush=True)
        return v

    def _bend_quat(self, bone, deg, want):
        """A rotation of `bone` about its own X axis by deg degrees, with the sign chosen so the bone's tail
        moves toward `want` (a world direction): the rigs differ in which way X points."""
        pb = self.find_bone(bone)
        if pb is None: return None, None
        rm = pb.rotation_mode; pb.rotation_mode = "QUATERNION"; old = pb.rotation_quaternion.copy()
        bpy.context.view_layer.update(); t0 = self.arm.matrix_world @ pb.tail
        q = Quaternion((1, 0, 0), math.radians(abs(deg)))
        pb.rotation_quaternion = q; bpy.context.view_layer.update(); t1 = self.arm.matrix_world @ pb.tail
        pb.rotation_quaternion = old; pb.rotation_mode = rm; bpy.context.view_layer.update()
        if (t1 - t0).dot(Vector(want)) < 0: q = Quaternion((1, 0, 0), -math.radians(abs(deg)))
        return pb, q

    def float_legs(self, f0, f1, knee=14.0, hip=8.0, toe=28.0, blend=8, upright=False):
        """Floating legs over whatever the clips below are doing: legs together and nearly straight (the rest
        pose), knees softly bent, toes pointed, hips level. A REPLACE layer on top of the leg bones only, so the
        arms, spine and head keep the clip's motion. Call after all play() calls (it must be the top track)."""
        sc = bpy.context.scene; keep = sc.frame_current; sc.frame_set(f0)
        for tr in self.arm.animation_data.nla_tracks: tr.mute = True   # measure bends from the rest pose
        bpy.context.view_layer.update()
        yaw = self.arm.rotation_euler.z
        fwd = Vector((math.cos(yaw), math.sin(yaw), 0))   # placeholder, refined below from the feet
        lf, lt = self.find_bone("LeftFoot"), self.find_bone("LeftToeBase")
        if lf and lt:
            d = (self.arm.matrix_world @ lt.head) - (self.arm.matrix_world @ lf.head); d.z = 0
            if d.length > 1e-4: fwd = d.normalized()
        down = Vector((0, 0, -1))
        poses = []
        for side in ("Left", "Right"):
            poses.append(self._bend_quat(side + "UpLeg", hip, fwd))      # thigh a little forward
            poses.append(self._bend_quat(side + "Leg", knee, -fwd))      # shin back: a soft knee
            poses.append(self._bend_quat(side + "Foot", toe, down))      # toes pointed down
        for tr in self.arm.animation_data.nla_tracks: tr.mute = False
        ad = self.arm.animation_data; held = ad.action
        act = bpy.data.actions.new(self.key + "_float"); ad.action = act
        hips = self.find_bone("Hips")
        for fr in (f0, f1):
            for pb, q in poses:
                if pb is None: continue
                pb.rotation_mode = "QUATERNION"; pb.rotation_quaternion = q
                pb.keyframe_insert("rotation_quaternion", frame=fr)
            if hips:   # hips level and at their rest height (the clips crouch)
                hips.rotation_mode = "QUATERNION"; hips.rotation_quaternion = Quaternion()
                hips.keyframe_insert("rotation_quaternion", frame=fr)
                hips.location = (0, 0, 0); hips.keyframe_insert("location", frame=fr)
            if upright:
                for n in ("Spine", "Spine1"):
                    pb = self.find_bone(n)
                    if pb: pb.rotation_mode = "QUATERNION"; pb.rotation_quaternion = Quaternion(); pb.keyframe_insert("rotation_quaternion", frame=fr)
        ad.action = held
        tr = ad.nla_tracks.new(); tr.name = "float_legs"
        st = tr.strips.new("float", int(f0), act)
        try:
            if act.slots: st.action_slot = act.slots[0]
        except Exception: pass
        st.blend_type = "REPLACE"; st.extrapolation = "NOTHING"; st.use_auto_blend = False
        st.blend_in = blend; st.blend_out = blend
        sc.frame_set(keep)
        return st

    def hover(self, f0, f1, p0, p1, height=0.4, bob=0.03, period=40, ease=True):
        """Glide from p0 to p1 (ground points) floating `height` above the ground with a slow bob."""
        p0, p1 = Vector(p0), Vector(p1)
        n = max(2, int((f1 - f0) / 4))
        for i in range(n + 1):
            t = i / n; fr = f0 + (f1 - f0) * t
            u = t * t * (3 - 2 * t) if ease else t
            p = p0.lerp(p1, u); p.z = p0.z + height + bob * math.sin(2 * math.pi * (fr - f0) / period)
            self.key_loc(int(round(fr)), p, "BEZIER")

    def turn(self, f0, f1, yaw0, yaw1):
        self.key_yaw(f0, yaw0); self.key_yaw(f1, yaw1)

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
    "pit":     ("fight_pit.jpg", 0.38, (0.05, 0.045, 0.04), 0.55, False, (0.05, 0.045, 0.04), 0.02),
    "factory": ("robot_factory.jpg", 0.38, (0.08, 0.085, 0.095), 0.2, True, (0.03, 0.03, 0.045), 0.015),
    "shrine":  ("shrine.jpg", 0.34, (0.035, 0.04, 0.05), 0.3, True, (0.04, 0.05, 0.09), 0.015),
    "castle":  ("castle_tournament.jpg", 0.45, (0.17, 0.13, 0.085), 0.8, False, (0.25, 0.22, 0.18), 0.006),
    "volcano": ("volcano.jpg", 0.6, (0.035, 0.03, 0.028), 0.75, False, (0.2, 0.07, 0.03), 0.015),
    "temple":  ("jungle_temple.jpg", 0.4, (0.045, 0.045, 0.032), 0.85, False, (0.2, 0.18, 0.12), 0.008),
}


# How each set's ground is worn: stains, scorch marks, cracks, wet patches (0-1), grain size.
FLOORS = {
    "alley":   dict(stains=0.5, scorch=0.0, cracks=0.5, wet=0.8, dirt=(0.07, 0.065, 0.06)),
    "pit":     dict(stains=0.9, scorch=0.5, cracks=0.6, wet=0.45, dirt=(0.06, 0.05, 0.04)),
    "factory": dict(stains=0.7, scorch=0.25, cracks=0.3, wet=0.5, dirt=(0.05, 0.045, 0.04)),
    "shrine":  dict(stains=0.3, scorch=0.0, cracks=0.6, wet=0.85, dirt=(0.04, 0.045, 0.05)),
    "castle":  dict(stains=0.5, scorch=0.0, cracks=0.2, wet=0.1, dirt=(0.2, 0.15, 0.09)),
    "volcano": dict(stains=0.6, scorch=0.9, cracks=1.0, wet=0.0, dirt=(0.06, 0.045, 0.04), lava=1.0, crack_scale=0.9, spec=0.06),
    "temple":  dict(stains=0.9, scorch=0.0, cracks=1.0, wet=0.15, dirt=(0.03, 0.07, 0.02), crack_scale=1.1, spec=0.1),
}

# The ground's shape: flat where the fighters stand, then rising unevenly toward the backdrop so there is no
# straight seam where floor meets picture, with loose rocks scattered out there (count, colour, size).
GROUNDS = {
    "volcano": dict(flat=5.5, rim=2.2, bumps=0.35, rocks=70, rock_col=(0.03, 0.026, 0.024), rock_size=(0.25, 1.6)),
    "temple":  dict(flat=6.0, rim=1.4, bumps=0.25, rocks=40, rock_col=(0.09, 0.09, 0.07), rock_size=(0.2, 1.1)),
    "pit":     dict(flat=7.0, rim=0.25, bumps=0.06, rocks=0),
    "castle":  dict(flat=7.0, rim=0.6, bumps=0.12, rocks=0),
}


def floor_material(kind, base, rough, wet_set, stains=0.5, scorch=0.0, cracks=0.4, wet=0.3, dirt=(0.1, 0.08, 0.06), lava=0.0, crack_scale=1.6, spec=None):
    """Worn ground: concrete/stone/earth with blotchy stains, scorch marks, a crack network, grain, and wet
    patches that go dark and glossy. Everything in world metres, so it reads at any distance."""
    m = bpy.data.materials.new(kind + "_floor"); m.use_nodes = True; nt = m.node_tree; N = nt.nodes; L = nt.links.new
    b = N["Principled BSDF"]
    tc = N.new("ShaderNodeTexCoord")
    def noise(scale, detail=6, rough_=0.55, dist=0.0):
        n = N.new("ShaderNodeTexNoise"); n.inputs["Scale"].default_value = scale; n.inputs["Detail"].default_value = detail
        n.inputs["Roughness"].default_value = rough_; n.inputs["Distortion"].default_value = dist; L(tc.outputs["Object"], n.inputs["Vector"]); return n
    def ramp(src, p0, c0, p1, c1):
        r = N.new("ShaderNodeValToRGB"); e = r.color_ramp.elements
        e[0].position, e[0].color, e[1].position, e[1].color = p0, (*c0, 1) if len(c0) == 3 else c0, p1, (*c1, 1) if len(c1) == 3 else c1
        L(src, r.inputs[0]); return r
    def mix(a, b_, fac, blend="MIX"):
        mx = N.new("ShaderNodeMix"); mx.data_type = "RGBA"; mx.blend_type = blend; mx.clamp_result = True
        L(fac, mx.inputs["Factor"]) if not isinstance(fac, float) else None
        if isinstance(fac, float): mx.inputs["Factor"].default_value = fac
        L(a, mx.inputs[6]) if not isinstance(a, tuple) else None
        if isinstance(a, tuple): mx.inputs[6].default_value = (*a, 1)
        L(b_, mx.inputs[7]) if not isinstance(b_, tuple) else None
        if isinstance(b_, tuple): mx.inputs[7].default_value = (*b_, 1)
        return mx.outputs[2]
    # base: two tones of the ground, broken up at metre scale, plus fine grain
    lo = tuple(c * 0.4 for c in base); hi = tuple(min(1, c * 1.2 + d * 0.4) for c, d in zip(base, dirt))
    col = ramp(noise(0.35, 8, 0.6, 0.4).outputs[0], 0.3, lo, 0.7, hi).outputs[0]
    grain = ramp(noise(55, 4).outputs[0], 0.35, (0.82, 0.82, 0.82), 0.65, (1.08, 1.08, 1.08)).outputs[0]
    col = mix(col, grain, 1.0, "MULTIPLY")
    # dirt drifts: earthy colour in the low spots
    col = mix(col, dirt, ramp(noise(0.9, 10, 0.7, 1.2).outputs[0], 0.5, (0, 0, 0), 0.75, (0.65 * stains, 0, 0)).outputs[0])
    # stains: dark blotches (oil, blood, old spills)
    st = N.new("ShaderNodeTexVoronoi"); st.inputs["Scale"].default_value = 0.8; st.inputs["Randomness"].default_value = 1
    warp = noise(1.5, 4, 0.5); vm = N.new("ShaderNodeVectorMath"); vm.operation = "ADD"; L(tc.outputs["Object"], vm.inputs[0]); L(warp.outputs[1], vm.inputs[1])
    L(vm.outputs[0], st.inputs["Vector"])
    stain = ramp(st.outputs["Distance"], 0.1, (0.75 * stains, 0, 0), 0.3, (0, 0, 0)).outputs[0]
    col = mix(col, (0.025, 0.02, 0.018), stain)
    # scorch: black soot rings
    if scorch > 0:
        sc_ = ramp(noise(0.45, 6, 0.6, 2.0).outputs[0], 0.62, (0, 0, 0), 0.72, (0.85 * scorch, 0, 0)).outputs[0]
        col = mix(col, (0.008, 0.007, 0.006), sc_)
    # cracks: a thin dark network
    cr = N.new("ShaderNodeTexVoronoi"); cr.feature = "DISTANCE_TO_EDGE"; cr.inputs["Scale"].default_value = crack_scale
    vm2 = N.new("ShaderNodeVectorMath"); vm2.operation = "ADD"; L(tc.outputs["Object"], vm2.inputs[0]); L(noise(3, 5).outputs[1], vm2.inputs[1])
    L(vm2.outputs[0], cr.inputs["Vector"])
    crack = ramp(cr.outputs["Distance"], 0.0, (cracks, 0, 0), 0.02, (0, 0, 0)).outputs[0]
    col = mix(col, (0.01, 0.01, 0.01), crack)
    # wet patches: darker and glossy
    wv = wet if wet_set or wet > 0 else 0
    wmask = ramp(noise(0.25, 5, 0.5, 0.6).outputs[0], 0.62 - 0.3 * wv, (0, 0, 0), 0.68 - 0.3 * wv, (1, 1, 1)).outputs[0]
    col = mix(col, mix(col, (0.45, 0.45, 0.45), 1.0, "MULTIPLY"), wmask)
    L(col, b.inputs["Base Color"])
    if spec is not None:
        # dry dusty ground hardly mirrors anything: at a low camera angle the default sheen turned the whole
        # floor into a copy of the bright sky. Wet patches keep a proper reflection.
        sm = N.new("ShaderNodeMapRange"); sm.inputs["To Min"].default_value = spec; sm.inputs["To Max"].default_value = 0.5
        sp_ = N.new("ShaderNodeSeparateColor"); L(wmask, sp_.inputs[0]); L(sp_.outputs[0], sm.inputs["Value"])
        L(sm.outputs[0], b.inputs["Specular IOR Level"])
    if lava > 0:
        # molten rock showing through the cracks: a wider glowing seam, hottest in the middle
        # thin seams, and only some of the cracks run hot (the rest are cold black rock)
        glow = ramp(cr.outputs["Distance"], 0.0, (1.0, 0.3, 0.035), 0.012, (0, 0, 0)).outputs[0]
        flick = ramp(noise(0.5, 4).outputs[0], 0.55, (0, 0, 0), 0.68, (1, 1, 1)).outputs[0]
        L(mix(glow, flick, 1.0, "MULTIPLY"), b.inputs["Emission Color"]); b.inputs["Emission Strength"].default_value = 3.0 * lava
    rmap = N.new("ShaderNodeMapRange"); rmap.inputs["To Min"].default_value = max(rough, 0.45); rmap.inputs["To Max"].default_value = 0.04
    sep = N.new("ShaderNodeSeparateColor"); L(wmask, sep.inputs[0]); L(sep.outputs[0], rmap.inputs["Value"]); L(rmap.outputs[0], b.inputs["Roughness"])
    # relief: grain plus cracks cut in (flattened where wet)
    hb = N.new("ShaderNodeMath"); hb.operation = "SUBTRACT"; L(noise(30, 8).outputs[0], hb.inputs[0]); sep2 = N.new("ShaderNodeSeparateColor"); L(crack, sep2.inputs[0]); L(sep2.outputs[0], hb.inputs[1])
    bump = N.new("ShaderNodeBump"); bump.inputs["Strength"].default_value = 0.35; bump.inputs["Distance"].default_value = 0.02
    L(hb.outputs[0], bump.inputs["Height"]); L(bump.outputs[0], b.inputs["Normal"])
    return m


def ground_mesh(kind, R, flat=8.0, rim=0.0, bumps=0.0, rocks=0, rock_col=(0.05, 0.05, 0.05), rock_size=(0.2, 1.0)):
    """The floor disc: exactly flat inside `flat` metres (feet stay on it), then rolling up to `rim` metres at the
    edge with uneven bumps, so it meets the backdrop along a broken line instead of a ruler-straight seam."""
    import random
    from mathutils import noise as mnoise
    rnd = random.Random(hash(kind) & 0xffff)
    bm = bmesh.new(); segs = 160
    radii = [0.0] + [r * 0.25 for r in range(1, int(flat / 0.25) + 1)]
    r = radii[-1]
    while r < R: r = min(R, r + 0.35); radii.append(r)
    rows = []
    for ri, rr in enumerate(radii):
        row = []
        for i in range(segs if rr > 0 else 1):
            a = 2 * math.pi * i / segs; x, y = math.cos(a) * rr, math.sin(a) * rr
            t = max(0.0, (rr - flat) / max(0.01, R - flat))
            z = 0.0
            if t > 0:
                n = mnoise.noise(Vector((x * 0.18, y * 0.18, 3.7))) * 0.5 + mnoise.noise(Vector((x * 0.6, y * 0.6, 9.1))) * 0.25
                z = rim * (t ** 1.6) * (0.75 + 0.6 * n) + bumps * min(1.0, t * 4) * n
            row.append(bm.verts.new((x, y, z)))
        rows.append(row)
    for ri in range(1, len(rows)):
        a_, b_ = rows[ri - 1], rows[ri]
        for i in range(segs):
            j = (i + 1) % segs
            if len(a_) == 1: bm.faces.new((a_[0], b_[i], b_[j]))
            else: bm.faces.new((a_[i], b_[i], b_[j], a_[j]))
    me = bpy.data.meshes.new(kind + "_floor"); bm.to_mesh(me); bm.free()
    for poly in me.polygons: poly.use_smooth = True
    fl = bpy.data.objects.new(kind + "_floor", me); bpy.context.scene.collection.objects.link(fl)
    if rocks:
        rm = bpy.data.materials.new(kind + "_rock"); rm.use_nodes = True; rnt = rm.node_tree; rb = rnt.nodes["Principled BSDF"]
        rtc = rnt.nodes.new("ShaderNodeTexCoord"); rn = rnt.nodes.new("ShaderNodeTexNoise"); rn.inputs["Scale"].default_value = 4; rn.inputs["Detail"].default_value = 10
        rnt.links.new(rtc.outputs["Object"], rn.inputs["Vector"])
        rr_ = rnt.nodes.new("ShaderNodeValToRGB"); e = rr_.color_ramp.elements
        e[0].position, e[0].color = 0.35, (*[c * 0.5 for c in rock_col], 1); e[1].position, e[1].color = 0.7, (*[min(1, c * 1.8) for c in rock_col], 1)
        rnt.links.new(rn.outputs[0], rr_.inputs[0]); rnt.links.new(rr_.outputs[0], rb.inputs["Base Color"]); rb.inputs["Roughness"].default_value = 0.85
        bp = rnt.nodes.new("ShaderNodeBump"); bp.inputs["Strength"].default_value = 0.6; rnt.links.new(rn.outputs[0], bp.inputs["Height"]); rnt.links.new(bp.outputs[0], rb.inputs["Normal"])
        for k in range(rocks):
            # most out on the rising ground near the backdrop, a few closer in (never where the fighters stand)
            rr = rnd.uniform(flat + 1.5, R * 0.97) if k % 5 else rnd.uniform(flat * 0.8 + 1.0, flat + 4)
            a = rnd.uniform(0, 2 * math.pi)
            # keep the camera side (−Y, in front of the fighters) clear close in
            x, y = math.cos(a) * rr, math.sin(a) * rr
            if y < 0 and rr < flat + 6: continue
            t = max(0.0, (rr - flat) / max(0.01, R - flat))
            n = mnoise.noise(Vector((x * 0.18, y * 0.18, 3.7))) * 0.5 + mnoise.noise(Vector((x * 0.6, y * 0.6, 9.1))) * 0.25
            z = rim * (t ** 1.6) * (0.75 + 0.6 * n) + bumps * min(1.0, t * 4) * n
            sz = rnd.uniform(*rock_size) * (0.5 + t)
            bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=3, radius=1, location=(x, y, z - sz * 0.25))
            ro = bpy.context.object; ro.name = "rock"
            ro.scale = (sz * rnd.uniform(0.8, 1.4), sz * rnd.uniform(0.8, 1.4), sz * rnd.uniform(0.45, 0.8))
            ro.rotation_euler = (rnd.uniform(-0.3, 0.3), rnd.uniform(-0.3, 0.3), rnd.uniform(0, 6.3))
            for v in ro.data.vertices:
                v.co += v.co.normalized() * (mnoise.noise(v.co * 1.7 + Vector((k, k * 0.3, 0))) * 0.35)
            for poly in ro.data.polygons: poly.use_smooth = False
            ro.data.materials.append(rm)
    return fl


def build_set(kind, exposure=1.0, radius=26.0, fog=True, tall=1.0):
    pic, horizon, floor_col, rough, wet, fogc, dens = SETS[kind]
    # The picture on a big curved wall behind the action (the far view), lit by itself.
    img = bpy.data.images.load(os.path.join(RES, "Backdrops", pic))
    aspect = img.size[0] / max(1, img.size[1])
    arc = math.radians(150)
    width = radius * arc; height = width / aspect * 0.55 * 1.8 * tall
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
            loop[uvl].uv = (col / segs, 1.0 + 1.0 if row == 2 else row)
    me = bpy.data.meshes.new(kind + "_wall"); bm.to_mesh(me); bm.free()
    wall = bpy.data.objects.new(kind + "_wall", me); bpy.context.scene.collection.objects.link(wall)
    m = bpy.data.materials.new(kind + "_picture"); m.use_nodes = True; nt = m.node_tree
    for n in list(nt.nodes): nt.nodes.remove(n)
    tex = nt.nodes.new("ShaderNodeTexImage"); tex.image = img; tex.extension = "EXTEND"
    em = nt.nodes.new("ShaderNodeEmission"); em.inputs[1].default_value = exposure
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    # above the picture: its top rows' average colour, blended in over a short height (no smeared streaks)
    import numpy as np
    px = np.empty(img.size[0] * img.size[1] * 4, dtype=np.float32); img.pixels.foreach_get(px)
    px = px.reshape(img.size[1], img.size[0], 4); top = px[-max(2, img.size[1] // 30):, :, :3].reshape(-1, 3).mean(0) * 0.6
    uv = nt.nodes.new("ShaderNodeUVMap"); sp = nt.nodes.new("ShaderNodeSeparateXYZ"); nt.links.new(uv.outputs[0], sp.inputs[0])
    fac = nt.nodes.new("ShaderNodeMapRange"); fac.inputs["From Min"].default_value = 1.0; fac.inputs["From Max"].default_value = 1.03
    fac.interpolation_type = "SMOOTHSTEP"; nt.links.new(sp.outputs[1], fac.inputs["Value"])
    mx = nt.nodes.new("ShaderNodeMix"); mx.data_type = "RGBA"; mx.inputs[7].default_value = (*top, 1)
    nt.links.new(fac.outputs[0], mx.inputs["Factor"]); nt.links.new(tex.outputs[0], mx.inputs[6])
    nt.links.new(mx.outputs[2], em.inputs[0]); nt.links.new(em.outputs[0], out.inputs[0])
    wall.data.materials.append(m)
    try: wall.visible_shadow = False
    except Exception: pass
    # The floor: a wide disc of worn ground (see floor_material) that runs out to the picture's own ground.
    fl = ground_mesh(kind, radius * 0.98, **GROUNDS.get(kind, {}))
    fl.data.materials.append(floor_material(kind, floor_col, rough, wet, **FLOORS.get(kind, {})))
    w = bpy.context.scene.world.node_tree.nodes["Background"]; w.inputs[0].default_value = (*fogc, 1); w.inputs[1].default_value = 1.0
    if fog and dens > 0 and bpy.context.scene.render.engine == "CYCLES":
        # Cycles: a set-wide volume costs minutes a frame here, so the air's depth haze is laid on in the
        # compositor from the mist pass instead (glare() reads this); local smoke and vapour stay real volumes.
        bpy.context.scene["fog"] = (*[min(1, c * 3 + 0.04) for c in fogc], min(0.55, dens * 14))
    elif fog and dens > 0:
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
    try:
        import arena3d; arena3d.dress(kind, fl)
    except Exception as ex: print("ARENA3D failed", kind, ex)
    return wall, fl


# ------------------------------------------------------------------ lights and camera

def _aim(o, at):
    d = Vector(at) - o.location
    o.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()


def area_light(name, loc, at, energy, color=(1, 1, 1), size=2.0, shadow=True, spec=0.0):
    L = bpy.data.lights.new(name, "AREA"); L.energy = energy; L.color = color; L.size = size
    try: L.use_shadow = shadow
    except Exception: pass
    L.volume_factor = 0.0; L.specular_factor = spec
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

def _emitter(name, loc, size, rot=(0, 0, 0)):
    bpy.ops.mesh.primitive_plane_add(size=1, location=loc, rotation=rot); e = bpy.context.object; e.name = name
    e.scale = (size[0], size[1], 1); e.show_instancer_for_render = False
    return e


def rain_anim(f0=-40, f1=400, area=(22, 18), center=(0, 6), rate=900, top=9):
    """Falling rain: thin bright streaks from a plane above the set, aligned to their fall (motion-blurred in the final)."""
    e = _emitter("rain_src", (center[0], center[1], top), area, (math.pi, 0, 0))
    ps = e.modifiers.new("rain", "PARTICLE_SYSTEM").particle_system.settings
    ps.count = int(rate * (f1 - f0) / 30); ps.frame_start = f0; ps.frame_end = f1; ps.lifetime = 34; ps.emit_from = "FACE"
    ps.normal_factor = 9.0; ps.factor_random = 1.0; ps.effector_weights.gravity = 0.4
    ps.render_type = "OBJECT"; ps.use_rotations = True; ps.rotation_mode = "VEL"; ps.particle_size = 1; ps.size_random = 0.4
    bpy.ops.mesh.primitive_cylinder_add(vertices=4, radius=0.0012, depth=0.22, location=(0, 0, -60), rotation=(0, math.pi / 2, 0))
    d = bpy.context.object; d.name = "raindrop"; bpy.ops.object.transform_apply(location=False, rotation=True, scale=False)
    d.data.materials.append(mat_principled("rain", (0.8, 0.85, 1.0), 0.1, 0, (0.75, 0.82, 1.0), 0.6))
    ps.instance_object = d
    return e


def dust_motes(center=(0, 1, 1.5), size=(8, 6, 3), count=1500, color=(1, 0.85, 0.65)):
    """Dust hanging in the light: tiny specks drifting slowly (they catch the lamps)."""
    bpy.ops.mesh.primitive_cube_add(size=1, location=center); e = bpy.context.object; e.name = "dust_src"; e.scale = size
    e.show_instancer_for_render = False; e.display_type = "WIRE"
    ps = e.modifiers.new("dust", "PARTICLE_SYSTEM").particle_system.settings
    ps.count = count; ps.frame_start = -200; ps.frame_end = -199; ps.lifetime = 2000; ps.emit_from = "VOLUME"
    ps.normal_factor = 0; ps.effector_weights.gravity = 0; ps.brownian_factor = 0.04
    ps.render_type = "OBJECT"; ps.particle_size = 1; ps.size_random = 0.7
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1, radius=0.003, location=(0, 0, -60)); d = bpy.context.object; d.name = "mote"
    d.data.materials.append(mat_principled("mote", color, 0.6, 0, color, 1.5)); ps.instance_object = d
    return e


def burst(loc, f, size=1.5, color=(0.5, 0.45, 0.4), density=0.8, life=45):
    """A dust/smoke burst on impact: grows and thins out."""
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=3, radius=1, location=loc); o = bpy.context.object; o.name = "burst"
    m = bpy.data.materials.new("burst"); m.use_nodes = True; nt = m.node_tree
    for n in list(nt.nodes): nt.nodes.remove(n)
    tc = nt.nodes.new("ShaderNodeTexCoord"); nz = nt.nodes.new("ShaderNodeTexNoise"); nz.inputs["Scale"].default_value = 3; nz.inputs["Detail"].default_value = 10
    gr = nt.nodes.new("ShaderNodeTexGradient"); gr.gradient_type = "SPHERICAL"
    mul = nt.nodes.new("ShaderNodeMath"); mul.operation = "MULTIPLY"
    rp = nt.nodes.new("ShaderNodeValToRGB"); rp.color_ramp.elements[0].position = 0.25; rp.color_ramp.elements[1].position = 0.55
    dm = nt.nodes.new("ShaderNodeMath"); dm.operation = "MULTIPLY"
    pv = nt.nodes.new("ShaderNodeVolumePrincipled"); pv.inputs["Color"].default_value = (*color, 1)
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    L = nt.links.new
    L(tc.outputs["Object"], nz.inputs["Vector"]); L(tc.outputs["Object"], gr.inputs["Vector"]); L(nz.outputs[0], mul.inputs[0]); L(gr.outputs[0], mul.inputs[1])
    L(mul.outputs[0], rp.inputs[0]); L(rp.outputs[0], dm.inputs[0]); L(dm.outputs[0], pv.inputs["Density"]); L(pv.outputs[0], out.inputs["Volume"])
    o.data.materials.append(m)
    for fr, d, sc in ((f - 1, 0, 0.1), (f, density, 0.25), (f + 8, density * 0.7, 0.75), (f + life, 0, 1.0)):
        dm.inputs[1].default_value = d; dm.inputs[1].keyframe_insert("default_value", frame=fr)
        o.scale = (size * sc, size * sc, size * sc * 0.45); o.keyframe_insert("scale", frame=fr)
    return o


def light_key(obj, keys):
    for f, e in keys:
        obj.data.energy = e; obj.data.keyframe_insert("energy", frame=f)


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


GOLD = (1.0, 0.604, 0.107)   # the home screen's gold, #FFCC5C, in linear light
TITLE_FONTS = (r"C:\Windows\Fonts\ariblk.ttf", r"C:\Windows\Fonts\arialbd.ttf", r"C:\Windows\Fonts\impact.ttf")


def _title_material(name, style, color, emit, frame_in, frame_out):
    """Flat, unlit title colour (drawn over the picture). gold: the game's gold with a metallic sheen, a bright
    band across the letters and a highlight that sweeps over them; outline: near-black; else the given colour."""
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree; N = nt.nodes; Ln = nt.links.new
    for n in list(N): N.remove(n)
    em = N.new("ShaderNodeEmission"); em.inputs[1].default_value = emit
    if style == "gold":
        tc = N.new("ShaderNodeTexCoord"); sp = N.new("ShaderNodeSeparateXYZ"); Ln(tc.outputs["Generated"], sp.inputs[0])
        r = N.new("ShaderNodeValToRGB"); e = r.color_ramp.elements
        e[0].position, e[0].color = 0.0, (0.30, 0.13, 0.015, 1); e[1].position, e[1].color = 1.0, (0.85, 0.48, 0.07, 1)
        for pos, c in ((0.38, GOLD), (0.56, (1.0, 0.86, 0.55)), (0.62, (1.0, 0.95, 0.8)), (0.7, GOLD)):
            el = e.new(pos); el.color = (*c, 1)
        Ln(sp.outputs[1], r.inputs[0])
        # the sweep: a narrow diagonal shine moving left to right once after the title lands
        mp = N.new("ShaderNodeMapping"); Ln(tc.outputs["Generated"], mp.inputs[0])
        dg = N.new("ShaderNodeMath"); dg.operation = "ADD"; sx = N.new("ShaderNodeSeparateXYZ"); Ln(mp.outputs[0], sx.inputs[0])
        sy = N.new("ShaderNodeMath"); sy.operation = "MULTIPLY"; sy.inputs[1].default_value = 0.25; Ln(sx.outputs[1], sy.inputs[0])
        Ln(sx.outputs[0], dg.inputs[0]); Ln(sy.outputs[0], dg.inputs[1])
        band = N.new("ShaderNodeMapRange"); band.interpolation_type = "SMOOTHSTEP"
        band.inputs["From Min"].default_value = 0.0; band.inputs["From Max"].default_value = 0.06
        ab = N.new("ShaderNodeMath"); ab.operation = "ABSOLUTE"; Ln(dg.outputs[0], ab.inputs[0]); Ln(ab.outputs[0], band.inputs["Value"])
        band.inputs["To Min"].default_value = 0.85; band.inputs["To Max"].default_value = 0.0
        mx = N.new("ShaderNodeMix"); mx.data_type = "RGBA"; mx.blend_type = "SCREEN"; mx.inputs[7].default_value = (1, 0.97, 0.88, 1)
        Ln(band.outputs[0], mx.inputs["Factor"]); Ln(r.outputs[0], mx.inputs[6]); Ln(mx.outputs[2], em.inputs[0])
        loc = mp.inputs["Location"]
        for f, v in ((frame_in + 8, -0.3), (frame_in + 32, 1.4)):
            loc.default_value = (-v, 0, 0); loc.keyframe_insert("default_value", frame=f)
    else:
        em.inputs[0].default_value = (*color, 1)
    tr = N.new("ShaderNodeBsdfTransparent"); mix = N.new("ShaderNodeMixShader"); out = N.new("ShaderNodeOutputMaterial")
    Ln(tr.outputs[0], mix.inputs[1]); Ln(em.outputs[0], mix.inputs[2]); Ln(mix.outputs[0], out.inputs[0])
    try: m.blend_method = "BLEND"; m.surface_render_method = "BLENDED"
    except Exception: pass
    fac = mix.inputs[0]
    for f, v in ((frame_in - 1, 0), (frame_in + 6, 1), (frame_out - 6, 1), (frame_out, 0)):
        fac.default_value = v; fac.keyframe_insert("default_value", frame=f)
    return m


def title_text(text, frame_in, frame_out, cam, color=(1, 1, 1), size=0.05, y=-0.3, x=0.0, align="CENTER", emit=1.0, font=None,
               style="name", outline=None, near=1.0):
    """Words fixed in front of the camera, fading in and out, in the game's bold type with a dark outline.
    x, y and size are fractions of the frame width. style: name (the given colour), gold (the game's title gold
    with sheen), boss (red with a gold edge), plain (no outline)."""
    fp = font or next((f for f in TITLE_FONTS if os.path.exists(f)), None)
    fnt = bpy.data.fonts.load(fp, check_existing=True) if fp else None
    sw = cam.o.data.sensor_width
    if style == "boss": color, edge, ow = (0.9, 0.05, 0.02), GOLD, 0.05
    elif style == "gold": edge, ow = (0.006, 0.004, 0.002), 0.07
    else: edge, ow = (0.004, 0.004, 0.005), 0.06
    if outline is not None: ow = outline
    made = []
    layers = [("fill", 0.97, 0.0)] + ([] if style == "plain" else [("edge", 0.975, ow * size)])
    for part, depth, off in layers:
        depth = depth * near   # near < 1: in front of whatever the camera is focused on (a close-up's face)
        cu = bpy.data.curves.new("txt", "FONT"); cu.body = text; cu.align_x = align; cu.size = size
        if fnt: cu.font = fnt
        cu.extrude = 0.0; cu.offset = off; cu.space_character = 1.04
        o = bpy.data.objects.new(f"txt_{part}_" + text[:10], cu); o["title"] = True; bpy.context.scene.collection.objects.link(o)
        o.parent = cam.o; o.location = (x, y, -1.0)
        # in the focus plane (depth of field never blurs it), scaled so x, y and size stay in frame widths
        def drv(path, i, expr):
            d = o.driver_add(path, i).driver; d.type = "SCRIPTED"
            v = d.variables.new(); v.name = "lens"; v.targets[0].id_type = "CAMERA"; v.targets[0].id = cam.o.data; v.targets[0].data_path = "lens"
            v2 = d.variables.new(); v2.name = "dist"; v2.type = "LOC_DIFF"; v2.targets[0].id = cam.o; v2.targets[1].id = cam.target
            d.expression = expr
        k = f"(dist*{depth}*{sw}/lens)"
        drv("location", 0, f"{x}*{k}"); drv("location", 1, f"{y}*{k}"); drv("location", 2, f"-dist*{depth}")
        for i in range(3): drv("scale", i, k)
        st = style if part == "fill" else "edge"
        o.data.materials.append(_title_material("txt_" + part, st, color if part == "fill" else edge, emit, frame_in, frame_out))
        try: o.visible_shadow = False
        except Exception: pass
        made.append(o)
    return made[0]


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
        if sc.get("png"):
            sc.render.image_settings.file_format = "PNG"; sc.render.image_settings.color_depth = "8"; sc.render.image_settings.compression = 40
        else:
            sc.render.image_settings.file_format = "JPEG"; sc.render.image_settings.quality = 94
        sc.render.filepath = out_path
        bpy.ops.render.render(animation=True)


# ------------------------------------------------------------------ mesh fix (film only; the game's FBX is untouched)

FIX_SETTINGS = dict(smooth_iters=int(os.environ.get("FIX_SMOOTH", 8)), smooth_amount=0.5, rigid_frac=0.12, hole_sides=256, solidify=0.0)


CLOAKED = {"phantom": dict(r0=0.07, r1=0.20)}   # fighters in a long cloak or robe over the legs


def cloak_weights(f, r0=0.07, r1=0.2, top=0.62):
    """A long cloak hangs from the hips; it does not belong to the legs. The auto-rig weighted the cloak to the
    leg bones, so in kicks and flips it was dragged into long streaks. Cloth below the waist that is away from
    the legs (further than r0 x height from a leg bone) is moved over to the Hips, fully by r1 x height; the leg
    skin itself keeps its weights, and the legs move freely inside the cloak."""
    import numpy as np
    H = f.height
    hips = f.find_bone("Hips")
    if hips is None: return
    mw = f.arm.matrix_world
    segs = []
    for side in ("Left", "Right"):
        for b in ("UpLeg", "Leg", "Foot", "Arm", "ForeArm", "Hand"):
            pb = f.find_bone(side + b)
            if pb: segs.append((mw @ pb.bone.head_local, mw @ pb.bone.tail_local))
    # the cloak hangs off the body: limb weights on cloak cloth go to the hips (below the waist) or the chest
    legs = set(pb.name for pb in f.arm.pose.bones if any(k in pb.name for k in ("UpLeg", "Leg", "Foot", "Toe", "Arm", "Hand")))
    chest = f.find_bone("Spine2") or hips
    zh = (mw @ hips.bone.head_local).z
    def seg_d(p, a, b):
        ab = b - a; t = max(0.0, min(1.0, (p - a).dot(ab) / max(ab.length_squared, 1e-9))); return (a + ab * t - p).length
    moved = 0
    for o in f.meshes:
        tv = {}
        for bb in (hips, chest):
            tv[bb.name] = o.vertex_groups.get(bb.name) or o.vertex_groups.new(name=bb.name)
        idx = {g.index: g for g in o.vertex_groups}
        ow = o.matrix_world
        for v in o.data.vertices:
            p = ow @ v.co
            hv = tv[hips.name] if p.z < zh + 0.05 * H else tv[chest.name]
            d = min(seg_d(p, a, b) for a, b in segs) / H
            k = (d - r0) / (r1 - r0)
            if k <= 0: continue
            k = min(1.0, k) * (1.0 if p.z < zh * top else 0.6)
            legw = 0.0
            for g in v.groups:
                vg = idx.get(g.group)
                if vg is not None and vg.name in legs:
                    take = g.weight * k; legw += take; vg.add([v.index], g.weight - take, "REPLACE")
            if legw > 0:
                cur = next((g.weight for g in v.groups if g.group == hv.index), 0.0)
                hv.add([v.index], cur + legw, "REPLACE"); moved += 1
    print("FILM cloak", f.key, "vertices moved to the hips", moved)
    f.cloak_pin = {}
    for o in f.meshes:   # how far each vertex is out on the cloak (0 = on the body), for the cloth simulation's pins
        pin = o.vertex_groups.new(name="cloak_pin"); ow = o.matrix_world
        for v in o.data.vertices:
            p = ow @ v.co
            d = min(seg_d(p, a, b) for a, b in segs + [(mw @ hips.bone.head_local, mw @ chest.bone.tail_local)]) / H
            k = max(0.0, min(1.0, (d - r0) / (r1 - r0)))
            pin.add([v.index], 1.0 - k, "REPLACE")


def cloak_cloth(f, f0, f1, quality=5):
    """Cloth simulation on the cloak, after the skinning: the body stays pinned to the skin, the cloak swings
    and trails with weight. Baked from f0 to f1 (the scene must be at its final animation first)."""
    for o in f.meshes:
        if o.vertex_groups.get("cloak_pin") is None: continue
        cm = o.modifiers.new("cloak", "CLOTH"); st = cm.settings
        st.quality = quality; st.mass = 0.3; st.tension_stiffness = 20; st.compression_stiffness = 20
        st.shear_stiffness = 10; st.bending_stiffness = 0.6; st.air_damping = 2.0
        st.vertex_group_mass = "cloak_pin"; st.pin_stiffness = 1.0
        try: st.use_internal_springs = False
        except Exception: pass
        cm.collision_settings.use_self_collision = False; cm.collision_settings.use_collision = False
        cm.point_cache.frame_start = f0; cm.point_cache.frame_end = f1
    sc = bpy.context.scene
    keep = sc.frame_current
    for fr in range(f0, f1 + 1): sc.frame_set(fr)   # step through once so the cache fills
    sc.frame_set(keep)


_IMG_CACHE = {}


def _base_image(o, mat_index):
    """(pixels as an h x w x 4 array, (w, h)) of the picture feeding the Base Color of the object's material."""
    import numpy as np
    try: m = o.material_slots[mat_index].material
    except Exception: return None
    if not m or not m.use_nodes: return None
    b = next((n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
    if not b or not b.inputs["Base Color"].is_linked: return None
    n = b.inputs["Base Color"].links[0].from_node
    while n.type != "TEX_IMAGE":
        ins = [i for i in n.inputs if i.is_linked]
        if not ins: return None
        n = ins[0].links[0].from_node
    img = n.image
    if img is None or img.size[0] == 0: return None
    if img.name not in _IMG_CACHE:
        w, h = img.size; a = np.empty(w * h * 4, np.float32); img.pixels.foreach_get(a)
        _IMG_CACHE[img.name] = (a.reshape(h, w, 4), (w, h))
    return _IMG_CACHE[img.name]


def fix_fighter_mesh(meshes, arm, height, smooth_iters=None, smooth_amount=None, rigid_frac=None, hole_sides=None,
                     solidify=None, verbose=False):
    """The fighters are generated, auto-rigged models: noisy skin weights (neighbouring vertices on different
    bones) tear the skin open in big poses, the clothing is a thin open shell, and small hard parts float off.
    Repair at import, film only:
      1. weights: smooth along the surface, keep the 4 strongest bones, normalize;
      2. loose small parts (spikes, saws, plates, crowns): 100% on one bone, so they move rigidly;
      3. loose cloth pieces (jacket over body): weights from the nearest body surface, so they follow it;
      4. fill open holes (up to hole_sides), normals outward;
      5. Solidify (after the Armature) on meshes that are open, so no inside or gap ever shows."""
    import numpy as np
    from mathutils.kdtree import KDTree
    s = dict(FIX_SETTINGS)
    for k, v in dict(smooth_iters=smooth_iters, smooth_amount=smooth_amount, rigid_frac=rigid_frac,
                     hole_sides=hole_sides, solidify=solidify).items():
        if v is not None: s[k] = v
    bones = set(b.name for b in arm.data.bones)
    out = {}
    for o in meshes:
        me = o.data
        if not any(m.type == "ARMATURE" for m in o.modifiers): continue
        nv = len(me.vertices)
        defs = [g for g in o.vertex_groups if g.name in bones]
        if not defs or nv == 0: continue
        col = {g.index: i for i, g in enumerate(defs)}
        W = np.zeros((nv, len(defs)), np.float32)
        for v in me.vertices:
            for g in v.groups:
                c = col.get(g.group)
                if c is not None: W[v.index, c] = g.weight
        dom = W.argmax(1)
        if (dom == np.bincount(dom).argmax()).mean() > 0.98: continue   # a rigid prop (weapon): leave it alone
        ed = np.zeros(len(me.edges) * 2, np.int32); me.edges.foreach_get("vertices", ed); ed = ed.reshape(-1, 2)
        co = np.zeros(nv * 3, np.float32); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3)
        # islands
        parent = np.arange(nv)
        def find(x):
            r = x
            while parent[r] != r: r = parent[r]
            while parent[x] != r: parent[x], x = r, parent[x]
            return r
        for a, b in ed:
            ra, rb = find(a), find(b)
            if ra != rb: parent[ra] = rb
        isl = np.array([find(i) for i in range(nv)])
        ids, counts = np.unique(isl, return_counts=True)
        main = ids[np.argmax(counts)]
        span = co.max(0) - co.min(0); size = float(span.max())
        # 1. smooth weights along the surface
        deg = np.zeros(nv, np.float32); np.add.at(deg, ed[:, 0], 1); np.add.at(deg, ed[:, 1], 1)
        has = deg > 0
        for _ in range(s["smooth_iters"]):
            acc = np.zeros_like(W); np.add.at(acc, ed[:, 0], W[ed[:, 1]]); np.add.at(acc, ed[:, 1], W[ed[:, 0]])
            avg = acc[has] / deg[has, None]
            W[has] = (1 - s["smooth_amount"]) * W[has] + s["smooth_amount"] * avg
        # 2./3. loose pieces
        kd = KDTree(int((isl == main).sum()))
        main_idx = np.nonzero(isl == main)[0]
        for j, i in enumerate(main_idx): kd.insert(co[i].tolist(), j)
        kd.balance()
        rigid = cloth = 0
        for r, n in zip(ids, counts):
            if r == main: continue
            vs = np.nonzero(isl == r)[0]
            ext = float((co[vs].max(0) - co[vs].min(0)).max())
            if ext < s["rigid_frac"] * size:
                b = int(np.argmax(W[vs].sum(0))); W[vs] = 0; W[vs, b] = 1; rigid += 1
            else:  # cloth/armour over the body: follow the nearest body surface (blend of 3 nearest)
                for i in vs:
                    near = kd.find_n(co[i].tolist(), 3)
                    if not near: continue
                    wsum = sum(1.0 / (d + 1e-4) for _, _, d in near)
                    W[i] = sum(W[main_idx[j]] * (1.0 / (d + 1e-4)) for _, j, d in near) / wsum
                cloth += 1
        # limit 4, normalize
        if W.shape[1] > 4:
            cut = np.argsort(-W, axis=1)[:, 4:]
            np.put_along_axis(W, cut, 0.0, axis=1)
        tot = W.sum(1, keepdims=True); W = np.where(tot > 1e-6, W / np.maximum(tot, 1e-6), W)
        # write back
        allv = list(range(nv))
        for c, g in enumerate(defs):
            g.remove(allv)
            nz = np.nonzero(W[:, c] > 1e-4)[0]
            for i in nz: g.add([int(i)], float(W[i, c]), "REPLACE")
        # 4. holes and normals
        bm = bmesh.new(); bm.from_mesh(me)
        before = sum(1 for e in bm.edges if e.is_boundary)
        res = bmesh.ops.holes_fill(bm, edges=[e for e in bm.edges if e.is_boundary], sides=s["hole_sides"])
        caps = set(res["faces"])
        for lay in bm.loops.layers.uv.values():   # caps take the texture of the cloth at their rim, not the UV corner
            for fc in caps:
                for lp in fc.loops:
                    nb = next((l for l in lp.vert.link_loops if l.face not in caps), None)
                    if nb: lp[lay].uv = nb[lay].uv
        for fc in caps:
            if bm.faces.layers.int.get("material_index") is None and fc.loops:
                other = next((l.link_loop_radial_next.face for l in fc.loops if l.link_loop_radial_next.face not in caps), None)
                if other: fc.material_index = other.material_index
        # holes that holes_fill could not close (tangled rims: two loops sharing a vertex, folds) get a fan to a
        # new centre vertex, which takes the average weights, UVs and material of its rim
        dl = bm.verts.layers.deform.verify(); uvl = list(bm.loops.layers.uv.values())
        left = set(e for e in bm.edges if e.is_boundary); fans = 0
        while left:
            e0 = left.pop(); comp = {e0}; stack = [e0]
            while stack:
                x = stack.pop()
                for v in x.verts:
                    for y in v.link_edges:
                        if y in left: left.remove(y); comp.add(y); stack.append(y)
            if len(comp) < 3 or len(comp) > 600: continue
            vs = list({v for e in comp for v in e.verts})
            c = bm.verts.new(sum((v.co for v in vs), Vector()) / len(vs))
            acc = {}
            for v in vs:
                for g, w in v[dl].items(): acc[g] = acc.get(g, 0.0) + w / len(vs)
            for g, w in acc.items(): c[dl][g] = w
            made = []
            for e in comp:
                lp = e.link_loops[0] if e.link_loops else None
                a_, b_ = (lp.vert, lp.link_loop_next.vert) if lp else e.verts
                try: fc = bm.faces.new((b_, a_, c))   # opposite winding to the neighbour across the rim
                except ValueError: continue
                if lp: fc.material_index = lp.face.material_index
                fc.smooth = True; made.append(fc)
            # one texture spot for the whole fan (the rim's own UV, from the face across its first edge), so it
            # reads as plain cloth instead of streaks
            for lay in uvl:
                mf = set(made); rim = [l[lay].uv.copy() for e in comp for l in e.link_loops if l.face not in mf]
                if not rim: continue
                ref = rim[0]
                img = _base_image(o, made[0].material_index) if made else None
                if img is None and os.environ.get("FIX_DEBUG"): print("FANLUM no image", o.name)
                if img is not None:   # a darker colour off the rim (5th percentile of brightness): the cloth, not a skin edge
                    px, (w_, h_) = img
                    lum = []
                    for uv in rim:
                        x_ = int((uv.x % 1.0) * (w_ - 1)); y_ = int((uv.y % 1.0) * (h_ - 1))
                        r, g, b = px[y_, x_, :3]; lum.append((0.3 * r + 0.6 * g + 0.1 * b, uv))
                    lum.sort(key=lambda t: t[0]); ref = lum[len(lum) // 20][1]
                    if os.environ.get("FIX_DEBUG"): print("FANLUM", o.name, len(rim), [round(t[0], 3) for t in lum[::max(1, len(lum)//8)]], tuple(round(x, 3) for x in ref))
                for fc in made:
                    for l in fc.loops: l[lay].uv = ref
            fans += 1
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        after = sum(1 for e in bm.edges if e.is_boundary)
        bm.to_mesh(me); bm.free(); me.update()
        # 5. Solidify on open meshes (thickness in the mesh's own units, scaled to its size)
        if after > 0 and s["solidify"]:
            sm = o.modifiers.new("fix_solidify", "SOLIDIFY")
            sm.thickness = s["solidify"] * size; sm.offset = -1.0; sm.use_rim = True; sm.use_even_offset = True
            sm.use_quality_normals = True
        out[o.name] = dict(pieces=len(ids), rigid=rigid, cloth=cloth, open_before=before, open_after=after, fans=fans)
        if verbose: print("FIXMESH", o.name, out[o.name], flush=True)
    return out
