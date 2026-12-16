"""Physically based effects for the film: real water (glassy ribbons that shed droplets and mist), ground spray
with wet ripples, palm water knots, and a soft contact shadow under floating fighters.

Replaces the old glowing-line look (thin emissive tubes and hoops) used in flow.py."""
import bpy, math, random
from mathutils import Vector
from film_lib import mat_principled, point_light, light_key
from shots import smoke, dens_key

WATER_TINT = (0.72, 0.92, 0.95)
GLOW = (0.35, 0.8, 1.0)


def _set(node, name, value):
    try: node.inputs[name].default_value = value
    except (KeyError, TypeError): pass


def water_glass(name="water_glass", glow=0.12):
    """Clear water: refraction, slight blue-green tint, a bright specular coat, a whisper of cyan glow so it
    still reads against dark ground in Eevee."""
    m = bpy.data.materials.get(name)
    if m: return m
    m = bpy.data.materials.new(name); m.use_nodes = True; b = m.node_tree.nodes["Principled BSDF"]
    _set(b, "Base Color", (*WATER_TINT, 1)); _set(b, "Transmission Weight", 1.0); _set(b, "IOR", 1.33)
    _set(b, "Roughness", 0.03); _set(b, "Coat Weight", 0.6); _set(b, "Coat Roughness", 0.02)
    _set(b, "Emission Color", (*GLOW, 1)); _set(b, "Emission Strength", glow)
    for k, v in (("use_raytrace_refraction", True), ("surface_render_method", "DITHERED"), ("use_screen_refraction", True)):
        try: setattr(m, k, v)
        except Exception: pass
    return m


def _drop_mesh(name="water_drop", r=0.0035, stretch=1.4):
    me = bpy.data.meshes.get(name)
    if me is None:
        bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=r, location=(0, 0, -80)); o = bpy.context.object
        o.scale = (1, 1, stretch); bpy.ops.object.transform_apply(location=False, rotation=False, scale=True); o.name = name; o.data.name = name
        # small drops read by the light they catch, not by refraction: mostly white-blue, a little see-through
        o.data.materials.append(water_glass("water_drop_m", glow=0.2)); me = o.data
        b = o.data.materials[0].node_tree.nodes["Principled BSDF"]
        _set(b, "Base Color", (0.85, 0.93, 0.97, 1)); _set(b, "Roughness", 0.12); _set(b, "Coat Weight", 0.0)
        _set(b, "Transmission Weight", 0.75); _set(b, "Emission Color", (0.75, 0.9, 1.0, 1))
        for p in o.data.polygons: p.use_smooth = True
    return bpy.data.objects[name]


def drops(name, starts, f, life=16, size=1.0, seed=0, floor=0.02, fps=30.0, step=2):
    """Water droplets as keyframed objects flying ballistic arcs: starts is a list of (birth frame offset,
    position, velocity m/s). Each drop is stretched along its motion and gone when it hits the floor."""
    proto = _drop_mesh(); me = proto.data; rnd = random.Random(seed); g = Vector((0, 0, -9.81))
    coll = bpy.context.scene.collection; out = []
    for i, (db, p0, v0) in enumerate(starts):
        o = bpy.data.objects.new(f"{name}_{i}", me); coll.objects.link(o)
        try: o.visible_shadow = False
        except Exception: pass
        s_ = size * rnd.uniform(0.5, 1.4); fb = f + db; end = fb
        for k in range(0, life + 1, step):
            t = k / fps; p = Vector(p0) + Vector(v0) * t + g * (0.5 * t * t); v = Vector(v0) + g * t
            if p.z < floor and k > 0: break
            o.location = p; o.keyframe_insert("location", frame=fb + k)
            o.rotation_euler = v.to_track_quat("Z", "Y").to_euler(); o.keyframe_insert("rotation_euler", frame=fb + k)
            st = min(5.0, 1.0 + v.length * 0.8)   # stretched along its motion, like a streak on film
            o.scale = (s_, s_, s_ * st); o.keyframe_insert("scale", frame=fb + k); end = fb + k
        _vis(o, fb, end); out.append(o)
    return out


def _vis(o, f0, f1):
    o.hide_render = True; o.keyframe_insert("hide_render", frame=f0 - 1)
    o.hide_render = False; o.keyframe_insert("hide_render", frame=f0)
    o.hide_render = True; o.keyframe_insert("hide_render", frame=f1 + 1)


def _helix(a, b, n, turns, radius, phase, wobble=0.25, seed=0):
    a, b = Vector(a), Vector(b); d = b - a
    z = d.normalized(); x = z.cross(Vector((0, 0, 1)))
    if x.length < 1e-3: x = Vector((1, 0, 0))
    x.normalize(); y = z.cross(x); rnd = random.Random(seed)
    w1, w2 = rnd.uniform(5, 9), rnd.uniform(0, 6.28)
    pts = []
    for i in range(n):
        t = i / (n - 1); ang = phase + t * turns * 2 * math.pi
        r = radius * (0.3 + 0.7 * math.sin(math.pi * t)) * (1 + wobble * math.sin(w1 * t + w2))
        pts.append((t, a + d * t + (x * math.cos(ang) + y * math.sin(ang)) * r))
    return pts


