# Join the beats' rendered frames into one video with the music. The music never stops: one half-second dip
# on the shockwave of Megaton's landing in the volcano (volcano/marks.json "dip"), and a fade at the very end.
#   blender -b -P tools/film/preview_flow.py -- <beats root> <out.mp4> <music> [width] [kbps]
import bpy, sys, os
a = sys.argv[sys.argv.index("--") + 1:]
root, out, music = a[0], a[1], a[2]
width = int(a[3]) if len(a) > 3 else 1280; kbps = int(a[4]) if len(a) > 4 else 3500
ORDER = ["alley", "factory", "shrine", "castle", "temple", "volcano", "pit", "finale"]
sc = bpy.context.scene
sc.render.resolution_x, sc.render.resolution_y, sc.render.resolution_percentage = width, width * 9 // 16, 100
sc.render.fps = 30
ed = sc.sequence_editor_create(); coll = ed.strips if hasattr(ed, "strips") else ed.sequences
start, marks = 1, {}
for b in ORDER:
    d = os.path.join(root, b)
    files = sorted(f for f in os.listdir(d) if f.startswith("f") and f.endswith(".jpg") and os.path.getsize(os.path.join(d, f)) > 0)
    st = coll.new_image(b, os.path.join(d, files[0]), 1, start, fit_method="FIT")
    for f in files[1:]: st.elements.append(f)
    st.frame_final_duration = len(files)
    marks[b] = (start, len(files)); print("PREVIEW", b, start, len(files))
    start += len(files)
sc.frame_start, sc.frame_end = 1, start - 1
snd = coll.new_sound("music", music, 2, 1)
import json
v0, _ = marks["volcano"]
try: dip = v0 - 1 + json.load(open(os.path.join(root, "volcano", "marks.json")))["dip"]
except Exception: dip = None
keys = [(1, 1.0)]
if dip: keys += [(dip - 1, 1.0), (dip + 2, 0.45), (dip + 15, 1.0)]
keys += [(start - 30, 1.0), (start - 1, 0.0)]
for f, v in keys:
    snd.volume = v; snd.keyframe_insert("volume", frame=f)
try: sc.render.image_settings.media_type = "VIDEO"
except Exception: pass
sc.render.image_settings.file_format = "FFMPEG"
sc.render.ffmpeg.format = "MPEG4"; sc.render.ffmpeg.codec = "H264"
sc.render.ffmpeg.constant_rate_factor = "NONE"; sc.render.ffmpeg.video_bitrate = kbps; sc.render.ffmpeg.maxrate = int(kbps * 1.6)
sc.render.ffmpeg.audio_codec = "AAC"; sc.render.ffmpeg.audio_bitrate = 160
sc.render.filepath = os.path.abspath(out)
bpy.ops.render.render(animation=True)
print("PREVIEW done", out, (start - 1) / 30.0, "s")
