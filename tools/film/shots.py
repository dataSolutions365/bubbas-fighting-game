"""The trailer's shots. blender -b -P tools/film/shots.py -- <shot> <out> [eevee|cycles] [still|frames] [draft|final] [frame]"""
import sys, os, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import importlib, film_lib, bpy
importlib.reload(film_lib)
from film_lib import *
from film_lib import _fcurves
from mathutils import Vector

FIRE = (1.0, 0.16, 0.01)
ICE = (0.55, 0.85, 1.0)


def shot_debug(engine, quality):
    sc = reset(engine, quality, (960, 540))
    build_set("shrine")
    fk = Fighter("fireking", (-1.0, 0, 0), yaw=0)
    iq = Fighter("icequeen", (1.0, 0, 0), yaw=0)
    fk.play("SwordGuard", 1); iq.play("FightIdle", 1)
    fk.sword(glow=FIRE)
    three_point((0, 0, 1.2))
    cam = Cam(35, 4)
    cam.key(1, (0, -6, 1.4), (0, 0, 1.1))
    glare()
    return 1, 1


def ice_material(name):
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree
    b = nt.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (0.82, 0.93, 1.0, 1)
    b.inputs["Roughness"].default_value = 0.06
    b.inputs["IOR"].default_value = 1.31
    b.inputs["Transmission Weight"].default_value = 1.0
    try:
        b.inputs["Subsurface Weight"].default_value = 0.15; b.inputs["Subsurface Radius"].default_value = (0.2, 0.4, 0.8)
    except Exception: pass
    # frosted, uneven surface: cloudy patches in roughness and a crackle bump
    nz = nt.nodes.new("ShaderNodeTexNoise"); nz.inputs["Scale"].default_value = 18; nz.inputs["Detail"].default_value = 10
    rr = nt.nodes.new("ShaderNodeMapRange"); rr.inputs["To Min"].default_value = 0.02; rr.inputs["To Max"].default_value = 0.35
    nt.links.new(nz.outputs[0], rr.inputs[0]); nt.links.new(rr.outputs[0], b.inputs["Roughness"])
    vo = nt.nodes.new("ShaderNodeTexVoronoi"); vo.inputs["Scale"].default_value = 30
    bump = nt.nodes.new("ShaderNodeBump"); bump.inputs["Strength"].default_value = 0.35
    nt.links.new(vo.outputs[0], bump.inputs["Height"]); nt.links.new(bump.outputs[0], b.inputs["Normal"])
    for k, v in (("use_raytrace_refraction", True), ("surface_render_method", "DITHERED"), ("use_screen_refraction", True)):
        try: setattr(m, k, v)
        except Exception: pass
    return m


def crystal(name, length, width, mat, seed=0):
    """An irregular ice crystal: a stretched, faceted, noise-broken gem, pointing along +Z."""
    import random
    random.seed(seed)
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1, radius=1)
    o = bpy.context.object; o.name = name
    for v in o.data.vertices:
        v.co.x *= width * random.uniform(0.6, 1.3); v.co.y *= width * random.uniform(0.6, 1.3)
        v.co.z *= length * (1.0 if v.co.z > 0 else 0.45) * random.uniform(0.8, 1.15)
    o.data.materials.append(mat)
    for poly in o.data.polygons: poly.use_smooth = False
    return o


def ice_fx(fk, iq, tipb, cast, hit):
    import random
    sc = bpy.context.scene
    ice = ice_material("ice")
    handb = iq.find_bone("RightHand").name
    # where things are: sample the animated hand and blade tip
    def bone(f, arm_f, b): sc.frame_set(f); return arm_f.arm.matrix_world @ arm_f.arm.pose.bones[b].head
    start = bone(cast + 4, iq, handb)
    # cold mist gathering at her palm while she casts
    hm = smoke(start, (0.12, 0.12, 0.12), 0.0, (0.85, 0.92, 1.0)); hm.name = "palm_mist"
    hc = hm.constraints.new("COPY_LOCATION"); hc.target = iq.arm; hc.subtarget = handb
    dens_key(hm, ((cast - 6, 0.0), (cast + 2, 12), (hit + 30, 6), (hit + 80, 0.0)))
    # the shard in flight, aimed at the blade tip as it moves
    shard = crystal("frost_shard", 0.34, 0.06, ice, 1)
    sl = point_light("shard_light", (0, 0, 0), 5, (0.7, 0.88, 1.0), 0.05); sl.parent = shard
    for f, e in ((1, 0), (cast + 3, 0), (cast + 5, 5), (hit, 5), (hit + 1, 0)):
        sl.data.energy = e; sl.data.keyframe_insert("energy", frame=f)
    tr = shard.constraints.new("DAMPED_TRACK"); tr.track_axis = "TRACK_Z"
    tgt = bpy.data.objects.new("shard_aim", None); sc.collection.objects.link(tgt)
    tc = tgt.constraints.new("COPY_LOCATION"); tc.target = fk.arm; tc.subtarget = tipb
    tr.target = tgt
    path = []
    for f in range(cast + 4, hit + 1):
        t = (f - cast - 4) / max(1, hit - cast - 4)
        p = start.lerp(bone(f, fk, tipb), t ** 0.85)
        path.append((f, p))
        shard.location = p; shard.keyframe_insert("location", frame=f)
    shard.hide_render = True; shard.keyframe_insert("hide_render", frame=1)
    shard.hide_render = False; shard.keyframe_insert("hide_render", frame=cast + 4)
    shard.hide_render = True; shard.keyframe_insert("hide_render", frame=hit + 1)
    # vapour trail: small cold puffs left behind it, thinning and spreading
    for i, (f, p) in enumerate(path[::2]):
        puff = smoke(p, (0.05, 0.05, 0.05), 0.0, (0.88, 0.94, 1.0)); puff.name = "trail%d" % i
        k = 0.3 if sc.render.engine == "CYCLES" else 1.0
        dens_key(puff, ((f - 1, 0.0), (f, 18 * k), (f + 40, 5 * k), (f + 90, 0.0)))
        for ff, r in ((f, 0.05), (f + 40, 0.18), (f + 90, 0.3)):
            puff.scale = (r, r, r); puff.keyframe_insert("scale", frame=ff)
    hitp = bone(hit, fk, tipb)
    # steam where ice meets the lava blade
    st = smoke(hitp, (0.1, 0.1, 0.1), 0.0, (0.92, 0.92, 0.95)); st.name = "steam"
    dens_key(st, ((hit - 1, 0.0), (hit + 2, 10), (hit + 40, 3), (hit + 90, 0.0)))
    stc = st.constraints.new("COPY_LOCATION"); stc.target = fk.arm; stc.subtarget = tipb; stc.use_offset = True
    for ff, r, z in ((hit, 0.05, 0), (hit + 40, 0.18, 0.15), (hit + 90, 0.3, 0.4)):
        st.scale = (r, r, r * 1.5); st.location = (0, 0, z); st.keyframe_insert("scale", frame=ff); st.keyframe_insert("location", frame=ff)
    # splinters: the shard bursts, pieces tumble away and fall (slow motion: 1/5 speed gravity)
    random.seed(7)
    g = 9.8 / (30 * 30) * 0.04
    for i in range(16):
        sp = crystal("splinter%d" % i, random.uniform(0.018, 0.04), random.uniform(0.005, 0.01), ice, 20 + i)
        v = Vector((random.uniform(-1, 1), random.uniform(-1, 1), random.uniform(-0.2, 1.2))).normalized() * random.uniform(0.004, 0.012)
        spin = Vector((random.uniform(-0.15, 0.15) for _ in range(3)))
        sp.hide_render = True; sp.keyframe_insert("hide_render", frame=1)
        sp.hide_render = False; sp.keyframe_insert("hide_render", frame=hit)
        for k in range(0, 121, 6):
            pos = hitp + v * k + Vector((0, 0, -0.5 * g * k * k))
            if pos.z < 0.01: pos.z = 0.01
            sp.location = pos; sp.rotation_euler = spin * k
            sp.keyframe_insert("location", frame=hit + k); sp.keyframe_insert("rotation_euler", frame=hit + k)
    # frost creeping along the blade from the tip: crystals parented to the sword, growing
    holder = bpy.data.objects.get("fireking_sword")
    if holder:
        L = holder.scale.x
        for i in range(14):
            c = crystal("frost%d" % i, random.uniform(0.04, 0.08), random.uniform(0.01, 0.02), ice, 50 + i)
            c.parent = holder
            z = (1.0 - i * 0.045) / L
            c.location = (random.uniform(-0.012, 0.012) / L, random.uniform(-0.012, 0.012) / L, z)
            c.rotation_euler = (random.uniform(-1.2, 1.2), random.uniform(-1.2, 1.2), random.uniform(0, 6.28))
            grow = hit + 2 + i * 3
            for ff, r in ((grow - 1, 0.0), (grow + 8, 1.0 / L)):
                c.scale = (r, r, r); c.keyframe_insert("scale", frame=ff)
    # light: a soft cold flash at the hit, and the blade's own glow dims where the frost takes it
    fl = point_light("hit_flash", hitp, 0, (0.8, 0.9, 1.0), 0.15)
    for f, e in ((1, 0), (hit - 1, 0), (hit + 1, 50), (hit + 20, 10), (hit + 50, 0)):
        fl.data.energy = e; fl.data.keyframe_insert("energy", frame=f)
    bl = bpy.data.objects.get("fireking_blade_light")
    if bl:
        for f, e in ((1, 60), (hit, 60), (hit + 40, 22)):
            bl.data.energy = e; bl.data.keyframe_insert("energy", frame=f)


