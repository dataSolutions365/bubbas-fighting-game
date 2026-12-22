"""The restaged trailer: one continuous ~70 s fight across the eight arenas. The camera follows the action, each
cut comes out of the action (a body through a shutter, sparks, steam, a thrown body, a shockwave), and every
fighter's name lands on a 1 s freeze-frame on a big move.

Each beat is its own scene; a freeze is rendered as 30 sub-frames of one frame (so the world all but stops,
drifting by one frame over the second) while the name slams in.

  blender -b -P tools/film/flow.py -- <beat> <out dir> [eevee|cycles] [draft|film] [percent] [first] [last]
  beats: alley factory shrine castle temple volcano pit finale   (or "list")
Frames are written as out/f0001.jpg... in playback order, freezes included."""
import sys, os, math, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import shots as S
from shots import smoke, dens_key, hand_vapour, water_material, ice_material, crystal, embers, FIRE, ICE
from film_lib import *
from film_lib import _fcurves, _emitter, _title_material
from mathutils import Vector, Euler
import fx_real as FX
import hits as H

FREEZE = 30          # frames a freeze-frame holds (1 s)
WATER = (0.35, 0.75, 1.0)


# ------------------------------------------------------------------ titles on a freeze

def slam(cam, F, name, color, sub=None, side="LEFT", near=1.0, y=-0.16):
    """The fighter's name slammed on screen for the freeze at frame F: in at F, punched in big and settling,
    gone at the end of the hold (keys at sub-frames of F)."""
    x = -0.40 if side == "LEFT" else 0.40
    made = [title_text(name, F, F + 1, cam, color, 0.078, y, x, side, near=near)]
    if sub: made.append(title_text(sub, F, F + 1, cam, None, 0.05, -0.24, x, side, style="boss"))
    objs = [o for o in bpy.context.scene.collection.objects if o.get("title")][-2 * len(made):]
    for o in objs:
        m = o.data.materials[0]; mix = next(n for n in m.node_tree.nodes if n.type == "MIX_SHADER")
        for fc in _fcurves(m.node_tree.animation_data.action):
            if mix.name in fc.data_path:
                while fc.keyframe_points: fc.keyframe_points.remove(fc.keyframe_points[0])
        for f, v in ((F - 0.5, 0), (F - 0.01, 0), (F + 0.02, 1), (F + 0.92, 1), (F + 0.975, 0)):
            mix.inputs[0].default_value = v; mix.inputs[0].keyframe_insert("default_value", frame=f)
        o["slam"] = 1.0
        for f, v in ((F - 0.5, 2.2), (F, 2.2), (F + 0.07, 0.94), (F + 0.12, 1.0)):
            o["slam"] = v; o.keyframe_insert('["slam"]', frame=f)
        for fc in o.animation_data.drivers:
            if fc.data_path == "scale":
                d = fc.driver; v = d.variables.new(); v.name = "sl"; v.type = "SINGLE_PROP"
                v.targets[0].id_type = "OBJECT"; v.targets[0].id = o; v.targets[0].data_path = '["slam"]'
                d.expression = "(" + d.expression + ")*sl"


def fade_plane(cam, keys, color=(0, 0, 0), name="fade"):
    """A sheet over the picture (drawn with the titles): keys of (frame, opacity), CONSTANT steps."""
    bpy.ops.mesh.primitive_plane_add(size=3)
    o = bpy.context.object; o.name = name; o["title"] = True
    o.parent = cam.o; o.location = (0, 0, -60.0); o.scale = (60, 60, 1)   # far behind the words, so titles stay on top
    m = _title_material(name, "plain", color, 1.0, -100, 100000); o.data.materials.append(m)
    mix = next(n for n in m.node_tree.nodes if n.type == "MIX_SHADER")
    for fc in _fcurves(m.node_tree.animation_data.action):
        while fc.keyframe_points: fc.keyframe_points.remove(fc.keyframe_points[0])
    for f, v in keys:
        mix.inputs[0].default_value = v; mix.inputs[0].keyframe_insert("default_value", frame=f)
    try: o.visible_shadow = False
    except Exception: pass
    return o


# ------------------------------------------------------------------ props that break

def _metal(name, col=(0.32, 0.33, 0.35), rough=0.45):
    return mat_principled(name, col, rough, 0.9)


def shards(name, loc, f, n, size, direction, spread, mat, seed=1, life=40, spin=6.0, gravity=True, shape="box"):
    """n pieces that sit together at loc until frame f, then fly along `direction` and tumble down."""
    random.seed(seed); out = []
    d = Vector(direction)
    for i in range(n):
        if shape == "box": bpy.ops.mesh.primitive_cube_add(size=1)
        else: bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1, radius=0.5)
        o = bpy.context.object; o.name = f"{name}{i}"; o.data.materials.append(mat)
        sx, sy, sz = (random.uniform(0.5, 1.2) * s for s in size); o.scale = (sx, sy, sz)
        p0 = Vector(loc) + Vector((random.uniform(-1, 1) * size[0] * 2, random.uniform(-1, 1) * size[1] * 2, random.uniform(-1, 1) * size[2] * 2))
        v = d * random.uniform(0.6, 1.3) + Vector((random.gauss(0, spread), random.gauss(0, spread), random.uniform(0, spread)))
        o.location = p0; o.rotation_euler = (0, 0, 0)
        o.keyframe_insert("location", frame=f); o.keyframe_insert("rotation_euler", frame=f)
        for k in range(1, 5):
            t = k * life / 4 / FPS
            p = p0 + v * t; p.z = max(size[2], p.z - (4.9 * t * t if gravity else 0))
            o.location = p; o.keyframe_insert("location", frame=f + k * life / 4)
        o.rotation_euler = (random.uniform(-spin, spin), random.uniform(-spin, spin), random.uniform(-spin, spin))
        o.keyframe_insert("rotation_euler", frame=f + life)
        out.append(o)
    return out


def shutter(loc, yaw, width, height, f_hit, push, seed=3):
    """A corrugated metal roller shutter: slats in a frame. At f_hit the slats burst along `push`."""
    m = _metal("shutter", (0.28, 0.29, 0.3), 0.55)
    random.seed(seed); n = 14; out = []
    rot = math.radians(yaw)
    for i in range(n):
        z = height * (i + 0.5) / n
        bpy.ops.mesh.primitive_cube_add(size=1); o = bpy.context.object; o.name = f"slat{i}"
        o.scale = (width, 0.04, height / n * 0.92); o.rotation_euler = (0, 0, rot)
        o.location = Vector(loc) + Vector((0, 0, z)); o.data.materials.append(m)
        o.keyframe_insert("location", frame=f_hit); o.keyframe_insert("rotation_euler", frame=f_hit)
        hitz = 1.0 - abs(z - 1.1) / height
        v = Vector(push) * (0.5 + hitz) + Vector((random.gauss(0, 0.6), random.gauss(0, 0.6), random.uniform(0, 1.5)))
        for k, t in ((1, 0.15), (2, 0.4), (3, 0.8)):
            p = o.location + v * t; p.z = max(0.03, p.z - 4.9 * t * t)
            o.location = p; o.keyframe_insert("location", frame=f_hit + int(t * FPS))
            o.location = Vector(loc) + Vector((0, 0, z))
        o.rotation_euler = (random.uniform(-2, 2), random.uniform(-1, 1), rot + random.uniform(-1.5, 1.5))
        o.keyframe_insert("rotation_euler", frame=f_hit + 24)
        out.append(o)
    for side in (-1, 1):   # the frame posts stay
        bpy.ops.mesh.primitive_cube_add(size=1); p = bpy.context.object; p.data.materials.append(m)
        p.scale = (0.08, 0.1, height + 0.2)
        p.location = Vector(loc) + Vector((math.cos(rot) * width / 2 * side, math.sin(rot) * width / 2 * side, (height + 0.2) / 2))
    return out


def spark_burst(name, loc, f, count, color=(1, 0.55, 0.15), velocity=5.0, size=0.01, life=14, gravity=1.0):
    bpy.ops.mesh.primitive_ico_sphere_add(radius=0.06, location=loc); e = bpy.context.object; e.name = name + "_src"
    e.show_instancer_for_render = False
    p = particles_sparks(name, e, f, f + 2, count, color, size, velocity, gravity); p.lifetime = life
    L = point_light(name + "_flash", loc, 0, color, 0.2)
    light_key(L, ((f - 1, 0), (f, 2500), (f + 4, 600), (f + 12, 0)))
    return e


def snow(f0=-60, f1=400, area=(14, 12), center=(0, 3), count=4000, top=7):
    e = _emitter("snow_src", (center[0], center[1], top), area, (math.pi, 0, 0))
    ps = e.modifiers.new("snow", "PARTICLE_SYSTEM").particle_system.settings
    ps.count = count; ps.frame_start = f0; ps.frame_end = f1; ps.lifetime = 260; ps.emit_from = "FACE"
    ps.normal_factor = 0.6; ps.factor_random = 0.3; ps.effector_weights.gravity = 0.05; ps.brownian_factor = 0.3
    ps.render_type = "OBJECT"; ps.particle_size = 1; ps.size_random = 0.6
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1, radius=0.008, location=(0, 0, -60)); d = bpy.context.object; d.name = "flake"
    d.data.materials.append(mat_principled("flake", (0.95, 0.97, 1.0), 0.6, 0, (0.9, 0.95, 1.0), 0.6)); ps.instance_object = d
    return e


def steam_burst(loc, f, size=3.0, density=6.0, life=50, name="steam"):
    st = smoke(loc, (0.2, 0.2, 0.2), 0.0, (0.92, 0.94, 0.97)); st.name = name
    dens_key(st, ((f - 1, 0), (f + 3, density), (f + life * 0.6, density * 0.5), (f + life, 0)))
    for fr, r in ((f, 0.2), (f + 6, size * 0.6), (f + life, size)):
        st.scale = (r, r * 0.8, r * 0.7); st.keyframe_insert("scale", frame=fr)
    return st


def cracks(loc, f, n=9, length=2.2, seed=4):
    """Dark cracks running out across the floor from an impact at frame f."""
    random.seed(seed)
    m = mat_principled("crack", (0.008, 0.007, 0.006), 0.9, 0)
    for i in range(n):
        a = i / n * 2 * math.pi + random.uniform(-0.3, 0.3); L = length * random.uniform(0.5, 1.2)
        segs, p = 4, Vector(loc)
        for s_ in range(segs):
            a += random.uniform(-0.5, 0.5); q = p + Vector((math.cos(a), math.sin(a), 0)) * L / segs
            bpy.ops.mesh.primitive_cube_add(size=1); o = bpy.context.object; o.data.materials.append(m)
            o.location = (p + q) / 2; o.location.z = 0.006; o.rotation_euler = (0, 0, a)
            w = 0.04 * (1 - s_ / segs) + 0.01
            o.scale = (0.001, w, 0.004); o.keyframe_insert("scale", frame=f + s_ * 2)
            o.scale = ((q - p).length, w, 0.004); o.keyframe_insert("scale", frame=f + s_ * 2 + 3)
            p = q


def shockwave(loc, f, radius=12, color=(1.0, 0.5, 0.2), life=18):
    bpy.ops.mesh.primitive_torus_add(major_radius=1, minor_radius=0.03, location=loc)
    o = bpy.context.object; o.name = "shockwave"
    o.data.materials.append(mat_principled("shock", color, 0.5, 0, color, 30))
    for fr, r, z in ((f - 1, 0.01, 1), (f, 0.2, 1), (f + life, radius, 3)):
        o.scale = (r, r, z); o.keyframe_insert("scale", frame=fr)
    o.hide_render = True; o.keyframe_insert("hide_render", frame=f - 1)
    o.hide_render = False; o.keyframe_insert("hide_render", frame=f)
    o.hide_render = True; o.keyframe_insert("hide_render", frame=f + life + 1)
    return o


def banner(loc, yaw, w, h, f_hit, push, color=(0.45, 0.03, 0.03)):
    """A hanging cloth banner on a pole; torn into two halves that fly apart at f_hit."""
    m = mat_principled("banner", color, 0.8, 0)
    m2 = mat_principled("gold_trim", (0.8, 0.55, 0.15), 0.35, 1.0)
    rot = math.radians(yaw)
    bpy.ops.mesh.primitive_cylinder_add(radius=0.03, depth=w + 0.3); pole = bpy.context.object
    pole.rotation_euler = (0, math.pi / 2, rot); pole.location = Vector(loc) + Vector((0, 0, h + 0.05)); pole.data.materials.append(m2)
    halves = []
    for side in (-1, 1):
        bpy.ops.mesh.primitive_plane_add(size=1); o = bpy.context.object; o.data.materials.append(m)
        o.scale = (w / 2, h, 1); o.rotation_euler = (math.pi / 2, 0, rot)
        o.location = Vector(loc) + Vector((math.cos(rot) * w / 4 * side, math.sin(rot) * w / 4 * side, h / 2))
        o.keyframe_insert("location", frame=f_hit); o.keyframe_insert("rotation_euler", frame=f_hit)
        v = Vector(push) * 0.8 + Vector((math.cos(rot) * side * 1.6, math.sin(rot) * side * 1.6, -0.5))
        o.location = o.location + v * 0.6; o.keyframe_insert("location", frame=f_hit + 18)
        o.rotation_euler = (math.pi / 2 + 0.9, side * 0.7, rot + side * 0.9); o.keyframe_insert("rotation_euler", frame=f_hit + 18)
        halves.append(o)
    return halves


# ------------------------------------------------------------------ Chrome Sea's telekinesis

def hand_glow(f, keys, color=WATER, hands=("RightHand", "LeftHand")):
    """A water-blue glow at her palms: a small bright orb and a light, energy keyed as (frame, strength 0-1)."""
    m = mat_principled("palm_glow", color, 0.2, 0, color, 0.0)
    em = m.node_tree.nodes["Principled BSDF"].inputs["Emission Strength"]
    for fr, s in keys: em.default_value = 40 * s; em.keyframe_insert("default_value", frame=fr)
    for hb in hands:
        pb = f.find_bone(hb)
        if not pb: continue
        bpy.ops.mesh.primitive_uv_sphere_add(radius=0.045, segments=16, ring_count=8)
        orb = bpy.context.object; orb.data.materials.append(m)
        orb.parent = f.arm; orb.parent_type = "BONE"; orb.parent_bone = pb.name; orb.location = (0, pb.length * 0.6, 0)
        orb.matrix_parent_inverse.identity()
        try: orb.visible_shadow = False
        except Exception: pass
        L = point_light("palm_" + hb, (0, 0, 0), 0, color, 0.05)
        L.parent = f.arm; L.parent_type = "BONE"; L.parent_bone = pb.name; L.location = (0, pb.length * 0.6, 0)
        light_key(L, [(fr, 60 * s) for fr, s in keys])


