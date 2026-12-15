# Model check for every fighter the film uses: holes, normals, see-through material settings, unweighted or
# tearing skin, and the full clip list. Writes a JSON report and opaque Workbench close-ups (front and back,
# backface culling ON, so a hole or a flipped/one-sided face shows as a gap).
#
#   blender -b -P tools/film/diag_fighters.py -- <out dir> [fighter keys...]
import bpy, bmesh, os, sys, json, math
from mathutils import Vector
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import film_lib as F

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = os.path.abspath(argv[0]) if argv else os.path.join(F.ROOT, "media", "intro", "film", "diag")
KEYS = argv[1:] or list(F.FIGHTERS)
os.makedirs(OUT, exist_ok=True)

# Poses to check each fighter in (clip, fraction): the hard bends where tearing shows. Jacke gets the
# crouched landing from the volcano shot (JumpAttack near its end) and the ground punch.
POSES = {"jacke": [("JumpAttack", 0.72), ("GroundPunch", 0.45), ("HammerSmash", 0.5)],
         "dino": [("FootStomp", 0.5), ("RoarMutant", 0.5)],
         "fireking": [("SwordOutward", 0.6)], "phantom": [("FlipSlash", 0.5)], "aurelius": [("SwordOutward", 0.6)]}
DEFAULT_POSES = [("FlyingKnee", 0.5), ("Uppercut", 0.5), ("KnockDown", 0.6)]


def mesh_checks(o):
    bm = bmesh.new(); bm.from_mesh(o.data)
    boundary = sum(1 for e in bm.edges if e.is_boundary)
    nonman = sum(1 for e in bm.edges if not e.is_manifold)
    # inconsistent winding: a manifold edge whose two faces run it in the same direction (one face flipped)
    flipped = 0
    for e in bm.edges:
        if len(e.link_loops) == 2:
            l1, l2 = e.link_loops
            if l1.vert == l2.vert: flipped += 1
    # separate pieces (islands)
    seen, islands = set(), 0
    for v in bm.verts:
        if v.index in seen: continue
        islands += 1; stack = [v]
        while stack:
            x = stack.pop()
            if x.index in seen: continue
            seen.add(x.index); stack.extend(e.other_vert(x) for e in x.link_edges)
    bm.free()
    # skin: vertices with no weight (they stay behind in the bind pose and tear away), and over 4 influences
    groups = {g.index: g.name for g in o.vertex_groups}
    arm = next((m.object for m in o.modifiers if m.type == "ARMATURE"), None)
    bones = set(b.name for b in arm.data.bones) if arm else set()
    unweighted = over4 = 0
    for v in o.data.vertices:
        ws = [g.weight for g in v.groups if g.weight > 1e-4 and groups.get(g.group) in bones]
        if not ws: unweighted += 1
        if len(ws) > 4: over4 += 1
    return dict(verts=len(o.data.vertices), faces=len(o.data.polygons), boundary_edges=boundary,
                non_manifold_edges=nonman, flipped_edges=flipped, pieces=islands,
                unweighted_verts=unweighted, verts_over_4_bones=over4)