def hand_vapour(f, f0, f1, strength=1.0, every=7, hands=("RightHand", "LeftHand")):
    """Cold vapour curling off a fighter's hands: little wisps shed every few frames at the hand, drifting
    down and out (cold air sinks), growing and thinning away."""
    import random
    random.seed(len(f.key) * 7 + f0)
    sc = bpy.context.scene; k = (0.8 if sc.render.engine == "CYCLES" else 1.0) * strength
    for hb in hands:
        pb = f.find_bone(hb)
        if not pb: continue
        for t in range(f0, f1, every):
            sc.frame_set(t); p = f.arm.matrix_world @ pb.head
            w = smoke(p, (0.05, 0.05, 0.05), 0.0, (0.88, 0.94, 1.0)); w.name = "vapour"
            dens_key(w, ((t - 1, 0.0), (t + 2, 14 * k), (t + 25, 5 * k), (t + 50, 0.0)))
            d = Vector((random.uniform(-0.08, 0.08), random.uniform(-0.08, 0.08), -random.uniform(0.15, 0.3)))
            for ff, r, dd in ((t, 0.07, 0), (t + 25, 0.17, 0.6), (t + 50, 0.28, 1.0)):
                w.location = p + d * dd; w.keyframe_insert("location", frame=ff)
                w.scale = (r, r, r * 1.3); w.keyframe_insert("scale", frame=ff)


def dens_key(obj, keys):
    m = obj.data.materials[0]
    node = next(n for n in m.node_tree.nodes if n.type == "MATH" and n.operation == "MULTIPLY" and not n.inputs[1].is_linked)
    m = obj.data.materials[0] = m.copy(); node = m.node_tree.nodes[node.name]
    for f, d in keys:
        node.inputs[1].default_value = d; node.inputs[1].keyframe_insert("default_value", frame=f)
    # Out of render while its density is zero: Cycles still steps through an empty volume's bounds, and the
    # many short-lived wisps and puffs added up (the shrine shot slowed to 5 min a frame). Looks identical.
    if keys[0][1] == 0 or keys[-1][1] == 0:
        obj.hide_render = keys[0][1] == 0; obj.keyframe_insert("hide_render", frame=min(0, keys[0][0] - 1))
        if keys[0][1] == 0: obj.hide_render = False; obj.keyframe_insert("hide_render", frame=keys[0][0])
        if keys[-1][1] == 0: obj.hide_render = True; obj.keyframe_insert("hide_render", frame=keys[-1][0] + 1)


def shot_fire_ice(engine, quality):
    """0:18-0:26 night shrine: Fire King draws the lava sword and cuts; Ice Queen answers with a Frost Bolt;
    slow motion where fire meets frost."""
    sc = reset(engine, quality)
    build_set("shrine", exposure=0.8)
    YAW_FK, YAW_IQ = 90, -90   # face each other along X (set from the debug still)
    fk = Fighter("fireking", (-1.3, 0, 0), yaw=YAW_FK)
    iq = Fighter("icequeen", (1.4, 0, 0), yaw=YAW_IQ)
    sword = fk.sword(glow=FIRE)
    # Fire King: guard, draw-up power pose, the cut across with follow-through, back to guard (slowed in the clash).
    # Fire King: on guard, then one clean diagonal cut that finishes with the blade held out level at the waist
    # (no chop into the floor, no backbend draw); the slow motion is on the held blade as the frost hits it.
    fk.play("SwordGuard", 1, repeat=3)
    cut = fk.length("SwordOutward", 1.0, (0.05, 0.75))
    fk.play("SwordOutward", 40, speed=1.0, part=(0.05, 0.75), blend=5)
    hold = int(40 + cut)
    fk.play("SwordOutward", hold, speed=0.2, part=(0.75, 0.97), blend=2)
    fk.play("SwordGuard", 150, blend=12, repeat=3)
    print("FILM cut ends", hold)
    # Ice Queen: on guard, then the spell: a Frost Bolt off her palm straight into the cut (slowed in the clash).
    iq.play("FightIdle", 1, repeat=4)
    iq.play("SpellCast", 52, speed=1.0, part=(0.0, 0.45))
    iq.play("SpellCast", 66, speed=0.25, part=(0.45, 0.9), blend=3)
    iq.play("FightIdle", 152, blend=10, repeat=3)
    # Light: cold moonlight from the shrine side, warm lava from the blade, cold ice from her hand.
    sun("moon", (55, 0, 150), 1.2, (0.55, 0.65, 1.0), 1.5)
    area_light("rim_cold", (3.5, 3.5, 3.2), (0.5, 0, 1.2), 1500, ICE, 1.5)
    area_light("rim_warm", (-3.5, 3.2, 3.0), (-1, 0, 1.2), 1300, (1.0, 0.55, 0.25), 1.5)
    area_light("key", (0.5, -4.5, 3.2), (0, 0, 1.2), 300, (0.85, 0.85, 1.0), 3.0)
    hand_light = point_light("ice_hand", (1.0, 0, 1.3), 0, ICE, 0.05)
    for f, e in ((1, 0), (60, 0), (70, 40), (140, 40), (160, 5)):
        hand_light.data.energy = e; hand_light.data.keyframe_insert("energy", frame=f)
    hand_light.parent = iq.arm; hand_light.parent_type = "BONE"; hb = iq.find_bone("RightHand"); hand_light.parent_bone = hb.name if hb else ""
    hand_light.location = (0, 0, 0)
    # Frost Bolt, done as real ice: a jagged glassy shard flies from her palm into the lava blade (in the slow motion),
    # leaving a cold vapour trail; it bursts into ice splinters with a cloud of steam where it hits the hot blade,
    # and frost crystals creep along the blade.
    tipb = fk.find_bone("SwordTip").name
    ice_fx(fk, iq, tipb, cast=58, hit=76)
    # Camera: low, circling in on the Fire King for the draw, round to the side for the cut, slow push into the clash,
    # then up and back to see them squared off.
    cam = Cam(32, 2.0)
    cam.key(1, (-3.2, -3.6, 0.55), (-1.3, 0, 1.25), lens=32)
    cam.key(46, (-2.4, -2.6, 0.75), (-1.1, 0, 1.35), lens=38)
    cam.key(68, (-0.3, -4.6, 0.8), (-0.15, 0, 1.0), lens=30)
    cam.key(140, (-0.1, -3.6, 0.9), (-0.1, 0, 1.0), lens=36)
    cam.key(180, (0.6, -5.2, 1.6), (0.05, 0, 1.15), lens=30)
    cam.shake(1, 180, 0.012, 0.4)
    cam.shake(70, 82, 0.05, 0.12)
    glare(0.25, 2.0)
    hand_vapour(iq, 1, 175, 1.0)
    title_text("FIRE KING", 20, 62, cam, (1, 0.62, 0.32), 0.07, -0.19, -0.40, "LEFT")
    title_text("ICE QUEEN", 146, 181, cam, (0.75, 0.9, 1.0), 0.07, -0.19, 0.40, "RIGHT")
    return 1, 180