def water_spiral(name, a, b, f, life=12, turns=3.0, radius=0.12, color=WATER, phase=0.0, thick=0.006):
    """A ribbon of glowing water spiralling from a (her palm) to b, drawn on over a few frames and then
    running off the far end."""
    a, b = Vector(a), Vector(b); d = b - a
    if d.length < 1e-3: return None
    z = d.normalized(); x = z.cross(Vector((0, 0, 1)))
    if x.length < 1e-3: x = Vector((1, 0, 0))
    x.normalize(); y = z.cross(x)
    cu = bpy.data.curves.new(name, "CURVE"); cu.dimensions = "3D"; cu.bevel_depth = thick; cu.bevel_resolution = 2
    sp = cu.splines.new("POLY"); n = 64; sp.points.add(n - 1)
    for i in range(n):
        t = i / (n - 1); ang = phase + t * turns * 2 * math.pi; r = radius * (0.35 + 0.65 * math.sin(math.pi * t))
        p = a + d * t + (x * math.cos(ang) + y * math.sin(ang)) * r
        sp.points[i].co = (*p, 1)
    o = bpy.data.objects.new(name, cu); bpy.context.scene.collection.objects.link(o)
    o.data.materials.append(mat_principled(name + "_m", color, 0.1, 0, color, 18))
    for fr, s, e in ((f - 1, 0, 0), (f, 0, 0.05), (f + life * 0.45, 0, 1), (f + life, 1, 1)):
        cu.bevel_factor_start = s; cu.bevel_factor_end = e
        cu.keyframe_insert("bevel_factor_start", frame=fr); cu.keyframe_insert("bevel_factor_end", frame=fr)
    o.hide_render = True; o.keyframe_insert("hide_render", frame=f - 1)
    o.hide_render = False; o.keyframe_insert("hide_render", frame=f)
    o.hide_render = True; o.keyframe_insert("hide_render", frame=f + life + 1)
    try: o.visible_shadow = False
    except Exception: pass
    return o


def telekinesis(f, target_fn, f0, f1, every=4, hands=("RightHand", "LeftHand")):
    """Spirals from both palms to a moving target (target_fn(frame) -> point) between f0 and f1."""
    sc = bpy.context.scene
    for i, t in enumerate(range(f0, f1, every)):
        for j, hb in enumerate(hands):
            pb = f.find_bone(hb)
            if not pb: continue
            sc.frame_set(t); a = f.arm.matrix_world @ pb.tail
            water_spiral(f"tk{t}_{j}", a, target_fn(t), t, 12, 2.5 + j * 0.5, 0.1 + 0.03 * (i % 3), phase=i * 1.3 + j * math.pi)


def spray_ring(f, pulses, height_off=0.0):
    """Water thrown up off the ground under her where the telekinesis presses down: a ring of spray that follows
    her, pulsing at the given frames (frame, strength)."""
    bpy.ops.mesh.primitive_torus_add(major_radius=0.45, minor_radius=0.05, location=(0, 0, 0))
    src = bpy.context.object; src.name = "spray_ring_src"; src.show_instancer_for_render = False
    c = src.constraints.new("COPY_LOCATION"); c.target = f.arm; hb = f.find_bone("Hips"); c.subtarget = hb.name if hb else ""
    c2 = src.constraints.new("LIMIT_LOCATION"); c2.use_min_z = c2.use_max_z = True; c2.min_z = c2.max_z = 0.05 + height_off
    wm = water_material()
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1, radius=0.014, location=(0, 0, -60)); drop = bpy.context.object; drop.name = "ring_drop"
    drop.scale = (1, 1, 2.5); bpy.ops.object.transform_apply(location=False, rotation=False, scale=True); drop.data.materials.append(wm)
    for k, (fr, s) in enumerate(pulses):
        ps = src.modifiers.new(f"ring{k}", "PARTICLE_SYSTEM").particle_system.settings
        ps.count = int(500 * s); ps.frame_start = fr; ps.frame_end = fr + 4; ps.lifetime = 22; ps.lifetime_random = 0.4
        ps.emit_from = "FACE"; ps.normal_factor = 2.4 * s; ps.factor_random = 0.6; ps.object_align_factor = (0, 0, 1.2 * s)
        ps.effector_weights.gravity = 1.0; ps.render_type = "OBJECT"; ps.instance_object = drop
        ps.use_rotations = True; ps.rotation_mode = "VEL"; ps.particle_size = 1; ps.size_random = 0.6
        # the pressure wave on the ground: a thin bright ring running out
        bpy.ops.mesh.primitive_torus_add(major_radius=1, minor_radius=0.005)
        w = bpy.context.object; w.name = f"press{k}"; w.data.materials.append(mat_principled(f"press{k}", WATER, 0.1, 0, WATER, 2.5 * s))
        c = w.constraints.new("COPY_LOCATION"); c.target = src
        for fr2, r in ((fr - 1, 0.01), (fr, 0.3), (fr + 14, 1.6 + s)):
            w.scale = (r, r, 1); w.keyframe_insert("scale", frame=fr2)
        w.hide_render = True; w.keyframe_insert("hide_render", frame=fr - 1)
        w.hide_render = False; w.keyframe_insert("hide_render", frame=fr)
        w.hide_render = True; w.keyframe_insert("hide_render", frame=fr + 15)
        mist = smoke((0, 0, 0), (0.6, 0.6, 0.25), 0.0, (0.85, 0.93, 1.0)); mist.name = f"ring_mist{k}"
        c = mist.constraints.new("COPY_LOCATION"); c.target = src
        dens_key(mist, ((fr - 1, 0), (fr + 3, 2.5 * s), (fr + 30, 0)))
        for fr2, r in ((fr, 0.4), (fr + 30, 1.4)):
            mist.scale = (r, r, r * 0.35); mist.keyframe_insert("scale", frame=fr2)
    return src


def mist_aura(f, f0, f1, density=0.35):
    """A faint drifting water mist around her shoulders and hair, slowly breathing."""
    for i, (bn, off, r) in enumerate((("Spine2", (0.0, 0.0, 0.0), 0.35), ("Head", (0.0, 0.0, 0.05), 0.28))):
        pb = f.find_bone(bn)
        if not pb: continue
        m = smoke((0, 0, 0), (r, r, r), 0.0, (0.82, 0.92, 1.0)); m.name = f"aura{i}"
        m.parent = f.arm; m.parent_type = "BONE"; m.parent_bone = pb.name; m.location = off
        sc_ = 1.0 / max(1e-4, f.arm.scale.x); m.scale = (r * sc_, r * sc_, r * sc_)
        keys = [(f0 - 1, 0.0)]
        for t in range(f0, f1, 24): keys.append((t, density * (0.7 + 0.3 * math.sin(t * 0.21 + i))))
        keys.append((f1, 0.0)); dens_key(m, keys)


def readable(f, f0, f1, key=9, rim=45, rim_cols=((1.0, 0.6, 0.85), (0.5, 0.8, 1.0)), every=2):
    """Lights that follow a dark fighter so his design reads: a soft key from the camera side and two rims from
    behind him, all lighting only him (light linking). Keyed every few frames from where he and the camera are."""
    if os.environ.get("FILM_NOREAD"): return []
    sc = bpy.context.scene; cam = sc.camera
    rec = bpy.data.collections.new(f.key + "_lit")
    for o in f.meshes: rec.objects.link(o)
    for h in f.props:
        for c in h.children: rec.objects.link(c)
    aim = bpy.data.objects.new(f.key + "_aim", None); sc.collection.objects.link(aim)
    c = aim.constraints.new("COPY_LOCATION"); c.target = f.arm; c.subtarget = f.find_bone("Spine2").name
    lights = [area_light(f.key + "_key", (0, 0, 0), (0, 0, 1), key, (0.92, 0.95, 1.0), 1.2),
              area_light(f.key + "_rimL", (0, 0, 0), (0, 0, 1), rim, rim_cols[0], 0.8),
              area_light(f.key + "_rimR", (0, 0, 0), (0, 0, 1), rim, rim_cols[1], 0.8)]
    for L in lights:
        L.constraints.clear(); t = L.constraints.new("TRACK_TO"); t.target = aim; t.track_axis = "TRACK_NEGATIVE_Z"; t.up_axis = "UP_Y"
        L.light_linking.receiver_collection = rec
    lights[0].data.specular_factor = 0.4
    for L in lights[1:]: L.data.specular_factor = 1.0      # the rims trace his edges with highlights
    for fr in list(range(f0, f1 + 1, every)) + [f1]:
        sc.frame_set(fr)
        ch = f.chest(); cp = cam.matrix_world.translation
        fwd = Vector((cp.x - ch.x, cp.y - ch.y, 0)); fwd = fwd.normalized() if fwd.length > 1e-3 else Vector((0, -1, 0))
        side = Vector((fwd.y, -fwd.x, 0))
        for L, p in zip(lights, (ch + fwd * 1.5 + side * 0.6 + Vector((0, 0, 0.7)),
                                 ch - fwd * 1.2 + side * 1.0 + Vector((0, 0, 0.6)),
                                 ch - fwd * 1.2 - side * 1.0 + Vector((0, 0, 0.4)))):
            L.location = p; L.keyframe_insert("location", frame=fr)
    return lights


def hover_in(f, f0, f1, p0, p1, base="FightIdle", height=0.42):
    f.hover(f0, f1, p0, p1, height)


# ------------------------------------------------------------------ the beats

HANDS = ["RightHand", "LeftHand"]
FEET = ["RightFoot", "RightToe", "RightLeg", "LeftFoot", "LeftToe", "LeftLeg"]
SAWS = ["Hand", "Arm"]


def beat_alley(e, q):
    """0:00 neon alley in the rain. Speed Zinc sprints straight at Metal Zinc; the saw-arm swings at his head and
    he ducks under it by a hair, coming up into an uppercut. A tight, fast duel: Metal Zinc's punch on his guard,
    a saw swing he sways back from, his combo, until Metal Zinc's kick sends him through a metal shutter."""
    reset(e, q); build_set("alley", exposure=0.9)
    rain_anim(center=(0, 4))
    sz = Fighter("speedzinc", (-1.6, 8.0, 0), -15)
    mz = Fighter("metalzinc", (0.7, 2.5, 0), 195)
    # 1-26 the sprint, down his own (left) side of the alley and straight at him; Metal Zinc turns to meet it
    sz.walk("GorillaRun", 1, 26, (-1.6, 8.0, 0), (-0.75, 2.5, 0)); sz.turn(18, 28, -15, 90)
    mz.play("FightIdle", 1, repeat=2); mz.turn(8, 24, 195, 270)
    # 22 the saw-arm hook at his head; he drops under it (miss by a hair, no contact), and comes up
    mz.play("Hook", 22, 1.1)
    sz.play("Sweep", 26, 1.1, part=(0.0, 0.24))   # just the drop into a low crouch (tilt under 60 degrees), not the flat spin
    # 38 the uppercut out of the crouch (freeze 50: SPEED ZINC)
    H.hit("uppercut", sz, HANDS, mz, 48, sz.play("Uppercut", 38), "metal"); mz.play("HitHead", 48, part=(0, 0.8))
    sz.play("FightIdle", 62); mz.play("FightIdle", 64)
    # 66 Metal Zinc's power punch: on his guard, sparks off the saw, he slides back
    H.hit("mz_power", mz, SAWS, sz, 72, mz.play("PowerPunch", 66), "metal", lead=4); sz.play("GuardBlock", 72, part=(0, 0.8))
    # 88 the saw swings again; Speed Zinc sways back out of reach and straight back in
    mz.play("Hook", 88, 1.1); mz.play("FightIdle", 103, blend=6)
    sz.play("Backflip", 90, 1.6, part=(0.0, 0.32)); sz.key_loc(90, (-0.75, 2.5, 0)); sz.key_loc(97, (-1.25, 2.5, 0)); sz.key_loc(106, (-0.7, 2.5, 0))
    # 106-140 his combo: jab, cross, spin kick, each one landing
    for i, (fz, part, rc) in enumerate((("Jab", (0, 1), "HitHead"), ("Cross", (0, 1), "HitHead"), ("SpinKick", (0.35, 1), "HitBody"))):
        t = 106 + i * 11
        a_ = sz.play(fz, t, part=part); mz.play("HitHead" if fz == "SpinKick" else rc, t + (4 if fz == "SpinKick" else 2), part=(0, 0.8))
        H.hit("trade_" + fz.lower(), sz, FEET if fz == "SpinKick" else HANDS, mz, t + (4 if fz == "SpinKick" else 2), a_, "metal", lead=1)
    sz.play("FightIdle", 142); mz.play("FightIdle", 140)
    # 148 the kick: Speed Zinc thrown back through the shutter (158)
    H.hit("kick_front", mz, FEET, sz, 152, mz.play("KickFront", 146, part=(0.3, 1.0)), "heavy", lead=1, push=0.0)
    sz.play("Thrown", 153, part=(0.1, 0.9))
    sz.key_loc(153, (-0.7, 2.5, 0), "LINEAR"); sz.key_loc(158, (-2.9, 2.4, 0.9), "LINEAR"); sz.key_loc(174, (-5.5, 2.4, 0.3))
    shutter((-3.2, 2.4, 0), 90, 2.6, 2.6, 158, (-4.5, 0, 0.5))
    spark_burst("shutter_sparks", (-3.2, 2.4, 1.0), 158, 400)
    burst((-3.3, 2.4, 0.2), 159, 2.5, (0.35, 0.33, 0.35), 0.5)
    area_light("street_rim", (0, 12, 4), (0, 3, 1.5), 3000, (1.0, 0.35, 0.8), 3)
    area_light("cyan", (-4, 3, 3), (0, 3, 1.5), 700, (0.3, 0.8, 1.0), 2)
    area_light("warm", (3.5, 6, 2.5), (0, 3, 1.2), 500, (1.0, 0.6, 0.3), 1.5)
    area_light("front", (0, -3, 2.5), (0, 3, 1.2), 500, (0.8, 0.85, 1.0), 3)
    cam = Cam(24, 2.8)
    cam.key(1, (1.3, 0.6, 0.9), (-0.3, 6.5, 1.0), 34)       # over Metal Zinc's shoulder: Speed Zinc coming at us
    cam.key(24, (0.6, -0.4, 0.6), (-0.4, 2.8, 0.9), 28)
    cam.key(44, (-0.2, -0.4, 0.75), (-0.1, 2.5, 1.15), 32); cam.key(54, (-0.2, -0.3, 0.8), (-0.1, 2.5, 1.2), 34)   # in close on the uppercut
    cam.key(70, (0.0, -1.2, 0.9), (0.0, 2.5, 1.15), 26)
    cam.key(110, (0.2, -1.3, 0.85), (0.0, 2.5, 1.1), 26); cam.key(140, (-0.1, -1.2, 0.85), (-0.1, 2.5, 1.1), 26)
    cam.key(152, (-0.4, -1.2, 0.8), (-0.8, 2.45, 1.0), 22)
    cam.key(174, (-1.9, -0.6, 0.8), (-3.6, 2.4, 0.8), 20)
    cam.shake(1, 174, 0.012, 0.1); cam.shake(158, 168, 0.08, 0.12)
    slam(cam, 50, "SPEED ZINC", (0.6, 1.0, 0.6))
    glare(0.3, 1.5)
    MARKS["free"] = [(146, 176)]   # the kick and his flight through the shutter
    H.solve("alley")
    return 1, 174, [50]