def material_checks(o):
    out = []
    for s in o.material_slots:
        m = s.material
        if not m: continue
        r = dict(name=m.name)
        b = next((n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None) if m.use_nodes else None
        if b:
            a = b.inputs["Alpha"]; r["alpha"] = "linked" if a.is_linked else round(a.default_value, 3)
            if a.is_linked:
                src = a.links[0].from_node; r["alpha_from"] = f"{src.type}:{getattr(getattr(src, 'image', None), 'name', '')}"
            t = b.inputs.get("Transmission Weight")
            if t is not None: r["transmission"] = "linked" if t.is_linked else round(t.default_value, 3)
        r["backface_culling"] = m.use_backface_culling
        r["render_method"] = getattr(m, "surface_render_method", "")
        out.append(r)
    return out


def deformed_stretch(f, o):
    """Edge stretch of the posed mesh against its rest shape: edges over 2x their rest length are tears."""
    dg = bpy.context.evaluated_depsgraph_get()
    ev = o.evaluated_get(dg); me = ev.to_mesh()
    rest = o.data
    worst, torn = 0.0, 0
    for e in rest.edges:
        i, j = e.vertices
        l0 = (rest.vertices[i].co - rest.vertices[j].co).length
        if l0 < 1e-6: continue
        l1 = (me.vertices[i].co - me.vertices[j].co).length
        r_ = l1 / l0
        worst = max(worst, r_)
        if r_ > 2.0 or r_ < 0.2: torn += 1
    ev.to_mesh_clear()
    return round(worst, 2), torn


def frame_camera(f, cam, side):
    bpy.context.view_layer.update()
    pts = [o.matrix_world @ Vector(c) for o in f.meshes for c in o.bound_box]
    lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    c = (lo + hi) / 2; size = max((hi - lo).length, 0.5)
    d = Vector((0.35, -1, 0.15)) if side == "front" else Vector((-0.35, 1, 0.15))
    cam.location = c + d.normalized() * size * 1.45
    cam.rotation_euler = (c - cam.location).to_track_quat("-Z", "Y").to_euler()


def setup_render():
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_WORKBENCH"
    sh = sc.display.shading
    sh.light = "STUDIO"; sh.color_type = "SINGLE"; sh.single_color = (0.78, 0.72, 0.66)
    sh.show_backface_culling = True; sh.show_cavity = True; sh.cavity_type = "BOTH"; sh.show_object_outline = True
    sh.background_type = "VIEWPORT"; sh.background_color = (0.05, 0.25, 0.6)   # blue shows through any hole
    sc.render.resolution_x, sc.render.resolution_y, sc.render.resolution_percentage = 900, 1100, 100
    sc.render.image_settings.file_format = "JPEG"; sc.render.image_settings.quality = 88
    cd = bpy.data.cameras.new("diag"); cd.lens = 50; cam = bpy.data.objects.new("diag", cd)
    sc.collection.objects.link(cam); sc.camera = cam
    return cam


report = {}
for key in KEYS:
    F.reset("eevee", "draft")
    f = F.Fighter(key, (0, 0, 0), 0)
    folder = F.FIGHTERS[key][0]
    r = dict(model=folder, meshes={}, materials={}, clips={}, poses={}, fix=getattr(f, "fix_report", {}))
    for name, a in sorted(f.actions.items()):
        f0, f1 = a.frame_range; r["clips"][name] = dict(frames=int(round(f1 - f0)), seconds=round((f1 - f0) / F.FPS, 2))
    for o in f.meshes:
        r["meshes"][o.name] = mesh_checks(o)
        r["materials"][o.name] = material_checks(o)
    cam = setup_render()
    poses = [p for p in POSES.get(key, []) + DEFAULT_POSES if p[0] in f.actions][:3]
    for clip, frac in poses:
        for tr in list(f.arm.animation_data.nla_tracks): f.arm.animation_data.nla_tracks.remove(tr)
        f.tracks = []
        f.play(clip, 1)
        fr = 1 + int(f.length(clip) * frac)
        bpy.context.scene.frame_set(fr)
        r["poses"][clip] = {o.name: dict(zip(("max_stretch", "torn_edges"), deformed_stretch(f, o))) for o in f.meshes}
        for side in ("front", "back"):
            frame_camera(f, cam, side)
            bpy.context.scene.render.filepath = os.path.join(OUT, f"{key}_{clip}_{side}.jpg")
            bpy.ops.render.render(write_still=True)
    report[key] = r
    print("DIAG done", key, flush=True)

with open(os.path.join(OUT, "diag_fighters.json"), "w") as fh:
    json.dump(report, fh, indent=1)
print("DIAG all done")
