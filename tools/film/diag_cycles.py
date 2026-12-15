# Full-material Cycles close-ups of a fighter's upper body in a pose, front/back/sides, over a flat blue
# background (blue through the body = a real hole as the film renders it).
#   blender -b -P tools/film/diag_cycles.py -- <out dir> <fighter> <clip> <fraction> [clip fraction ...]
import bpy, sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import film_lib as F
from mathutils import Vector
a = sys.argv[sys.argv.index("--") + 1:]; out, key = os.path.abspath(a[0]), a[1]; os.makedirs(out, exist_ok=True)
for clip, frac in zip(a[2::2], a[3::2]):
    sc = F.reset("cycles", "draft", (700, 700)); sc.cycles.samples = 48
    f = F.Fighter(key, (0, 0, 0), 0)
    f.play(clip, 1); sc.frame_set(1 + int(f.length(clip) * float(frac)))
    sc.world.node_tree.nodes["Background"].inputs[0].default_value = (0.05, 0.25, 0.6, 1)
    sc.world.node_tree.nodes["Background"].inputs[1].default_value = 1.0
    F.area_light("key", (2, -3, 3), (0, 0, 1.2), 600, (1, 0.95, 0.9), 2)
    F.area_light("back", (-2, 3, 3), (0, 0, 1.2), 500, (0.9, 0.95, 1), 2)
    c = f.chest(); cd = bpy.data.cameras.new("c"); cd.lens = 50; cam = bpy.data.objects.new("c", cd); sc.collection.objects.link(cam); sc.camera = cam
    for nm, d in (("front", Vector((0.2, -1, 0.15))), ("back", Vector((-0.2, 1, 0.15))), ("left", Vector((-1, -0.2, 0.1))), ("right", Vector((1, 0.2, 0.1)))):
        cam.location = c + d.normalized() * f.height * 0.9
        cam.rotation_euler = (c - cam.location).to_track_quat("-Z", "Y").to_euler()
        sc.render.filepath = os.path.join(out, f"{key}_{clip}_{nm}_cycles.jpg"); sc.render.image_settings.file_format = "JPEG"
        bpy.ops.render.render(write_still=True)
print("DIAGC done", key)
