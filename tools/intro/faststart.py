# Moves an MP4's index (the moov box) in front of the video data, so a browser can start playing
# before the whole file has downloaded (what "ffmpeg -movflags +faststart" does).
#   python tools/intro/faststart.py <in.mp4> [out.mp4]   (no out: rewrites the file in place)
import struct, sys

def boxes(data, start, end):
    i = start
    while i + 8 <= end:
        size, kind = struct.unpack(">I4s", data[i:i + 8])
        head = 8
        if size == 1: size = struct.unpack(">Q", data[i + 8:i + 16])[0]; head = 16
        elif size == 0: size = end - i
        yield kind.decode("latin1"), i, size, head
        i += size

def shift_offsets(moov, delta):
    # Every chunk offset table (stco, co64) inside moov points into mdat, which moves by delta.
    out = bytearray(moov)
    def walk(start, end):
        for kind, i, size, head in boxes(out, start, end):
            if kind in ("trak", "mdia", "minf", "stbl", "edts", "udta"): walk(i + head, i + size)
            elif kind == "stco":
                n = struct.unpack(">I", out[i + 12:i + 16])[0]
                for k in range(n):
                    p = i + 16 + 4 * k
                    out[p:p + 4] = struct.pack(">I", struct.unpack(">I", out[p:p + 4])[0] + delta)
            elif kind == "co64":
                n = struct.unpack(">I", out[i + 12:i + 16])[0]
                for k in range(n):
                    p = i + 16 + 8 * k
                    out[p:p + 8] = struct.pack(">Q", struct.unpack(">Q", out[p:p + 8])[0] + delta)
    walk(8, len(out))
    return bytes(out)

src = sys.argv[1]; dst = sys.argv[2] if len(sys.argv) > 2 else src
data = open(src, "rb").read()
top = list(boxes(data, 0, len(data)))
kinds = [k for k, *_ in top]
if "moov" not in kinds or "mdat" not in kinds: sys.exit("not an mp4 with moov and mdat")
if kinds.index("moov") < kinds.index("mdat"): print("already faststart"); sys.exit(0)
_, mi, msize, _ = next(b for b in top if b[0] == "moov")
moov = shift_offsets(data[mi:mi + msize], msize)
out = bytearray()
for kind, i, size, head in top:
    if kind == "moov": continue
    if kind == "mdat": out += moov
    out += data[i:i + size]
open(dst, "wb").write(out)
print("faststart done:", dst, len(out), "bytes")
