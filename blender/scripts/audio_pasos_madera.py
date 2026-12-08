# Arma una caminata sobre madera a partir de la pisada suelta (0,28 s) que ya estaba en el proyecto: repetida tal cual sonaba a redoble.
# Uso: python blender/scripts/audio_pasos_madera.py   (escribe Assets/SFX/406750_pasos_madera_bucle.wav)
import os, wave
import numpy as np

RAIZ = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")
SFX = os.path.join(RAIZ, "Assets", "SFX")
w = wave.open(os.path.join(SFX, "406750__kretopi__steponwood-014.wav"))
FS = w.getframerate()
u = np.frombuffer(w.readframes(w.getnframes()), np.uint8).reshape(-1, 3).astype(np.int32)      # 24 bits, mono
v = u[:, 0] | (u[:, 1] << 8) | (u[:, 2] << 16)
paso = np.where(v >= 1 << 23, v - (1 << 24), v) / float(1 << 23)

rng = np.random.default_rng(14)
SEPARACION, N = 0.57, 8                          # a velocidad de paseo (tono 1,08) da unos 1,9 pasos por segundo
y = np.zeros(int(SEPARACION * N * FS))
for i in range(N):
    tono = rng.uniform(0.92, 1.07)
    p = np.interp(np.arange(0, len(paso) - 1, tono), np.arange(len(paso)), paso) * rng.uniform(0.82, 1.0)
    en = int((0.02 + i * SEPARACION + rng.uniform(-0.015, 0.015)) * FS)
    fin = min(len(y), en + len(p))
    y[en:fin] += p[:fin - en]

salida = wave.open(os.path.join(SFX, "406750_pasos_madera_bucle.wav"), "wb")
salida.setnchannels(1); salida.setsampwidth(2); salida.setframerate(FS)
salida.writeframes((np.clip(y, -1, 1) * 32767).astype("<i2").tobytes())
salida.close()
print("OK", round(len(y) / FS, 2), "s, pico", round(float(np.abs(y).max()), 3))
