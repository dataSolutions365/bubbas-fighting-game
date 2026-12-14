# Turns the recorded intro frames + soundtrack into an MP4 with Blender's video editor.
#   1. In Unity: Bubba > Record Intro Frames  (writes game/Recordings/intro/f00000.jpg ... and intro.wav)
#   2. blender -b -P tools/intro/encode.py -- <frames folder> <out.mp4> [kbps] [width] [audio kbps]
#      (web page version: 1250 1280 128)
# Default 6000 kbps keeps a 44 second 1080p video around 33 MB.
import bpy, sys, os

argv = sys.argv[sys.argv.index("--") + 1:]
frames, out = argv[0], argv[1]
kbps = int(argv[2]) if len(argv) > 2 else 6000
width = int(argv[3]) if len(argv) > 3 else 1920  # 1280 for the web page version
audio_kbps = int(argv[4]) if len(argv) > 4 else 192
files = sorted(f for f in os.listdir(frames) if f.startswith("f") and f.endswith((".jpg", ".png")) and os.path.getsize(os.path.join(frames, f)) > 0)
wav = os.path.join(frames, "intro.wav")

sc = bpy.context.scene
sc.render.resolution_x, sc.render.resolution_y, sc.render.resolution_percentage = width, width * 9 // 16, 100
sc.render.fps = 30
sc.frame_start, sc.frame_end = 1, len(files)
ed = sc.sequence_editor_create()
coll = ed.strips if hasattr(ed, "strips") else ed.sequences
# Scale the frames to the output size. Without FIT, 1920-wide frames sat at their own size in a
# smaller video and were cut down to the middle (the 1280 web and phone videos were 1.5x too close).
st = coll.new_image("frames", os.path.join(frames, files[0]), 1, 1, fit_method="FIT")
for f in files[1:]:
    st.elements.append(f)
st.frame_final_duration = len(files)
if os.path.exists(wav):
    coll.new_sound("music", wav, 2, 1)

try:
    sc.render.image_settings.media_type = "VIDEO"
except Exception:
    pass
sc.render.image_settings.file_format = "FFMPEG"
sc.render.ffmpeg.format = "MPEG4"
sc.render.ffmpeg.codec = "H264"
sc.render.ffmpeg.constant_rate_factor = "NONE"
sc.render.ffmpeg.video_bitrate = kbps
sc.render.ffmpeg.maxrate = int(kbps * 1.6)
sc.render.ffmpeg.minrate = 0
sc.render.ffmpeg.buffersize = 2 * kbps
sc.render.ffmpeg.gopsize = 30
sc.render.ffmpeg.ffmpeg_preset = "BEST"
sc.render.ffmpeg.audio_codec = "AAC"
sc.render.ffmpeg.audio_bitrate = audio_kbps
sc.render.ffmpeg.audio_channels = "STEREO"
sc.render.ffmpeg.audio_mixrate = 44100
sc.render.filepath = out
bpy.ops.render.render(animation=True)
print("VIDEO", out, len(files), "frames")
