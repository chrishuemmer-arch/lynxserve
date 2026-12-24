from PIL import Image, ImageDraw

SIZE = 512
BG = (16, 36, 95, 255)      # #10245f dunkelblau
FG = (255, 255, 255, 255)   # weiße Pfote

img = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
d = ImageDraw.Draw(img)

# Hintergrund: abgerundetes Rechteck
d.rounded_rectangle([0, 0, SIZE - 1, SIZE - 1], radius=110, fill=BG)

# Pfote (in 512er-Koordinaten)
# Hauptballen
pad_cx, pad_cy = 256, 345
pad_w, pad_h = 205, 155
d.ellipse([pad_cx - pad_w // 2, pad_cy - pad_h // 2,
           pad_cx + pad_w // 2, pad_cy + pad_h // 2], fill=FG)

# Zehen (4 Stück, Bogenformation)
toes = [
    # (cx, cy, w, h, winkel_grad)
    (140, 190, 62, 95, -22),
    (205, 165, 62, 95, -8),
    (307, 165, 62, 95, 8),
    (372, 190, 62, 95, 22),
]
import math
for cx, cy, w, h, angle in toes:
    # Zehe als Ellipse, rotiert
    toe = Image.new("RGBA", (w + 20, h + 20), (0, 0, 0, 0))
    td = ImageDraw.Draw(toe)
    td.ellipse([10, 10, 10 + w, 10 + h], fill=FG)
    toe = toe.rotate(angle, expand=True, resample=Image.BICUBIC)
    img.paste(toe, (cx - toe.width // 2, cy - toe.height // 2), toe)

# ICO mit mehreren Auflösungen speichern
img.save(r"E:\OneDrive\Dokumente\LynxServe\installer\icon.ico",
         format="ICO",
         sizes=[(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)])
print("icon.ico erstellt")