# ------------------------------------------------------------------ storyboard: one frame per beat

def pose(key, loc, yaw, clip, at=0.5, height=None):
    f = Fighter(key, loc, yaw, height)
    f.play(clip, 1, part=(at, min(1.0, at + 0.004)))
    return f


def smoke(loc, size, density=0.6, color=(0.5, 0.48, 0.45)):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=3, radius=1, location=loc); o = bpy.context.object; o.scale = size
    m = bpy.data.materials.new("smoke"); m.use_nodes = True; nt = m.node_tree
    for n in list(nt.nodes): nt.nodes.remove(n)
    tc = nt.nodes.new("ShaderNodeTexCoord"); nz = nt.nodes.new("ShaderNodeTexNoise"); nz.inputs["Scale"].default_value = 3.5; nz.inputs["Detail"].default_value = 12; nz.inputs["Roughness"].default_value = 0.65
    grad = nt.nodes.new("ShaderNodeTexGradient"); grad.gradient_type = "SPHERICAL"
    mul = nt.nodes.new("ShaderNodeMath"); mul.operation = "MULTIPLY"
    ramp = nt.nodes.new("ShaderNodeValToRGB"); ramp.color_ramp.elements[0].position = 0.22; ramp.color_ramp.elements[1].position = 0.5
    pv = nt.nodes.new("ShaderNodeVolumePrincipled"); pv.inputs["Color"].default_value = (*color, 1)
    dm = nt.nodes.new("ShaderNodeMath"); dm.operation = "MULTIPLY"; dm.inputs[1].default_value = density
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    nt.links.new(tc.outputs["Object"], nz.inputs["Vector"]); nt.links.new(tc.outputs["Object"], grad.inputs["Vector"])
    nt.links.new(nz.outputs[0], mul.inputs[0]); nt.links.new(grad.outputs[0], mul.inputs[1]); nt.links.new(mul.outputs[0], ramp.inputs[0])
    nt.links.new(ramp.outputs[0], dm.inputs[0]); nt.links.new(dm.outputs[0], pv.inputs["Density"]); nt.links.new(pv.outputs[0], out.inputs["Volume"])
    o.data.materials.append(m)
    return o


def rain(count=500, area=(10, 14), top=8):
    import random
    random.seed(3)
    m = mat_principled("rain", (0.8, 0.85, 1.0), 0.1, 0, (0.7, 0.8, 1.0), 0.5)
    for i in range(count):
        x = random.uniform(-area[0], area[0]); y = random.uniform(-3, area[1]); z = random.uniform(0, top)
        bpy.ops.mesh.primitive_cylinder_add(vertices=4, radius=0.0015, depth=0.25, location=(x, y, z)); r = bpy.context.object
        r.data.materials.append(m); r.rotation_euler = (0.08, 0.04, 0)


def water_material():
    m = bpy.data.materials.get("water")
    if m: return m
    m = bpy.data.materials.new("water"); m.use_nodes = True; b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (0.9, 0.95, 1.0, 1); b.inputs["Transmission Weight"].default_value = 0.45
    b.inputs["IOR"].default_value = 1.33; b.inputs["Roughness"].default_value = 0.08
    b.inputs["Emission Color"].default_value = (0.85, 0.92, 1.0, 1); b.inputs["Emission Strength"].default_value = 0.25
    try: m.use_raytrace_refraction = True
    except Exception: pass
    return m


def water_spray(a, b, count=250, seed=5):
    """Chrome Sea's Tide Dash wake: a sheet of water spray thrown off behind her (stretched droplets, densest
    near her and fanning out behind), with fine mist hanging in the air along the path."""
    import random
    random.seed(seed); a, b = Vector(a), Vector(b); d = (b - a)
    wm = water_material()
    for i in range(count):
        t = random.random() ** 0.6                     # more near her (t=1)
        spread = (1.15 - t) * 0.55
        p = a + d * t + Vector((random.gauss(0, 0.05), random.gauss(0, spread), random.gauss(0, spread * 0.7)))
        r = random.uniform(0.004, 0.014) * (0.6 + t)
        bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1, radius=r, location=p); o = bpy.context.object
        o.scale = (1, 1, 1 + 6 * random.random() * t)  # motion-stretched along the dash
        o.rotation_euler = (0, math.pi / 2, 0); o.data.materials.append(wm)
    for i in range(6):
        t = (i + 0.5) / 6
        smoke(tuple(a + d * t + Vector((0, 0, -0.1))), (0.5, 0.3 + 0.25 * (1 - t), 0.35 + 0.2 * (1 - t)), 0.12 * (1.2 - t), (0.85, 0.92, 1.0))


def board_text(cam, text, color=(1, 1, 1), size=0.075, y=0.0):
    return title_text(text, -20, 400, cam, color, size, y, 0.0, "CENTER")


def lower_third(cam, text, color, boss=False):
    title_text(text, -20, 400, cam, color, 0.055, -0.19, -0.40, "LEFT")
    if boss: title_text("BOSS", -20, 400, cam, None, 0.055, -0.255, -0.40, "LEFT", style="boss")


def sb01_coldopen(e, q):
    reset(e, q); build_set("alley", exposure=0.9)
    j = pose("jacke", (0, 7, 0), 180, "GorillaWalk", 0.3)
    rain(450)
    area_light("street_rim", (0, 12, 4), (0, 7, 1.5), 3000, (1.0, 0.35, 0.8), 3)
    area_light("cyan", (-4, 3, 3), (0, 7, 1.5), 900, (0.3, 0.8, 1.0), 2)
    cam = Cam(28, 2.8); cam.key(1, (0.4, -2.5, 2.6), (0, 7, 1.6))
    board_text(cam, "TEN FIGHTERS.", size=0.07, y=0.12)
    glare(0.3, 1.5); return 1


def sb02_lineup(e, q):
    reset(e, q); build_set("pit", exposure=0.35)
    order = ["chromesea", "icequeen", "speedzinc", "fireking", "jacke", "megaton", "dino", "aurelius", "phantom", "metalzinc"]
    for i, k in enumerate(order):
        x = (i - 4.5) * 1.35
        pose(k, (x, 3.0, 0), 0, "FightIdle" if k != "dino" else "Idle", 0.2)
        spot_light("spot%d" % i, (x, 1.0, 7.5), (x, 3.0, 0), 1800, (1, 0.9, 0.75), 22, 0.3, 0.05)
    area_light("back", (0, 9, 3), (0, 3, 1.5), 6000, (1, 0.55, 0.3), 12)
    cam = Cam(24, 5.6); cam.key(1, (0, -7.5, 1.0), (0, 3, 1.8))
    board_text(cam, "ONE CHAMPION.", size=0.06, y=0.2)
    glare(0.35, 1.3); return 1


def sb03_factory(e, q):
    reset(e, q); build_set("factory", exposure=0.8)
    mz = pose("metalzinc", (0.3, 0.5, 0), -20, "Taunt", 0.4)
    sz = pose("speedzinc", (-2.2, 2.4, 0), 40, "Roll", 0.7)
    sm = smoke((0.3, 1.6, 1.0), (1.6, 1.0, 1.2), 0.4, (0.6, 0.5, 0.45))
    for i in range(30):
        import random; random.seed(i)
        a = (random.uniform(-1, 1.6), random.uniform(0.4, 2.2), random.uniform(0.3, 2.2))
        emissive_streak("spark%d" % i, a, (a[0] + random.uniform(-0.25, 0.25), a[1] - 0.1, a[2] - random.uniform(0.05, 0.3)), (1, 0.45, 0.1), 0.0018, 12)
    three_point((0.3, 0.5, 1.2), rim_a=(1, 0.5, 0.2), rim_b=(0.6, 0.4, 1.0))
    cam = Cam(35, 2.0); cam.key(1, (1.8, -3.0, 0.8), (0.1, 0.8, 1.3))
    lower_third(cam, "METAL ZINC", (0.75, 0.55, 1.0))
    glare(0.3, 1.5); return 1


