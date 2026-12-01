import sys, numpy as np
from PIL import Image, ImageFilter
src, dst = sys.argv[1], sys.argv[2]
P, MARGIN, EDGE = 60, 40, 18
img = np.array(Image.open(src).convert('RGBA'))
H, W, _ = img.shape
# grunge detail: high-pass of a flat, worn strip of the LCD frame (bottom bar), tiled
g = Image.fromarray(img).convert('L')
hp = (np.array(g, float) - np.array(g.filter(ImageFilter.GaussianBlur(6)), float))
rng = np.random.default_rng(7)
std = hp[360:425, 255:318].std()
from scipy.ndimage import gaussian_filter
noise = gaussian_filter(rng.standard_normal((H, 800)), 1.2) * 0.6 + gaussian_filter(rng.standard_normal((H, 800)), 4.0) * 2.5
noise = noise / noise.std() * std * 0.75
def detail_row(y, w, x0):
    return noise[y, (np.arange(w) + x0) % noise.shape[1]]

def widen_left(a):
    A = a[..., 3] > 128
    first = np.array([np.argmax(A[y]) if A[y].any() else -1 for y in range(H)])
    pod_rows = np.where((first >= 0) & (first < P + 150))[0]
    py0, py1 = pod_rows.min(), pod_rows.max() + 1
    wall_rows = [y for y in range(H) if first[y] >= P + 150]
    lw_typ = int(np.median([first[y] for y in wall_rows if y > py1]))
    pod_right = P + 322
    D = (lw_typ - P) + MARGIN
    out = a.copy()
    synth = {}
    bases = {}
    for y in wall_rows:
        lw = first[y]
        if y >= py0 or lw > pod_right - EDGE - 10: continue
        s_ = a[y, lw + EDGE + 14: pod_right, :3].astype(float)
        if len(s_) < 8: s_ = a[y, lw + EDGE: lw + EDGE + 40, :3].astype(float)
        bases[y] = np.median(s_, axis=0)
    ys = sorted(bases)
    sm = {}
    for i, y in enumerate(ys):
        win = [bases[ys[j]] for j in range(max(0, i - 4), min(len(ys), i + 5))]
        sm[y] = np.median(np.array(win), axis=0)
    for y in wall_rows:
        lw = first[y]
        if lw > pod_right - EDGE - 10: continue           # top plate rows, untouched
        row = a[y].copy(); new_lw = lw - D
        if y < py0:
            # shoulder: keep the original wall, move only the outline; fill = this row's surface + grunge
            base = sm[y]
            w = lw + EDGE - (new_lw + EDGE)
            fill = np.tile(base, (w, 1)) + detail_row(y, w, new_lw)[:, None] * 1.0
            # ease into the real pixels over the last 12 px so there's no seam
            k = min(12, w); t = np.linspace(0, 1, k)[:, None]
            fill[-k:] = fill[-k:] * (1 - t) + row[lw + EDGE - k: lw + EDGE, :3] * t if False else fill[-k:]
            real = row[lw + EDGE: lw + EDGE + 24, :3].astype(float)
            k = min(24, w, real.shape[0]); t = np.linspace(0, 1, k)[:, None]
            fill[-k:] = fill[-k:] * (1 - t) + real[:k] * t
            row[new_lw + EDGE: lw + EDGE, :3] = np.clip(fill, 0, 255).astype(np.uint8)
            row[new_lw + EDGE: lw + EDGE, 3] = 255
            row[new_lw: new_lw + EDGE] = a[y, lw: lw + EDGE]
            row[:new_lw] = 0
        else:
            # grip below the mounts: ping-pong tiling of the wall band
            band = a[y, lw + EDGE: pod_right]
            fill_w = pod_right - (new_lw + EDGE)
            tiles, k, total = [], 0, 0
            while total < fill_w:
                t = band if k % 2 == 0 else band[::-1]; tiles.append(t); total += len(t); k += 1
            row[new_lw + EDGE: pod_right] = np.concatenate(tiles)[:fill_w][::-1]
            row[new_lw: new_lw + EDGE] = a[y, lw: lw + EDGE]
            row[:new_lw] = 0
        synth[y] = row; out[y] = row
    below = [y for y in range(py1, H) if y in synth][:120]
    for i, y in enumerate(range(py0, py1)):
        k = i % (2 * len(below)); sy = below[k] if k < len(below) else below[2 * len(below) - 1 - k]
        row = synth[sy].copy(); row[pod_right:] = a[y, pod_right:]; out[y] = row
    pod = a[py0:py1, :pod_right]; m = pod[..., 3:4].astype(float) / 255
    base = out[py0:py1, :pod_right].astype(float)
    comp = pod[..., :3] * m + base[..., :3] * (1 - m)
    out[py0:py1, :pod_right] = np.dstack([comp, np.maximum(pod[..., 3], out[py0:py1, :pod_right, 3])]).astype(np.uint8)
    return out

big = np.zeros((H, W + 2 * P, 4), np.uint8); big[:, P:P + W] = img
res = widen_left(widen_left(big)[:, ::-1].copy())[:, ::-1]
Image.fromarray(np.ascontiguousarray(res)).save(dst)
