"""Join the shots' frames in film order into one folder (f0001...), with the music, ready for tools/intro/encode.py.
python tools/film/assemble.py <frames root> <out dir> <music> [shot dir names in order...]"""
import os, sys, shutil
root, out, music = sys.argv[1:4]
order = sys.argv[4:] or ["01_alley", "02_lineup", "03_factory", "04_fire_ice", "05_castle", "06_bosses", "07_temple",
                         "08_brawl", "09_megaton", "10_finish", "11_title"]
os.makedirs(out, exist_ok=True)
n = 0
for d in order:
    src = os.path.join(root, d)
    files = sorted(f for f in os.listdir(src) if f.startswith("f") and f.endswith((".jpg", ".png")) and os.path.getsize(os.path.join(src, f)) > 0)
    for f in files:
        n += 1; shutil.copyfile(os.path.join(src, f), os.path.join(out, "f%05d%s" % (n, os.path.splitext(f)[1])))
    print(d, len(files))
shutil.copyfile(music, os.path.join(out, "intro.wav"))
print("frames", n, "seconds", n / 30)
