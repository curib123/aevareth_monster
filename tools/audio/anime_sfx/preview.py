"""Dependency-free spectrogram previews (PNG) with the cue's sync beats marked."""
import struct
import zlib

import numpy as np

from .dsp import SR


def _png(path, rgb):
    h, w, _ = rgb.shape
    raw = b''.join(b'\x00' + rgb[y].astype(np.uint8).tobytes() for y in range(h))

    def chunk(tag, data):
        return struct.pack('>I', len(data)) + tag + data + struct.pack('>I', zlib.crc32(tag + data) & 0xffffffff)

    with open(path, 'wb') as handle:
        handle.write(b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', w, h, 8, 2, 0, 0, 0)) +
                     chunk(b'IDAT', zlib.compress(raw, 9)) + chunk(b'IEND', b''))


def _palette(v):
    """Black -> violet -> orange -> yellow-white (perceptually ordered)."""
    stops = np.array([[0, 0, 0], [40, 10, 90], [160, 30, 120], [240, 110, 40], [255, 230, 150], [255, 255, 255]], float)
    pos = np.clip(v, 0, 1) * (len(stops) - 1)
    i = np.clip(pos.astype(int), 0, len(stops) - 2)
    f = (pos - i)[..., None]
    return stops[i] * (1 - f) + stops[i + 1] * f


def spectrogram(path, x, beats=(), height=220, px_per_second=900, floor_db=-80.0, wave_rows=60):
    hop = max(1, int(SR / px_per_second))
    win = 1024
    pad = np.concatenate([np.zeros(win // 2), x, np.zeros(win)])
    frames = max(1, (len(pad) - win) // hop)
    window = np.hanning(win)
    spec = np.empty((win // 2 + 1, frames))
    for k in range(frames):
        seg = pad[k * hop:k * hop + win] * window
        spec[:, k] = np.abs(np.fft.rfft(seg))
    db = 20 * np.log10(spec / (np.max(spec) + 1e-12) + 1e-12)
    # Log-frequency rows from 40 Hz to 20 kHz.
    freqs = np.geomspace(40, 20000, height)
    bins = np.clip((freqs / (SR / 2) * (win // 2)).astype(int), 0, win // 2)
    img = (db[bins][::-1] - floor_db) / -floor_db
    rgb = _palette(img)
    # Waveform strip below.
    strip = np.zeros((wave_rows, frames, 3))
    for k in range(frames):
        seg = x[k * hop:k * hop + hop]
        if len(seg):
            a = int(min(1, np.max(np.abs(seg)) / 0.7) * (wave_rows // 2 - 1))
            mid = wave_rows // 2
            strip[mid - a:mid + a + 1, k] = (120, 220, 255)
    out = np.concatenate([rgb, strip], axis=0)
    for b in beats:
        col = int(b * SR / hop)
        if 0 <= col < frames:
            out[:, col] = (0, 255, 120)
    _png(path, out)
