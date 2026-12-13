"""The trailer's shots. blender -b -P tools/film/shots.py -- <shot> <out> [eevee|cycles] [still|frames] [draft|final] [frame]"""
import sys, os, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import importlib, film_lib, bpy
importlib.reload(film_lib)
from film_lib import *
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
        dens_key(puff, ((f - 1, 0.0), (f, 18), (f + 40, 5), (f + 90, 0.0)))
        for ff, r in ((f, 0.07), (f + 40, 0.2), (f + 90, 0.3)):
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


def dens_key(obj, keys):
    m = obj.data.materials[0]
    node = next(n for n in m.node_tree.nodes if n.type == "MATH" and n.operation == "MULTIPLY" and not n.inputs[1].is_linked)
    m = obj.data.materials[0] = m.copy(); node = m.node_tree.nodes[node.name]
    for f, d in keys:
        node.inputs[1].default_value = d; node.inputs[1].keyframe_insert("default_value", frame=f)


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


def board_text(cam, text, color=(1, 1, 1), size=0.075, y=0.0):
    return title_text(text, -20, 400, cam, color, size, y, 0.0, "CENTER", 4.0)


def lower_third(cam, text, color, boss=False):
    title_text(text, -20, 400, cam, color, 0.065, -0.19, -0.40, "LEFT")
    if boss: title_text("BOSS", -20, 400, cam, (1, 0.25, 0.18), 0.035, -0.24, -0.40, "LEFT")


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
    reset(e, q); build_set("volcano", exposure=0.8)
    dn = pose("dino", (1.4, 1.6, 0), -30, "RoarMutant", 0.45)
    jk = pose("jacke", (-1.3, 0.8, 0), 25, "RoarMutant", 0.45)
    pose("speedzinc", (0.2, -0.4, 0), 200, "KnockDown", 0.35)
    area_light("lava_under", (0, 0.5, 0.2), (0, 1, 1.5), 1500, (1, 0.3, 0.05), 6)
    area_light("rim_a", (-3, 5, 4), (0, 1, 2), 3000, (1, 0.45, 0.15), 3)
    area_light("rim_b", (3, 5, 3), (0, 1, 2), 2000, (1, 0.6, 0.3), 3)
    area_light("key", (2, -5, 4), (0, 1, 2), 500, (0.8, 0.8, 1.0), 4)
    smoke((0, 4, 1.5), (5, 1.5, 2), 0.25, (0.3, 0.25, 0.22))
    cam = Cam(20, 4.0); cam.key(1, (0, -4.2, 0.4), (0, 1.2, 2.0))
    title_text("JACKE NELSON", -20, 400, cam, (1, 0.8, 0.5), 0.04, -0.2, -0.44, "LEFT")
    title_text("BOSS", -20, 400, cam, (1, 0.2, 0.15), 0.024, -0.233, -0.44, "LEFT")
    title_text("INTARAGIAS", -20, 400, cam, (0.6, 1.0, 0.5), 0.04, -0.2, 0.44, "RIGHT")
    title_text("BOSS", -20, 400, cam, (1, 0.2, 0.15), 0.024, -0.233, 0.44, "RIGHT")
    glare(0.3, 1.5); return 1


def sb07_temple(e, q):
    reset(e, q); build_set("temple", exposure=0.9)
    cs = pose("chromesea", (0, 0.5, 0.25), 90, "FlyingKnee", 0.45)
    pose("icequeen", (-1.6, 1.4, 0), 120, "HitBody", 0.4)
    pose("phantom", (-1.9, -0.6, 0), 60, "HitHead", 0.4)
    for i in range(7):
        z = 0.5 + i * 0.18
        emissive_streak("wake%d" % i, (-2.6, 0.5 + (i - 3) * 0.05, z), (-0.2, 0.5, z), (0.4, 0.8, 1.0), 0.008, 6)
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
    reset(e, q); build_set("pit", exposure=0.45)
    m = pose("megaton", (0, 2.2, 0), 0, "GorillaWalk", 0.3)
    pose("jacke", (-2.0, -0.2, 0), 160, "FightIdle", 0.3)
    pose("dino", (2.1, -0.4, 0), 200, "Idle", 0.3)
    smoke((0, 3.2, 1.2), (3.5, 1.4, 2), 0.7, (0.45, 0.42, 0.4))
    area_light("behind", (0, 7, 2.5), (0, 2, 1.8), 9000, (1, 0.55, 0.25), 4)
    area_light("top", (0, 1.5, 6), (0, 2.2, 1.5), 800, (0.8, 0.85, 1.0), 2)
    cam = Cam(18, 4.0); cam.key(1, (0.1, -3.4, 0.3), (0, 2.2, 2.0))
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
    title_text("CHAMPIONS", -20, 400, cam, (1.0, 0.75, 0.3), 0.11, 0.03, 0.0, "CENTER", 5)
    title_text("OF THE REALM", -20, 400, cam, (1.0, 0.75, 0.3), 0.05, -0.04, 0.0, "CENTER", 5)
    glare(0.25, 2.0); return 1


BOARD = [("01 cold open, alley", sb01_coldopen), ("02 ten silhouettes, Fight Pit", sb02_lineup), ("03 Metal Zinc, factory", sb03_factory),
         ("04 Fire King vs Ice Queen, shrine", None), ("05 Sir Aurelius duel, castle", sb05_castle), ("06 the bosses arrive, volcano", sb06_bosses),
         ("07 Chrome Sea Tide Dash, temple", sb07_temple), ("08 all-in brawl, Fight Pit", sb08_brawl), ("09 Megaton, the final boss", sb09_megaton),
         ("10 the finish: shoulder drop", sb10_finish), ("11 title", sb11_title)]


SHOTS = {"debug": shot_debug, "fire_ice": shot_fire_ice}
SHOTS.update({fn.__name__: fn for _, fn in BOARD if fn})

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
        if len(a) > 7: f0, f1 = int(a[6]), int(a[7])
        render(os.path.join(out, "f"), f0, f1)
    print("FILM done", name)
