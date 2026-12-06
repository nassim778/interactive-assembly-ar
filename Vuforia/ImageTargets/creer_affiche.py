"""Generates the Image Target poster (A4, 150 dpi) from the Blender renders.
Rich in contrast and details, no repeated patterns, so Vuforia gets a 4-5 star rating."""
import random, sys
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont, ImageOps, ImageEnhance

ROOT = Path(sys.argv[1] if len(sys.argv) > 1 else r"C:\Projets\InteractiveAssemblyAR")
R = ROOT / "Documentation" / "Rendus"
OUT = ROOT / "Vuforia" / "ImageTargets" / "Cible_BoiteDeVitesses.jpg"
W, H = 1240, 1754
rnd = random.Random(9)

def font(size, bold=False):
    for n in (["arialbd.ttf", "segoeuib.ttf"] if bold else ["arial.ttf", "segoeui.ttf"]):
        try: return ImageFont.truetype(n, size)
        except OSError: pass
    return ImageFont.load_default()

img = Image.new("RGB", (W, H), (246, 244, 238))
d = ImageDraw.Draw(img)

# Irregular background: scattered marks of different sizes/shapes (no regular grid)
for _ in range(900):
    x, y = rnd.randint(0, W), rnd.randint(0, H)
    s = rnd.choice([2, 3, 4, 6, 9, 14])
    g = rnd.randint(150, 215)
    if rnd.random() < 0.5: d.ellipse([x, y, x + s, y + s], outline=(g, g, g), width=1)
    else: d.line([x, y, x + rnd.randint(-30, 30), y + rnd.randint(-30, 30)], fill=(g, g, g), width=1)

def paste(name, box, crop=None, contrast=1.35):
    im = Image.open(R / name).convert("RGB")
    if crop: im = im.crop(crop)
    im = ImageEnhance.Contrast(im).enhance(contrast)
    im = ImageOps.fit(im, (box[2] - box[0], box[3] - box[1]), Image.LANCZOS)
    img.paste(im, box[:2])
    d.rectangle(box, outline=(15, 15, 15), width=5)

# Title bar
d.rectangle([0, 0, W, 170], fill=(18, 22, 30))
d.rectangle([0, 170, W, 182], fill=(240, 140, 20))
d.text((50, 28), "BOÎTE DE VITESSES", font=font(74, True), fill=(255, 255, 255))
d.text((52, 112), "Manuelle · 3 rapports + point mort · Interactive Assembly AR", font=font(32), fill=(240, 140, 20))
d.text((1010, 40), "BV-3", font=font(66, True), fill=(240, 140, 20))

# Images
paste("01_assemblee.png", (50, 220, 1190, 820), crop=(180, 60, 1450, 940))
paste("04_vue_eclatee.png", (50, 850, 700, 1330), crop=(380, 80, 1220, 990))
paste("03_engrenages_gros_plan.png", (730, 850, 1190, 1090))
paste("02_interieur.png", (730, 1110, 1190, 1330))

# Numbered callouts on the exploded view (asymmetrical)
for n, (x, y) in enumerate([(95, 1200), (640, 1290), (110, 1060), (560, 1000), (470, 900), (660, 890)], 1):
    d.ellipse([x - 22, y - 22, x + 22, y + 22], fill=(240, 140, 20), outline=(10, 10, 10), width=3)
    d.text((x - 9, y - 17), str(n), font=font(28, True), fill=(10, 10, 10))

# Specifications block
y0 = 1365
d.rectangle([50, y0, 700, 1700], fill=(255, 255, 255), outline=(15, 15, 15), width=4)
d.text((70, y0 + 15), "NOMENCLATURE", font=font(34, True), fill=(15, 15, 15))
items = ["1  Carter en fonte", "2  Roulements à billes ×4", "3  Arbre primaire Z10/15/20",
         "4  Arbre second. Z30/25/20", "5  Crabots ×2", "6  Fourchettes + axe",
         "7  Couvercle + levier", "8  Vis H ×6"]
for i, t in enumerate(items):
    d.text((72 + (i // 4) * 352, y0 + 75 + (i % 4) * 56), t, font=font(21), fill=(25, 25, 25))

d.rectangle([730, y0, 1190, 1700], fill=(18, 22, 30))
d.text((755, y0 + 15), "RAPPORTS", font=font(34, True), fill=(240, 140, 20))
for i, (g, r) in enumerate([("1re", "3,00 : 1"), ("2e", "1,67 : 1"), ("3e", "1,00 : 1"), ("N", "libre")]):
    d.text((760, y0 + 75 + i * 58), g, font=font(36, True), fill=(255, 255, 255))
    d.text((880, y0 + 75 + i * 58), r, font=font(36), fill=(220, 220, 220))
# Shift pattern (H) drawn
px, py = 1110, y0 + 110
d.line([px - 40, py, px - 40, py + 120], fill=(240, 140, 20), width=7)
d.line([px + 20, py, px + 20, py + 60], fill=(240, 140, 20), width=7)
d.line([px - 40, py + 60, px + 20, py + 60], fill=(240, 140, 20), width=7)

d.rectangle([40, 1706, 1200, 1742], fill=(246, 244, 238))
d.text((50, 1712), "ISG · Master Modélisation 3D & RA · Projet 9 · Visez cette affiche avec l'application",
       font=font(22), fill=(40, 40, 40))
d.rectangle([8, 8, W - 9, H - 9], outline=(15, 15, 15), width=8)

OUT.parent.mkdir(parents=True, exist_ok=True)
img.save(OUT, quality=92)
img.save(OUT.with_suffix(".pdf"), resolution=150)
print(OUT, OUT.stat().st_size)