def water_stream(name, a, b, f, life=14, turns=2.5, radius=0.12, phase=0.0, thick=0.03, droplets=30, mist=3, seed=0):
    """A ribbon of real water spiralling from a to b: thick and glassy in the middle, tapering and breaking
    into droplets at the ends, shedding spray along its length and leaving mist behind."""
    pts = _helix(a, b, 48, turns, radius, phase, seed=seed)
    cu = bpy.data.curves.new(name, "CURVE"); cu.dimensions = "3D"; cu.bevel_depth = thick; cu.bevel_resolution = 3
    cu.use_fill_caps = True
    sp = cu.splines.new("NURBS"); sp.points.add(len(pts) - 1); sp.order_u = 4; sp.use_endpoint_u = True
    rnd = random.Random(seed * 13 + 1)
    for i, (t, p) in enumerate(pts):
        sp.points[i].co = (*p, 1)
        # thickness swells and pinches along the stream, like water under tension
        sp.points[i].radius = max(0.05, math.sin(math.pi * t) ** 0.7 * (0.65 + 0.35 * math.sin(t * 17 + phase)) * rnd.uniform(0.8, 1.15))
    o = bpy.data.objects.new(name, cu); bpy.context.scene.collection.objects.link(o)
    o.data.materials.append(water_glass())
    for fr, s, e in ((f - 1, 0, 0), (f, 0, 0.05), (f + life * 0.45, 0, 1), (f + life, 1, 1)):
        cu.bevel_factor_start = s; cu.bevel_factor_end = e
        cu.keyframe_insert("bevel_factor_start", frame=fr); cu.keyframe_insert("bevel_factor_end", frame=fr)
    _vis(o, f, f + life)
    try: o.visible_shadow = False
    except Exception: pass
    # droplets shed off the stream as it passes: flung out sideways and falling
    st = []
    for k in range(droplets):
        t = rnd.uniform(0.1, 0.95); p = pts[int(t * (len(pts) - 1))][1]
        v = Vector((rnd.gauss(0, 0.6), rnd.gauss(0, 0.6), rnd.uniform(-0.2, 0.8)))
        st.append((int(t * life * 0.45) + rnd.randint(0, 3), p, v))
    drops(name + "_d", st, f, life=14, size=1.2, seed=seed)
    # mist left hanging where the stream went
    for k in range(mist):
        t = (k + 1) / (mist + 1); p = pts[int(t * (len(pts) - 1))][1]
        m = smoke(tuple(p), (0.05, 0.05, 0.05), 0.0, (0.86, 0.94, 1.0)); m.name = name + f"_mist{k}"
        dens_key(m, ((f + 2, 0.0), (f + 6, 7.0), (f + 24, 2.5), (f + 40, 0.0)))
        for fr, r in ((f + 2, 0.08), (f + 40, 0.32)):
            m.scale = (r, r, r * 0.8); m.keyframe_insert("scale", frame=fr)
    return o


def telekinesis(f, target_fn, f0, f1, every=5, hands=("RightHand", "LeftHand")):
    """Water streams from both palms to a moving target (target_fn(frame) -> point) between f0 and f1."""
    sc = bpy.context.scene
    for i, t in enumerate(range(f0, f1, every)):
        for j, hb in enumerate(hands):
            pb = f.find_bone(hb)
            if not pb: continue
            sc.frame_set(t); a = f.arm.matrix_world @ pb.tail
            water_stream(f"tk{t}_{j}", a, target_fn(t), t, 14, 2.0 + j * 0.5, 0.09 + 0.03 * (i % 3),
                         phase=i * 1.3 + j * math.pi, thick=0.026 + 0.008 * (i % 2), seed=i * 2 + j)


def palm_knot(f, keys, hands=("RightHand", "LeftHand")):
    """A small swirling knot of water turning in each palm, with a soft cyan glow; keys: (frame, strength 0-1)."""
    core = mat_principled("palm_core", GLOW, 0.2, 0, GLOW, 0.0)
    em = core.node_tree.nodes["Principled BSDF"].inputs["Emission Strength"]
    for fr, s in keys: em.default_value = 1.5 * s; em.keyframe_insert("default_value", frame=fr)
    for hi, hb in enumerate(hands):
        pb = f.find_bone(hb)
        if not pb: continue
        cu = bpy.data.curves.new("knot_" + hb, "CURVE"); cu.dimensions = "3D"; cu.bevel_depth = 0.0045; cu.bevel_resolution = 2
        sp = cu.splines.new("NURBS"); n = 90; sp.points.add(n - 1); sp.use_cyclic_u = True; sp.order_u = 4
        P, Q, R, r = 2, 5, 0.026, 0.013
        for i in range(n):
            t = i / n * 2 * math.pi
            sp.points[i].co = ((R + r * math.cos(Q * t)) * math.cos(P * t), (R + r * math.cos(Q * t)) * math.sin(P * t), r * math.sin(Q * t), 1)
            sp.points[i].radius = 0.6 + 0.4 * math.sin(3 * t + hi)
        kn = bpy.data.objects.new("knot_" + hb, cu); bpy.context.scene.collection.objects.link(kn)
        kn.data.materials.append(water_glass())
        sc_ = 1.0 / max(1e-4, f.arm.scale.x)
        kn.parent = f.arm; kn.parent_type = "BONE"; kn.parent_bone = pb.name; kn.location = (0, pb.length * 0.7, 0)
        kn.scale = (sc_, sc_, sc_)
        for ax, rate in ((0, 0.21), (2, 0.33)):
            d = kn.driver_add("rotation_euler", ax).driver; d.expression = f"frame*{rate}+{hi}"
        bpy.ops.mesh.primitive_uv_sphere_add(radius=0.011, segments=12, ring_count=6); c = bpy.context.object
        c.name = "knot_core_" + hb; c.data.materials.append(core)
        c.parent = f.arm; c.parent_type = "BONE"; c.parent_bone = pb.name; c.location = (0, pb.length * 0.7, 0); c.scale = (sc_, sc_, sc_)
        for o in (kn, c):
            try: o.visible_shadow = False
            except Exception: pass
        L = point_light("palm_" + hb, (0, 0, 0), 0, GLOW, 0.06)
        L.parent = f.arm; L.parent_type = "BONE"; L.parent_bone = pb.name; L.location = (0, pb.length * 0.7, 0)
        light_key(L, [(fr, 6 * s) for fr, s in keys])


