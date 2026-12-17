"""The game's newer 3D arena pieces in the film: Preston's Hyper3D models (castle tilt barrier and grandstands, the
temple's gorilla guardians, pillars, ferns and trees, the shrine's torii gate, lanterns and cherry trees, lava rocks
and the dino skeleton) and his ground photos, laid on the film floors. They come from the game's
Resources/ArenaModels and ArenaTextures (copied into .film_cache/arena while that work is on its own branch).

Coordinates are the film's: x across the shot, y into it (the camera mostly sits at -y), z up. Sizes are the
model's height in metres, as the game's Model(name, position, height, yaw) uses them."""
import bpy, os, math
from mathutils import Vector

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
SRC = [os.path.join(ROOT, "game", "Assets", "Resources", "ArenaModels"), os.path.join(ROOT, ".film_cache", "arena")]
TEX = [os.path.join(ROOT, "game", "Assets", "Resources", "ArenaTextures"), os.path.join(ROOT, ".film_cache", "arena")]

PROPS = {
    "castle": [("tilt-barrier", (x, 3.6), 1.05, 0) for x in (-6.6, -4.2, -1.8, 0.6, 3.0, 5.4, 7.8, 10.2)] +
              [("grandstand", (-10.5, 11), 5.5, 8), ("grandstand", (12, 10), 5.0, -10)],
    "temple": [("gorilla-statue", (-7.5, 8.5), 4.8, 25), ("gorilla-statue", (7.5, 9.0), 4.8, -25),
               ("broken-pillar", (-6.2, 5.2), 2.3, 40), ("broken-pillar", (6.4, 4.4), 1.9, 200), ("broken-pillar", (9.5, 1.5), 2.6, 120),
               ("fern-bush", (-4.6, 6.4), 1.1, 20), ("fern-bush", (4.8, 6.0), 1.0, 160), ("fern-bush", (-8.6, 2.0), 1.3, 80), ("fern-bush", (8.2, 6.8), 1.2, 300),
               ("jungle-tree", (-12, 13), 13, 30), ("jungle-tree-2", (13, 14), 12, 200)],
    "shrine": [("torii-gate", (0.0, 7.5), 4.2, 0), ("stone-lantern", (-3.4, 4.0), 1.4, 0), ("stone-lantern", (3.6, 4.2), 1.4, 0),
               ("cherry-tree", (-7.5, 7.0), 5.0, 40), ("cherry-tree-2", (8.0, 8.5), 4.0, 200)],
    "volcano": [("lava-rock", (-6.5, 7.0), 3.2, 30), ("lava-rock", (7.0, 8.0), 3.8, 140), ("lava-rock", (-11, 13), 5.5, 250),
                ("dino-skeleton", (9.0, 10.5), 1.8, 70)],
}
GROUND = {"castle": ("ground-dirt.jpg", 3.0), "temple": ("ground-mossy-stone.jpg", 3.0), "shrine": ("ground-shrine-stone.jpg", 2.6)}


def _find(dirs, name):
    for d in dirs:
        for n in (name, name + ".bytes"):
            p = os.path.join(d, n)
            if os.path.exists(p): return p
    return None


def model(name, xy, height, yaw):
    p = _find(SRC, name + ".glb")
    if not p: print("ARENA3D missing", name); return None
    if p.endswith(".bytes"):
        import shutil, tempfile
        q = os.path.join(tempfile.gettempdir(), name + ".glb"); shutil.copyfile(p, q); p = q
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=p)
    new = [o for o in bpy.data.objects if o not in before]
    root = bpy.data.objects.new("prop_" + name, None); bpy.context.scene.collection.objects.link(root)
    for o in new:
        if o.parent is None: o.parent = root
    bpy.context.view_layer.update()
    pts = [o.matrix_world @ Vector(c) for o in new if o.type == "MESH" for c in o.bound_box]
    if not pts: return root
    h = max(v.z for v in pts) - min(v.z for v in pts); z0 = min(v.z for v in pts)
    k = height / max(h, 1e-3)
    root.scale = (k, k, k); root.location = (xy[0], xy[1], -z0 * k); root.rotation_euler = (0, 0, math.radians(yaw))
    for o in new:
        if o.type == "MESH":
            for s in o.material_slots:
                m = s.material
                if m and m.use_nodes:
                    b = next((n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
                    if b and not b.inputs["Roughness"].is_linked: b.inputs["Roughness"].default_value = max(0.6, b.inputs["Roughness"].default_value)
    return root


def ground(kind, floor):
    """Preston's ground photo over the film floor: tiled every few metres and mixed with the film floor's own
    wear, so it keeps its cracks, stains and wet patches."""
    if kind not in GROUND or floor is None or not floor.data.materials: return
    p = _find(TEX, GROUND[kind][0])
    if not p: return
    m = floor.data.materials[0]; nt = m.node_tree; N = nt.nodes; L = nt.links
    b = next((n for n in N if n.type == "BSDF_PRINCIPLED"), None)
    if b is None or not b.inputs["Base Color"].is_linked: return
    src = b.inputs["Base Color"].links[0].from_socket
    tc = N.new("ShaderNodeTexCoord"); mp = N.new("ShaderNodeMapping"); s = 1.0 / GROUND[kind][1]
    mp.inputs["Scale"].default_value = (s, s, s); L.new(tc.outputs["Object"], mp.inputs["Vector"])
    im = N.new("ShaderNodeTexImage"); im.image = bpy.data.images.load(p); L.new(mp.outputs[0], im.inputs["Vector"])
    mx = N.new("ShaderNodeMix"); mx.data_type = "RGBA"; mx.blend_type = "MIX"; mx.inputs[0].default_value = 0.7
    L.new(src, mx.inputs[6]); L.new(im.outputs[0], mx.inputs[7]); L.new(mx.outputs[2], b.inputs["Base Color"])


def dress(kind, floor=None, skip=()):
    if os.environ.get("FILM_NO3D"): return []
    out = [model(*p) for p in PROPS.get(kind, []) if p[0] not in skip]
    ground(kind, floor)
    print("ARENA3D", kind, len([o for o in out if o]), "props", flush=True)
    return out
