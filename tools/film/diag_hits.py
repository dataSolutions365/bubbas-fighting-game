"""Measure (and with FILM_HITS=fix, fix) every hit in a beat, then render a close-up still of each contact frame,
seen from the film's own camera position, zoomed in on the contact point.

  FILM_HITS=measure|fix blender -b -P tools/film/diag_hits.py -- <beat> <out dir> [percent]
Writes <out dir>/<beat>_hits.json and <out dir>/<beat>_<hit>.jpg."""
import sys, os, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
a = sys.argv[sys.argv.index("--") + 1:]
beat, out = a[0], os.path.abspath(a[1]); pct = int(a[2]) if len(a) > 2 else 50
os.environ["FILM_HITS_OUT"] = os.path.join(out, beat + "_hits.json")
import bpy
from mathutils import Vector
import flow, hits as H
H.clear()
dict(flow.BEATS)[beat]("eevee", "draft")
sc = bpy.context.scene
for o in sc.objects:
    if o.get("title"): o.hide_render = True
cam0 = sc.camera
cd = bpy.data.cameras.new("closeup"); cc = bpy.data.objects.new("closeup", cd); sc.collection.objects.link(cc)
sc.camera = cc
sc.render.resolution_x, sc.render.resolution_y, sc.render.resolution_percentage = 1280, 720, pct
sc.render.image_settings.file_format = "JPEG"
only = os.environ.get("FILM_HITS_ONLY", "").split(",") if os.environ.get("FILM_HITS_ONLY") else None
for r in H.RESULTS:
    if not r.get("point") or (only and r["hit"] not in only): continue
    sc.frame_set(r["frame"])
    if os.environ.get("FILM_HITS_FILMCAM"):     # also the film's own framing
        sc.camera = cam0; sc.render.filepath = os.path.join(out, "%s_%s_film.jpg" % (beat, r["hit"])); bpy.ops.render.render(write_still=True); sc.camera = cc
    q = Vector(r["point"]); p0 = cam0.matrix_world.translation
    d = (q - p0); dist = min(d.length, 2.2)
    cc.location = q - d.normalized() * dist
    cc.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()
    cd.lens = 36 * dist / 1.8   # about 1.8 m across at the contact
    cd.dof.use_dof = False
    sc.render.filepath = os.path.join(out, "%s_%s.jpg" % (beat, r["hit"]))
    bpy.ops.render.render(write_still=True)
print("HITS done", beat, flush=True)