def sb05_castle(e, q):
    reset(e, q); build_set("castle", exposure=0.95)
    sa = pose("aurelius", (-0.9, 0, 0), 90, "SwordHeavy", 0.45); sa.sword()
    ph = pose("phantom", (0.9, 0, 0), -90, "SwordGuard", 0.5); ph.sword()
    sun("sun", (40, 0, 200), 3.5, (1, 0.88, 0.7), 1.0)
    area_light("fill", (0, -5, 2), (0, 0, 1.2), 300, (0.8, 0.85, 1.0), 4)
    cam = Cam(24, 2.8); cam.key(1, (0.3, -2.4, 0.35), (0, 0, 1.5))
    lower_third(cam, "SIR AURELIUS", (1.0, 0.8, 0.35))
    glare(0.25, 1.8); return 1


def sb06_bosses(e, q):
    reset(e, q); build_set("volcano", exposure=0.8, tall=1.5)
    dn = pose("dino", (1.4, 1.6, 0), -30, "RoarMutant", 0.45)
    jk = pose("jacke", (-1.3, 0.8, 0), 25, "RoarMutant", 0.45)
    pose("speedzinc", (0.2, -0.4, 0), 200, "KnockDown", 0.35)
    area_light("lava_under", (0, 0.5, 0.2), (0, 1, 1.5), 1500, (1, 0.3, 0.05), 6)
    area_light("rim_a", (-3, 5, 4), (0, 1, 2), 3000, (1, 0.45, 0.15), 3)
    area_light("rim_b", (3, 5, 3), (0, 1, 2), 2000, (1, 0.6, 0.3), 3)
    area_light("key", (2, -5, 4), (0, 1, 2), 500, (0.8, 0.8, 1.0), 4)
    smoke((0, 4, 1.5), (5, 1.5, 2), 0.25, (0.3, 0.25, 0.22))
    cam = Cam(20, 4.0); cam.key(1, (0, -4.2, 0.6), (0, 1.2, 1.7))
    title_text("JACKE NELSON", -20, 400, cam, (1, 0.8, 0.5), 0.042, -0.19, -0.40, "LEFT")
    title_text("BOSS", -20, 400, cam, None, 0.034, -0.24, -0.40, "LEFT", style="boss")
    title_text("INTARAGIAS", -20, 400, cam, (0.6, 1.0, 0.5), 0.042, -0.19, 0.40, "RIGHT")
    title_text("BOSS", -20, 400, cam, None, 0.034, -0.24, 0.40, "RIGHT", style="boss")
    glare(0.3, 1.5); return 1


def sb07_temple(e, q):
    reset(e, q); build_set("temple", exposure=0.9)
    cs = pose("chromesea", (0, 0.5, 0.25), 90, "FlyingKnee", 0.45)
    pose("icequeen", (-1.6, 1.4, 0), 120, "HitBody", 0.4)
    pose("phantom", (-1.9, -0.6, 0), 60, "HitHead", 0.4)
    water_spray((-2.8, 0.5, 0.9), (-0.3, 0.5, 1.0), 260)
    sun("sun", (50, 0, 140), 3, (1, 0.92, 0.75), 2)
    area_light("rim", (2, 4, 3), (0, 0.5, 1), 1500, (0.4, 0.8, 1.0), 2)
    cam = Cam(24, 2.8); cam.key(1, (1.2, -3.0, 1.0), (-0.4, 0.5, 1.1))
    lower_third(cam, "CHROME SEA", (0.55, 0.85, 1.0))
    glare(0.3, 1.5); return 1


def sb08_brawl(e, q):
    reset(e, q); build_set("pit", exposure=0.6)
    pose("jacke", (-2.2, 1.0, 0), 80, "PowerPunch", 0.45, 2.9)
    pose("metalzinc", (-0.9, 1.2, 0), -100, "HitHead", 0.35)
    pose("dino", (2.4, 2.6, 0), -110, "TailSmack", 0.5, 2.9)
    pose("speedzinc", (1.0, 2.4, 0), 60, "HitBody", 0.4)
    a = pose("aurelius", (-1.0, 4.0, 0), 100, "SwordOutward", 0.45); a.sword()
    pose("chromesea", (0.4, 4.2, 0), -80, "GuardBlock", 0.5)
    pose("icequeen", (2.6, 0.2, 0), -130, "SpellCast", 0.5)
    f = pose("fireking", (1.4, -0.4, 0), 40, "SwordGuard", 0.5); f.sword(glow=FIRE)
    p = pose("phantom", (-3.2, 3.4, 0), 70, "SpinKick", 0.5)
    for i, x in enumerate((-4, 0, 4)):
        spot_light("pit%d" % i, (x, 1.5, 8), (x * 0.5, 2, 0), 2500, (1, 0.85, 0.65), 45, 0.5, 0.2)
    area_light("crowd", (0, 10, 4), (0, 2, 1.5), 5000, (1, 0.5, 0.25), 14)
    smoke((0, 5, 0.6), (8, 2, 1), 0.15)
    cam = Cam(20, 4.0); cam.key(1, (0.2, -5.0, 1.4), (0, 2.0, 1.2))
    glare(0.3, 1.5); return 1


def sb09_megaton(e, q):
    # the final boss: Megaton walks out of the smoke straight at a low camera; the two bosses behind turn to look
    reset(e, q); build_set("pit", exposure=0.45)
    m = pose("megaton", (0, 1.0, 0), 0, "GorillaWalk", 0.3)
    pose("jacke", (-2.6, 4.6, 0), -25, "FightIdle", 0.3)
    pose("dino", (2.8, 5.2, 0), 30, "Idle", 0.3)
    smoke((0, 2.6, 1.0), (4.0, 1.2, 1.8), 0.55, (0.45, 0.42, 0.4))
    area_light("behind", (0, 6, 2.5), (0, 1, 1.8), 9000, (1, 0.55, 0.25), 4)
    area_light("top", (0.5, 0.2, 5.5), (0, 1.0, 1.5), 900, (0.8, 0.85, 1.0), 1.5)
    area_light("under", (0, -1.2, 0.3), (0, 1.0, 2.0), 120, (1, 0.6, 0.35), 1)
    cam = Cam(16, 4.0); cam.key(1, (0.15, -1.6, 0.25), (0, 1.0, 1.9))
    lower_third(cam, "MEGATON", (1.0, 0.75, 0.45), boss=True)
    glare(0.35, 1.3); return 1


def sb10_finish(e, q):
    reset(e, q); build_set("pit", exposure=0.55)
    m = pose("megaton", (0, 0.6, 0), 90, "MegaDrop", 0.55)
    f = pose("fireking", (0.9, 0.6, 0), 90, "KnockDown", 0.55)
    smoke((0.6, 0.6, 0.15), (2.2, 2.2, 0.4), 0.5, (0.5, 0.45, 0.4))
    three_point((0.3, 0.6, 0.8), rim_a=(1, 0.5, 0.25), rim_b=(1, 0.75, 0.5), k=1.4)
    cam = Cam(20, 3.2); cam.key(1, (1.5, -2.6, 0.35), (0.4, 0.6, 0.9))
    cam.o.data.dof.focus_distance = 3
    glare(0.35, 1.3); return 1


