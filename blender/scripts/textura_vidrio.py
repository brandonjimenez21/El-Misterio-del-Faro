# Vidrio de la linterna: casi transparente, con regueros de lluvia, gotas y salitre acumulado en los bordes bajos.
# Uso: python blender/scripts/textura_vidrio.py
import numpy as np, os
from PIL import Image, ImageDraw, ImageFilter
W, H = 1024, 1024
rng = np.random.default_rng(5)
alfa = Image.new("L", (W, H), 12)
d = ImageDraw.Draw(alfa)
for _ in range(150):                                   # regueros
    x, y = rng.uniform(0, W), rng.uniform(-100, H)
    a = int(rng.uniform(35, 90))
    for i in range(int(rng.uniform(15, 90))):
        x2, y2 = x + rng.uniform(-1.4, 1.4), y + 5
        d.line((x, y, x2, y2), fill=a, width=2)
        x, y = x2, y2
    d.ellipse((x - 3, y - 3, x + 3, y + 5), fill=min(150, a + 50))
for _ in range(2600):                                  # gotas
    x, y, r = rng.uniform(0, W), rng.uniform(0, H), rng.uniform(0.8, 2.6)
    d.ellipse((x - r, y - r, x + r, y + r * 1.3), fill=int(rng.uniform(40, 120)))
alfa = np.asarray(alfa.filter(ImageFilter.GaussianBlur(0.7)), np.float32)
chico = (rng.random((64, 64)) * 255).astype(np.uint8)
nube = np.asarray(Image.fromarray(chico).resize((W, H), Image.BICUBIC), np.float32) / 255
yy = np.linspace(0, 1, H)[:, None]
alfa += (np.clip(yy - 0.7, 0, 1) / 0.3) ** 2 * 70 * nube + (np.clip(0.12 - yy, 0, 1) / 0.12) * 30 * nube
rgb = np.zeros((H, W, 3), np.float32) + np.array([150, 176, 190.])
im = np.dstack([rgb, np.clip(alfa, 0, 255)]).astype(np.uint8)
os.makedirs("Assets/Textures/Faro", exist_ok=True)
Image.fromarray(im, "RGBA").save("Assets/Textures/Faro/Vidrio_Lluvia.png")
print("ok vidrio")