def _decal(name, size):
    bpy.ops.mesh.primitive_plane_add(size=2); o = bpy.context.object; o.name = name; o.scale = (size, size, 1)
    try: o.visible_shadow = False
    except Exception: pass
    return o


def _radial_alpha_material(name, color, rough, inner, outer, ripples=0.0):
    """A floor decal: colour fading out radially (alpha 1 at 'inner', 0 at 'outer' of the unit disc), with
    optional concentric ripple bumps."""
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree; b = nt.nodes["Principled BSDF"]
    _set(b, "Base Color", (*color, 1)); _set(b, "Roughness", rough)
    tc = nt.nodes.new("ShaderNodeTexCoord")
    ln = nt.nodes.new("ShaderNodeVectorMath"); ln.operation = "LENGTH"; nt.links.new(tc.outputs["Object"], ln.inputs[0])
    mr = nt.nodes.new("ShaderNodeMapRange"); mr.inputs["From Min"].default_value = inner; mr.inputs["From Max"].default_value = outer
    mr.inputs["To Min"].default_value = 1.0; mr.inputs["To Max"].default_value = 0.0; mr.interpolation_type = "SMOOTHSTEP"
    nt.links.new(ln.outputs["Value"], mr.inputs["Value"])
    op = nt.nodes.new("ShaderNodeMath"); op.operation = "MULTIPLY"; op.name = "opacity"; op.inputs[1].default_value = 1.0
    nt.links.new(mr.outputs[0], op.inputs[0]); nt.links.new(op.outputs[0], b.inputs["Alpha"])
    if ripples:
        wv = nt.nodes.new("ShaderNodeTexWave"); wv.wave_type = "RINGS"; wv.inputs["Scale"].default_value = ripples
        wv.inputs["Distortion"].default_value = 1.5; wv.inputs["Detail"].default_value = 2
        nt.links.new(tc.outputs["Object"], wv.inputs["Vector"])
        bm = nt.nodes.new("ShaderNodeBump"); bm.inputs["Strength"].default_value = 0.6; bm.inputs["Distance"].default_value = 0.02
        nt.links.new(wv.outputs["Fac"], bm.inputs["Height"]); nt.links.new(bm.outputs["Normal"], b.inputs["Normal"])
    for k, v in (("blend_method", "BLEND"), ("surface_render_method", "BLENDED"), ("shadow_method", "NONE")):
        try: setattr(m, k, v)
        except Exception: pass
    return m


def _follow(o, f, z):
    c = o.constraints.new("COPY_LOCATION"); c.target = f.arm; hb = f.find_bone("Hips"); c.subtarget = hb.name if hb else ""
    c2 = o.constraints.new("LIMIT_LOCATION"); c2.use_min_z = c2.use_max_z = True; c2.min_z = c2.max_z = z


def contact_shadow(f, f0, f1, size=0.7, strength=0.8):
    """A soft dark pool on the floor under a floating fighter, so the gap between feet and ground reads."""
    o = _decal(f.key + "_contact", size)
    o.data.materials.append(_radial_alpha_material(f.key + "_contact", (0.0, 0.0, 0.0), 1.0, 0.0, 1.0))
    op = o.data.materials[0].node_tree.nodes["opacity"].inputs[1]; op.default_value = strength
    _follow(o, f, 0.03); _vis(o, f0, f1)
    return o


