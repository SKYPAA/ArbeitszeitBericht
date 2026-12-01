"""Builds ArbeitszeitBericht/Resources/AppIcon.Dev.ico from AppIcon.png.

The dev icon is the normal logo with the hue turned from orange to blue plus a "DEV" badge, so a local build can be told
apart from an installed release. Needs Pillow:  python tools/MakeDevIcon.py
The csproj uses it for every build that is not made by GitHub Actions (see <ApplicationIcon> there).
"""
import colorsys
import os

from PIL import Image, ImageDraw, ImageFont

root = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "ArbeitszeitBericht", "Resources")
src = Image.open(os.path.join(root, "AppIcon.png")).convert("RGBA")

SIZE = 512
img = src.resize((SIZE, SIZE), Image.LANCZOS)

# Orange (~10 deg) -> blue (~215 deg); the grey-white paper has no saturation and stays as it is.
shift = 205 / 360
px = img.load()
for y in range(SIZE):
    for x in range(SIZE):
        r, g, b, a = px[x, y]
        if a == 0:
            continue
        h, s, v = colorsys.rgb_to_hsv(r / 255, g / 255, b / 255)
        r2, g2, b2 = colorsys.hsv_to_rgb((h + shift) % 1.0, s, v)
        # Only the saturated clock is turned; the faintly tinted paper would pick up a yellow cast.
        w = min(1.0, max(0.0, (s - 0.10) / 0.20))
        px[x, y] = (round(r + (r2 * 255 - r) * w), round(g + (g2 * 255 - g) * w), round(b + (b2 * 255 - b) * w), a)

# "DEV" badge, bottom right.
draw = ImageDraw.Draw(img)
bw, bh = 300, 150
x0, y0 = SIZE - bw - 6, SIZE - bh - 6
draw.rounded_rectangle((x0, y0, x0 + bw, y0 + bh), radius=34, fill=(17, 24, 39, 255), outline=(255, 255, 255, 255), width=8)
font = ImageFont.truetype("C:/Windows/Fonts/segoeuib.ttf", 110)
draw.text((x0 + bw / 2, y0 + bh / 2 + 4), "DEV", font=font, fill=(255, 255, 255, 255), anchor="mm")

sizes = [16, 24, 32, 48, 64, 128, 256]
img.save(os.path.join(root, "AppIcon.Dev.ico"), format="ICO", sizes=[(s, s) for s in sizes])
