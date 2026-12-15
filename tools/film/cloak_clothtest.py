import bpy, sys, os
sys.path.insert(0, os.path.abspath("tools/film")); import film_lib as F
from mathutils import Vector
out = sys.argv[sys.argv.index("--")+1]; os.makedirs(out, exist_ok=True)
sc = F.reset("eevee", "draft", (640, 480))
f = F.Fighter("phantom", (0,0,0), 0)
f.play("FightIdle", 1); f.play("FlipSlash", 20); f.play("FightIdle", 86)
use = os.environ.get("CLOTH") == "1"
if use: F.cloak_cloth(f, 1, 110)
sc.render.engine = "BLENDER_WORKBENCH"; sh = sc.display.shading; sh.light="STUDIO"; sh.color_type="VERTEX" if False else "SINGLE"; sh.show_cavity=True
sh.background_type="VIEWPORT"; sh.background_color=(0.05,0.25,0.6)
cd = bpy.data.cameras.new("c"); cd.lens = 70; cam = bpy.data.objects.new("c", cd); sc.collection.objects.link(cam); sc.camera = cam
cam.location = (3.5, -4.5, 1.6); c = Vector((0, 0, 1.0)); cam.rotation_euler = (c - cam.location).to_track_quat("-Z","Y").to_euler()
sc.render.image_settings.file_format = "JPEG"
for fr in range(1, 111):
    sc.frame_set(fr)
    if fr in (45, 55, 65):
        sc.render.filepath = f"{out}/{'cloth' if use else 'skin'}_{fr:03d}.jpg"; bpy.ops.render.render(write_still=True)