def sb11_title(e, q):
    reset(e, q); build_set("pit", exposure=0.3)
    m = pose("megaton", (0, 3, 0), 0, "Victory", 0.6)
    area_light("behind", (0, 8, 3), (0, 3, 1.8), 6000, (1, 0.6, 0.3), 6)
    cam = Cam(30, 2.0); cam.key(1, (0, -4, 1.4), (0, 3, 2.0))
    title_text("CHAMPIONS", -20, 400, cam, None, 0.105, 0.075, 0.0, "CENTER", style="gold")
    title_text("~ OF THE ~", -20, 400, cam, None, 0.044, 0.02, 0.0, "CENTER", style="gold")
    title_text("REALM", -20, 400, cam, None, 0.105, -0.075, 0.0, "CENTER", style="gold")
    glare(0.25, 2.0); return 1


# ------------------------------------------------------------------ the film: every shot animated (frames from 1)
# yaw: 0 faces the camera side (-Y), 90 faces +X, 180 faces away (+Y).

def face(f): return f


def film01_alley(e, q):
    """0:00 cold open. Rain on a neon alley at night; a low camera on the wet ground rises behind Jacke Nelson as he
    walks away into the light. TEN FIGHTERS."""
    reset(e, q); build_set("alley", exposure=0.9)
    j = Fighter("jacke", (0, 2.2, 0), 180)
    j.walk("GorillaWalk", 1, 180, (0, 2.2, 0), (0, 6.6, 0), 0.85)
    rain_anim(center=(0, 4))
    area_light("street_rim", (0, 12, 4), (0, 6, 1.5), 3000, (1.0, 0.35, 0.8), 3)
    area_light("cyan", (-4, 3, 3), (0, 5, 1.5), 700, (0.3, 0.8, 1.0), 2)
    area_light("warm", (3.5, 6, 2.5), (0, 5, 1.2), 500, (1.0, 0.6, 0.3), 1.5)
    cam = Cam(24, 2.8)
    cam.key(1, (0.3, -1.8, 0.22), (0, 2.6, 1.3)); cam.key(180, (0.45, 1.2, 2.3), (0, 6.8, 1.7), 30)
    cam.shake(1, 180, 0.012, 0.08)
    title_text("TEN FIGHTERS.", 70, 178, cam, (1, 1, 1), 0.07, 0.12, 0.0, "CENTER")
    glare(0.3, 1.5); return 1, 180


def film02_lineup(e, q):
    """0:06 the Fight Pit. Ten fighters in a row; the overhead lamps bang on one by one. ONE CHAMPION."""
    reset(e, q); build_set("pit", exposure=0.35)
    order = ["chromesea", "icequeen", "speedzinc", "fireking", "jacke", "megaton", "dino", "aurelius", "phantom", "metalzinc"]
    for i, k in enumerate(order):
        x = (i - 4.5) * 1.35
        f = Fighter(k, (x, 3.0, 0), 0)
        f.play("FightIdle" if k != "dino" else "Idle", 1, repeat=4)
        L = spot_light("spot%d" % i, (x, 1.0, 7.5), (x, 3.0, 0), 1800, (1, 0.9, 0.75), 22, 0.3, 0.05)
        on = 8 + i * 5
        light_key(L, ((1, 0), (on - 1, 0), (on, 2600), (on + 4, 1800)))
    back = area_light("back", (0, 9, 3), (0, 3, 1.5), 6000, (1, 0.55, 0.3), 12)
    light_key(back, ((1, 1500), (40, 1500), (60, 6000)))
    dust_motes((0, 3, 3), (12, 4, 3))
    cam = Cam(24, 5.6); cam.key(1, (0, -6.4, 0.9), (0, 3, 1.7)); cam.key(120, (0, -8.0, 1.25), (0, 3, 1.85))
    title_text("ONE CHAMPION.", 62, 118, cam, (1, 1, 1), 0.06, 0.2, 0.0, "CENTER")
    glare(0.35, 1.3); return 1, 120


def film03_factory(e, q):
    """0:10 the robot factory. Speed Zinc rolls in out of the dark and pops up to fight; the camera swings over to
    Metal Zinc stepping out of a shower of sparks."""
    reset(e, q); build_set("factory", exposure=0.8)
    sz = Fighter("speedzinc", (-6, 2.0, 0), 90)
    sz.walk("Roll", 1, 40, (-6, 2.0, 0), (-2.2, 2.0, 0), 1.3)
    sz.play("FightIdle", 40, repeat=4); sz.key_loc(80, (-2.2, 2.0, 0))
    sz.turn(40, 52, 90, 30)
    mz = Fighter("metalzinc", (1.4, 1.6, 0), -30)
    mz.play("FightIdle", 1, repeat=3); mz.walk("GorillaWalk", 110, 150, (1.6, 2.6, 0), (0.9, 1.2, 0)); mz.play("Taunt", 150)
    mz.key_loc(1, (1.6, 2.6, 0))
    bpy.ops.mesh.primitive_ico_sphere_add(radius=0.05, location=(2.2, 3.0, 1.6)); src = bpy.context.object; src.name = "grinder"
    src.show_instancer_for_render = False
    particles_sparks("sparks", src, 90, 240, 900, (1, 0.45, 0.1), 0.006, 3.5, 1.0)
    point_light("spark_glow", (2.2, 3.0, 1.6), 300, (1, 0.5, 0.15), 0.1)
    smoke((1.5, 3.2, 0.8), (2.5, 1.2, 1.4), 0.3, (0.55, 0.5, 0.48))
    three_point((-0.5, 1.8, 1.0), rim_a=(1, 0.5, 0.2), rim_b=(0.6, 0.4, 1.0))
    dust_motes((0, 2, 2), (8, 4, 3), 900, (0.8, 0.85, 1))
    cam = Cam(28, 2.2)
    cam.key(1, (-3.6, -1.4, 0.45), (-4.0, 2.0, 0.6)); cam.key(45, (-2.6, -1.6, 0.6), (-2.2, 2.0, 0.8))
    cam.key(100, (-1.6, -1.8, 0.8), (-1.6, 2.0, 0.9)); cam.key(160, (0.6, -1.7, 0.9), (0.9, 1.4, 1.2), 32); cam.key(240, (1.2, -1.2, 0.8), (0.9, 1.2, 1.3), 35)
    lower_third(cam, "SPEED ZINC", (0.6, 1.0, 0.6)); _range_last(1, 30, 100)
    lower_third(cam, "METAL ZINC", (0.75, 0.55, 1.0)); _range_last(1, 155, 238)
    glare(0.3, 1.5); return 1, 240


def _range_last(n, f0, f1):
    """Re-time the fade of the last n title objects made (lower_third makes them for the whole shot)."""
    objs = [o for o in bpy.context.scene.collection.objects if o.get("title")][-n * 2:]
    for o in objs:
        m = o.data.materials[0]; mix = next(nd for nd in m.node_tree.nodes if nd.type == "MIX_SHADER")
        fc = None
        ad = m.node_tree.animation_data
        if ad and ad.action:
            for c in _fcurves(ad.action):
                if mix.name in c.data_path: fc = c
        if fc:
            while fc.keyframe_points: fc.keyframe_points.remove(fc.keyframe_points[0])
        for f, v in ((f0 - 1, 0), (f0 + 6, 1), (f1 - 6, 1), (f1, 0)):
            mix.inputs[0].default_value = v; mix.inputs[0].keyframe_insert("default_value", frame=f)


