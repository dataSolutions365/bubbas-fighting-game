"""Render chosen beat frames (beat time, not output index) of a flow beat: titles hidden.
  blender -b -P tools/film/diag_frames.py -- <beat> <out dir> <percent> <frame> [frame...]"""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
a = sys.argv[sys.argv.index("--") + 1:]
beat, out, pct, frames = a[0], os.path.abspath(a[1]), int(a[2]), [int(x) for x in a[3:]]
import bpy, flow, hits as H
H.clear(); dict(flow.BEATS)[beat]("eevee", "draft")
sc = bpy.context.scene; sc.render.resolution_percentage = pct; sc.render.image_settings.file_format = "JPEG"
for o in sc.objects:
    if o.get("title"): o.hide_render = True
for f in frames:
    sc.frame_set(f); sc.render.filepath = os.path.join(out, "%s_f%04d.jpg" % (beat, f)); bpy.ops.render.render(write_still=True)
print("FRAMES done", beat, flush=True)