def ground_spray(f, pulses, height_off=0.0):
    """Where her telekinesis presses down on the ground: droplets and spray thrown up and out in a ring,
    mist rolling outward, and the stone going dark and wet with ripples running out. No drawn lines."""
    bpy.ops.mesh.primitive_torus_add(major_radius=0.45, minor_radius=0.06, location=(0, 0, 0))
    src = bpy.context.object; src.name = "spray_src"; src.hide_render = True
    _follow(src, f, 0.05 + height_off)
    drop = _drop_mesh()
    wet = _decal("wet_floor", 1.0); _follow(wet, f, 0.028 + height_off)
    wm = _radial_alpha_material("wet_floor", (0.015, 0.02, 0.022), 0.05, 0.25, 1.0, ripples=6.0)
    wet.data.materials.append(wm); opw = wm.node_tree.nodes["opacity"].inputs[1]
    opw.default_value = 0.0; opw.keyframe_insert("default_value", frame=pulses[0][0] - 1)
    rip = _decal("ripples", 1.0); _follow(rip, f, 0.032 + height_off)
    rm = _radial_alpha_material("ripples", (0.03, 0.05, 0.06), 0.02, 0.55, 1.0, ripples=14.0)
    rip.data.materials.append(rm); opr = rm.node_tree.nodes["opacity"].inputs[1]
    for k, (fr, s) in enumerate(pulses):
        rnd = random.Random(k * 31 + 7); bpy.context.scene.frame_set(fr)
        c0 = src.matrix_world.translation.copy(); st = []
        for i in range(int(160 * s)):
            ang = rnd.uniform(0, 2 * math.pi); r0 = rnd.uniform(0.3, 0.55)
            p = c0 + Vector((math.cos(ang) * r0, math.sin(ang) * r0, rnd.uniform(0.0, 0.08)))
            out_ = rnd.uniform(0.8, 2.6) * s; up = rnd.uniform(1.2, 3.6) * s
            st.append((rnd.randint(0, 5), p, Vector((math.cos(ang) * out_, math.sin(ang) * out_, up))))
        drops(f"spray{k}", st, fr, life=22, size=1.3, seed=k)
        for mk in range(10):   # a ring of spray haze thrown up and rolling outward low over the floor
            ang = mk / 10 * 2 * math.pi + k
            mist = smoke((0, 0, 0), (0.3, 0.3, 0.15), 0.0, (0.86, 0.94, 1.0)); mist.name = f"spray_mist{k}_{mk}"
            c = mist.constraints.new("COPY_LOCATION"); c.target = src; c.use_offset = True
            dens_key(mist, ((fr - 1, 0), (fr + 3, 2.6 * s), (fr + 14, 1.1 * s), (fr + 40, 0)))
            for fr2, r, dd, zz in ((fr, 0.2, 0.3, 0.1), (fr + 10, 0.5 + 0.15 * s, 0.6 + 0.3 * s, 0.3 * s + 0.12), (fr + 40, 0.8 + 0.4 * s, 1.0 + 0.5 * s, 0.25)):
                mist.location = (math.cos(ang) * dd, math.sin(ang) * dd, zz); mist.keyframe_insert("location", frame=fr2)
                mist.scale = (r, r, r * 0.7); mist.keyframe_insert("scale", frame=fr2)
        # wet stone and running ripples
        for fr2, r in ((fr - 1, 0.2), (fr, 0.3), (fr + 18, 1.3 + 0.8 * s)):
            rip.scale = (r, r, 1); rip.keyframe_insert("scale", frame=fr2)
        for fr2, a in ((fr - 1, 0.0), (fr + 1, 0.9 * min(1, s + 0.2)), (fr + 18, 0.0)):
            opr.default_value = a; opr.keyframe_insert("default_value", frame=fr2)
        wet_r = 0.8 + 0.6 * s
        wet.scale = (wet_r, wet_r, 1); wet.keyframe_insert("scale", frame=fr + 6)
        opw.default_value = min(0.85, 0.45 + 0.3 * s); opw.keyframe_insert("default_value", frame=fr + 4)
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


# ------------------------------------------------------------------ fire

def _frame_driver(sock, expr):
    d = sock.driver_add("default_value").driver; d.expression = expr