def beat_factory(e, q):
    """0:09 the robot factory, straight on from the alley. Speed Zinc crashes in with the shutter slats and Metal
    Zinc leaps in after him through the hole; Metal Zinc swings his saws in showers of sparks, Speed Zinc dodges
    and lands a combo; a saw strike explodes into sparks."""
    reset(e, q); build_set("factory", exposure=0.8)
    sz = Fighter("speedzinc", (-6.0, 1.8, 0.8), 90)
    mz = Fighter("metalzinc", (0.9, 1.8, 0), -90)
    # 1-16 he comes flying in and skids to Metal Zinc's feet
    sz.play("Thrown", 1, part=(0.45, 1.0)); sz.key_loc(1, (-6.0, 1.8, 1.0), "LINEAR"); sz.key_loc(12, (-0.9, 1.8, 0.0)); sz.key_loc(18, (-0.1, 1.8, 0.0))
    sz.play("GroundRise", 26, 1.2)
    shards("slats_in", (-6.0, 1.8, 1.0), 1, 6, (0.5, 0.03, 0.08), (12, 0, -1), 0.8, _metal("slat_in"), life=22)
    # Metal Zinc out of the alley after him: hidden until 12, then a leap over him to land at 36
    mz.key_loc(1, (-7.0, 1.8, -10.0), "CONSTANT"); mz.key_loc(11, (-7.0, 1.8, -10.0), "CONSTANT")
    mz.key_loc(12, (-6.4, 1.8, 1.4), "LINEAR"); mz.key_loc(24, (-2.4, 1.8, 2.0)); mz.key_loc(31, (-0.3, 1.8, 1.6)); mz.key_loc(36, (0.9, 1.8, 0.0))
    mz.play("JumpAttack", 6, part=(0.3, 0.8)); mz.play("FightIdle", 38)
    # 44 the saw hook at his head as he rises (freeze 54); he ducks under it by a hair
    sz.key_loc(40, (-0.1, 1.8, 0)); sz.key_loc(52, (-0.35, 1.8, 0))
    mz.play("Hook", 44); sz.play("Sweep", 47, 1.4, part=(0.0, 0.42))
    # 70 the saw cross: on his guard, sparks where steel meets steel, and he is pushed back
    H.hit("saw_cross", mz, ["Hand", "Arm"], sz, 76, mz.play("Cross", 70), "metal", lead=4); sz.play("GuardBlock", 76, part=(0, 0.8))
    # 92 the power punch: he slips inside it and is straight back in his face
    mz.play("PowerPunch", 92); mz.play("FightIdle", 107, blend=6); fo = sz.play("FlipOver", 95, 1.4, part=(0.0, 1.0))
    sz.key_loc(94, (-0.45, 1.8, 0)); sz.key_loc(100, (-0.45, 1.25, 0)); sz.key_loc(112, (-0.5, 1.8, 0))
    sz.play("FightIdle", min(116, int(fo.frame_end) - 3), blend=6)
    MARKS["landing"] = int(fo.frame_end)
    # 118-160 Speed Zinc's combo
    for i, (a, r) in enumerate((("Jab", "HitHead"), ("Cross", "HitHead"), ("BodyCross", "HitRib"), ("FlipKick", "HitStomach"))):
        t = 118 + i * 12
        a_ = sz.play(a, t); mz.play(r, t + 5, part=(0, 0.6))
        if a == "FlipKick": sz.play("FightIdle", int(a_.frame_end) - 4, blend=8)   # lands back in his guard
        H.hit("combo_" + a.lower(), sz, ["RightFoot", "RightToe", "RightLeg", "LeftFoot", "LeftToe", "LeftLeg"] if a == "FlipKick" else ["RightHand", "LeftHand"], mz, t + 5, a_, "metal", lead=1)
    mz.play("FightIdle", 172)
    # 180 Metal Zinc's big saw strike: sparks fill the frame (210)
    H.hit("saw_strike", mz, ["Hand", "Arm"], sz, 192, mz.play("PowerPunch", 186), "metal", lead=5); sz.play("GuardBlock", 192, part=(0, 0.7))
    spark_burst("big_sparks", (0.2, 1.4, 1.3), 200, 2600, velocity=9.0, size=0.014, life=20, gravity=0.3)
    spark_burst("big_sparks2", (0.1, 0.4, 1.3), 204, 1800, velocity=7.0, size=0.02, life=16, gravity=0.2)
    bpy.ops.mesh.primitive_ico_sphere_add(radius=0.05, location=(2.2, 3.0, 1.6)); src = bpy.context.object; src.show_instancer_for_render = False
    particles_sparks("grinder", src, -40, 240, 900, (1, 0.45, 0.1), 0.006, 3.5, 1.0)
    point_light("grinder_glow", (2.2, 3.0, 1.6), 300, (1, 0.5, 0.15), 0.1)
    smoke((1.5, 3.6, 0.8), (3.5, 1.2, 1.4), 0.25, (0.55, 0.5, 0.48))
    three_point((0.3, 1.8, 1.0), rim_a=(1, 0.5, 0.2), rim_b=(0.6, 0.4, 1.0))
    cam = Cam(24, 2.4)
    cam.key(1, (-4.6, -1.2, 0.5), (-4.0, 1.8, 0.7)); cam.key(16, (-1.6, -1.5, 0.45), (-0.4, 1.8, 0.6), 22)
    cam.key(50, (-1.2, -1.2, 0.6), (0.6, 1.8, 1.4), 22); cam.key(90, (-0.6, -1.9, 0.8), (-0.4, 1.5, 1.1), 24)
    cam.key(150, (0.2, -1.8, 0.9), (0.3, 1.8, 1.2), 26); cam.key(200, (0.4, -0.9, 1.1), (0.2, 1.6, 1.3), 30); cam.key(212, (0.3, -0.2, 1.2), (0.2, 1.5, 1.3), 34)
    cam.shake(1, 212, 0.012, 0.1)
    for fr in (50, 76, 100, 200): cam.shake(fr, fr + 6, 0.05, 0.12)
    slam(cam, 54, "METAL ZINC", (0.75, 0.55, 1.0), side="RIGHT")
    # the cut is carried by the sparks themselves: a last burst right at the lens keeps the frame full of shape and
    # light to the end; the warm wash never goes past 60%, so it is never a flat card
    spark_burst("big_sparks3", (0.3, 0.2, 1.25), 207, 700, velocity=6.0, size=0.011, life=12, gravity=0.2)
    point_light("spark_core", (0.3, 0.4, 1.3), 0, (1, 0.7, 0.4), 0.4)
    light_key(bpy.data.objects["spark_core"], ((198, 0), (204, 120), (212, 220)))
    fade_plane(cam, ((1, 0), (204, 0), (208, 0.3), (212, 0.6)), (1.0, 0.75, 0.45), "spark_white")
    glare(0.3, 1.5)
    MARKS["free"] = [(1, 46)]      # flying in through the hole, and Metal Zinc's leap after him
    H.solve("factory")
    return 1, 212, [54]


def face_light(f, f0, f1, power=18, col=(0.95, 0.97, 1.0), every=2):
    """A soft spot on a fighter's face from the camera side (lighting only that fighter), keyed every few frames."""
    if os.environ.get("FILM_NOREAD"): return None
    sc = bpy.context.scene; cam = sc.camera
    rec = bpy.data.collections.new(f.key + "_facelit")
    for o in f.meshes: rec.objects.link(o)
    d = bpy.data.lights.new(f.key + "_face", "SPOT"); d.energy = power; d.color = col; d.shadow_soft_size = 0.35
    d.spot_size = math.radians(32); d.spot_blend = 0.8; d.specular_factor = 0.3
    L = bpy.data.objects.new(f.key + "_face", d); sc.collection.objects.link(L)
    L.light_linking.receiver_collection = rec
    aim = bpy.data.objects.new(f.key + "_face_aim", None); sc.collection.objects.link(aim)
    c = aim.constraints.new("COPY_LOCATION"); c.target = f.arm; c.subtarget = f.find_bone("Head").name
    t = L.constraints.new("TRACK_TO"); t.target = aim; t.track_axis = "TRACK_NEGATIVE_Z"; t.up_axis = "UP_Y"
    for fr in list(range(f0, f1 + 1, every)) + [f1]:
        sc.frame_set(fr)
        hd = f.bone_world("Head", fr); cp = cam.matrix_world.translation
        fwd = Vector((cp.x - hd.x, cp.y - hd.y, 0)); fwd = fwd.normalized() if fwd.length > 1e-3 else Vector((0, -1, 0))
        L.location = hd + fwd * 1.1 + Vector((0, 0, 0.35)); L.keyframe_insert("location", frame=fr)
    return L


def beat_shrine(e, q):
    """0:18 the snowy shrine, in three clear beats: Fire King's flaming slash bites into Ice Queen's frost wall and
    stops there; her frost blast knocks him back; his cut and her frost meet and the steam clash throws both apart.
    Tighter and cleaner than before: a closer camera with a shallow focus, half the snow, shards and sparks, the
    fighters kept apart so the long burning blade never passes through her, and a light on her face."""
    reset(e, q); build_set("shrine", exposure=0.62)
    bpy.context.scene.eevee.volumetric_tile_size = "2"   # flames need fine volume detail
    snow(count=1800)
    X = 2.6   # where she stands: far enough that his long burning blade stops short of her
    fk = Fighter("fireking", (-1.4, 0, 0), 90); blade = fk.sword(glow=FIRE)
    FX.blade_fire(blade, 1.05 * max(0.5, fk.height / 1.85), 0.13, ((1, 0.6), (36, 1.0), (52, 1.4), (70, 1.0), (124, 1.5), (148, 1.0)))
    iq = Fighter("icequeen", (X, 0, 0), -90)
    embers((0, 0.5, 3.0), (3, 2), 150, -20, 14)
    fk.play("SwordGuard", 1); iq.play("FightIdle", 1)
    # beat 1: he charges in and cuts; the blade bites into her frost wall and stops there (freeze 52 mid cut)
    fk.walk("GorillaRun", 18, 36, (-1.4, 0, 0), (-0.45, 0, 0), 1.2)
    fk.play("SwordOutward", 38, part=(0.0, 0.85)); fk.key_loc(52, (-0.35, 0, 0))
    iq.play("SpellCast", 34, part=(0.0, 0.7)); iq.key_loc(30, (X, 0, 0))
    WX = 1.3   # the wall, between his blade tip and her
    wall = FX.frost_wall("wall", WX, -1.3, 1.3, 38)
    wall_m = bpy.data.materials["wall_ice"]
    steam_burst((WX - 0.1, 0, 1.0), 54, 1.0, 2.0, 34, "cut_steam")
    spark_burst("cut_sparks", (WX - 0.1, 0, 1.1), 54, 140, (1, 0.5, 0.15), 3.0)
    shards("wall_break", (WX, 0, 1.0), 72, 9, (0.08, 0.08, 0.2), (2.0, 0, 1.0), 1.2, wall_m, life=28, shape="ico")
    for c in wall:
        c.hide_render = False; c.keyframe_insert("hide_render", frame=71)
        c.hide_render = True; c.keyframe_insert("hide_render", frame=72)
    fk.play("SwordGuard", 66, blend=8); fk.key_loc(66, (-0.35, 0, 0)); fk.key_loc(80, (-0.6, 0, 0))   # he draws the blade back out
    # beat 2: her frost blast (freeze 92: ICE QUEEN, close on her) knocks him back
    iq.play("SpellCast2", 78, part=(0.0, 0.6))
    S.ice_fx(fk, iq, fk.find_bone("SwordTip").name, cast=86, hit=104)
    fk.play("HitStomach", 103, blend=1, part=(0, 0.85)); fk.key_loc(103, (-0.6, 0, 0), "LINEAR"); fk.key_loc(112, (-1.2, 0, 0))
    steam_burst((-0.9, 0, 1.2), 104, 0.9, 2.0, 26, "frost_hit")
    # beat 3: he comes straight back in; his cut and her frost meet between them and blow up in steam; both thrown back
    fk.play("SwordGuard", 112, blend=4); fk.key_loc(114, (-1.2, 0, 0)); fk.key_loc(122, (-0.5, 0, 0))
    fk.play("SwordOutward", 116, part=(0.0, 0.7)); iq.play("SpellCast2", 115, part=(0.1, 0.5))
    fk.play("HitHead", 127, blend=1, part=(0, 0.8)); iq.play("HitHead", 127, blend=1, part=(0, 0.8))
    fk.key_loc(126, (-0.5, 0, 0), "LINEAR"); fk.key_loc(136, (-1.2, 0, 0))
    iq.key_loc(126, (X, 0, 0), "LINEAR"); iq.key_loc(136, (X + 0.6, 0, 0))
    MARKS["sfx"] = [(126, "boom")]
    # the clash: a contained puff between them (never more than about a third of the frame), lit from inside
    steam_burst((1.0, 0.4, 1.2), 124, 1.0, 3.0, 44, "big_steam")
    steam_burst((1.0, 1.3, 1.5), 130, 0.9, 2.5, 36, "big_steam2")
    hand_vapour(iq, 1, 148, 1.0)
    sun("moon", (55, 0, 150), 1.2, (0.55, 0.65, 1.0), 1.5)
    area_light("rim_cold", (4.0, 3.5, 3.2), (1.0, 0, 1.2), 1500, ICE, 1.5)
    area_light("rim_warm", (-3.5, 3.2, 3.0), (-1, 0, 1.2), 1300, (1.0, 0.55, 0.25), 1.5)
    area_light("key", (0.8, -4.5, 3.2), (0.4, 0, 1.2), 300, (0.85, 0.85, 1.0), 3.0)
    cam = Cam(30, 1.8)
    cam.key(1, (0.9, -4.2, 2.0), (1.0, 0, 1.3), 30); cam.key(24, (-1.0, -3.4, 0.9), (0.3, 0, 1.2), 30)
    cam.key(52, (0.1, -3.3, 1.0), (0.9, 0, 1.2), 30); cam.key(76, (1.1, -3.3, 1.1), (1.2, 0, 1.3), 30)
    cam.key(86, (1.45, -1.9, 1.6), (2.6, 0, 1.55), 52); cam.key(94, (1.45, -1.9, 1.6), (2.6, 0, 1.55), 52)   # close on her face for her name
    cam.key(104, (0.6, -3.6, 1.0), (0.7, 0, 1.2), 30); cam.key(126, (0.85, -3.5, 1.15), (0.85, 0, 1.25), 30)
    cam.key(148, (0.85, -3.9, 1.2), (0.85, 0, 1.25), 28)
    cam.shake(1, 148, 0.012, 0.3); cam.shake(54, 62, 0.05, 0.12); cam.shake(124, 138, 0.06, 0.12)
    MARKS["cam"] = cam
    slam(cam, 52, "FIRE KING", (1, 0.62, 0.32))
    slam(cam, 92, "ICE QUEEN", (0.75, 0.9, 1.0), side="RIGHT", near=0.8, y=-0.2)   # in front of her, clear of her head
    face_light(iq, 1, 148, 16)
    readable(iq, 1, 148, key=3, rim=40, rim_cols=((0.6, 0.8, 1.0), (0.55, 0.75, 1.0)))
    sl = point_light("steam_glow", (1.0, 0.4, 1.3), 0, (1.0, 0.7, 0.45), 0.6)
    light_key(sl, ((122, 0), (126, 600), (138, 300), (148, 500)))
    sb = point_light("steam_back", (1.0, 1.8, 1.6), 0, (0.6, 0.8, 1.0), 0.8)
    light_key(sb, ((122, 0), (128, 900), (148, 1200)))
    fade_plane(cam, ((1, 0), (140, 0), (146, 0.2), (148, 0.3)), (0.92, 0.94, 0.97), "steam_white")
    glare(0.25, 2.0)
    H.solve("shrine")
    return 1, 148, [52, 92]


