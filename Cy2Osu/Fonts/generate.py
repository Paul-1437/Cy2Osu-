"""Rebuild the three padded mod glyphs with Pillow. Only the atlas and metrics ship in the DLL."""
from pathlib import Path
from PIL import Image, ImageDraw

folder = Path(__file__).parent
scale = 6
atlas = Image.new("L", (360 * scale, 84 * scale))
draw = ImageDraw.Draw(atlas)

def line(points, width=8):
    draw.line([(x * scale, y * scale) for x, y in points], fill=255, width=width * scale, joint="curve")
    for x, y in points:
        draw.ellipse(tuple(int((p + d) * scale) for d in (-width/2, width/2) for p in (x,y)), fill=255)

# Double Length, Half Length, Local Replay.
line([(60, 16), (60, 68)])
for y, sign in [(15, 1), (69, -1)]:
    line([(47, y + sign*13), (60, y), (73, y + sign*13)])
for y, sign in [(36, -1), (48, 1)]:
    line([(180, y), (180, y + sign*23)], 7)
    line([(169, y + sign*11), (180, y), (191, y + sign*11)], 7)
draw.arc(tuple(v * scale for v in (270, 12, 330, 72)), 200, 320, fill=255, width=8 * scale)
# Clockwise arc around the right side with a return arrow at upper left.
draw.arc(tuple(v * scale for v in (270, 12, 330, 72)), 305, 510, fill=255, width=8 * scale)
line([(272, 19), (274, 34), (289, 32)], 7)
line([(300, 27), (300, 43), (311, 50)], 7)
output = Image.new("RGBA", (360, 84), "white")
output.putalpha(atlas.resize(output.size, Image.Resampling.LANCZOS))
output.save(folder / "Cy2Mods_0.png")

# lazer reads AngelCode BMFont v3 binary metrics.
from struct import pack

def block(kind, data):
    return pack("<BI", kind, len(data)) + data

info = pack("<hBBHB", 84, 0x40, 0, 100, 1) + bytes(7) + b"Cy2Mods\0"
common = pack("<5H5B", 84, 84, 360, 84, 1, 0, 0, 4, 4, 4)
chars = b"".join(pack("<I4H3h2B", 0xE000 + i, 120*i, 0, 120, 84, 0, 0, 120, 0, 15) for i in range(3))
(folder / "Cy2Mods.fnt").write_bytes(b"BMF\x03" + block(1, info) + block(2, common) +
                                     block(3, b"Cy2Mods_0.png\0") + block(4, chars))