def film05_castle(e, q):
    """0:26 the castle tournament: Sir Aurelius and the Phantom Warrior trade sword blows; the camera circles."""
    reset(e, q); build_set("castle", exposure=0.95)
    sa = Fighter("aurelius", (-0.95, 0, 0), 90); sa.sword()
    ph = Fighter("phantom", (0.95, 0, 0), -90); ph.sword()
    sa.play("SwordGuard", 1, repeat=2); ph.play("SwordGuard", 1, repeat=2)
    sa.play("SwordHeavy", 24); ph.play("GuardBlock", 30, part=(0.0, 0.6))
    ph.play("SwordGuard", 52)
    ph.play("SwordOutward", 70); sa.play("GuardBlock", 76, part=(0.0, 0.6)); sa.play("SwordGuard", 98)
    sa.play("SwordChop", 112); ph.play("HitBody", 126, part=(0.0, 0.5)); ph.play("SwordGuard", 150)
    ph.play("BackflipCut", 160, part=(0.0, 0.7))
    sa.play("SwordGuard", 150, repeat=2)
    for f, x in ((36, 0.0), (84, 0.0), (126, 0.3)):
        bpy.ops.mesh.primitive_ico_sphere_add(radius=0.03, location=(x, 0, 1.35)); s_ = bpy.context.object; s_.show_instancer_for_render = False
        particles_sparks("clash%d" % f, s_, f, f + 2, 70, (1, 0.6, 0.25), 0.004, 2.8, 1.0)
    sun("sun", (40, 0, 200), 3.5, (1, 0.88, 0.7), 1.0)
    area_light("fill", (0, -5, 2), (0, 0, 1.2), 300, (0.8, 0.85, 1.0), 4)
    cam = Cam(24, 2.8)
    cam.key(1, (-1.0, -2.6, 0.35), (0, 0, 1.4)); cam.key(105, (1.2, -2.6, 0.6), (0, 0, 1.4), 28); cam.key(210, (1.7, -2.1, 0.8), (0, 0, 1.3), 30)
    cam.shake(1, 210, 0.01, 0.1)
    lower_third(cam, "SIR AURELIUS", (1.0, 0.8, 0.35)); _range_last(1, 12, 95)
    title_text("PHANTOM WARRIOR", 110, 208, cam, (0.8, 0.8, 0.9), 0.055, -0.19, 0.40, "RIGHT")
    glare(0.25, 1.8); return 1, 210


def embers(center, area, count, f0=-120, f1=260):
    """Glowing embers lifting off hot ground and drifting up and sideways."""
    from film_lib import _emitter, mat_principled
    e = _emitter("ember_src", center, area)
    ps = e.modifiers.new("embers", "PARTICLE_SYSTEM").particle_system.settings
    ps.count = count; ps.frame_start = f0; ps.frame_end = f1; ps.lifetime = 110; ps.lifetime_random = 0.6
    ps.emit_from = "FACE"; ps.normal_factor = 0.9; ps.factor_random = 0.6; ps.effector_weights.gravity = -0.06
    ps.brownian_factor = 0.25; ps.render_type = "OBJECT"; ps.particle_size = 1; ps.size_random = 0.8
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1, radius=0.012, location=(0, 0, -60)); d = bpy.context.object; d.name = "ember"
    d.data.materials.append(mat_principled("ember", (1, 0.35, 0.05), 0.5, 0, (1, 0.35, 0.05), 25)); ps.instance_object = d
    return e


def film06_bosses(e, q):
    """0:33 the volcano: Intaragias stomps in and roars; Jacke Nelson drops from above, slams the ground and roars."""
    reset(e, q); build_set("volcano", exposure=0.8, tall=2.6)
    dn = Fighter("dino", (5.0, 2.2, 0), -90)
    dn.walk("Walk", 1, 60, (5.0, 2.2, 0), (1.6, 1.8, 0)); dn.turn(50, 70, -90, -30)
    dn.play("FootStomp", 60); dn.play("RoarMutant", 92); dn.play("Idle", 146, repeat=3)
    jk = Fighter("jacke", (-1.4, 1.0, 0), 25)
    jk.play("JumpAttack", 118, part=(0.30, 0.75))        # from the top of the leap down to the landing
    jk.play("GroundPunch", 152, part=(0.25, 0.6)); jk.play("RoarMutant", 172, part=(0.1, 0.6))
    # before the drop he is out of the picture, high above
    jk.key_loc(1, (-1.4, 1.0, 9.0), "CONSTANT"); jk.key_loc(117, (-1.4, 1.0, 9.0), "CONSTANT"); jk.key_loc(118, (-1.4, 1.0, 0.0), "CONSTANT")
    burst((2.0, 1.6, 0.1), 72, 2.5, (0.3, 0.25, 0.22), 0.6)
    burst((-1.4, 0.6, 0.1), 140, 3.0, (0.3, 0.25, 0.22), 0.7)
    burst((-1.2, 0.4, 0.1), 162, 2.0, (0.3, 0.25, 0.22), 0.5)
    lights = [area_light("lava_under", (0.5, 3.5, 0.3), (1, 1.5, 1.8), 700, (1, 0.3, 0.05), 5),
              area_light("rim_a", (-3, 5, 4), (0, 1, 2), 3000, (1, 0.45, 0.15), 3),
              area_light("rim_b", (4, 5, 3), (1.5, 1.6, 2), 2600, (1, 0.5, 0.2), 3)]
    area_light("key", (2, -5, 4), (0, 1, 2), 180, (0.8, 0.8, 1.0), 4)
    # the fighters' strong orange lights skip the ground (they washed it out to a flat tan): the ground stays
    # dark basalt, lit by its own glowing cracks, the key and the sky
    floor = bpy.data.objects.get("volcano_floor")
    if floor:
        nolit = bpy.data.collections.new("not_floor"); nolit.objects.link(floor)
        for L_ in lights:
            o = L_ if hasattr(L_, "light_linking") else bpy.data.objects.get(getattr(L_, "name", ""))
            if o is None: continue
            o.light_linking.receiver_collection = nolit
        for co in nolit.collection_objects: co.light_linking.link_state = "EXCLUDE"
    smoke((0, 4, 1.5), (5, 1.5, 2), 0.25, (0.3, 0.25, 0.22))
    # low ash smoke rolling along the far ground (over where the ground meets the picture), and embers rising
    smoke((0, 15, 0.8), (16, 4, 1.4), 0.12, (0.25, 0.16, 0.12))
    embers((0.5, 3.0, 0.05), (14, 10), 1400)
    cam = Cam(20, 4.0)
    # low and close as he stomps and roars, so he towers; then back and wide as Jacke drops in beside him
    cam.key(1, (2.2, -1.6, 0.3), (3.6, 1.8, 1.6), 22); cam.key(60, (1.9, -1.5, 0.35), (1.7, 1.8, 1.95), 18)
    cam.key(110, (1.6, -1.3, 0.32), (1.6, 1.8, 2.05), 16); cam.key(122, (0.6, -3.6, 0.5), (-0.2, 1.4, 2.2), 20); cam.key(210, (0.2, -4.2, 0.45), (0.0, 1.2, 1.7), 20)
    cam.shake(70, 80, 0.06, 0.15); cam.shake(138, 150, 0.09, 0.15); cam.shake(160, 168, 0.05, 0.15)
    title_text("INTARAGIAS", 76, 145, cam, (0.6, 1.0, 0.5), 0.042, -0.19, 0.40, "RIGHT")
    title_text("BOSS", 76, 145, cam, None, 0.042, -0.255, 0.40, "RIGHT", style="boss")
    title_text("JACKE NELSON", 150, 208, cam, (1, 0.8, 0.5), 0.042, -0.19, -0.40, "LEFT")
    title_text("BOSS", 150, 208, cam, None, 0.042, -0.255, -0.40, "LEFT", style="boss")
    glare(0.3, 1.5); return 1, 210