def beat_castle(e, q):
    """0:28 the castle courtyard: the steam clears on Sir Aurelius parrying the Phantom and driving him back;
    a shield bash sends him through a hanging banner."""
    reset(e, q); build_set("castle", exposure=0.95)
    sa = Fighter("aurelius", (-0.9, 0, 0), 90); sa.sword()
    ph = Fighter("phantom", (0.9, 0, 0), -90); ph.sword()
    st = steam_burst((0.2, 0.6, 1.2), -40, 3.0, 2.2, 56, "clearing")   # thin drifts already up as the shot opens, gone by 16
    H.hit("ph_chop", ph, ["sword"], sa, 6, ph.play("SwordChop", 1), "metal", lead=5); sa.play("GuardBlock", 6, part=(0, 0.7))
    # 18 the Phantom's flip slash comes down on Aurelius' guard (freeze 46: PHANTOM WARRIOR)
    H.hit("ph_flipslash", ph, ["sword"], sa, 44, ph.play("FlipSlash", 18, part=(0.0, 0.85)), "metal", lead=2); sa.play("GuardBlock", 44, part=(0, 0.7))
    ph.play("SwordGuard", 52); sa.play("SwordGuard", 52); ph.key_loc(18, (0.9, 0, 0)); ph.key_loc(51, (0.9, 0, 0))   # (he flips from his mark)
    # 60-130 Aurelius drives him back across the yard, blow after blow
    for i, (a, p) in enumerate((("SwordChop", "GuardBlock"), ("SwordHeavy", "HitStomach"), ("SwordOutward", "GuardBlock"))):
        t = 60 + i * 22
        H.hit("drive_%d" % i, sa, ["sword"], ph, t + 6, sa.play(a, t), "metal", lead=1 if p == "HitStomach" else 5); ph.play(p, t + 6, part=(0, 0.7))
        # in sword reach, from where the Phantom's flip slash brought him down (x 0.15)
        sa.key_loc(t, (-0.9 + i * 0.7, 0, 0)); sa.key_loc(t + 20, (-0.2 + i * 0.7, 0, 0))
        ph.key_loc(t + 4, (0.2 + i * 0.7, 0, 0)); ph.key_loc(t + 22, (0.9 + i * 0.7, 0, 0))
    # 130 the bash (freeze 140): the Phantom thrown back through the banner (150)
    H.hit("bash", sa, ["RightHand", "LeftHand"], ph, 140, sa.play("PowerPunch", 130), "heavy", lead=0); ph.play("Thrown", 140, part=(0.1, 0.9))
    ph.key_loc(140, (2.35, 0, 0), "LINEAR"); ph.key_loc(150, (4.6, 0, 0.9), "LINEAR"); ph.key_loc(170, (6.6, 0.6, 0.3))
    sa.play("SwordGuard", 156)
    for f, x in ((10, -0.1), (40, 0.1), (66, 0.5), (88, 1.2), (110, 1.9)):
        bpy.ops.mesh.primitive_ico_sphere_add(radius=0.03, location=(x, 0, 1.35)); s_ = bpy.context.object; s_.show_instancer_for_render = False
        particles_sparks("clash%d" % f, s_, f, f + 2, 70, (1, 0.6, 0.25), 0.004, 2.8, 1.0)
    sun("sun", (40, 0, 200), 3.5, (1, 0.88, 0.7), 1.0)
    area_light("fill", (0, -5, 2), (0, 0, 1.2), 300, (0.8, 0.85, 1.0), 4)
    cam = Cam(24, 2.8)
    cam.key(1, (-0.3, -2.4, 1.0), (0, 0, 1.3)); cam.key(40, (0.9, -1.9, 1.0), (0.3, 0, 1.45), 30); cam.key(52, (0.9, -1.9, 1.0), (0.3, 0, 1.45), 30)
    cam.key(64, (-0.6, -2.6, 0.7), (0.2, 0, 1.3), 26)
    cam.key(128, (1.0, -2.6, 0.5), (1.4, 0, 1.4), 26); cam.key(150, (3.4, -3.0, 0.9), (4.6, 0.6, 1.3), 24); cam.key(170, (4.2, -3.4, 1.1), (5.6, 1.0, 1.2), 26)   # stays inside the backdrop
    cam.shake(1, 170, 0.01, 0.1); cam.shake(130, 140, 0.05, 0.12)
    slam(cam, 46, "PHANTOM WARRIOR", (0.8, 0.8, 0.92), side="RIGHT")
    slam(cam, 140, "SIR AURELIUS", (1.0, 0.8, 0.35))
    MARKS["free"] = [(138, 170)]   # the bash: thrown through the banner
    H.solve("castle")
    readable(ph, 1, 170, key=6, rim=35, rim_cols=((1.0, 0.8, 0.55), (0.7, 0.75, 1.0)))
    FX.cloth_banner((4.7, 0, 0), 90, 1.6, 3.0, 150, (4, 0, 0.5), 172)   # last: it runs its simulation over the whole shot
    glare(0.25, 1.8)
    return 1, 170, [46, 140]


def dissolve(f, f0, f1, edge=(0.6, 0.85, 1.0)):
    """The fighter breaks up and fades away between f0 and f1: a noise mask eats him from the edges in, with a thin
    glowing rim on the breakup, until he is gone. Works on every material of his meshes and his props."""
    mats = []
    objs = list(f.meshes) + [c for h in f.props for c in h.children_recursive if c.type == "MESH"]
    for o in objs:
        for sl in o.material_slots:
            if sl.material and sl.material not in mats: mats.append(sl.material)
    for m in mats:
        nt = m.node_tree; N, Lk = nt.nodes, nt.links
        out = next((n for n in N if n.type == "OUTPUT_MATERIAL" and n.is_active_output), None)
        if out is None or not out.inputs["Surface"].is_linked: continue
        src = out.inputs["Surface"].links[0].from_socket
        tc = N.new("ShaderNodeTexCoord"); nz = N.new("ShaderNodeTexNoise"); nz.inputs["Scale"].default_value = 9.0
        nz.inputs["Detail"].default_value = 4.0; Lk.new(tc.outputs["Object"], nz.inputs["Vector"])
        v = N.new("ShaderNodeValue"); v.name = "dissolve"
        v.outputs[0].default_value = 0.0; v.outputs[0].keyframe_insert("default_value", frame=f0)
        v.outputs[0].default_value = 1.0; v.outputs[0].keyframe_insert("default_value", frame=f1)
        sub = N.new("ShaderNodeMath"); sub.operation = "SUBTRACT"          # >0 where gone
        mul = N.new("ShaderNodeMath"); mul.operation = "MULTIPLY_ADD"; mul.inputs[1].default_value = 1.7; mul.inputs[2].default_value = -0.4
        Lk.new(v.outputs[0], mul.inputs[0]); Lk.new(mul.outputs[0], sub.inputs[0]); Lk.new(nz.outputs["Fac"], sub.inputs[1])
        gone = N.new("ShaderNodeMath"); gone.operation = "GREATER_THAN"; gone.inputs[1].default_value = 0.0; Lk.new(sub.outputs[0], gone.inputs[0])
        rim = N.new("ShaderNodeMath"); rim.operation = "COMPARE"; rim.inputs[1].default_value = -0.03; rim.inputs[2].default_value = 0.03
        Lk.new(sub.outputs[0], rim.inputs[0])
        em = N.new("ShaderNodeEmission"); em.inputs["Color"].default_value = (*edge, 1); em.inputs["Strength"].default_value = 2.5
        mix1 = N.new("ShaderNodeMixShader"); Lk.new(rim.outputs[0], mix1.inputs[0]); Lk.new(src, mix1.inputs[1]); Lk.new(em.outputs[0], mix1.inputs[2])
        tr = N.new("ShaderNodeBsdfTransparent")
        mix2 = N.new("ShaderNodeMixShader"); Lk.new(gone.outputs[0], mix2.inputs[0]); Lk.new(mix1.outputs[0], mix2.inputs[1]); Lk.new(tr.outputs[0], mix2.inputs[2])
        Lk.new(mix2.outputs[0], out.inputs["Surface"])
        try: m.surface_render_method = "DITHERED"
        except Exception: pass
    for o in objs:   # gone for good after f1 (no stray rim pixels, no shadow)
        o.hide_render = False; o.keyframe_insert("hide_render", frame=f1)
        o.hide_render = True; o.keyframe_insert("hide_render", frame=f1 + 1)


TK = (0.55, 0.85, 1.0)   # Chrome Sea's telekinesis: blue-white
TK_SHIELD = (0.25, 0.6, 1.0)


def _temple_stone():
    """Weathered temple stone: two greys broken up by noise, with a little bump."""
    m = bpy.data.materials.new("temple_pillar"); m.use_nodes = True; N, Lk = m.node_tree.nodes, m.node_tree.links
    b = N["Principled BSDF"]; b.inputs["Roughness"].default_value = 0.92
    tc = N.new("ShaderNodeTexCoord"); nz = N.new("ShaderNodeTexNoise"); nz.inputs["Scale"].default_value = 6.0; nz.inputs["Detail"].default_value = 8.0
    Lk.new(tc.outputs["Object"], nz.inputs["Vector"])
    rp = N.new("ShaderNodeValToRGB"); rp.color_ramp.elements[0].color = (0.05, 0.048, 0.04, 1); rp.color_ramp.elements[1].color = (0.16, 0.15, 0.12, 1)
    Lk.new(nz.outputs["Fac"], rp.inputs[0]); Lk.new(rp.outputs[0], b.inputs["Base Color"])
    bm = N.new("ShaderNodeBump"); bm.inputs["Strength"].default_value = 0.4; Lk.new(nz.outputs["Fac"], bm.inputs["Height"]); Lk.new(bm.outputs[0], b.inputs["Normal"])
    return m


def _tk_mat(name, strength=12.0, alpha=1.0, color=TK):
    m = bpy.data.materials.new(name); m.use_nodes = True; N, Lk = m.node_tree.nodes, m.node_tree.links
    for n in list(N): N.remove(n)
    em = N.new("ShaderNodeEmission"); em.inputs["Color"].default_value = (*color, 1); em.inputs["Strength"].default_value = strength
    out = N.new("ShaderNodeOutputMaterial")
    if alpha < 1.0:
        tr = N.new("ShaderNodeBsdfTransparent"); mx = N.new("ShaderNodeMixShader"); mx.inputs[0].default_value = alpha
        Lk.new(tr.outputs[0], mx.inputs[1]); Lk.new(em.outputs[0], mx.inputs[2]); Lk.new(mx.outputs[0], out.inputs["Surface"])
        try: m.surface_render_method = "BLENDED"
        except Exception: pass
    else:
        Lk.new(em.outputs[0], out.inputs["Surface"])
    return m, em


def _no_shadow(o):
    try: o.visible_shadow = False
    except Exception: pass


def _bolt(name, src_fn, dst_fn, f0, f1):
    """A blue-white bolt of her power from her palm (src_fn(frame)) into him (dst_fn(frame)), landing at f1."""
    bpy.ops.mesh.primitive_uv_sphere_add(radius=0.12, segments=16, ring_count=8); b = bpy.context.object; b.name = name
    b.data.materials.append(_tk_mat(name + "_m", 30.0)[0]); _no_shadow(b)
    a = Vector(src_fn(f0)); z = Vector(dst_fn(f1))
    for t in range(f0, f1 + 1):
        u = (t - f0) / max(1, f1 - f0); b.location = a.lerp(z, u); b.keyframe_insert("location", frame=t)
    FX._vis(b, f0, f1)
    L = point_light(name + "_l", (0, 0, 0), 0, TK, 0.1); L.parent = b
    light_key(L, ((f0 - 1, 0), (f0, 400), (f1, 600), (f1 + 1, 0)))
    FX.water_stream(name + "_trail", a, z, f0, 10, 1.5, 0.06, thick=0.02, droplets=20, mist=2, seed=hash(name) % 50)
    spark_burst(name + "_hit", tuple(z), f1, 160, TK, 4.0, 0.012, 12, 0.6)
    FX.splash(name + "_spl", z, f1, 50, 2.2, tuple(z - a), 0.8, 1.0, seed=hash(name) % 31, life=18)
    return z


def _rocks(name, loc, f, n=14, direction=(0, 0, 1), speed=3.0, seed=1):
    """Chunks of stone thrown off a break, falling under gravity."""
    rnd = random.Random(seed); me = FX._rock_mesh(); d0 = Vector(direction).normalized()
    for i in range(n):
        o = bpy.data.objects.new(f"{name}{i}", me); bpy.context.scene.collection.objects.link(o)
        s = rnd.uniform(2.5, 6.0); o.scale = (s, s, s)
        v = (d0 + Vector((rnd.uniform(-0.8, 0.8), rnd.uniform(-0.8, 0.8), rnd.uniform(0.0, 0.9)))).normalized() * speed * rnd.uniform(0.6, 1.3)
        p = Vector(loc)
        for k in range(0, 31, 3):
            t = k / 30.0; q = p + v * t + Vector((0, 0, -4.9 * t * t))
            if q.z < 0.05: q.z = 0.05
            o.location = q; o.keyframe_insert("location", frame=f + k)
            o.rotation_euler = (k * 0.3 * (i % 3 - 1), k * 0.25, k * 0.2); o.keyframe_insert("rotation_euler", frame=f + k)
        o.hide_render = True; o.keyframe_insert("hide_render", frame=f - 1); o.hide_render = False; o.keyframe_insert("hide_render", frame=f)


def _stone(name, size, loc, mat):
    bpy.ops.mesh.primitive_cylinder_add(vertices=10, radius=size[0], depth=size[1], location=loc); o = bpy.context.object
    o.name = name; o.data.materials.append(mat)
    return o


