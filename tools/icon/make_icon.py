# Draws the app icon: a teal rounded square with three white bars and a baseline.
import sys
from PIL import Image, ImageDraw

def draw(size):
    scale = 4  # supersample for smooth edges
    s = size * scale
    img = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    d.rounded_rectangle([0, 0, s - 1, s - 1], radius=int(s * 0.22), fill=(15, 118, 110, 255))
    white = (255, 255, 255, 255)
    bar_w = s * 0.14
    base = s * 0.76
    for i, h in enumerate([0.28, 0.46, 0.36]):
        x = s * 0.22 + i * (bar_w + s * 0.08)
        d.rounded_rectangle([x, base - s * h, x + bar_w, base], radius=int(bar_w * 0.3), fill=white)
    d.rounded_rectangle([s * 0.18, base + s * 0.035, s * 0.82, base + s * 0.075],
                        radius=int(s * 0.02), fill=(255, 255, 255, 190))
    return img.resize((size, size), Image.LANCZOS)

out = sys.argv[1]
big = draw(256)
big.save(out + "/app-icon.png")
big.save(out + "/app-icon.ico", sizes=[(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)])
