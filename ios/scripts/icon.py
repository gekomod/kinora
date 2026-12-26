"""Rysuje ikonę 1024x1024 z logo Kinory. Bez bibliotek: python ios/scripts/icon.py"""
import pathlib, struct, zlib
N, SS = 1024, 3
shards = [([(.18, 0), (.42, 0), (.22, 1), (0, 1)], (0x23, 0x86, 0x7f)), ([(.68, 0), (1, 0), (.55, .5), (.3, .55)], (0x7f, 0xd6, 0xc9)), ([(.3, .55), (.55, .48), (.9, 1), (.58, 1)], (0x4d, 0xb6, 0xac))]
W, H = 620, 521
X, Y = (N - W) / 2 + 10, (N - H) / 2
def span(poly, y):
    xs = []
    for (x1, y1), (x2, y2) in zip(poly, poly[1:] + poly[:1]):
        if (y1 <= y) != (y2 <= y): xs.append(x1 + (y - y1) * (x2 - x1) / (y2 - y1))
    return (min(xs), max(xs)) if len(xs) > 1 else None
rows = bytearray()
for y in range(N):
    t = y / N
    bg = [a + (b - a) * t for a, b in zip((0x12, 0x2e, 0x38), (0x08, 0x14, 0x1b))]
    row = [list(bg) for _ in range(N)]
    for poly, color in shards:
        cover = {}
        for s in range(SS):
            r = span(poly, (y + (s + .5) / SS - Y) / H)
            if not r: continue
            a, b = X + r[0] * W, X + r[1] * W
            for x in range(max(0, int(a)), min(N, int(b) + 1)):
                cover[x] = cover.get(x, 0) + max(0, min(b, x + 1) - max(a, x)) / SS
        for x, k in cover.items(): row[x] = [v + (c - v) * k for v, c in zip(row[x], color)]
    rows += b'\0' + bytes(max(0, min(255, round(v))) for px in row for v in px)
chunk = lambda t, d: struct.pack('>I', len(d)) + t + d + struct.pack('>I', zlib.crc32(t + d))
out = pathlib.Path(__file__).resolve().parents[1] / 'Kinora/Assets.xcassets/AppIcon.appiconset/icon.png'
out.write_bytes(b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>2I5B', N, N, 8, 2, 0, 0, 0)) + chunk(b'IDAT', zlib.compress(bytes(rows), 9)) + chunk(b'IEND', b''))