def beat_temple(e, q):
    """0:36 the jungle temple, all action: Chrome Sea floats backwards fast with Intaragias chasing her, jaws
    snapping; she slips aside and he crashes through a temple pillar. She catches the falling top of it in her
    telekinetic grip and smashes it into his side. He roars it off and charges again; she flips over him and
    blasts the back of his head; he spins his tail into her and she stops it on a shield, skidding back. Three
    blows up close (his claws, her kick, her water-fist), a big telekinetic push that skids him metres back, and
    he comes again with the tail and swats her away: the cut, through the spray."""
    reset(e, q); build_set("temple", exposure=0.95)
    dn = Fighter("dino", (-6.0, 1.0, 0), 90)
    cs = Fighter("chromesea", (-2.0, 1.2, 0), -90)
    sc = bpy.context.scene
    cs.play("FightIdle", 1, 0.6, repeat=6); cs.float_legs(1, 400, upright=True)
    FX.contact_shadow(cs, 1, 230); FX.mist_aura(cs, 1, 230)
    stone = _temple_stone()
    # 1-24 the chase: she floats backwards fast, he runs her down snapping (claws at 10)
    dn.walk("GorillaRun", 1, 24, (-6.0, 1.0, 0), (1.3, 1.0, 0)); dn.play("ClawSwipe", 8, 1.3, blend=3)
    cs.hover(1, 18, (-2.0, 1.2, 0), (1.4, 1.2, 0), ease=False)
    # 18-26 she slips aside, up the steps; he can't stop and crashes into the pillar (26)
    cs.hover(18, 28, (1.4, 1.2, 0), (2.0, -0.5, 0)); cs.play("FlipOver", 16, 1.4, blend=3, part=(0.1, 0.7))
    pil = (2.5, 0.9)
    stump = _stone("pillar_stump", (0.4, 0.8), (pil[0], pil[1], 0.4), stone)
    mid = _stone("pillar_mid", (0.4, 0.9), (pil[0], pil[1], 1.25), stone)
    top = _stone("pillar_top", (0.4, 1.0), (pil[0], pil[1], 2.2), stone)
    dn.key_loc(24, (1.3, 1.0, 0)); dn.key_loc(26, (1.75, 1.0, 0), "LINEAR")
    dn.play("HitHead", 26, part=(0, 0.8)); dn.key_loc(34, (1.15, 1.0, 0))
    FX.ground_impact((pil[0], pil[1], 0.05), 26, 3.5, 0.6, (0.4, 0.37, 0.3), "pillar_dust", seed=21)
    burst((pil[0] - 0.2, pil[1], 1.4), 26, 2.0, (0.42, 0.38, 0.3), 0.45, 40)
    _rocks("pillar_rock", (pil[0] - 0.3, pil[1], 1.3), 26, 16, (1, -0.3, 0.6), 3.2, seed=4)
    for o, keys in ((mid, ((26, (pil[0], pil[1], 1.25), (0, 0, 0)), (32, (pil[0] + 0.5, pil[1] + 0.2, 1.0), (0, 0.6, 0)),
                           (38, (pil[0] + 1.0, pil[1] + 0.4, 0.4), (0, 1.5, 0.2)))),):
        for fr, p, r in keys:
            o.location = p; o.keyframe_insert("location", frame=fr); o.rotation_euler = r; o.keyframe_insert("rotation_euler", frame=fr)
    # 26-42 she catches the falling top in her grip and lifts it (freeze 38: CHROME SEA)
    cs.play("ChokeLift", 26, 0.9, blend=4, part=(0.2, 0.5))
    tkey = ((26, (pil[0], pil[1], 2.2), (0, 0, 0)), (30, (pil[0] + 0.1, pil[1] + 0.2, 1.95), (0.3, 0.2, 0)),
            (36, (2.4, -0.1, 2.5), (0.6, 0.5, 0.4)), (42, (2.3, -0.3, 2.9), (1.0, 0.9, 0.9)))
    for fr, p, r in tkey:
        top.location = p; top.keyframe_insert("location", frame=fr); top.rotation_euler = r; top.keyframe_insert("rotation_euler", frame=fr)
    tm, tem = _tk_mat("pillar_grip", 0.0, 0.12, TK_SHIELD)
    shell = _stone("pillar_grip", (0.46, 1.08), (0, 0, 0), tm); shell.parent = top; shell.location = (0, 0, 0); _no_shadow(shell)
    for fr, s in ((29, 0.0), (31, 0.8), (42, 1.0), (49, 1.4), (50, 0.0)):
        tem.inputs["Strength"].default_value = s; tem.inputs["Strength"].keyframe_insert("default_value", frame=fr)
    gl = point_light("grip_glow", (0, 0, 0), 0, TK, 0.5); gl.parent = top
    light_key(gl, ((29, 0), (31, 600), (49, 900), (50, 0)))
    FX.telekinesis(cs, lambda t: (sc.frame_set(t), top.matrix_world.translation.copy())[1], 30, 48, every=6)
    # 44-50 hurled into his side: it smashes (50), he staggers sideways
    cs.play("ThrowA", 40, 1.3, blend=3, part=(0.45, 0.85))
    dn.key_loc(44, (1.15, 1.0, 0))
    # BIG HIT 1: the chunk folds him and throws him off his feet, sideways up the stones; he lands hard and skids
    dn.play("Thrown", 49, 1.3, blend=1, part=(0.05, 0.55))
    dn.key_loc(50, (1.15, 1.0, 0), "LINEAR"); dn.key_loc(53, (1.0, 1.8, 0.55), "LINEAR"); dn.key_loc(56, (0.85, 2.5, 0.0), "LINEAR")
    dn.key_loc(62, (0.8, 2.9, 0.0))
    land1 = Vector((0.85, 2.5, 0.05))
    cracks(tuple(land1), 56, 9, 2.4, seed=31); FX.ground_impact(tuple(land1), 56, 5.0, 1.0, (0.4, 0.37, 0.3), "land1_dust", seed=32)
    burst((0.85, 2.6, 0.5), 56, 3.0, (0.42, 0.38, 0.3), 0.6, 50)
    _rocks("land1_rock", land1 + Vector((0, 0, 0.2)), 56, 14, (0, 1, 0.8), 3.0, seed=33)
    hitp = dn.chest(50) + Vector((0.05, -0.35, 0.15))
    top.location = hitp; top.keyframe_insert("location", frame=50); top.rotation_euler = (1.6, 1.4, 1.5); top.keyframe_insert("rotation_euler", frame=50)
    for fr in (50, 51):
        top.hide_render = fr == 51; top.keyframe_insert("hide_render", frame=fr)
    shell.hide_render = False; shell.keyframe_insert("hide_render", frame=50); shell.hide_render = True; shell.keyframe_insert("hide_render", frame=51)
    burst(tuple(hitp), 50, 1.8, (0.42, 0.38, 0.3), 0.5, 40)
    _rocks("block_rock", hitp, 50, 30, (0.2, 1, 0.6), 4.2, seed=7)
    for i, (dx, dy, dz) in enumerate(((0.5, 1.8, 1.1), (-0.4, 2.0, 1.5), (0.9, 1.5, 0.6))):   # the chunk bursts into big pieces
        pc = _stone("chunk_piece%d" % i, (0.15, 0.26), tuple(hitp), stone)
        for k in range(0, 25, 3):
            t = k / 30.0; q = hitp + Vector((dx, dy, dz)) * (t * 3.0) + Vector((0, 0, -4.9 * t * t))
            if q.z < 0.2: q.z = 0.2
            pc.location = q; pc.keyframe_insert("location", frame=50 + k)
            pc.rotation_euler = (k * 0.4, k * 0.3 * (i - 1), k * 0.2); pc.keyframe_insert("rotation_euler", frame=50 + k)
        pc.hide_render = True; pc.keyframe_insert("hide_render", frame=49); pc.hide_render = False; pc.keyframe_insert("hide_render", frame=50)
    # 50-66 he roars it off (freeze 58: INTARAGIAS, BOSS) while she glides out to the right, past the broken pillar
    dn.play("RoarMutant", 58, 1.6, blend=4, part=(0.05, 0.5)); dn.key_loc(66, (0.9, 2.6, 0))
    cs.hover(28, 66, (2.0, -0.5, 0), (3.8, 1.3, 0))
    # 66-78 he charges; she flips over him (apex 79) and blasts the back of his head (84); he stumbles on
    dn.walk("GorillaRun", 66, 80, (0.9, 2.6, 0), (3.0, 1.1, 0)); dn.play("ClawSwipe", 72, 1.3, blend=3)
    for fr, p in ((70, (3.8, 1.3, 0.42)), (74, (3.5, 1.2, 1.7)), (79, (2.7, 1.2, 3.0)), (84, (1.7, 1.2, 2.5)), (90, (0.9, 1.2, 0.42))):
        cs.key_loc(fr, p)
    cs.play("FlipOver", 71, 1.05, blend=3); cs.key_yaw(73, -90); cs.key_yaw(87, 90)
    cs.play("Cross", 79, 1.2, blend=3)
    _bolt("bolt_head", lambda t: cs.bone_world("RightHand", t), lambda t: dn.bone_world("Head", t), 81, 84)
    dn.play("HitHead", 84, part=(0, 0.8)); dn.key_loc(80, (3.0, 1.1, 0)); dn.key_loc(84, (3.15, 1.1, 0)); dn.key_loc(90, (3.5, 1.1, 0))
    # 90-98 he turns on her; the tail spin (contact ~109) meets her shield; she skids back
    dn.key_yaw(90, 90); dn.key_yaw(98, -90)
    ts = dn.play("TailSmack", 96, 1.5, blend=3)
    tip_bone = next((n for n in ("Tail6", "Tail5", "Tail4") if dn.find_bone(n)), "Tail4")
    best = min(range(102, 118), key=lambda t: dn.bone_world(tip_bone, t).x)
    tip = dn.bone_world(tip_bone, best); C = best
    me_x = tip.x - 0.6
    cs.hover(90, C - 1, (0.9, 1.2, 0), (me_x, 1.2, 0)); cs.play("GuardBlock", C - 6, 1.2, blend=3, part=(0, 0.7))
    bpy.ops.mesh.primitive_uv_sphere_add(radius=0.75, segments=32, ring_count=16, location=(tip.x - 0.12, 1.2, max(1.0, tip.z)))
    sh = bpy.context.object; sh.name = "tk_shield"; shm, shem = _tk_mat("tk_shield_m", 0.0, 0.18, TK_SHIELD); sh.data.materials.append(shm); _no_shadow(sh)
    for fr, s, st in ((C - 5, 0.01, 0.0), (C - 3, 1.0, 1.5), (C, 1.05, 5.0), (C + 4, 1.0, 2.0), (C + 9, 0.9, 0.0)):
        sh.scale = (0.12 * s, s, 1.15 * s); sh.keyframe_insert("scale", frame=fr)
        shem.inputs["Strength"].default_value = st; shem.inputs["Strength"].keyframe_insert("default_value", frame=fr)
    FX._vis(sh, C - 5, C + 9)
    spark_burst("shield_flash", (tip.x - 0.12, 1.2, tip.z), C, 220, TK, 4.5, 0.012, 14, 0.5)
    FX.splash("shield_spl", Vector((tip.x - 0.15, 1.2, tip.z)), C, 60, 2.6, (-0.3, -0.6, 0.6), 0.9, 1.0, seed=12, life=20)
    cs.hover(C, C + 10, (me_x, 1.2, 0), (me_x - 1.2, 1.2, 0))
    FX.ground_spray(cs, ((C, 1.2), (C + 6, 0.8)), 0.0)
    # 116-150 up close: his claws rake her (124), her kick to his ribs (136), her water-fist to his jaw (146)
    x0 = me_x - 1.2
    dn.walk("GorillaWalk", 112, 122, (3.5, 1.1, 0), (x0 + 1.6, 1.1, 0))
    cs.hover(C + 10, 160, (x0, 1.2, 0), (x0 + 0.2, 1.2, 0))
    H.hit("t_claw", dn, ["RightHand", "LeftHand"], cs, 124, dn.play("ClawSwipe", 116, 1.2, blend=3), "body", lead=1)
    cs.play("HitHead", 124, part=(0, 0.7))
    H.hit("t_kick", cs, ["RightFoot", "LeftFoot", "RightLeg", "LeftLeg"], dn, 136, cs.play("KickSide", 126, 1.3, blend=3), "heavy", lead=1)
    dn.play("HitRib", 136, part=(0, 0.75))
    H.hit("t_fist", cs, ["RightHand", "LeftHand"], dn, 146, cs.play("Cross", 140, 1.2, blend=3), "heavy", lead=1)
    dn.play("HitHead", 146, part=(0, 0.75))
    FX.splash("fist_spl", dn.bone_world("Head", 147), 147, 60, 2.8, (1, -0.2, 0.4), 0.8, 1.1, seed=14, life=20)
    # 150-176 the big push: she gathers it (palm glow), throws both hands (164); he skids back metres in the dust
    cs.play("ThrowA", 150, 1.5, blend=4, part=(0.3, 0.85))
    FX.palm_knot(cs, ((1, 0.3), (28, 0.9), (50, 0.4), (150, 0.4), (162, 1.6), (166, 0.3), (230, 0.3)))
    P = 164; d0 = dn.arm.location.copy(); sc.frame_set(P); d0 = dn.arm.location.copy()
    # BIG HIT 2: blown clean off his feet, flying back, slammed down on the stones metres away and skidding
    dn.play("Thrown", P - 1, 1.2, blend=1, part=(0.05, 0.75))
    dn.key_loc(P, tuple(d0), "LINEAR"); dn.key_loc(P + 4, (d0.x + 1.6, d0.y, 0.9), "LINEAR"); dn.key_loc(P + 8, (d0.x + 3.2, d0.y, 0.0), "LINEAR")
    dn.key_loc(P + 14, (d0.x + 4.0, d0.y, 0))
    land2 = Vector((d0.x + 3.2, d0.y, 0.05))
    cracks(tuple(land2), P + 8, 11, 2.8, seed=41); FX.ground_impact(tuple(land2), P + 8, 6.0, 1.2, (0.4, 0.37, 0.3), "land2_dust", seed=42)
    burst(tuple(land2 + Vector((0, 0, 0.5))), P + 8, 3.4, (0.42, 0.38, 0.3), 0.65, 50)
    _rocks("land2_rock", land2 + Vector((0, 0, 0.2)), P + 8, 18, (1, 0, 0.8), 3.4, seed=43)
    bpy.ops.mesh.primitive_torus_add(major_radius=0.35, minor_radius=0.05); ring = bpy.context.object; ring.name = "push_ring"
    ring.data.materials.append(_tk_mat("push_ring_m", 2.0, 0.3, TK_SHIELD)[0]); ring.rotation_euler = (0, math.radians(90), 0); _no_shadow(ring)
    h0 = cs.bone_world("RightHand", P - 2); c1 = dn.chest(P)
    for fr, p, s in ((P - 2, h0, 0.8), (P, c1, 2.0), (P + 3, c1 + Vector((0.6, 0, 0)), 3.0)):
        ring.location = p; ring.keyframe_insert("location", frame=fr); ring.scale = (s, s, s); ring.keyframe_insert("scale", frame=fr)
    FX._vis(ring, P - 2, P + 3)
    spark_burst("push_flash", tuple(c1), P, 260, TK, 5.0, 0.012, 14, 0.5)
    FX.splash("push_spl", c1, P, 90, 3.2, (1, 0, 0.3), 1.0, 1.2, seed=16, life=22)
    for i, fr in enumerate((P + 9, P + 11, P + 13)):
        sc.frame_set(fr); burst((dn.arm.location.x, d0.y, 0.25), fr, 1.6, (0.42, 0.38, 0.3), 0.4, 36)
    FX.ground_impact((d0.x + 1.0, d0.y, 0.05), P + 2, 3.0, 0.5, (0.4, 0.37, 0.3), "push_dust", seed=17)
    # 176-200 he comes again: the tail spin swats her away (~195), then the cut through the spray
    sc.frame_set(P + 14); d1 = dn.arm.location.copy(); sc.frame_set(176); cx = cs.arm.location.x
    dn.walk("GorillaRun", P + 14, 188, (d1.x, d1.y, 0), (cx + 1.25, 1.1, 0))
    tail2 = dn.play("TailSmack", 182, 1.5, blend=3)
    H.hit("t_tail", dn, ["Tail"], cs, 195, tail2, "heavy", lead=0)
    # BIG HIT 3: the tail folds her and throws her across the temple; she slams into the stones and skids
    cs.play("Thrown", 195, 1.2, blend=1, part=(0.05, 0.8))
    FX.splash("swat", cs.chest(195), 195, 160, 4.5, (-1, -0.3, 0.6), 0.7, 1.4, seed=9, life=28)
    cs.key_loc(196, (cx - 0.2, 1.2, 0.6), "LINEAR"); cs.key_loc(199, (cx - 1.6, 1.3, 1.3), "LINEAR"); cs.key_loc(202, (cx - 2.9, 1.4, 0.05), "LINEAR")
    cs.key_loc(206, (cx - 3.5, 1.45, 0.05))
    land3 = Vector((cx - 2.9, 1.4, 0.05))
    cracks(tuple(land3), 202, 9, 2.2, seed=51); FX.ground_impact(tuple(land3), 202, 4.5, 1.0, (0.4, 0.37, 0.3), "land3_dust", seed=52)
    burst(tuple(land3 + Vector((0, 0, 0.4))), 202, 2.6, (0.42, 0.38, 0.3), 0.55, 40)
    FX.splash("land3_spl", land3 + Vector((0, 0, 0.3)), 202, 120, 3.6, (0, 0, 1), 1.0, 1.3, seed=53, life=24)
    MARKS["free"] = [(1, 116), (130, 138), (150, 206)]   # (130-138: the kick knocks him back as his claw swipe ends)
    MARKS["sfx"] = [(26, "boom"), (50, "heavy"), (56, "thud"), (84, "heavy"), (C, "block"), (C + 1, "shimmer"), (P, "boom"), (P + 8, "thud"), (202, "thud")]
    col = smoke((-9, 20, 6), (3, 3, 7), 0.5, (0.22, 0.18, 0.16))
    point_light("horizon_glow", (-9, 19.5, 0.5), 6000, (1, 0.35, 0.1), 3)
    sun("sun", (50, 0, 140), 3.2, (1, 0.92, 0.75), 2)
    area_light("rim", (2, 4, 3), (0, 1, 1), 1500, (0.4, 0.8, 1.0), 2)
    area_light("front", (0, -5, 3), (0, 1, 1.5), 700, (0.95, 0.95, 1.0), 5)
    area_light("dino_rim", (-5, 5, 4), (-2.5, 1, 1.6), 2500, (1.0, 0.8, 0.55), 3)
    # the camera runs with them: keyed on the pair every 6 frames, in close for the two name freezes
    cam = Cam(24, 3.0); END = 206
    for f in list(range(1, END, 6)) + [END]:
        if 23 <= f <= 47 or 53 <= f <= 63: continue
        a, b = dn.chest(f), cs.chest(f); m = (a + b) / 2; sep = (Vector((a.x, a.y, 0)) - Vector((b.x, b.y, 0))).length
        cam.key(f, (m.x + 0.4, m.y - (3.6 + 0.5 * sep), 0.85 + 0.08 * sep), (m.x, m.y + 0.3, m.z + 0.05), 24)
    b = cs.chest(38); d = dn.chest(26)
    cam.key(22, (d.x + 1.6, d.y - 4.6, 1.1), (d.x + 0.8, d.y + 0.3, 1.4), 24)          # wide on the crash into the pillar
    cam.key(30, (b.x + 0.9, b.y - 3.4, 1.3), (b.x + 0.1, b.y + 0.2, 2.0), 26)           # on her in front, him behind
    cam.key(42, (b.x + 0.7, b.y - 3.2, 1.4), (b.x, b.y + 0.2, 2.2), 26)
    cam.key(48, (b.x + 0.2, b.y - 3.9, 1.3), (b.x - 0.6, b.y + 0.8, 1.6), 24)          # the throw into his side
    h = dn.bone_world("Head", 58); cam.key(55, (h.x + 0.6, h.y - 4.6, 0.8), (h.x, h.y, h.z - 0.2), 24); cam.key(62, (h.x + 0.7, h.y - 4.4, 0.75), (h.x, h.y, h.z - 0.2), 24)
    cam.shake(1, END, 0.012, 0.1)
    for fr in (26, 84, C): cam.shake(fr, fr + 10, 0.09, 0.13)   # (the three big hits get their shake in the edit)
    MARKS["cam"] = cam
    H.solve("temple")
    slam(cam, 38, "CHROME SEA", (0.55, 0.85, 1.0), side="LEFT")
    slam(cam, 58, "INTARAGIAS", (0.6, 1.0, 0.5), "BOSS", side="RIGHT")
    readable(dn, 1, END, key=40, rim=120, rim_cols=((1.0, 0.85, 0.6), (0.6, 0.85, 1.0)))
    fade_plane(cam, ((1, 0), (198, 0), (202, 0.25), (206, 0.4)), (0.88, 0.94, 1.0), "spray_white")
    glare(0.3, 1.5)
    return 1, END, [38, 58]


