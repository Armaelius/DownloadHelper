from PIL import Image, ImageDraw
import os

def make(size):
    s = size * 4
    img = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    r = int(s * 0.22)
    d.rounded_rectangle([int(s*0.04), int(s*0.04), int(s*0.96), int(s*0.96)], radius=r, fill=(24, 105, 220, 255))
    d.rounded_rectangle([int(s*0.04), int(s*0.04), int(s*0.96), int(s*0.72)], radius=r, fill=(39, 129, 241, 255))
    white = (255, 255, 255, 255)
    cx = s // 2
    d.rounded_rectangle([cx - int(s*0.07), int(s*0.20), cx + int(s*0.07), int(s*0.55)], radius=int(s*0.03), fill=white)
    d.polygon([(cx - int(s*0.20), int(s*0.47)), (cx + int(s*0.20), int(s*0.47)), (cx, int(s*0.68))], fill=white)
    d.rounded_rectangle([int(s*0.22), int(s*0.765), int(s*0.78), int(s*0.825)], radius=int(s*0.02), fill=white)
    return img.resize((size, size), Image.Resampling.LANCZOS)

sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256]
imgs = [make(n) for n in sizes]
out = os.path.join(os.path.dirname(os.path.abspath(__file__)), "app.ico")
imgs[-1].save(out, format="ICO", sizes=[(n, n) for n in sizes])
print("icon saved", out, os.path.getsize(out))
