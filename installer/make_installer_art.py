from PIL import Image, ImageDraw, ImageFont
import os

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ASSETS = os.path.join(ROOT, "src", "Zipify.App", "Assets")
OUT = os.path.dirname(os.path.abspath(__file__))

TRUNK = (14, 84, 56)
PRIM  = (28, 138, 87)
EMER  = (39, 182, 115)
MINT  = (201, 240, 222)
WHITE = (255, 255, 255)
GREY  = (120, 134, 128)

FONTS = r"C:\Windows\Fonts"
def font(name, size):
    return ImageFont.truetype(os.path.join(FONTS, name), size)

f_title = font("segoeuib.ttf", 72)
f_tag   = font("segoeui.ttf", 27)
f_cap   = font("segoeuib.ttf", 19)

badge = Image.open(os.path.join(ASSETS, "zipify.png")).convert("RGBA")
tree  = Image.open(os.path.join(ASSETS, "treelabs-logo.png")).convert("RGBA")

def lerp(a, b, t):
    return tuple(int(round(a[i] + (b[i] - a[i]) * t)) for i in range(3))

def gradient(w, h):
    img = Image.new("RGB", (w, h)); px = img.load()
    stops = [(0.0, TRUNK), (0.5, PRIM), (1.0, EMER)]
    for y in range(h):
        t = y / (h - 1)
        for i in range(len(stops) - 1):
            t0, c0 = stops[i]; t1, c1 = stops[i + 1]
            if t0 <= t <= t1:
                col = lerp(c0, c1, (t - t0) / (t1 - t0)); break
        for x in range(w):
            px[x, y] = col
    return img

def center_text(draw, cx, y, text, fnt, fill):
    l, t, r, b = draw.textbbox((0, 0), text, font=fnt)
    draw.text((cx - (r - l) / 2, y), text, font=fnt, fill=fill)
    return b - t

# ---------- large wizard banner (164x314 @ 3x = 492x942) ----------
W, H = 492, 942
img = gradient(W, H).convert("RGBA")
d = ImageDraw.Draw(img)

# soft glow behind badge
glow = Image.new("RGBA", (W, H), (0, 0, 0, 0))
gd = ImageDraw.Draw(glow)
gd.ellipse([W//2-170, 120, W//2+170, 460], fill=(255, 255, 255, 30))
img = Image.alpha_composite(img, glow)
d = ImageDraw.Draw(img)

# badge (main logo)
bsize = 220
b = badge.resize((bsize, bsize), Image.LANCZOS)
# drop shadow
sh = Image.new("RGBA", (W, H), (0, 0, 0, 0))
ImageDraw.Draw(sh).rounded_rectangle(
    [W//2 - bsize//2 + 6, 150 + 10, W//2 + bsize//2 + 6, 150 + bsize + 10],
    radius=int(bsize*0.22), fill=(10, 50, 34, 90))
img = Image.alpha_composite(img, sh)
img.paste(b, (W//2 - bsize//2, 150), b)
d = ImageDraw.Draw(img)

# wordmark + tagline
y = 150 + bsize + 26
center_text(d, W//2, y, "Zipify", f_title, WHITE)
y += 92
center_text(d, W//2, y, "fast, modern archiving", f_tag, MINT)

# footer: parent-company band
band_h = 212
by0 = H - band_h
d.rectangle([0, by0, W, H], fill=WHITE)
d.rectangle([0, by0, W, by0 + 4], fill=(39, 182, 115))
center_text(d, W//2, by0 + 24, "PARENT COMPANY", f_cap, GREY)
tw = 124
th = int(tree.height * tw / tree.width)
tscaled = tree.resize((tw, th), Image.LANCZOS)
img.paste(tscaled, (W//2 - tw//2, by0 + 60), tscaled)

img.convert("RGB").save(os.path.join(OUT, "wizard-large.bmp"))
img.convert("RGB").save(os.path.join(OUT, "wizard-large-preview.png"))

# ---------- small wizard image (55x55 @3x = 165) on white ----------
sm = 165
canvas = Image.new("RGB", (sm, sm), WHITE)
bb = badge.resize((sm, sm), Image.LANCZOS)
canvas.paste(bb, (0, 0), bb)
canvas.save(os.path.join(OUT, "wizard-small.bmp"))
canvas.save(os.path.join(OUT, "wizard-small-preview.png"))

print("wrote wizard-large.bmp", img.size, "and wizard-small.bmp", (sm, sm))