def film07_temple(e, q):
    """0:40 the jungle temple: Chrome Sea's Tide Dash: she sprints in on a wake of spray and mist, then a flying knee."""
    reset(e, q); build_set("temple", exposure=0.9)
    cs = Fighter("chromesea", (-6, 0.5, 0), 90)
    cs.walk("GorillaRun", 1, 38, (-6, 0.5, 0), (-1.8, 0.5, 0), 1.2)
    cs.play("FlyingKnee", 38, 1.2, part=(0.1, 0.9)); cs.key_loc(39, (-1.8, 0.5, 0), "LINEAR"); cs.key_loc(80, (-0.6, 0.5, 0))
    ph = Fighter("phantom", (0.4, 0.5, 0), -90); ph.play("FightIdle", 1, repeat=2); ph.play("HitHead", 56); ph.play("KnockDown", 66)
    # the wake: spray thrown up behind her feet while she runs, mist left hanging along the path
    hips = Fighter.find_bone(cs, "Hips")
    bpy.ops.mesh.primitive_plane_add(size=0.45, location=(0, 0, 0)); src = bpy.context.object; src.name = "wake_src"
    src.show_instancer_for_render = False
    c = src.constraints.new("COPY_LOCATION"); c.target = cs.arm; c.subtarget = hips.name if hips else ""
    c2 = src.constraints.new("LIMIT_LOCATION"); c2.use_max_z = True; c2.max_z = 0.06; c2.use_min_z = True; c2.min_z = 0.06
    ps = src.modifiers.new("spray", "PARTICLE_SYSTEM").particle_system.settings
    ps.count = 3200; ps.frame_start = 2; ps.frame_end = 62; ps.lifetime = 22; ps.lifetime_random = 0.5
    ps.normal_factor = 2.0; ps.factor_random = 0.9; ps.object_align_factor = (-2.8, 0, 0.6); ps.effector_weights.gravity = 1.0
    ps.render_type = "OBJECT"; ps.use_rotations = True; ps.rotation_mode = "VEL"; ps.particle_size = 1; ps.size_random = 0.7
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1, radius=0.02, location=(0, 0, -60)); d = bpy.context.object; d.name = "droplet"
    d.scale = (3, 1, 1); bpy.ops.object.transform_apply(location=False, rotation=False, scale=True); d.data.materials.append(water_material()); ps.instance_object = d
    for i, x in enumerate((-5.2, -4.2, -3.2, -2.2, -1.2)):
        mst = smoke((x, 0.5, 0.35), (0.7, 0.45, 0.45), 0.0, (0.85, 0.92, 1.0))
        dens_key(mst, ((1, 0), (int(4 + i * 8), 0), (int(10 + i * 8), 5.0), (int(60 + i * 8), 1.5), (120, 0.6)))
    sun("sun", (50, 0, 140), 3, (1, 0.92, 0.75), 2)
    area_light("rim", (2, 4, 3), (0, 0.5, 1), 1500, (0.4, 0.8, 1.0), 2)
    cam = Cam(24, 2.8)
    cam.key(1, (-4.2, -2.6, 0.5), (-5.0, 0.5, 0.9)); cam.key(40, (-1.8, -2.8, 0.6), (-2.0, 0.5, 1.0)); cam.key(120, (0.2, -2.9, 0.9), (-0.3, 0.5, 1.0), 26)
    cam.shake(56, 64, 0.04, 0.15)
    lower_third(cam, "CHROME SEA", (0.55, 0.85, 1.0)); _range_last(1, 14, 116)
    glare(0.3, 1.5); return 1, 120


def film08_brawl(e, q):
    """0:44 the Fight Pit erupts: all ten at once, pairs trading blows; a steadicam weaves around the ring."""
    reset(e, q); build_set("pit", exposure=0.6)
    def bout(a_key, a_loc, a_yaw, b_key, b_loc, b_yaw, att, hit, every, offset, a_h=None, b_h=None, sword_a=None, sword_b=None, idle_b="FightIdle"):
        a = Fighter(a_key, a_loc, a_yaw, a_h); b = Fighter(b_key, b_loc, b_yaw, b_h)
        if sword_a is not None: a.sword(glow=sword_a or None)
        if sword_b is not None: b.sword(glow=sword_b or None)
        a.play("FightIdle" if a_key != "dino" else "Idle", 1, repeat=8); b.play(idle_b if b_key != "dino" else "Idle", 1, repeat=8)
        f = offset
        while f < 350:
            a.play(att, f); b.play(hit, f + 8, part=(0, 0.7)); f += every
            a.play("FightIdle" if a_key != "dino" else "Idle", f - 14, repeat=2); b.play(idle_b if b_key != "dino" else "Idle", f - 10, repeat=2)
        return a, b
    bout("jacke", (-2.4, 1.0, 0), 80, "metalzinc", (-1.1, 1.2, 0), -100, "PowerPunch", "HitHead", 70, 10)
    bout("dino", (2.6, 2.6, 0), -110, "speedzinc", (1.2, 2.2, 0), 70, "TailSmack", "HitBody", 80, 30)
    bout("aurelius", (-1.0, 4.0, 0), 100, "chromesea", (0.3, 4.2, 0), -80, "SwordOutward", "GuardBlock", 60, 5, sword_a=False)
    iqb, _ = bout("icequeen", (2.6, 0.0, 0), -120, "fireking", (1.5, -0.6, 0), 60, "SpellCast", "HitBody", 90, 50, sword_b=FIRE)
    hand_vapour(iqb, 1, 355, 0.8, 10)
    ph = Fighter("phantom", (-3.4, 3.4, 0), 70); ph.sword(); ph.play("SwordGuard", 1, repeat=4); ph.play("Whirlwind", 120); ph.play("SwordGuard", 212, repeat=4)
    mg = Fighter("megaton", (0.2, 7.5, 0), 180); mg.play("FightIdle", 1, repeat=8)   # not yet: far behind, in the smoke
    for i, x in enumerate((-4, 0, 4)):
        spot_light("pit%d" % i, (x, 1.5, 8), (x * 0.5, 2, 0), 2500, (1, 0.85, 0.65), 45, 0.5, 0.2)
    area_light("crowd", (0, 10, 4), (0, 2, 1.5), 5000, (1, 0.5, 0.25), 14)
    smoke((0, 6, 0.6), (8, 2, 1), 0.2)
    dust_motes((0, 2, 2.5), (10, 8, 3))
    cam = Cam(20, 4.0)
    cam.key(1, (-4.2, -3.6, 1.2), (-1.7, 1.2, 1.3), 24); cam.key(90, (-0.6, -3.4, 1.6), (0, 2.0, 1.2), 20)
    cam.key(180, (3.4, -2.6, 1.0), (1.8, 1.4, 1.2), 24); cam.key(270, (5.0, -2.2, 1.4), (1.5, 2.0, 1.2), 22); cam.key(360, (2.2, -4.6, 1.7), (0, 2.2, 1.3), 20)
    cam.shake(1, 360, 0.02, 0.12)
    glare(0.3, 1.5); return 1, 360


def film09_megaton(e, q):
    """0:56 the final boss. The lights flicker, the ground shakes; Megaton walks out of the smoke towards a camera
    down at floor level between Jacke and Intaragias, who turn round to look up at him. He fills the frame."""
    reset(e, q); build_set("pit", exposure=0.45, tall=1.8)
    m = Fighter("megaton", (0, 5.0, 0), 0)
    m.walk("GorillaWalk", 1, 170, (0, 5.0, 0), (0, 0.9, 0), 0.75); m.play("Flex", 172, part=(0.0, 0.6))
    jk = Fighter("jacke", (-1.45, -0.5, 0), 20); jk.play("FightIdle", 1, repeat=6); jk.turn(60, 95, 20, 165)
    dn = Fighter("dino", (1.65, -0.2, 0), -25); dn.play("Idle", 1, repeat=4); dn.turn(75, 110, -25, -160)
    sm = smoke((0, 5.0, 1.0), (4.5, 1.5, 1.8), 0.6, (0.45, 0.42, 0.4))
    area_light("behind", (0, 9, 2.5), (0, 4, 1.8), 9000, (1, 0.55, 0.25), 4)
    top = area_light("top", (0.4, 0.6, 5.5), (0, 1.0, 1.5), 900, (0.8, 0.85, 1.0), 1.5)
    light_key(top, ((1, 0), (20, 0), (22, 600), (24, 0), (40, 0), (42, 900), (45, 200), (48, 900)))
    area_light("under", (0, -1.0, 0.3), (0, 1.0, 2.0), 140, (1, 0.6, 0.35), 1)
    for i, x in enumerate((-4, 4)):
        L = spot_light("pit%d" % i, (x, 2, 8), (x * 0.4, 3, 0), 1500, (1, 0.85, 0.65), 45, 0.5, 0.2)
        light_key(L, ((1, 1500), (30, 1500), (31, 100), (34, 1500), (52, 1500), (53, 0), (56, 1500)))
    cam = Cam(18, 4.0)
    cam.key(1, (0.1, -2.4, 0.22), (0, 4.0, 1.6)); cam.key(170, (0.1, -2.2, 0.2), (0, 0.9, 1.75)); cam.key(270, (0.15, -2.0, 0.18), (0, 0.9, 1.85), 17)
    steps = int(m.length("GorillaWalk", 0.75) / 2)
    for f in range(12, 170, max(8, steps)): cam.shake(f, f + 6, 0.03, 0.2)
    title_text("MEGATON", 175, 268, cam, (1.0, 0.75, 0.45), 0.06, -0.19, -0.40, "LEFT")
    title_text("FINAL BOSS", 175, 268, cam, None, 0.042, -0.255, -0.40, "LEFT", style="boss")
    glare(0.35, 1.3); return 1, 270


