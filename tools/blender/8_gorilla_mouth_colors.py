# Paints four small plain swatches into an unused corner of the gorilla's texture (no part of the scan
# uses it), so the mouth parts 8_gorilla_jaw.py adds get real colours: ivory teeth, dark red gums and
# inner lips, a pink tongue and a near-black throat. The normal map gets flat normals there.
#   blender -b --python 8_gorilla_mouth_colors.py -- ArmoredGorilla_Color.png ArmoredGorilla_Normal.png [uv=col,row]
# Safe to run again (it paints the same squares). The UV centres are MOUTH_UV in 8_gorilla_jaw.py.
# uv= is another model's free block (give 8_gorilla_jaw.py the same uv=); Jacke Nelson's suit: uv=1,12.
import bpy, sys

argv = sys.argv[sys.argv.index('--') + 1:]
args = [a for a in argv if '=' not in a]
opt = dict(a.split('=', 1) for a in argv if '=' in a)
color_png, normal_png = args[0], args[1] if len(args) > 1 else None

# 8-pixel cells of a 2048 texture: the free block found by rasterising every UV triangle of the scan
# starts at cell (170, 173) (UV origin bottom-left). Each swatch is 6x6 cells (48 px) with a cell of margin.
CELL, ORIGIN = 8, tuple(int(v) for v in opt.get('uv', '171,174').split(','))
SWATCHES = {  # name: ((column, row) in swatches, sRGB colour)
    'teeth':  ((0, 0), (0.92, 0.88, 0.76)),
    'gums':   ((1, 0), (0.36, 0.07, 0.08)),
    'tongue': ((0, 1), (0.72, 0.33, 0.35)),
    'throat': ((1, 1), (0.05, 0.012, 0.015)),
}


def paint(path, colour_of):
    img = bpy.data.images.load(path)
    w, h = img.size
    scale = w // 2048
    px = list(img.pixels)
    for name, ((cx, cy), rgb) in SWATCHES.items():
        x0 = (ORIGIN[0] + cx * 6) * CELL * scale
        y0 = (ORIGIN[1] + cy * 6) * CELL * scale
        r, g, b = colour_of(rgb)
        for y in range(y0, y0 + 6 * CELL * scale):
            for x in range(x0, x0 + 6 * CELL * scale):
                i = (y * w + x) * 4
                px[i:i + 4] = [r, g, b, 1.0]
    img.pixels = px
    img.save()
    print('PAINTED', path, w, h)


paint(color_png, lambda rgb: rgb)
if normal_png:
    paint(normal_png, lambda rgb: (0.5, 0.5, 1.0))
