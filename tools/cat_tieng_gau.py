# Cắt 4 tiếng sủa từ TiengThu/goc/dog_barking_mono.wav, lọc tiếng gió ù, lưu 48 kHz vào TiengThu/.
# Chỉ cần chạy lại khi đổi bản thu: python tools/cat_tieng_gau.py  (cần numpy và scipy)
import os
from math import gcd

import numpy as np
from scipy.io import wavfile
from scipy.signal import butter, resample_poly, sosfiltfilt

HERE = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "TiengThu")
CUTS = [(0.000, 0.300), (0.512, 0.800), (1.112, 1.390), (1.672, 2.030)]  # giây, đo trên hình sóng
OUT = 48000

rate, raw = wavfile.read(os.path.join(HERE, "goc", "dog_barking_mono.wav"))
x = raw.astype(float) / 32768
x = sosfiltfilt(butter(4, 200, "highpass", fs=rate, output="sos"), x)          # gió ù nằm dưới 150 Hz
x = x + 2.5 * sosfiltfilt(butter(2, 1300, "highpass", fs=rate, output="sos"), x)  # bản gốc hơi đục
for k, (a, b) in enumerate(CUTS):
    d = x[int(a * rate):int(b * rate)]
    g = gcd(OUT, rate)
    d = resample_poly(d, OUT // g, rate // g)
    n, rise, fall = len(d), int(0.002 * OUT), int(0.12 * OUT)
    d[:rise] *= np.linspace(0, 1, rise)
    d[-fall:] *= 0.5 + 0.5 * np.cos(np.linspace(0, np.pi, fall))
    d = np.tanh(1.6 * d / np.abs(d).max())  # nén nhẹ cho to đều với tiếng mèo
    d *= 0.80 / np.abs(d).max()
    wavfile.write(os.path.join(HERE, "gau%d.wav" % (k + 1)), OUT, np.round(d * 32767).astype(np.int16))
    print("gau%d.wav %d ms" % (k + 1, 1000 * n / OUT))