def fire_material(name="fire_vol", strength=95.0, smoke=1.5):
    """Real flame: a volume whose density and glow come from turbulent noise scrolling upward in world space,
    shaped by the domain (thick at the core, gone at the edges), coloured like a flame by its heat
    (deep red at the thin edges, orange, yellow-white at the hottest core), with a little dark smoke."""
    m = bpy.data.materials.get(name)
    if m: return m
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree
    for n in list(nt.nodes): nt.nodes.remove(n)
    out = nt.nodes.new("ShaderNodeOutputMaterial"); pv = nt.nodes.new("ShaderNodeVolumePrincipled")
    nt.links.new(pv.outputs[0], out.inputs["Volume"])
    tc = nt.nodes.new("ShaderNodeTexCoord"); geo = nt.nodes.new("ShaderNodeNewGeometry")
    # shape from the domain's own coordinates (-1..1): radial core, fading toward both ends
    sep = nt.nodes.new("ShaderNodeSeparateXYZ"); nt.links.new(tc.outputs["Object"], sep.inputs[0])
    cxy = nt.nodes.new("ShaderNodeCombineXYZ"); nt.links.new(sep.outputs[0], cxy.inputs[0]); nt.links.new(sep.outputs[1], cxy.inputs[1])
    rl = nt.nodes.new("ShaderNodeVectorMath"); rl.operation = "LENGTH"; nt.links.new(cxy.outputs[0], rl.inputs[0])
    rad = nt.nodes.new("ShaderNodeMapRange"); rad.inputs["From Min"].default_value = 0.05; rad.inputs["From Max"].default_value = 0.95
    rad.inputs["To Min"].default_value = 1.0; rad.inputs["To Max"].default_value = 0.0; rad.interpolation_type = "SMOOTHSTEP"
    nt.links.new(rl.outputs["Value"], rad.inputs["Value"])
    az = nt.nodes.new("ShaderNodeMath"); az.operation = "ABSOLUTE"; nt.links.new(sep.outputs[2], az.inputs[0])
    ax = nt.nodes.new("ShaderNodeMapRange"); ax.inputs["From Min"].default_value = 0.6; ax.inputs["From Max"].default_value = 1.0
    ax.inputs["To Min"].default_value = 1.0; ax.inputs["To Max"].default_value = 0.0; ax.interpolation_type = "SMOOTHSTEP"
    nt.links.new(az.outputs[0], ax.inputs["Value"])
    shape = nt.nodes.new("ShaderNodeMath"); shape.operation = "MULTIPLY"
    nt.links.new(rad.outputs[0], shape.inputs[0]); nt.links.new(ax.outputs[0], shape.inputs[1])
    # turbulence in world space, scrolling up: flames lick upward whatever the blade does
    up = nt.nodes.new("ShaderNodeVectorMath"); up.operation = "SUBTRACT"; nt.links.new(geo.outputs["Position"], up.inputs[0])
    d = up.inputs[1].driver_add("default_value", 2).driver; d.expression = "frame*0.07"
    nz = nt.nodes.new("ShaderNodeTexNoise"); nz.noise_dimensions = "4D"; nz.inputs["Scale"].default_value = 14.0
    nz.inputs["Detail"].default_value = 6.0; nz.inputs["Roughness"].default_value = 0.6
    nt.links.new(up.outputs[0], nz.inputs["Vector"]); _frame_driver(nz.inputs["W"], "frame*0.06")
    lick = nt.nodes.new("ShaderNodeMapRange"); lick.inputs["From Min"].default_value = 0.47; lick.inputs["From Max"].default_value = 0.6
    nt.links.new(nz.outputs["Fac"], lick.inputs["Value"])
    heat = nt.nodes.new("ShaderNodeMath"); heat.operation = "MULTIPLY"
    nt.links.new(shape.outputs[0], heat.inputs[0]); nt.links.new(lick.outputs[0], heat.inputs[1])
    ramp = nt.nodes.new("ShaderNodeValToRGB"); el = ramp.color_ramp.elements
    el[0].position = 0.0; el[0].color = (0.25, 0.01, 0.0, 1); el[1].position = 1.0; el[1].color = (1.0, 0.85, 0.45, 1)
    e2 = el.new(0.45); e2.color = (1.0, 0.28, 0.02, 1)
    nt.links.new(heat.outputs[0], ramp.inputs["Fac"]); nt.links.new(ramp.outputs["Color"], pv.inputs["Emission Color"])
    es = nt.nodes.new("ShaderNodeMath"); es.operation = "MULTIPLY"; es.name = "strength"; es.inputs[1].default_value = strength
    nt.links.new(heat.outputs[0], es.inputs[0]); nt.links.new(es.outputs[0], pv.inputs["Emission Strength"])
    dn = nt.nodes.new("ShaderNodeMath"); dn.operation = "MULTIPLY"; dn.inputs[1].default_value = smoke
    nt.links.new(heat.outputs[0], dn.inputs[0]); nt.links.new(dn.outputs[0], pv.inputs["Density"])
    _set(pv, "Color", (0.05, 0.03, 0.02, 1))
    return m


def blade_fire(holder, length, radius=0.07, keys=None, name="blade_fire"):
    """Flames running along a sword: a volume domain on the blade (holder's local +Z is the blade),
    keyed by (frame, strength 0-1)."""
    k = holder.scale.x or 1.0
    bpy.ops.mesh.primitive_cube_add(size=2); d = bpy.context.object; d.name = name
    d.parent = holder; d.matrix_parent_inverse.identity()
    d.location = (0, 0, length * 0.55 / k); d.scale = (radius / k, radius / k, length * 0.55 / k)
    m = fire_material(name + "_m"); d.data.materials.append(m)
    try: d.visible_shadow = False
    except Exception: pass
    if keys:
        s = m.node_tree.nodes["strength"].inputs[1]; base = s.default_value
        for fr, v in keys: s.default_value = base * v; s.keyframe_insert("default_value", frame=fr)
    return d


# ------------------------------------------------------------------ frost

