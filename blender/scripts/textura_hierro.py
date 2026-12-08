# genera la textura de hierro oxidado (se repite sin costuras)
import numpy as np, os
from PIL import Image
N = 512
rng = np.random.default_rng(7)
def ruido(beta):
    f = np.sqrt(np.fft.fftfreq(N)[:, None] ** 2 + np.fft.fftfreq(N)[None, :] ** 2); f[0, 0] = 1
    y = np.real(np.fft.ifft2(np.fft.fft2(rng.standard_normal((N, N))) / f ** beta))
    return (y - y.mean()) / y.std()
hierro = np.array([46, 42, 40.]); oxido = np.array([112, 66, 38.])
m = np.clip((ruido(1.6) - 0.1) * 0.9, 0, 1)[..., None]
im = hierro * (1 - m) + oxido * m
im *= np.clip(1 + 0.13 * ruido(0.8) + 0.07 * ruido(0.1), 0.5, 1.5)[..., None]
os.makedirs("Assets/Textures/Faro", exist_ok=True)
Image.fromarray(np.clip(im, 0, 255).astype(np.uint8)).save("Assets/Textures/Faro/Hierro_Oxidado.png")
print("ok")