def film10_finish(e, q):
    """1:05 the finish: Megaton's Steel Storm combo batters the Fire King to the floor, then the shoulder drop
    from on high; he stands over him."""
    reset(e, q); build_set("pit", exposure=0.55)
    mg = Fighter("megaton", (-0.9, 0.6, 0), 90)
    fk = Fighter("fireking", (0.5, 0.6, 0), -90); fk.sword(glow=FIRE)
    mg.play("FightIdle", 1); fk.play("SwordGuard", 1)
    for i, (clip, f) in enumerate((("BodyJab", 8), ("Hook", 20), ("BodyCross", 34), ("Uppercut", 48))):
        mg.play(clip, f); fk.play(("HitStomach", "HitHead", "HitRib", "HitHead")[i], f + 6, part=(0, 0.55))
    fk.play("KnockDown", 66)
    mg.play("FightIdle", 80, part=(0, 0.3))
    # the MegaDrop carries him about 1.4 m forward: start it so he comes down on the Fire King
    mg.key_loc(80, (-0.9, 0.6, 0)); mg.key_loc(96, (-0.35, 0.6, 0)); mg.play("MegaDrop", 96)
    mg.play("Victory", 196, part=(0.0, 0.6))
    burst((1.0, 0.6, 0.1), 151, 3.2, (0.5, 0.45, 0.4), 0.8)
    three_point((0.3, 0.6, 0.8), rim_a=(1, 0.5, 0.25), rim_b=(1, 0.75, 0.5), k=1.4)
    for i, x in enumerate((-3, 3)):
        spot_light("pit%d" % i, (x, 1.5, 8), (0.3, 0.6, 0), 2000, (1, 0.85, 0.65), 40, 0.5, 0.2)
    cam = Cam(24, 3.2)
    cam.key(1, (-0.2, -2.6, 1.1), (-0.2, 0.6, 1.4)); cam.key(70, (0.2, -2.8, 0.9), (0.2, 0.6, 1.2))
    cam.key(100, (0.6, -3.2, 0.6), (0.3, 0.6, 2.0), 22); cam.key(124, (0.9, -3.8, 0.45), (0.5, 0.6, 3.4), 18); cam.key(150, (1.4, -2.8, 0.35), (0.6, 0.6, 1.0), 20); cam.key(210, (1.8, -2.4, 0.3), (0.5, 0.6, 1.2), 22)
    for f in (14, 26, 40, 54): cam.shake(f, f + 4, 0.02, 0.2)
    cam.shake(150, 162, 0.12, 0.12)
    glare(0.35, 1.3); return 1, 210


def film11_title(e, q):
    """1:12 the title over Megaton's silhouette: CHAMPIONS ~ OF THE ~ REALM in the game's gold."""
    reset(e, q); build_set("pit", exposure=0.3)
    m = Fighter("megaton", (0, 3, 0), 0); m.play("Victory", 1, part=(0.3, 0.9), speed=0.6)
    area_light("behind", (0, 8, 3), (0, 3, 1.8), 3500, (1, 0.6, 0.3), 6)
    area_light("rim_l", (-2.2, 4.6, 2.6), (0, 3, 1.6), 2600, (1, 0.8, 0.55), 0.8)
    area_light("rim_r", (2.2, 4.6, 2.6), (0, 3, 1.6), 2600, (1, 0.8, 0.55), 0.8)
    area_light("top_rim", (0, 4.2, 5.0), (0, 3, 2.2), 900, (1, 0.85, 0.7), 0.8)
    dust_motes((0, 2.5, 2), (6, 3, 3), 800)
    cam = Cam(30, 2.0); cam.key(1, (0, -3.4, 1.3), (0, 3, 2.0)); cam.key(150, (0, -4.4, 1.5), (0, 3, 2.1))
    title_text("CHAMPIONS", 12, 160, cam, None, 0.105, 0.075, 0.0, "CENTER", style="gold")
    title_text("~ OF THE ~", 20, 160, cam, None, 0.044, 0.02, 0.0, "CENTER", style="gold")
    title_text("REALM", 26, 160, cam, None, 0.105, -0.075, 0.0, "CENTER", style="gold")
    glare(0.25, 2.0); return 1, 150


FILM = [("01", film01_alley), ("02", film02_lineup), ("03", film03_factory), ("04", shot_fire_ice), ("05", film05_castle),
        ("06", film06_bosses), ("07", film07_temple), ("08", film08_brawl), ("09", film09_megaton), ("10", film10_finish), ("11", film11_title)]



BOARD = [("01 cold open, alley", sb01_coldopen), ("02 ten silhouettes, Fight Pit", sb02_lineup), ("03 Metal Zinc, factory", sb03_factory),
         ("04 Fire King vs Ice Queen, shrine", None), ("05 Sir Aurelius duel, castle", sb05_castle), ("06 the bosses arrive, volcano", sb06_bosses),
         ("07 Chrome Sea Tide Dash, temple", sb07_temple), ("08 all-in brawl, Fight Pit", sb08_brawl), ("09 Megaton, the final boss", sb09_megaton),
         ("10 the finish: shoulder drop", sb10_finish), ("11 title", sb11_title)]


SHOTS = {"debug": shot_debug, "fire_ice": shot_fire_ice}
SHOTS.update({fn.__name__: fn for _, fn in BOARD if fn})
SHOTS.update({fn.__name__: fn for _, fn in FILM})

if __name__ == "__main__":
    a = sys.argv[sys.argv.index("--") + 1:]
    name, out = a[0], a[1]
    engine = a[2] if len(a) > 2 else "eevee"
    mode = a[3] if len(a) > 3 else "still"
    quality = a[4] if len(a) > 4 else "draft"
    if name == "board":
        # every storyboard frame in one go: out/sbNN.jpg (frame 04 is taken from the Fire and Ice shot)
        only = a[5].split(",") if len(a) > 5 else None
        for title, fn in BOARD:
            if fn is None or (only and title[:2] not in only): continue
            try:
                fn(engine, quality); bpy.context.scene.render.resolution_percentage = 50
                render(os.path.join(out, "sb" + title[:2] + ".jpg"), 1, still=True); print("FILM board", title)
            except Exception as ex:
                import traceback; traceback.print_exc(); print("FILM board failed", title, ex)
        sys.exit(0)
    r = SHOTS[name](engine, quality)
    f0, f1 = r if isinstance(r, tuple) else (r, r)
    if mode == "sample":
        import bpy
        if len(a) > 6: bpy.context.scene.render.resolution_percentage = int(a[6])
        for fr in [int(x) for x in a[5].split(",")]:
            render(os.path.join(out, f"{name}_{engine}_{fr:04d}.jpg"), fr, still=True)
    elif mode == "still":
        fr = int(a[5]) if len(a) > 5 else f0
        render(os.path.join(out, f"{name}_{engine}_{fr:04d}.jpg"), fr, still=True)
    else:
        if len(a) > 5: bpy.context.scene.render.resolution_percentage = int(a[5])
        if quality == "film":
            bpy.context.scene["png"] = True
        if len(a) > 7: f0, f1 = int(a[6]), int(a[7])
        render(os.path.join(out, "f"), f0, f1)
    print("FILM done", name)