def frost_wall(name, x, y0, y1, f, n=34, height=(0.5, 1.6), seed=9, grow=6):
    """A wall of real ice bursting up out of the ground: many clustered crystals of mixed size, frosted
    glassy ice, a bed of crushed ice at its foot, and freezing mist rolling off it."""
    from shots import ice_material, crystal
    m = ice_material(name + "_ice"); rnd = random.Random(seed); out = []
    # thick ice reads cloudy white-blue, not as dark glass: less clear transmission, more scattering inside
    b = m.node_tree.nodes["Principled BSDF"]; _set(b, "Base Color", (0.7, 0.86, 1.0, 1)); _set(b, "Subsurface Weight", 0.3)
    _set(b, "Transmission Weight", 0.85); _set(b, "Subsurface Radius", (0.3, 0.6, 1.0)); _set(b, "Coat Weight", 0.5)
    _set(b, "Emission Color", (0.6, 0.85, 1.0, 1)); _set(b, "Emission Strength", 0.08)
    for i in range(n):
        y = y0 + (y1 - y0) * rnd.random(); L = rnd.uniform(*height) * (1.0 - 0.5 * abs((y - (y0 + y1) / 2) / ((y1 - y0) / 2 + 1e-6)))
        c = crystal(f"{name}{i}", L, rnd.uniform(0.04, 0.09), m, seed=seed * 100 + i)
        sub = c.modifiers.new("sub", "SUBSURF"); sub.levels = sub.render_levels = 1; sub.subdivision_type = "SIMPLE"
        c.location = (x + rnd.gauss(0, 0.07), y, -0.05); c.rotation_euler = (rnd.uniform(-0.35, 0.35), rnd.uniform(-0.45, 0.25), rnd.uniform(0, 3))
        d0 = f + int(abs(y - (y0 + y1) / 2) * 6) + rnd.randint(0, 2)
        for fr, s in ((d0 - 1, 0.0), (d0 + grow, 1.0)):
            c.scale = (s, s, s); c.keyframe_insert("scale", frame=fr)
        out.append(c)
    for i in range(int(n * 1.5)):   # crushed ice at the foot
        c = crystal(f"{name}_bed{i}", rnd.uniform(0.04, 0.12), rnd.uniform(0.03, 0.06), m, seed=seed * 300 + i)
        c.location = (x + rnd.gauss(0, 0.18), y0 + (y1 - y0) * rnd.random(), 0.0); c.rotation_euler = (rnd.uniform(0, 3), rnd.uniform(0, 3), 0)
        d0 = f + rnd.randint(0, grow)
        for fr, s in ((d0 - 1, 0.0), (d0 + 3, 1.0)):
            c.scale = (s, s, s); c.keyframe_insert("scale", frame=fr)
        out.append(c)
    for i in range(5):   # freezing mist rolling off the wall and along the ground
        y = y0 + (y1 - y0) * (i + 0.5) / 5
        mi = smoke((x, y, 0.25), (0.3, 0.3, 0.2), 0.0, (0.88, 0.94, 1.0)); mi.name = f"{name}_mist{i}"
        dens_key(mi, ((f, 0.0), (f + 5, 4.0), (f + 30, 2.0), (f + 70, 0.0)))
        for fr, r, dx in ((f, 0.2, 0.0), (f + 70, 0.7, -0.6)):
            mi.location = (x + dx, y, 0.2 + 0.1 * (fr > f)); mi.keyframe_insert("location", frame=fr)
            mi.scale = (r, r, r * 0.5); mi.keyframe_insert("scale", frame=fr)
    return out


# ------------------------------------------------------------------ impacts

def _rock_mesh(name="debris_rock"):
    me = bpy.data.meshes.get(name)
    if me: return me
    import bmesh
    bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=1, radius=0.03)
    rnd = random.Random(3)
    for v in bm.verts: v.co *= rnd.uniform(0.6, 1.3)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    me.materials.append(mat_principled("debris_rock", (0.08, 0.07, 0.06), 0.9, 0))
    return me


def ground_impact(loc, f, radius=6.0, strength=1.0, dust=(0.45, 0.4, 0.35), name="impact", seed=1):
    """A real ground shockwave: a ring of dust thrown out along the floor and rising, chunks of rock
    flying in arcs, and a short hot flash of light. No drawn ring."""
    loc = Vector(loc); rnd = random.Random(seed); coll = bpy.context.scene.collection; g = Vector((0, 0, -9.81))
    n = 14
    for i in range(n):   # the dust wave
        ang = i / n * 2 * math.pi + rnd.uniform(-0.15, 0.15)
        mi = smoke(tuple(loc), (0.2, 0.2, 0.1), 0.0, dust); mi.name = f"{name}_dust{i}"
        dens_key(mi, ((f - 1, 0), (f + 2, 3.5 * strength), (f + 25, 1.8 * strength), (f + 70, 0)))
        for fr, dd, r, z in ((f, 0.2, 0.2, 0.1), (f + 8, radius * 0.45, 0.6, 0.35), (f + 30, radius * 0.8, 1.2, 0.7), (f + 70, radius, 1.6, 1.0)):
            mi.location = loc + Vector((math.cos(ang) * dd, math.sin(ang) * dd, z)); mi.keyframe_insert("location", frame=fr)
            mi.scale = (r, r, r * 0.5); mi.keyframe_insert("scale", frame=fr)
    core = smoke(tuple(loc), (0.3, 0.3, 0.3), 0.0, dust); core.name = name + "_core"
    dens_key(core, ((f - 1, 0), (f + 2, 5 * strength), (f + 40, 1.5), (f + 90, 0)))
    for fr, r in ((f, 0.3), (f + 20, 1.4), (f + 90, 2.4)):
        core.scale = (r, r, r * 0.8); core.location = loc + Vector((0, 0, r * 0.4))
        core.keyframe_insert("scale", frame=fr); core.keyframe_insert("location", frame=fr)
    me = _rock_mesh()
    for i in range(int(70 * strength)):   # debris
        o = bpy.data.objects.new(f"{name}_rock{i}", me); coll.objects.link(o)
        ang = rnd.uniform(0, 2 * math.pi); sp = rnd.uniform(2, 7) * strength
        v0 = Vector((math.cos(ang) * sp, math.sin(ang) * sp, rnd.uniform(2, 6) * strength)); p0 = loc + Vector((0, 0, 0.05))
        s = rnd.uniform(0.5, 2.2); o.scale = (s, s, s); end = f
        for k in range(0, 40, 2):
            t = k / 30; p = p0 + v0 * t + g * (0.5 * t * t)
            if p.z < 0 and k: break
            o.location = p; o.keyframe_insert("location", frame=f + k)
            o.rotation_euler = (k * 0.4, k * 0.3, ang); o.keyframe_insert("rotation_euler", frame=f + k); end = f + k
        _vis(o, f, end)
    L = point_light(name + "_flash", tuple(loc + Vector((0, 0, 0.6))), 0, (1.0, 0.55, 0.25), 0.5)
    light_key(L, ((f - 1, 0), (f, 4000 * strength), (f + 3, 1200 * strength), (f + 12, 0)))
    return core