def _boss_lights(at, warm=(1, 0.5, 0.2)):
    area_light("boss_key", Vector(at) + Vector((1.5, -4.5, 3.0)), at, 900, (1.0, 0.92, 0.85), 4)
    area_light("boss_rimA", Vector(at) + Vector((-4, 4, 3.2)), at, 3200, warm, 3)
    area_light("boss_rimB", Vector(at) + Vector((4, 4, 2.6)), at, 2400, (0.6, 0.7, 1.0), 3)


def carry(att, hands, vic, f0, f1, bone="Spine2", up=0.0, low=None, extra=(0, 0, 0)):
    """A grab: the victim's body held in the attacker's hands, frame by frame. Each frame the victim's location is
    keyed so his `bone` sits at the hands (their midpoint). With `low`, the hands lift him: his bone keeps its own
    height until the hands rise past `low`, then goes up `up` metres per metre the hands rise."""
    sc = bpy.context.scene; rest = None
    for t in range(f0, f1 + 1):
        sc.frame_set(t)
        hs = [att.bone_world(h, t) for h in hands]; hp = sum(hs, Vector()) / len(hs) + Vector(extra)
        vb = vic.bone_world(bone, t)
        if rest is None: rest = vb.z
        if low is not None: hp.z = rest + up * max(0.0, hp.z - low)
        vic.key_loc(t, tuple(vic.arm.location + (hp - vb)), "LINEAR")


def fly(f, f0, p0, frames):
    """Thrown free: a run of (frame offset, offset from p0) keys."""
    for dt, d in frames: f.key_loc(f0 + dt, tuple(Vector(p0) + Vector(d)), "LINEAR")


def beat_volcano(e, q):
    """0:44 the volcano: Jacke drops out of the sky onto his hammer; Megaton crashes down to meet him. They trade:
    Megaton blocks the hammer, his fist rocks Jacke; Jacke's double-fist slam splits the ground and blows Megaton
    back; Megaton's hook lands, and Jacke answers with pure gorilla strength: he grabs Megaton round the chest,
    swings him once round off his feet and hurls him away with his arms."""
    reset(e, q); build_set("volcano", exposure=0.9, tall=2.6)
    jk = Fighter("jacke", (-1.0, 1.2, 0), 90)
    mg = Fighter("megaton", (1.4, 1.4, 0), -90)
    # 1-48 Jacke out of the sky onto the hammer (freeze 50: JACKE NELSON)
    # (dropped in 0.9 m short of his mark: the leap carries his body forward onto it)
    jk.key_loc(1, (-1.9, 1.2, 9.0), "CONSTANT"); jk.key_loc(13, (-1.9, 1.2, 9.0), "CONSTANT"); jk.key_loc(14, (-1.9, 1.2, 0.0), "CONSTANT")
    jk.play("JumpAttack", 14, part=(0.30, 0.75)); jk.play("HammerSmash", 34)
    FX.ground_impact((-0.4, 1.2, 0.05), 48, 5.0, 0.9, (0.25, 0.2, 0.18), "jacke_land", seed=2)
    jk.play("FightIdle", 60, repeat=3)
    # 64-112 Megaton crashes down to meet him (the shockwave at 110: the one dip in the music)
    # (dropped in 0.7 m behind his mark: the dive carries his body forward onto it)
    mg.key_loc(1, (2.1, 1.4, 14.0), "CONSTANT"); mg.key_loc(63, (2.1, 1.4, 14.0), "CONSTANT"); mg.key_loc(64, (2.1, 1.4, 0.0), "CONSTANT")
    mg.play("MegaDrop", 64, 1.1, part=(0.0, 0.62))
    FX.ground_impact((1.3, 1.4, 0.05), 110, 8.0, 1.2, (0.25, 0.2, 0.18), "mega_land", seed=4)
    spark_burst("land_flash", (1.3, 1.4, 0.6), 110, 600, (1, 0.6, 0.25), 6.0)
    jk.play("GuardBlock", 108, part=(0, 0.7)); jk.key_loc(110, (-1.0, 1.2, 0)); jk.key_loc(120, (-1.4, 1.2, 0))
    mg.play("FightIdle", 112, 1.2, repeat=4)
    MARKS["dip"] = 110
    # 126 Jacke's hammer: Megaton takes it on his guard and is pushed back
    jk.key_loc(124, (-1.4, 1.2, 0)); jk.key_loc(132, (-0.6, 1.2, 0))
    H.hit("v_hammer_side", jk, ["obj:WarHammer"], mg, 132, jk.play("HammerSide", 126), "metal", lead=4); mg.play("GuardBlock", 132, 1.2, part=(0, 0.8))
    # 146 Megaton's power punch rocks him
    H.hit("v_mega_power", mg, ["RightHand", "LeftHand"], jk, 156, mg.play("PowerPunch", 146, 1.3), "heavy", lead=1); jk.play("HitHead", 156, part=(0, 0.8))
    jk.play("FightIdle", 170, repeat=2)
    # 174 Jacke's double-fist ground slam (fists hit the ground at 188): the ground splits, Megaton is blown back
    gp = jk.play("GroundPunch", 174, 1.0, part=(0.12, 0.42))
    bpy.context.scene.frame_set(188)
    fists = (jk.bone_world("RightHand", 188) + jk.bone_world("LeftHand", 188)) / 2; fists.z = 0.05
    FX.ground_impact(tuple(fists), 188, 7.0, 1.3, (0.25, 0.2, 0.18), "gorilla_slam", seed=8)
    spark_burst("slam_flash", tuple(fists + Vector((0, 0, 0.3))), 188, 500, (1, 0.6, 0.25), 5.0)
    cracks(tuple(fists), 188, 9, 2.4, seed=5)
    mg.play("HitStomach", 189, 1.1, blend=1, part=(0, 0.75))
    mg.key_loc(188, (1.4, 1.4, 0)); mg.key_loc(193, (2.0, 1.4, 0.25), "LINEAR"); mg.key_loc(201, (2.5, 1.4, 0))   # blown back off his feet
    mg.play("Taunt", 212, 1.6, part=(0.0, 0.35))                                                                   # he shrugs it off
    jk.play("FightIdle", 206, repeat=2); jk.key_loc(200, (-0.6, 1.2, 0)); jk.key_loc(222, (0.6, 1.2, 0))
    # 226 Megaton's hook lands; Jacke takes it and grabs him
    mg.key_loc(220, (2.5, 1.4, 0)); mg.key_loc(228, (2.15, 1.35, 0))
    mg.key_loc(244, (2.15, 1.35, 0))
    H.hit("v_mega_hook", mg, ["RightHand", "LeftHand"], jk, 236, mg.play("Hook", 228, 1.2), "heavy", lead=1); jk.play("HitHead", 236, part=(0, 0.6))
    # 246 the throw: Jacke grabs him round the chest with both hands, swings him round once off his feet and hurls
    # him away with his arms (release 273)
    # (one continuous motion: Jacke's hands close on him and lock at 252 and stay locked, no re-grip, until the
    # release; Megaton takes one held "caught" pose from the grab to the release, so nothing snaps mid-swing)
    mg.play("Thrown", 247, 1.0 / 60, blend=5, part=(0.12, 0.135))
    jk.key_loc(242, (0.6, 1.2, 0)); jk.key_loc(250, (0.75, 1.3, 0))
    jk.play("Grab", 244, 1.4, part=(0.0, 0.92)); jk.play("Grab", 252, 1.0 / 60, blend=2, part=(0.92, 0.94))   # arms locked round him
    fl0 = float(os.environ.get("VOL_FLING_PART", "0.74"))
    jk.play("Fling", 272, 1.0, blend=2, part=(fl0, 1.0))                                   # the throw, straight out of the swing
    jk.play("FightIdle", 286, blend=8, repeat=2)
    return dict(jk=jk, mg=mg, lift=(250, 273))


def _volcano_finish(e, q, jk, mg, lift):
    """The swing: Jacke turns once on the spot (90 to 430 degrees, eased) with Megaton held at arm's length in both
    hands, his feet coming off the ground as the swing builds; Megaton always faces him; at the release he flies
    off the way Jacke's arms throw."""
    L0, L1 = lift; sc = bpy.context.scene
    S0 = 254
    # (engage() has already keyed his yaw on every frame, so the swing is keyed on every frame too: keying only a
    # few frames left the in-between frames at 90 degrees and the swing strobed back and forth)
    for t in range(L0 - 4, L1 + 17):
        u = min(1.0, max(0.0, (t - S0) / (L1 - S0))); ease = u * u * (3 - 2 * u)
        v = min(1.0, max(0.0, (t - L1 - 4) / 12))   # then settling the last 20 degrees back to face the way he threw
        jk.key_yaw(t, 90 + 340 * ease + 20 * v * v * (3 - 2 * v))
    rest = None; G = 252; sc.frame_set(L0 - 4); start = mg.arm.location.copy()
    for t in range(L0 - 4, L1 + 1):
        sc.frame_set(t)
        hs = (jk.bone_world("RightHand", t) + jk.bone_world("LeftHand", t)) / 2
        yaw = jk.arm.rotation_euler.z
        face = Vector((math.sin(yaw), -math.cos(yaw), 0.0))
        vb = mg.bone_world("Spine2", t)
        if rest is None: rest = vb.z
        u = min(1.0, max(0.0, (t - S0 - 4) / 12)); lift_z = 0.32 * u * u * (3 - 2 * u)
        goal = Vector((hs.x, hs.y, rest + lift_z)) + face * 0.45   # his chest out past the hands, at arm's length
        target = mg.arm.location + (goal - vb)
        if t < G:   # eased from where he stands into the locked grip (no snap at the grab)
            w = (t - (L0 - 4)) / (G - (L0 - 4)); w = w * w * (3 - 2 * w)
            target = start.lerp(target, w)
        mg.key_loc(t, tuple(target), "LINEAR")
        mg.key_yaw(t, math.degrees(yaw) - 180)
    sc.frame_set(L1); p = mg.arm.location.copy()
    mg.play("Thrown", L1, 0.9, blend=2, part=(0.15, 0.9))
    for t in range(L1 + 1, L1 + 13):   # every frame: engage() keyed every frame before this ran
        mg.key_yaw(t, 250 + 20 * (t - L1) / 12)
    # unwrap both yaw curves (each key within 180 degrees of the one before) so no frame's motion blur spins a
    # full turn between 430 and 90, or 250 and -90
    for f in (jk, mg):
        for fc in _fcurves(f.arm.animation_data.action):
            if fc.data_path == "rotation_euler" and fc.array_index == 2:
                kps = sorted(fc.keyframe_points, key=lambda k: k.co[0]); prev = None
                for k in kps:
                    if prev is not None:
                        while k.co[1] - prev > math.pi: k.co[1] -= 2 * math.pi; k.handle_left[1] -= 2 * math.pi; k.handle_right[1] -= 2 * math.pi
                        while k.co[1] - prev < -math.pi: k.co[1] += 2 * math.pi; k.handle_left[1] += 2 * math.pi; k.handle_right[1] += 2 * math.pi
                    prev = k.co[1]
                fc.update()
    # hurled forward, the way his arms throw (Megaton stays on the right of the screen, Jacke on the left)
    fly(mg, L1, p, ((6, (1.6, -0.6, 0.7)), (14, (3.6, -1.4, 1.0)), (24, (6.5, -2.6, 0.5))))
    FX.ground_impact((jk.arm.location.x, 1.25, 0.05), L1 + 2, 3.0, 0.5, (0.25, 0.2, 0.18), "toss_step", seed=11)