# ------------------------------------------------------------------ cloth

def heraldic_material(name="banner_heraldic", field=(0.16, 0.03, 0.24), gold=(0.75, 0.52, 0.16)):
    """Woven banner cloth in the castle's colours: a purple field, a gold border and a gold centre stripe,
    with a fine weave bump and soft sheen."""
    m = bpy.data.materials.get(name)
    if m: return m
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree; b = nt.nodes["Principled BSDF"]
    _set(b, "Roughness", 0.8); _set(b, "Sheen Weight", 0.6); _set(b, "Sheen Tint", (1, 0.9, 0.7, 1))
    uv = nt.nodes.new("ShaderNodeUVMap"); sep = nt.nodes.new("ShaderNodeSeparateXYZ"); nt.links.new(uv.outputs[0], sep.inputs[0])
    def band(inp, lo, hi):
        a = nt.nodes.new("ShaderNodeMath"); a.operation = "GREATER_THAN"; a.inputs[1].default_value = lo; nt.links.new(inp, a.inputs[0])
        c = nt.nodes.new("ShaderNodeMath"); c.operation = "LESS_THAN"; c.inputs[1].default_value = hi; nt.links.new(inp, c.inputs[0])
        mm = nt.nodes.new("ShaderNodeMath"); mm.operation = "MULTIPLY"; nt.links.new(a.outputs[0], mm.inputs[0]); nt.links.new(c.outputs[0], mm.inputs[1])
        return mm.outputs[0]
    def inv(x):
        n = nt.nodes.new("ShaderNodeMath"); n.operation = "SUBTRACT"; n.inputs[0].default_value = 1.0; nt.links.new(x, n.inputs[1]); return n.outputs[0]
    def mx(a, c):
        n = nt.nodes.new("ShaderNodeMath"); n.operation = "MAXIMUM"; nt.links.new(a, n.inputs[0]); nt.links.new(c, n.inputs[1]); return n.outputs[0]
    border = mx(inv(band(sep.outputs[0], 0.06, 0.94)), inv(band(sep.outputs[1], 0.05, 2.0)))
    stripe = band(sep.outputs[0], 0.44, 0.56)
    g = mx(border, stripe)
    mix = nt.nodes.new("ShaderNodeMix"); mix.data_type = "RGBA"; mix.inputs[6].default_value = (*field, 1); mix.inputs[7].default_value = (*gold, 1)
    nt.links.new(g, mix.inputs["Factor"]); nt.links.new(mix.outputs[2], b.inputs["Base Color"])
    met = nt.nodes.new("ShaderNodeMath"); met.operation = "MULTIPLY"; met.inputs[1].default_value = 0.7; nt.links.new(g, met.inputs[0]); nt.links.new(met.outputs[0], b.inputs["Metallic"])
    wv = nt.nodes.new("ShaderNodeTexWave"); wv.inputs["Scale"].default_value = 180; wv.bands_direction = "X"
    wv2 = nt.nodes.new("ShaderNodeTexWave"); wv2.inputs["Scale"].default_value = 180; wv2.bands_direction = "Y"
    for w in (wv, wv2): nt.links.new(uv.outputs[0], w.inputs["Vector"])
    ad = nt.nodes.new("ShaderNodeMath"); ad.operation = "ADD"; nt.links.new(wv.outputs["Fac"], ad.inputs[0]); nt.links.new(wv2.outputs["Fac"], ad.inputs[1])
    bm = nt.nodes.new("ShaderNodeBump"); bm.inputs["Strength"].default_value = 0.15; nt.links.new(ad.outputs[0], bm.inputs["Height"]); nt.links.new(bm.outputs["Normal"], b.inputs["Normal"])
    return m


def cloth_banner(loc, yaw, w, h, f_hit, push, f_end, name="banner"):
    """A heavy hanging cloth banner on a pole, simulated: it hangs and sways, and when a body smashes
    through it at f_hit it tears down the middle into two halves that whip back and flap."""
    import bmesh
    m = heraldic_material(); trim = mat_principled("banner_pole", (0.75, 0.52, 0.16), 0.35, 1.0)
    rot = math.radians(yaw); side_v = Vector((math.cos(rot), math.sin(rot), 0)); loc = Vector(loc)
    bpy.ops.mesh.primitive_cylinder_add(radius=0.03, depth=w + 0.3); pole = bpy.context.object; pole.name = name + "_pole"
    pole.rotation_euler = (0, math.pi / 2, rot); pole.location = loc + Vector((0, 0, h + 0.05)); pole.data.materials.append(trim)
    halves = []
    for k, sd in enumerate((-1, 1)):
        bm = bmesh.new(); nx, nz = 14, 36; uvl = bm.loops.layers.uv.new()
        vs = [[bm.verts.new(((i / nx - (1 if sd < 0 else 0)) * w / 2, 0, -j / nz * h)) for i in range(nx + 1)] for j in range(nz + 1)]
        for j in range(nz):
            for i in range(nx):
                f = bm.faces.new((vs[j][i], vs[j][i + 1], vs[j + 1][i + 1], vs[j + 1][i]))
                for l, (ii, jj) in zip(f.loops, ((i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1))):
                    u = (ii / nx) * 0.5 + (0 if sd < 0 else 0.5); l[uvl].uv = (u, 1 - jj / nz)
        me = bpy.data.meshes.new(f"{name}{k}"); bm.to_mesh(me); bm.free()
        o = bpy.data.objects.new(f"{name}{k}", me); bpy.context.scene.collection.objects.link(o)
        o.data.materials.append(m)
        for p in o.data.polygons: p.use_smooth = True
        o.rotation_euler = (0, 0, rot); o.location = loc + Vector((0, 0, h))
        pin = o.vertex_groups.new(name="pin"); pin.add([v.index for v in me.vertices if abs(v.co.z) < 1e-4], 1.0, "REPLACE")
        sol = o.modifiers.new("thick", "SOLIDIFY"); sol.thickness = 0.008
        cm = o.modifiers.new("cloth", "CLOTH"); st = cm.settings
        st.quality = 6; st.mass = 0.4; st.tension_stiffness = 30; st.bending_stiffness = 2.0; st.air_damping = 1.5
        st.vertex_group_mass = "pin"; cm.point_cache.frame_start = 1; cm.point_cache.frame_end = f_end
        o.modifiers.move(len(o.modifiers) - 1, 0)   # cloth before the thickness
        # the tear: at the hit the half is ripped off its side of the pole and whipped back and out
        o.keyframe_insert("location", frame=f_hit); o.keyframe_insert("rotation_euler", frame=f_hit)
        v = Vector(push) * 0.35 + side_v * sd * 0.5 + Vector((0, 0, -0.25))
        o.location = o.location + v; o.keyframe_insert("location", frame=f_hit + 6)
        o.rotation_euler = (0.5 * sd, 0.9, rot + 0.8 * sd); o.keyframe_insert("rotation_euler", frame=f_hit + 6)
        o.location = o.location + v * 0.4 + Vector((0, 0, -1.2)); o.keyframe_insert("location", frame=f_hit + 22)
        halves.append(o)
    # a gust as the body goes through, and a light breeze before it
    bpy.ops.object.effector_add(type="WIND", location=tuple(loc - Vector(push).normalized() * 1.0 + Vector((0, 0, h * 0.5))))
    wind = bpy.context.object; wind.name = name + "_gust"
    wind.rotation_euler = Vector(push).normalized().to_track_quat("Z", "Y").to_euler()
    fs = wind.field; fs.noise = 1.5
    for fr, s in ((1, 3), (f_hit - 1, 3), (f_hit, 140), (f_hit + 8, 40), (f_hit + 30, 6)):
        fs.strength = s; fs.keyframe_insert("strength", frame=fr)
    sc = bpy.context.scene; keep = sc.frame_current
    for fr in range(1, f_end + 1): sc.frame_set(fr)   # run the simulation once so every frame is cached
    sc.frame_set(keep)
    return halves


def splash(name, loc, f, n=70, speed=2.6, direction=None, spread=0.9, size=1.2, seed=0, life=22):
    """Water bursting off a body or swatted aside: droplets thrown along `direction` (or all round)."""
    rnd = random.Random(seed); loc = Vector(loc); d0 = Vector(direction).normalized() if direction else None
    starts = []
    for i in range(n):
        v = Vector((rnd.gauss(0, 1), rnd.gauss(0, 1), rnd.gauss(0.4, 0.8)))
        if d0 is not None: v = d0 * 1.2 + v * spread
        v = v.normalized() * speed * rnd.uniform(0.5, 1.3)
        starts.append((rnd.randint(0, 3), loc + Vector((rnd.gauss(0, 0.06), rnd.gauss(0, 0.06), rnd.gauss(0, 0.06))), v))
    return drops(name, starts, f, life, size, seed)