def beat_volcano_full(e, q):
    d = beat_volcano(e, q); jk, mg = d["jk"], d["mg"]
    smoke((0, 15, 0.8), (16, 4, 1.4), 0.12, (0.25, 0.16, 0.12))
    embers((0.5, 3.0, 0.05), (14, 10), 1400)
    lights = [area_light("lava_under", (0.5, 3.5, 0.3), (1, 1.5, 1.8), 700, (1, 0.3, 0.05), 5),
              area_light("rim_a", (-3, 5, 4), (0, 1, 2), 3000, (1, 0.45, 0.15), 3),
              area_light("rim_b", (4, 5, 3), (1.5, 1.6, 2), 2600, (1, 0.5, 0.2), 3)]
    _boss_lights((0.4, 1.3, 1.6))
    floor = bpy.data.objects.get("volcano_floor")
    if floor:
        nolit = bpy.data.collections.new("not_floor"); nolit.objects.link(floor)
        for L_ in lights: L_.light_linking.receiver_collection = nolit
        for co in nolit.collection_objects: co.light_linking.link_state = "EXCLUDE"
    cam = Cam(22, 3.4)
    cam.key(1, (0.4, -5.2, 0.6), (-0.6, 1.4, 3.2), 20); cam.key(30, (0.0, -4.4, 0.5), (-0.8, 1.2, 1.4), 22)
    cam.key(44, (0.6, -2.6, 0.6), (-0.6, 1.2, 1.3), 28); cam.key(56, (0.6, -2.6, 0.6), (-0.6, 1.2, 1.3), 28)
    cam.key(70, (0.6, -4.6, 0.5), (0.8, 1.4, 3.0), 20); cam.key(108, (0.4, -5.0, 0.6), (0.6, 1.3, 1.6), 20)
    cam.key(130, (0.2, -3.8, 0.8), (0.2, 1.3, 1.5), 24); cam.key(160, (0.2, -3.6, 0.9), (0.2, 1.3, 1.5), 24)
    cam.key(186, (0.4, -4.4, 0.5), (0.8, 1.3, 1.2), 22); cam.key(214, (0.8, -4.0, 0.7), (1.4, 1.3, 1.5), 22)
    cam.key(250, (0.6, -4.8, 0.5), (1.0, 1.3, 2.0), 20); cam.key(282, (0.0, -5.2, 0.5), (0.4, 1.3, 2.8), 20)
    cam.key(300, (1.4, -4.8, 0.9), (4.6, 0.4, 1.6), 20)
    cam.shake(1, 300, 0.012, 0.1); cam.shake(48, 58, 0.09, 0.15); cam.shake(110, 124, 0.14, 0.12); cam.shake(188, 202, 0.16, 0.12)
    for fr in (136, 157, 237): cam.shake(fr, fr + 6, 0.06, 0.12)
    slam(cam, 50, "JACKE NELSON", (1, 0.8, 0.5), "BOSS", side="LEFT")
    fade_plane(cam, ((1, 0), (292, 0), (297, 0.7), (300, 1.0)), (0.55, 0.42, 0.32), "dust_out")
    glare(0.3, 1.5)
    MARKS["free"] = [(1, 50), (62, 114), (244, 300)]   # the drops from the sky, the swing and throw
    H.solve("volcano")
    _volcano_finish(e, q, jk, mg, d["lift"])
    return 1, 300, [50]


def beat_pit(e, q):
    """0:54 the Fight Pit, straight on: Megaton comes down out of the dust and smashes into the pit floor; Jacke
    leaps in after him. Jacke beats his chest and charges, a shoulder tackle that drives Megaton back across the
    floor. Megaton holds, then turns it around: fists, then a chokeslam (Jacke lifted high by the throat and
    slammed into the floor), then he goes up and drops his shoulder into him. The floor cracks; the dust hangs."""
    reset(e, q); build_set("pit", exposure=0.65)
    mg = Fighter("megaton", (1.4, 1.2, 0), -90)
    jk = Fighter("jacke", (-1.2, 1.2, 0), 90)
    # 1-14 Megaton comes down out of the dust and smashes into the floor
    mg.play("Thrown", 1, part=(0.5, 1.0)); mg.key_loc(1, (3.0, 0.4, 3.0), "LINEAR"); mg.key_loc(12, (1.4, 1.2, 0.0))
    mg.play("KnockDown", 10, part=(0.55, 1.0)); burst((1.4, 1.2, 0.1), 12, 2.6, (0.5, 0.45, 0.4), 0.7)
    cracks((1.4, 1.2, 0), 12, 7, 1.8, seed=2)
    # Jacke leaps in after him (lands 30)
    jk.key_loc(1, (-1.2, 1.2, 10.0), "CONSTANT"); jk.key_loc(17, (-1.2, 1.2, 10.0), "CONSTANT"); jk.key_loc(18, (-1.2, 1.2, 0.0), "CONSTANT")
    jk.play("JumpAttack", 14, 1.2, part=(0.45, 0.8))
    FX.ground_impact((-1.2, 1.2, 0.05), 30, 5.0, 0.8, (0.45, 0.4, 0.35), "jk_land", seed=6)
    mg.play("GroundRise", 34, 1.2); mg.play("FightIdle", 60, 1.2, repeat=3)
    # 46 the chest beat, 76 the charge, the shoulder tackle lands 92: Megaton driven back 1.4 m
    jk.play("Flex", 44, 1.4, part=(0.36, 0.62)); jk.play("GorillaRun", 72, 1.3, repeat=2)
    jk.key_loc(72, (-1.2, 1.2, 0)); jk.key_loc(88, (0.2, 1.2, 0), "LINEAR")
    tk = jk.play("BodyCross", 86, 1.0)
    H.hit("p_tackle", jk, ["Shoulder", "Arm", "Spine2"], mg, 90, tk, "heavy", lead=2, push=0.0)
    mg.play("HitStomach", 91, blend=1, part=(0, 0.9))
    jk.key_loc(92, (0.2, 1.2, 0), "LINEAR"); jk.key_loc(104, (1.4, 1.2, 0))
    mg.key_loc(90, (1.4, 1.2, 0), "LINEAR"); mg.key_loc(104, (2.8, 1.2, 0))
    burst((2.8, 1.2, 0.1), 104, 1.8, (0.5, 0.45, 0.4), 0.5)
    # 112 Megaton holds his ground and turns it around: a body blow, then the uppercut (freeze 150: MEGATON)
    mg.play("Taunt", 108, 1.8, part=(0.0, 0.25)); jk.play("FightIdle", 106, repeat=2)
    H.hit("p_body", mg, ["RightHand"], jk, 128, mg.play("BodyCross", 120, 1.2), "heavy", lead=1); jk.play("HitStomach", 128, part=(0, 0.8))
    H.hit("p_upper", mg, ["RightHand", "LeftHand"], jk, 148, mg.play("Uppercut", 140, 1.2), "heavy", lead=2); jk.play("HitHead", 148, part=(0, 0.8))
    jk.play("Dizzy", 166, 1.0, part=(0.0, 0.25)); mg.play("FightIdle", 162, blend=6)
    # 176 the chokeslam: by the throat (184), up to arm's length (219-228), then he drives him down: the arm
    # swings to the floor and Megaton drops to one knee, his hand still on the throat; Jacke lands on his back (234).
    # He holds him there (234-246), lets go and rises.
    ck = mg.play("ChokeLift", 176, 1.2, part=(0.0, 0.606))
    mg.key_loc(170, (2.8, 1.2, 0)); mg.key_loc(180, (2.45, 1.2, 0))
    mg.play("GroundPunch", 228, 1.0, blend=6, part=(0.123, 0.167))          # the drive down, to one knee
    mg.play("GroundPunch", 234, 1.0 / 12, blend=1, part=(0.167, 0.176))     # the hold, arm extended to the floor
    mg.play("FightIdle", 246, 1.2, blend=10)                                  # lets go and rises
    # (the blends between standing and kneeling would sink his feet into the floor for a few frames: lift him there)
    for t, z in ((228, 0.0), (230, 0.22), (232, 0.2), (234, 0.0), (246, 0.0), (248, 0.11), (250, 0.16), (252, 0.15)):
        mg.key_loc(t, (2.45, 1.2, z))
    jk.play("HitHead", 184, 0.5, blend=2, part=(0.0, 0.5))
    jk.play("KnockDown", 228, 2.5, blend=3, part=(0.057, 0.396))             # swung over in an arc onto his back
    jk.play("KnockDown", 235, 1.0 / 26, blend=1, part=(0.396, 0.415))      # flat on his back, still
    return dict(jk=jk, mg=mg, choke=(184, 246), impact=234)


def _pit_finish(jk, mg, choke, I):
    """The hand stays on Jacke's throat from the grab (c0) to the release (c1), through the slam (I): each frame his
    location is keyed so his neck sits just under Megaton's hand; a small bounce of his body right after the impact."""
    c0, c1 = choke
    sc = bpy.context.scene; nb = "Neck" if jk.find_bone("Neck") else "Head"
    bounce = {I + 1: 0.05, I + 2: 0.07, I + 3: 0.04, I + 4: 0.015}
    for t in range(c0, c1 + 1):
        sc.frame_set(t)
        hp = mg.bone_world("RightHand", t) + Vector((0.0, 0.0, -0.06 + bounce.get(t, 0.0)))
        jk.key_loc(t, tuple(jk.arm.location + (hp - jk.bone_world(nb, t))), "LINEAR")
    sc.frame_set(I); g = Vector((jk.arm.location.x, 1.2, 0.0)); n = jk.bone_world(nb, I)
    S0 = I + 7   # (the finish below is timed from here, as before)
    at = Vector((n.x - 0.4, 1.2, 0.0))   # under his back
    cracks(tuple(at), I, 13, 2.8, seed=7)
    burst(tuple(at + Vector((0, 0, 0.1))), I, 3.6, (0.5, 0.45, 0.4), 0.9, 100)
    FX.ground_impact(tuple(at), I, 6.0, 0.7, (0.45, 0.4, 0.35), "chokeslam", seed=9)
    fl = bpy.data.objects.get("chokeslam_flash")   # a small flash only, so the slam itself reads
    if fl and fl.data.animation_data and fl.data.animation_data.action:
        for fc in _fcurves(fl.data.animation_data.action):
            for kp in fc.keyframe_points: kp.co.y *= 0.2; kp.handle_left.y *= 0.2; kp.handle_right.y *= 0.2
    return S0, g


def beat_pit_full(e, q):
    d = beat_pit(e, q); jk, mg = d["jk"], d["mg"]
    MARKS["free"] = [(1, 40), (180, 250)]   # the falls into the pit, the chokeslam
    for i, x in enumerate((-3, 3)):
        spot_light("pit%d" % i, (x, 1.2, 8), (0.5, 1.2, 0), 2600, (1, 0.85, 0.65), 40, 0.5, 0.2)
    area_light("behind", (0, 9, 2.5), (0, 1.2, 1.8), 4000, (1, 0.55, 0.25), 4)
    _boss_lights((0.8, 1.2, 1.4), (1, 0.55, 0.25))
    cam = Cam(22, 3.0)
    cam.key(1, (1.2, -4.2, 1.2), (1.8, 1.2, 1.0), 22); cam.key(30, (0.2, -4.6, 0.8), (0.0, 1.2, 1.4), 22)
    cam.key(70, (0.0, -4.2, 0.7), (0.2, 1.2, 1.6), 22); cam.key(100, (1.0, -4.4, 0.7), (1.8, 1.2, 1.4), 22)
    cam.key(144, (1.4, -2.6, 1.3), (2.0, 1.2, 1.75), 28); cam.key(156, (1.4, -2.6, 1.3), (2.0, 1.2, 1.75), 28)   # in on Megaton
    cam.key(176, (1.0, -4.6, 0.5), (1.4, 1.2, 1.9), 22); cam.key(224, (0.8, -5.0, 0.3), (1.2, 1.2, 2.6), 20)   # low, looking up at the lift
    cam.key(242, (0.8, -4.4, 0.6), (1.2, 1.2, 1.0), 22)
    cam.key(300, (0.4, -3.6, 0.5), (1.4, 1.2, 0.9), 22); cam.key(350, (-0.2, -4.6, 0.4), (1.2, 1.2, 1.2), 22)
    cam.shake(1, 350, 0.01, 0.1); cam.shake(12, 20, 0.08, 0.12); cam.shake(30, 42, 0.1, 0.12); cam.shake(90, 100, 0.1, 0.12)
    for fr in (128, 148): cam.shake(fr, fr + 6, 0.06, 0.12)
    slam(cam, 150, "MEGATON", (1.0, 0.75, 0.45), "FINAL BOSS", side="LEFT")
    fade_plane(cam, ((1, 1.0), (3, 0.7), (9, 0)), (0.55, 0.42, 0.32), "dust_in")
    dust_motes((1.0, 1.2, 1.6), (8, 6, 3), 900)
    glare(0.35, 1.3)
    H.solve("pit")
    S0, g = _pit_finish(jk, mg, d["choke"], d["impact"])
    cam.shake(d["impact"], d["impact"] + 10, 0.16, 0.12)
    # the finish: he goes up and drops his shoulder into him on the floor (~S0+56)
    md = mg.play("MegaDrop", S0 + 12, 1.1)
    bpy.context.scene.frame_set(S0 + 12); m0 = mg.arm.location.copy()
    mg.key_loc(S0 + 12, tuple(m0), "LINEAR"); mg.key_loc(S0 + 52, (g.x + 0.45, 1.2, 0))
    jk.play("Dying", S0 + 20, part=(0.75, 1.0))
    jk.play("Dying", S0 + 55, 0.6, blend=1, part=(0.88, 1.0))   # the blow lands: a jolt on the floor
    R0 = list(H.RESULTS); H.HITS.clear(); H.RESULTS.clear()
    H.hit("p_shoulder", mg, ["Shoulder", "Arm", "Spine2"], jk, S0 + 54, md, "heavy", lead=1, window=(S0 + 42, S0 + 66), push=0.0, auto_react=False)
    H.solve("pit")
    H.RESULTS[:0] = R0
    if os.environ.get("FILM_HITS_OUT"):
        import json; json.dump(H.RESULTS, open(os.environ["FILM_HITS_OUT"], "w"), indent=1)
    F = S0 + 56
    cracks((g.x + 0.4, 1.2, 0), F, 13, 3.0, seed=4)
    burst((g.x + 0.4, 1.2, 0.1), F, 4.0, (0.5, 0.45, 0.4), 0.9, 120)
    burst((g.x + 1.4, 1.6, 0.1), F + 3, 2.4, (0.5, 0.45, 0.4), 0.6, 110)
    cam.shake(F, F + 16, 0.15, 0.12)
    return 1, F + 50, [150]


OCCASION = True   # Bubba's occasion version of the finale ("finale" renders it; "finale_regular" is the everyday one)


def beat_finale(e, q, occasion=None):
    """1:03 all ten charge in from every side and collide in one wide shot; smash cut to the title.
    Occasion version: after the collision, a cut to the ten together facing the camera, arms up, shouting
    "", then the title CHAMPIONS OF THE REALM."""
    occasion = OCCASION if occasion is None else occasion
    reset(e, q); build_set("pit", exposure=0.75)
    keys = ["chromesea", "icequeen", "speedzinc", "fireking", "jacke", "megaton", "dino", "aurelius", "phantom", "metalzinc"]
    C = 70   # the collision
    G = C + 8   # occasion: the group shot
    X = 115     # occasion: the group shot runs 115 frames longer, for the occasion message
    # occasion group, facing the camera: the big three at the back, the rest in a loose front row
    SPOT = {"dino": (-2.2, 4.2), "megaton": (0.1, 4.0), "jacke": (2.3, 4.1), "phantom": (-3.4, 2.4), "aurelius": (3.5, 2.5),
            "fireking": (-1.9, 1.7), "icequeen": (1.9, 1.7), "speedzinc": (-0.65, 0.9), "metalzinc": (0.75, 1.0), "chromesea": (-1.05, 3.0)}
    CHEER = {"dino": ["RoarMutant"], "megaton": ["Victory", "Taunt"], "jacke": ["Flex", "Victory"]}
    fs = {}
    for i, k in enumerate(keys):
        a = i / len(keys) * 2 * math.pi + 0.3
        start = Vector((math.cos(a) * 8, 2.5 + math.sin(a) * 6, 0)); end = Vector((math.cos(a) * 1.1, 2.5 + math.sin(a) * 1.1, 0))
        yaw = math.degrees(math.atan2(end.y - start.y, end.x - start.x)) + 90   # yaw 0 faces -Y, 90 faces +X
        f = Fighter(k, tuple(start), yaw); fs[k] = f
        if k == "chromesea":
            f.play("FightIdle", 1, 0.5); f.play("ThrowA", C - 10, part=(0.3, 0.85)); f.float_legs(1, 400, upright=True)
            f.hover(1, C, tuple(start), tuple(end), 0.6)
            hand_glow(f, ((1, 0.4), (C, 1.5), (C + 20, 0.5)))
        else:
            run = "Walk" if k == "dino" else "GorillaRun"
            f.walk(run, 1 + i % 3 * 2, C - 6, tuple(start), tuple(end), 1.2)
            att = {"dino": "HornCharge", "jacke": "HammerSmash", "megaton": "PowerPunch", "fireking": "SwordHeavy", "aurelius": "SwordHeavy",
                   "phantom": "FlipSlash", "icequeen": "SpellCast"}.get(k, "FlyingKnee")
            f.play(att, C - 8, part=(0.0, 0.9))
        if k in ("fireking", "aurelius", "phantom"): f.sword(glow=FIRE if k == "fireking" else None)
    spark_burst("collide", (0, 2.5, 1.2), C, 3000, (1, 0.7, 0.35), 10.0, 0.016, 18, 0.3)
    FX.ground_impact((0, 2.5, 0.05), C, 7.0, 1.0, (0.45, 0.4, 0.35), "collide_wave")
    burst((0, 2.5, 0.1), C, 5, (0.5, 0.45, 0.4), 0.9)
    for i, x in enumerate((-4, 0, 4)):
        spot_light("pit%d" % i, (x, 2.5, 9), (x * 0.3, 2.5, 0), 2600, (1, 0.85, 0.65), 50, 0.5, 0.2)
    area_light("behind", (0, 12, 3), (0, 2.5, 1.5), 8000, (1, 0.55, 0.3), 10)
    dust_motes((0, 2.5, 2), (10, 8, 3), 1200)
    # light the fighters themselves: a broad key from the front and a warm and a cold rim
    area_light("key", (0, -3.5, 3.2), (0, 2.5, 1.0), 1200, (1.0, 0.92, 0.82), 4)
    area_light("rim_l", (-5.5, 6.5, 2.6), (0, 2.5, 1.2), 3500, (1.0, 0.6, 0.3), 3)
    area_light("rim_r", (5.5, 6.5, 2.6), (0, 2.5, 1.2), 3500, (0.5, 0.75, 1.0), 3)
    cam = Cam(20, 5.6)
    # low and moving in: all ten visible on the charge, tight on the collision
    cam.key(1, (0, -6.2, 2.4), (0, 2.5, 0.9), 20); cam.key(C - 24, (0, -4.6, 1.9), (0, 2.5, 1.0), 22)
    cam.key(C, (0, -3.1, 1.5), (0, 2.5, 1.1), 22)
    cam.shake(C, C + 8, 0.2, 0.1)
    if not occasion:
        # smash cut: black at C+3, then the title in the game's gold
        fade_plane(cam, ((1, 0), (C + 2, 0), (C + 3, 1.0)), (0, 0, 0), "cut_black")
        title_text("CHAMPIONS", C + 6, C + 200, cam, None, 0.105, 0.075, 0.0, "CENTER", style="gold")
        title_text("~ OF THE ~", C + 10, C + 200, cam, None, 0.044, 0.02, 0.0, "CENTER", style="gold")
        title_text("REALM", C + 12, C + 200, cam, None, 0.105, -0.075, 0.0, "CENTER", style="gold")
        glare(0.3, 1.5)
        return 1, C + 120, []
    # occasion: black for a beat, then all ten together facing the camera; arms up and the shout
    for k, f in fs.items():
        x, y = SPOT[k]
        z = 0.6 if k == "chromesea" else 0.0
        f.arm.location = f.arm.location; f.arm.keyframe_insert("location", frame=G - 1)
        f.arm.location = (x, y, z); f.arm.keyframe_insert("location", frame=G)
        f.arm.rotation_euler.z = f.arm.rotation_euler.z; f.arm.keyframe_insert("rotation_euler", index=2, frame=G - 1)
        f.arm.rotation_euler.z = math.radians(-6 * x); f.arm.keyframe_insert("rotation_euler", index=2, frame=G)
        for fc in _fcurves(f.arm.animation_data.action):
            for kp in fc.keyframe_points:
                if int(kp.co.x) == G - 1: kp.interpolation = "CONSTANT"
        f.play("FightIdle", G, blend=1, repeat=10)
        opts = [c for c in CHEER.get(k, []) + ["Victory", "Taunt", "Flex"] if c in f.actions]
        for n, at in enumerate((12, 62, 112, 162)):   # four rounds of cheering, so nobody stands still through the long shot
            if opts: f.play(opts[(n + len(k)) % len(opts)], G + at + (hash(k) % 5) + n * (len(k) % 3), blend=6, part=(0.0, 0.7))
    MARKS["sfx"] = [(G + 14, "cheer")]   # the group shout, occasion_shout.wav
    fade_plane(cam, ((1, 0), (C + 2, 0), (C + 3, 1.0), (G - 1, 1.0), (G, 0.0), (G + X + 80, 0.0), (G + X + 83, 1.0)), (0, 0, 0), "cut_black")
    cam.key(G, (0, -5.6, 1.55), (0, 2.4, 1.45), 28, interp="CONSTANT"); cam.key(G + X + 80, (0, -4.9, 1.5), (0, 2.4, 1.45), 28)
    for fc in _fcurves(cam.o.animation_data.action) + _fcurves(cam.target.animation_data.action):
        for kp in fc.keyframe_points:
            if int(kp.co.x) == C: kp.interpolation = "CONSTANT"
    # no occasion text here: it is laid over in the final assembly, so this one render serves every version
    T = G + X + 86
    title_text("BUBBA'S", T, T + 200, cam, None, 0.06, 0.15, 0.0, "CENTER", style="gold")
    title_text("CHAMPIONS", T + 2, T + 200, cam, None, 0.105, 0.065, 0.0, "CENTER", style="gold")
    title_text("~ OF THE ~", T + 6, T + 200, cam, None, 0.044, 0.01, 0.0, "CENTER", style="gold")
    title_text("REALM", T + 8, T + 200, cam, None, 0.105, -0.085, 0.0, "CENTER", style="gold")
    glare(0.3, 1.5)
    return 1, T + 114, []


BEATS = [("alley", beat_alley), ("factory", beat_factory), ("shrine", beat_shrine), ("castle", beat_castle),
         ("temple", beat_temple), ("volcano", beat_volcano_full), ("pit", beat_pit_full), ("finale", beat_finale),
         ("finale_regular", lambda e, q: beat_finale(e, q, False))]


MARKS = {}
FLOATS = ("chromesea",)   # floats by design: no foot locks, no float flags


def _pairs():
    return MARKS.get("pairs") or ([(ROSTER[0], ROSTER[1])] if len(ROSTER) == 2 else [])


def absorb():
    """After a flip, a roll or a fall the fighter goes on from where his body came down: where the clip that follows
    one of those takes over with the body far off the fighter's spot, the spot is moved under the body over the
    blend, so the body stays put (the foot locks turn any later move back to his mark into steps)."""
    import flowcheck as FC
    sc = bpy.context.scene
    for f in ROSTER:
        if f.key in FLOATS: continue
        done = set()
        for st in sorted(f.tracks, key=lambda s: s.frame_start):
            if not FC._is(st.name, FC.AIR): continue
            T = None
            for o in f.tracks[f.tracks.index(st) + 1:]:
                if o.frame_start > st.frame_start + 2 and not FC._is(o.name, FC.AIR):
                    T = int(o.frame_start); nb = max(4, int(o.blend_in)); succ = o; break
            if T is None or T in done: continue
            # only where this clip is the one showing when the next takes over
            if FC._top(f, T - 1) != st.name: continue
            done.add(T)
            def off(t):
                sc.frame_set(t); v = f.bone_world("Hips") - f.arm.matrix_world.translation; v.z = 0; return v
            sc.frame_set(T)
            if f.arm.matrix_world.translation.z > 0.3: continue
            sh = off(T - 1) - off(T + nb)
            if sh.length < 0.5 * max(1.0, f.height / 1.8): continue
            # the body comes back under him no faster than 12 cm a frame: the blend is stretched to fit
            nb = max(nb, int(math.ceil(sh.length / 0.08))); succ.blend_in = nb
            sh = off(T - 1) - off(T + nb)
            sc.frame_set(T); p0 = f.arm.location.copy()
            f.key_loc(T, p0, "BEZIER"); f.key_loc(T + nb, p0 + sh, "BEZIER")
            print("ABSORB", f.key, st.name, T, round(sh.length, 2), flush=True)


def engage(again=False):
    """Each fighter keeps squared up to his opponent: his yaw keyed every 2 frames to face him, except in flights,
    throws, holds, dodges (MARKS["free"]) and scripted turns (MARKS["noface"])."""
    import flowcheck as FC
    pairs = _pairs()
    if not pairs or (MARKS.get("engaged") and not again): return
    MARKS["engaged"] = True
    sc = bpy.context.scene; skip = list(MARKS.get("free", [])) + list(MARKS.get("noface", []))
    hi = int(max([st.frame_end for f in ROSTER for st in f.tracks] + [2]))
    want = {f.key: {} for f in ROSTER}
    for t in range(1, min(hi, 420) + 1):
        sc.frame_set(t)
        for f in ROSTER: want[f.key].setdefault(t, f.arm.rotation_euler.z)    # the beat's own yaw, by default
        for a, b in pairs:
            for X, Y in ((a, b), (b, a)):
                if any(p <= t <= q for p, q in skip) or FC._is(FC._top(X, t), FC.AIR): continue
                if X.arm.matrix_world.translation.z > 0.5: continue
                d = Y.arm.matrix_world.translation - X.arm.matrix_world.translation; d.z = 0   # roots: a reeling
                if not 0.15 < d.length < 8: continue                                               # body doesn't spin him
                want[X.key][t] = ("face", math.atan2(d.x, -d.y))
    # the whole yaw curve rewritten, one key a frame: squared up where he should be, the beat's own turns elsewhere,
    # never turning more than 9 degrees a frame (a turn, not a snap)
    for f in ROSTER:
        if not want[f.key]: continue
        ad = f.arm.animation_data
        if ad and ad.action:
            for fc in _fcurves(ad.action):
                if fc.data_path == "rotation_euler" and fc.array_index == 2:
                    while fc.keyframe_points: fc.keyframe_points.remove(fc.keyframe_points[0])
        cur = None
        for t in sorted(want[f.key]):
            w = want[f.key][t]; z = w[1] if isinstance(w, tuple) else w
            if cur is not None:
                while z - cur > math.pi: z -= 2 * math.pi
                while z - cur < -math.pi: z += 2 * math.pi
                lim = 0.16 if isinstance(w, tuple) else 0.35
                z = cur + max(-lim, min(lim, z - cur))
            cur = z
            f.arm.rotation_euler.z = z; f.arm.keyframe_insert("rotation_euler", index=2, frame=t)


engage.refacing = True


def finish(name, f0, f1):
    """After the beat is built and its hits solved: facing (if no solve did it), then the foot locks; dust and a
    camera shake on the footfalls the beat asked for."""
    import footlock
    if name == "finale": return
    engage()
    free = MARKS.get("free", [])
    for f in list(ROSTER):
        if f.key in FLOATS: continue
        plants = footlock.lock(f, f0, f1, free)
        for g, a, b in MARKS.get("footfalls", []):
            if g is not f: continue
            cam = MARKS.get("cam")
            for side, ts in plants.items():
                pb = f.find_bone(side + "Foot")
                for t in ts:
                    if not a <= t <= b: continue
                    p = f.bone_world(side + "Foot", t); p.z = 0.05
                    burst(tuple(p), t, 1.6, (0.4, 0.38, 0.3), 0.45, 40)
                    if cam: cam.shake(t, t + 8, 0.06, 0.13)


def render_beat(name, out, engine, quality, pct, first=None, last=None, stride=1):
    fn = dict(BEATS)[name]
    H.clear(); MARKS.clear(); H.PRE_SOLVE[:] = [absorb, engage] if name != "finale" else []
    f0, f1, freezes = fn(engine, quality)
    finish(name, f0, f1)
    pauses = set(H.PAUSES) - set(freezes)
    sc = bpy.context.scene; sc.render.resolution_percentage = pct
    sc.render.image_settings.file_format = "JPEG"; sc.render.image_settings.quality = 96 if quality == "film" else 90
    if not sc.get("layered"):
        layer_titles(); sc["layered"] = True
    os.makedirs(out, exist_ok=True)
    seq = []
    for fr in range(f0, f1 + 1):
        seq.append((fr, 0.0))
        if fr in pauses: seq.extend([(fr, 0.0)] * 2)    # the hit-pause: the contact frame held
        if fr in freezes:
            seq.extend((fr, k / FREEZE) for k in range(1, FREEZE))
    print("FLOW", name, "frames", len(seq), "freezes", freezes, flush=True)
    import json
    with open(os.path.join(out, "marks.json"), "w") as fh:   # source frame -> output index, for the music
        json.dump({k: next(i for i, (fr, _) in enumerate(seq, 1) if fr == v) for k, v in MARKS.items()
                   if isinstance(v, int) and not isinstance(v, bool)}, fh)
    for i, (fr, sub) in enumerate(seq, 1):
        if first and i < first: continue
        if last and i > last: break
        if (i - 1) % stride: continue
        path = os.path.join(out, "f%04d.jpg" % i)
        if os.path.exists(path) and os.path.getsize(path) > 0: continue
        if i > 1 and seq[i - 2] == (fr, sub) and os.path.exists(os.path.join(out, "f%04d.jpg" % (i - 1))):
            import shutil; shutil.copyfile(os.path.join(out, "f%04d.jpg" % (i - 1)), path); continue
        sc.frame_set(fr, subframe=sub)
        sc.render.filepath = path
        bpy.ops.render.render(write_still=True)
    print("FLOW done", name, flush=True)


if __name__ == "__main__":
    a = sys.argv[sys.argv.index("--") + 1:]
    if a[0] == "list":
        for n, _ in BEATS: print("FLOW beat", n)
        sys.exit(0)
    name, out = a[0], a[1]
    engine = a[2] if len(a) > 2 else "eevee"; quality = a[3] if len(a) > 3 else "draft"
    pct = int(a[4]) if len(a) > 4 else 33
    first = int(a[5]) if len(a) > 5 else None; last = int(a[6]) if len(a) > 6 else None
    stride = int(a[7]) if len(a) > 7 else 1
    render_beat(name, out, engine, quality, pct, first, last, stride)
