"""Slice the Shutter Shift puppet sheets into parts and write puppet_manifest.json.

Repeatable: run from anywhere with
    python build_puppets.py <sheets_dir> <out_dir>
<sheets_dir> holds the original PNG sheets (never modified). <out_dir> receives
<Character>/<part>.png plus puppet_manifest.json, which the Unity builder reads.

Coordinates in SPEC are pixels on the source sheets (x right, y down).
Conventions written to the manifest are Unity's: y up, rotation in degrees CCW,
pivot normalised from the sprite's bottom-left, positions in units (pixels / PPU).
"""
import json, math, os, sys
import numpy as np, cv2
from PIL import Image

PPU = 100

# ---------------------------------------------------------------------------
# Part spec helpers
#   comp:   index into the sheet's connected components (dilate 3, area >= 300, sorted by row then x)
#   rect:   optional clip rectangle (x0, y0, x1, y1) applied to the component(s)
#   pivot:  (x, y) | 'hole' (nearest tab hole to the part) | 'top' | 'bottom'
#   end:    far end of a limb (x, y) | 'auto'  -> used to hang the limb at rest
#   hang:   rest angle of the limb, degrees outward from straight down (screen side by `side`)
#   attach: (x, y) on the parent's sheet where this part's pivot sits
#   order:  sorting order inside the puppet's SortingGroup (bigger = in front)
#   erase:  list of ('circle', x, y, r) | ('rect', x0, y0, x1, y1) | ('tabcircle', x, y, r) removed from this part
# ---------------------------------------------------------------------------

def P(name, comp, **kw):
    d = dict(name=name, comp=comp)
    d.update(kw)
    return d


def kid(prefix_comps, sheet_holes_note=None):
    pass


# How far each head sits lower than the first pass (sheet px). Ore: no gap at the neck, face in front of clothes.
NECK = dict(Boy=22, Girl=22, Kodama=30, Woman=24, Wraith=26)
NECK_ORDER = dict(Woman=22)

SPEC = {
    # ---------------- Children (tabbed sheet, holes give exact pivots) ----------------
    'Boy': dict(sheet='children_puppets_clean', parts=[
        P('torso', 7, pivot=(387, 420), order=10,
          erase=[('fill', 297.9, 319.3, 24), ('fill', 477.9, 319.3, 24),
                 ('fill', 296.3, 563.0, 24), ('fill', 471.4, 562.6, 24)]),
        P('head', 0, pivot='hole', parent='torso', attach=(387, 286 + NECK['Boy']), order=18, group='head', cut_below='auto',
          variants=[0, 1, 2], variant_names=['happy', 'curious', 'surprised']),
        P('upperArm_L', 6, pivot='hole', parent='torso', attach=(300, 322), end='auto', side=-1, hang=12, order=16, erase=[('fillsolid', 231.6, 312.9, 21)]),
        P('forearm_L', 12, pivot='hole', parent='upperArm_L', attach='end:0.86', end='auto', side=-1, hang=4, order=14),
        P('hand_L', 16, pivot='hole', parent='forearm_L', attach='end:0.86', end='auto', side=-1, order=12, group='handL',
          variants=[16, 18], variant_names=['relaxed', 'open']),
        P('upperArm_R', 8, pivot='hole', parent='torso', attach=(475, 322), end='auto', side=1, hang=12, order=16, erase=[('fillsolid', 538.9, 313.5, 21)]),
        P('forearm_R', 13, pivot='hole', parent='upperArm_R', attach='end:0.86', end='auto', side=1, hang=4, order=14),
        P('hand_R', 17, pivot='hole', parent='forearm_R', attach='end:0.86', end='auto', side=1, order=12, group='handR',
          variants=[17, 19], variant_names=['relaxed', 'open']),
        P('leg_L', 24, pivot='hole', parent='torso', attach=(300, 532), order=8),
        P('leg_R', 25, pivot='hole', parent='torso', attach=(468, 532), order=8),
    ]),
    'Girl': dict(sheet='children_puppets_clean', parts=[
        P('torso', 10, pivot=(1128, 430), order=10,
          erase=[('fill', 1041.2, 319.0, 24), ('fill', 1210.7, 318.5, 24),
                 ('fill', 1032.0, 569.6, 24), ('fill', 1223.2, 569.0, 24)]),
        P('head', 3, pivot='hole', parent='torso', attach=(1127, 298 + NECK['Girl']), order=18, group='head', cut_below='auto',
          variants=[3, 4, 5], variant_names=['happy', 'curious', 'surprised']),
        P('upperArm_L', 9, pivot='hole', parent='torso', attach=(1044, 322), end='auto', side=-1, hang=12, order=16, erase=[('fillsolid', 972.8, 312.9, 21)]),
        P('forearm_L', 14, pivot='hole', parent='upperArm_L', attach='end:0.86', end='auto', side=-1, hang=4, order=14),
        P('hand_L', 20, pivot='hole', parent='forearm_L', attach='end:0.86', end='auto', side=-1, order=12, group='handL',
          variants=[20, 22], variant_names=['relaxed', 'open']),
        P('upperArm_R', 11, pivot='hole', parent='torso', attach=(1208, 322), end='auto', side=1, hang=12, order=16, erase=[('fillsolid', 1280.7, 313.5, 21)]),
        P('forearm_R', 15, pivot='hole', parent='upperArm_R', attach='end:0.86', end='auto', side=1, hang=4, order=14),
        P('hand_R', 21, pivot='hole', parent='forearm_R', attach='end:0.86', end='auto', side=1, order=12, group='handR',
          variants=[21, 23], variant_names=['relaxed', 'open']),
        P('leg_L', 26, pivot='hole', parent='torso', attach=(1060, 538), order=8),
        P('leg_R', 27, pivot='hole', parent='torso', attach=(1196, 538), order=8),
    ]),
    # ---------------- Kodama (no tabs; joints read off the sheet) ----------------
    'GreenKodama': dict(sheet='kodama_puppets_clean', parts=[
        P('torso', 9, pivot=(365, 450), order=20),
        P('head', 0, pivot='bottom', parent='torso', attach=(365, 292 + NECK['Kodama']), order=22, group='head',
          variants=[0, 1, 2, 3], variant_names=['calm', 'awake', 'hollow', 'fury']),
        P('foliage_L', 26, pivot='top', parent='torso', attach=(300, 330), order=22, sway=1),
        P('foliage_R', 29, pivot='top', parent='torso', attach=(432, 330), order=22, sway=1),
        P('upperArm_L', 8, pivot=(222, 300), parent='torso', attach=(296, 340), end=(115, 395), side=-1, hang=14, order=16),
        P('forearm_L', 14, pivot=(193, 455), parent='upperArm_L', attach='end:0.9', end=(112, 567), side=-1, hang=6, order=14),
        P('hand_L', 18, pivot='top', parent='forearm_L', attach='end:0.92', end='auto', side=-1, order=12, group='handL',
          variants=[18, 20], variant_names=['relaxed', 'reach']),
        P('upperArm_R', 10, pivot=(532, 305), parent='torso', attach=(436, 336), end=(626, 400), side=1, hang=14, order=16),
        P('forearm_R', 15, pivot=(556, 455), parent='upperArm_R', attach='end:0.9', end=(642, 570), side=1, hang=6, order=14),
        P('hand_R', 19, pivot='top', parent='forearm_R', attach='end:0.92', end='auto', side=1, order=12, group='handR',
          variants=[19, 24], variant_names=['relaxed', 'reach']),
        P('leg_L', 27, pivot='top', parent='torso', attach=(322, 562), order=8),
        P('leg_R', 28, pivot='top', parent='torso', attach=(420, 562), order=8),
    ]),
    'OchreKodama': dict(sheet='kodama_puppets_clean', parts=[
        P('torso', 12, pivot=(1150, 450), order=20),
        P('head', 4, pivot='bottom', parent='torso', attach=(1150, 292 + NECK['Kodama']), order=22, group='head',
          variants=[4, 5, 6, 7], variant_names=['calm', 'awake', 'hollow', 'fury']),
        P('foliage_L', 30, pivot='top', parent='torso', attach=(1062, 336), order=22, sway=1),
        P('foliage_R', 33, pivot='top', parent='torso', attach=(1238, 336), order=22, sway=1),
        P('upperArm_L', 11, pivot=(982, 297), parent='torso', attach=(1052, 345), end=(882, 400), side=-1, hang=14, order=16),
        P('forearm_L', 16, pivot=(948, 452), parent='upperArm_L', attach='end:0.9', end=(872, 570), side=-1, hang=6, order=14),
        P('hand_L', 21, pivot='top', parent='forearm_L', attach='end:0.92', end='auto', side=-1, order=12, group='handL',
          variants=[21, 23], variant_names=['relaxed', 'reach']),
        P('upperArm_R', 13, pivot=(1308, 300), parent='torso', attach=(1248, 345), end=(1420, 408), side=1, hang=14, order=16),
        P('forearm_R', 17, pivot=(1357, 457), parent='upperArm_R', attach='end:0.9', end=(1440, 578), side=1, hang=6, order=14),
        P('hand_R', 22, pivot='top', parent='forearm_R', attach='end:0.92', end='auto', side=1, order=12, group='handR',
          variants=[22, 25], variant_names=['relaxed', 'reach']),
        P('leg_L', 31, pivot='top', parent='torso', attach=(1092, 566), order=8),
        P('leg_R', 32, pivot='top', parent='torso', attach=(1216, 566), order=8),
    ]),
    # ---------------- Woman (flat grey tabs; read off the sheet) ----------------
    'Woman': dict(sheet='woman_puppet_clean', parts=[
        P('torso', 5, pivot=(574, 560), order=20,
          erase=[('rect', 552, 326, 596, 343)]),
        P('hairBack_L', 14, pivot='top', parent='head', attach=(96, 250), order=2, sway=1),
        P('hairBack_R', 15, pivot='top', parent='head', attach=(276, 250), order=2, sway=1),
        P('head', 0, pivot='bottom', parent='torso', attach=(573, 374 + NECK['Woman']), order=NECK_ORDER['Woman'], group='head',
          variants=[0, 1, 2, 3], variant_names=['calm', 'mysterious', 'pleading', 'transforming']),
        P('upperArm_L', 9, pivot=(348, 414), parent='torso', attach=(492, 382), end=(248, 592), side=-1, hang=16, order=12),
        P('sleeve_L', 4, pivot=(194, 372), parent='upperArm_L', attach='end:0.45', end=(56, 556), side=-1, hang=22, order=14),
        P('hand_L', 7, pivot='top', parent='sleeve_L', attach='end:0.88', end='auto', side=-1, order=10, group='handL',
          variants=[7, 11], variant_names=['relaxed', 'reach']),
        P('upperArm_R', 10, pivot=(814, 420), parent='torso', attach=(668, 382), end=(915, 600), side=1, hang=16, order=12),
        P('sleeve_R', 6, pivot=(972, 368), parent='upperArm_R', attach='end:0.45', end=(1094, 540), side=1, hang=22, order=14),
        P('hand_R', 8, pivot='top', parent='sleeve_R', attach='end:0.88', end='auto', side=1, order=10, group='handR',
          variants=[8, 12], variant_names=['relaxed', 'reach']),
        P('skirt', 13, pivot='top', parent='torso', attach=(574, 618), order=6),
        P('tail_L', 16, pivot='top', parent='torso', attach=(540, 560), order=22, sway=1),
        P('tail_R', 17, pivot='top', parent='torso', attach=(622, 560), order=22, sway=1),
    ]),
    # ---------------- Wraith (body sheet + hand atlas) ----------------
    'Wraith': dict(sheet='wraith_body_faces', parts=[
        P('torso', 6, pivot=(604, 600), order=20),
        P('hair_L', 4, pivot='top', parent='head', attach=(70, 230), order=4, sway=1),
        P('hair_R', 8, pivot='top', parent='head', attach=(232, 230), order=4, sway=1),
        P('head', 0, pivot=(190, 300), parent='torso', attach=(608, 360 + NECK['Wraith']), order=22, group='head',
          variants=[0, 1, 2, 3], variant_names=['staring', 'sinister', 'hollow', 'scream'],
          variant_pivots=[(190, 300), (485, 300), (767, 300), (1061, 305)]),
        P('upperArm_L', 5, pivot=(418, 386), parent='torso', attach=(496, 408), end=(282, 530), side=-1, hang=12, order=16),
        P('forearm_L', 9, pivot=(258, 578), parent='upperArm_L', attach='end:0.9', end=(258, 738), side=-1, hang=6, order=14),
        P('hand_L', 'atlas', pivot=None, parent='forearm_L', attach='end:0.95', side=-1, order=12, group='handL',
          atlas_hands=[None, 6, 7, 8, 9], variant_names=['small', 'reaching', 'openGrasp', 'claw', 'cameraGrab']),
        P('upperArm_R', 7, pivot=(808, 386), parent='torso', attach=(712, 408), end=(940, 535), side=1, hang=12, order=16),
        P('forearm_R', 10, pivot=(955, 578), parent='upperArm_R', attach='end:0.9', end=(955, 738), side=1, hang=6, order=14),
        P('hand_R', 'atlas', pivot=None, parent='forearm_R', attach='end:0.95', side=1, order=12, group='handR',
          atlas_hands=[None, 1, 2, 3, 4], variant_names=['small', 'reaching', 'openGrasp', 'claw', 'cameraGrab']),
        P('robe_L', 11, pivot='top', parent='torso', attach=(500, 800), order=10, sway=1),
        P('robe_C', 12, pivot='top', parent='torso', attach=(608, 830), order=11, sway=1),
        P('robe_R', 13, pivot='top', parent='torso', attach=(712, 800), order=10, sway=1),
    ]),
}

# Wraith hand atlas: wrist points. Ore (2026-11-18): the first pass had the hands flipped, so *_L (screen-left) now
# uses row 2 and *_R row 1. The small hand drawn on each forearm is the normal hand; the big atlas hands only swap in
# as she gets close (foreshortening), drawn upright, in front, anchored at the elbow, with the forearm hidden.
ATLAS_WRISTS = {0: (176, 48), 1: (432, 300), 2: (858, 292), 3: (1172, 292), 4: (1592, 300),
                5: (140, 482), 6: (582, 702), 7: (924, 722), 8: (1232, 722), 9: (1592, 760)}
# Loom poses (Inspector-adjustable later): hide the forearm and place the hand in front, bigger.
#   (forearm_hidden, local x/y offset in units from the forearm joint, rotation deg, scale)
#   (forearm_hidden, x offset (outward), y offset, rotation, scale)
LOOM = {'reaching': (True, 0.2, 0.0, 0, 0.55), 'openGrasp': (True, 0.25, 0.1, 0, 0.7),
        'claw': (True, 0.3, 0.2, 0, 0.85), 'cameraGrab': (True, 0.35, 0.3, 0, 1.0)}


# ---------------------------------------------------------------------------
def components(sheet_img):
    a = sheet_img[..., 3]
    m = (a > 24).astype(np.uint8)
    md = cv2.dilate(m, np.ones((3, 3), np.uint8))
    n, lab, st, _ = cv2.connectedComponentsWithStats(md, 8)
    comps = []
    for i in range(1, n):
        x, y, w, h, area = st[i]
        if area < 300:
            continue
        comps.append(dict(label=i, x=int(x), y=int(y), w=int(w), h=int(h)))
    comps.sort(key=lambda c: (c['y'] // 100, c['x']))
    return comps, lab, m


def holes(mask):
    inv = (1 - mask).astype(np.uint8)
    n, hl, hs, hc = cv2.connectedComponentsWithStats(inv, 4)
    out = []
    H, W = mask.shape
    for i in range(1, n):
        x, y, w, h, area = hs[i]
        if 30 < area < 2500 and x > 0 and y > 0 and x + w < W and y + h < H and 0.6 < w / max(h, 1) < 1.6:
            out.append((float(hc[i][0]), float(hc[i][1])))
    return out


def part_mask(lab, comp, rect=None):
    m = (lab == comp['label'])
    if rect:
        r = np.zeros_like(m); r[rect[1]:rect[3], rect[0]:rect[2]] = True; m &= r
    return m


def band_centroid(alpha, which):
    ys, xs = np.nonzero(alpha > 128)
    if which == 'top':
        y0 = ys.min(); sel = ys <= y0 + 10
    else:
        y1 = ys.max(); sel = ys >= y1 - 10
    return float(xs[sel].mean()), float(ys[sel].mean())


def far_end(alpha_mask, pivot):
    ys, xs = np.nonzero(alpha_mask)
    d = np.hypot(xs - pivot[0], ys - pivot[1])
    sel = d >= np.percentile(d, 93)
    return float(xs[sel].mean()), float(ys[sel].mean())


def ang(vx, vy):  # Unity angle of a vector given in image coords (y down)
    return math.degrees(math.atan2(-vy, vx))


def apply_erase(rgba, ops, x0, y0):
    out = rgba.copy()
    H, W = out.shape[:2]
    yy, xx = np.mgrid[0:H, 0:W]
    for op in ops:
        if op[0] == 'rect':
            _, a, b, c, d = op
            out[max(0, int(b - y0)):max(0, int(d - y0)), max(0, int(a - x0)):max(0, int(c - x0)), 3] = 0
        elif op[0] in ('fill', 'fillsolid'):
            # cover a joint tab with real fabric copied from further inside the same piece
            _, cx, cy, r = op
            lx, ly = cx - x0, cy - y0
            near = ((xx - lx) ** 2 + (yy - ly) ** 2 < r * r)
            a = out[..., 3] > 128
            ys, xs = np.nonzero(a & ~near)
            dx, dy = xs.mean() - lx, ys.mean() - ly
            n = math.hypot(dx, dy) or 1
            ox, oy = int(round(dx / n * r * 2.2)), int(round(dy / n * r * 2.2))
            src = np.roll(np.roll(out, -oy, axis=0), -ox, axis=1)
            out[..., :3] = np.where(near[..., None], src[..., :3], out[..., :3])
            if op[0] == 'fillsolid':
                out[..., 3] = np.where(near, 255, out[..., 3])
            else:
                body = (a & ~near).astype(np.uint8)
                k = int(r * 1.6) | 1
                closed = cv2.morphologyEx(body, cv2.MORPH_CLOSE, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (k, k))) > 0
                out[..., 3] = np.where(near, np.where(closed, 255, 0), out[..., 3])
        elif op[0] in ('circle', 'tabcircle'):
            _, cx, cy, r = op
            near = (xx - (cx - x0)) ** 2 + (yy - (cy - y0)) ** 2 < r * r
            if op[0] == 'circle':
                out[near, 3] = 0
            else:  # only the pale wooden tab colour inside the circle
                rgb = out[..., :3].astype(int)
                mx, mn = rgb.max(2), rgb.min(2)
                tab = (mn > 150) & (mx - mn < 70)
                out[near & tab, 3] = 0
                # the hole ring left behind
                out[near & (out[..., 3] < 255), 3] = 0
    return out


def cut(sheet_rgba, mask, pad=4):
    ys, xs = np.nonzero(mask)
    x0, y0, x1, y1 = max(0, xs.min() - pad), max(0, ys.min() - pad), xs.max() + pad + 1, ys.max() + pad + 1
    rgba = sheet_rgba[y0:y1, x0:x1].copy()
    rgba[..., 3] = np.where(mask[y0:y1, x0:x1], rgba[..., 3], 0)
    return rgba, x0, y0


def main(src, out):
    os.makedirs(out, exist_ok=True)
    sheets = {}
    def sheet(name):
        if name not in sheets:
            img = np.array(Image.open(os.path.join(src, name + '.png')).convert('RGBA'))
            comps, lab, m = components(img)
            sheets[name] = dict(img=img, comps=comps, lab=lab, holes=holes(m))
        return sheets[name]

    atlas = sheet('wraith_hand_poses')
    manifest = dict(ppu=PPU, note='Generated by build_puppets.py. Unity: y up, degrees CCW, pivots normalised from bottom-left.', characters=[])

    for char, spec in SPEC.items():
        sh = sheet(spec['sheet'])
        cdir = os.path.join(out, char); os.makedirs(cdir, exist_ok=True)
        parts = {}
        for p in spec['parts']:
            parts[p['name']] = p
        info = {}
        # --- cut sprites and work out pivots / ends per part ---
        for p in spec['parts']:
            sprites = []
            if p['comp'] == 'atlas':
                for vi, ai in enumerate(p['atlas_hands']):
                    if ai is None:  # no sprite: the forearm's own small hand shows
                        sprites.append(dict(rgba=None, x0=0, y0=0, pivot=None, end=None, src=('none', -1), name=p['variant_names'][vi]))
                        continue
                    c = atlas['comps'][ai]
                    mask = part_mask(atlas['lab'], c)
                    rgba, x0, y0 = cut(atlas['img'], mask)
                    piv = ATLAS_WRISTS[ai]
                    end = far_end(mask, piv)
                    sprites.append(dict(rgba=rgba, x0=x0, y0=y0, pivot=piv, end=end, src=('wraith_hand_poses', ai), name=p['variant_names'][vi]))
            else:
                comp_ids = p.get('variants', [p['comp']])
                for vi, ci in enumerate(comp_ids):
                    c = sh['comps'][ci]
                    mask = part_mask(sh['lab'], c, p.get('rect'))
                    rgba, x0, y0 = cut(sh['img'], mask)
                    pv = p['pivot']
                    if 'variant_pivots' in p:
                        piv = p['variant_pivots'][vi]
                    elif pv == 'hole':
                        hs = [h for h in sh['holes'] if c['x'] <= h[0] <= c['x'] + c['w'] and c['y'] <= h[1] <= c['y'] + c['h']]
                        assert hs, (char, p['name'], 'no hole')
                        # head/leg tabs: the hole nearest the top for limbs hanging down, nearest bottom for heads
                        hs.sort(key=lambda h: h[1])
                        piv = hs[-1] if p.get('group') == 'head' else hs[0]
                        if p.get('group') in ('handL', 'handR') and len(hs) > 1:
                            piv = hs[0]
                        if p.get('group') in ('handL', 'handR') and vi == 1:  # open hands: tab is under the palm
                            piv = hs[-1]
                    elif pv in ('top', 'bottom'):
                        bx, by = band_centroid(rgba[..., 3], pv)
                        piv = (bx + x0, by + y0)
                    else:
                        piv = pv
                    end = p.get('end')
                    if end == 'auto' or (end is None and p.get('group') in ('handL', 'handR')):
                        end = far_end(mask, piv)
                    if p.get('erase') and vi == 0:
                        rgba = apply_erase(rgba, p['erase'], x0, y0)
                    if p.get('cut_below') is not None:
                        # drop everything below this row (sprite-local px, per variant): neck tabs on heads
                        cb = p['cut_below'][vi] if isinstance(p['cut_below'], (list, tuple)) else p['cut_below']
                        if cb == 'auto':  # first row (lower half) where the piece narrows to a tab
                            al = rgba[..., 3] > 40
                            wd = al.sum(1); mw = wd.max(); hh = len(wd)
                            cb = next((y for y in range(hh // 2, hh) if wd[y] < 0.45 * mw), hh) + 3
                        rgba = rgba.copy(); rgba[int(cb):, :, 3] = 0
                    name = p['variant_names'][vi] if 'variant_names' in p else p['name']
                    sprites.append(dict(rgba=rgba, x0=x0, y0=y0, pivot=piv, end=end, src=(spec['sheet'], ci), name=name))
            info[p['name']] = sprites

        # --- rest angles (world) ---
        world = {}
        for p in spec['parts']:
            s0 = info[p['name']][0]
            if s0['pivot'] is not None and s0['end'] is not None and p.get('side') is not None and p['name'] != 'torso' and not p['name'].startswith('leg'):
                vx, vy = s0['end'][0] - s0['pivot'][0], s0['end'][1] - s0['pivot'][1]
                side = p.get('side', 0); hang = p.get('hang', 0)
                desired = -90 + side * hang  # straight down, tilted outward (screen-left arm leans to -x)
                world[p['name']] = desired - ang(vx, vy)
            else:
                world[p['name']] = 0.0

        # --- manifest entries ---
        entries = []
        for p in spec['parts']:
            sprites = info[p['name']]
            parent = p.get('parent')
            if parent:
                ps = info[parent][0]
                at = p['attach']
                if isinstance(at, str) and at.startswith('end:'):
                    f = float(at.split(':')[1])
                    at = (ps['pivot'][0] + (ps['end'][0] - ps['pivot'][0]) * f, ps['pivot'][1] + (ps['end'][1] - ps['pivot'][1]) * f)
                elif parent == 'head' and spec['parts'][0]['name'] == 'torso':
                    # head-relative attach given in head-sprite-local pixels
                    hs0 = info['head'][0]
                    at = (hs0['x0'] + at[0], hs0['y0'] + at[1])
                lp = ((at[0] - ps['pivot'][0]) / PPU, -(at[1] - ps['pivot'][1]) / PPU)
                lr = world[p['name']] - world[parent]
            else:
                lp, lr = (0.0, 0.0), 0.0
            vlist = []
            for vi, s in enumerate(sprites):
                if s['rgba'] is None:
                    vlist.append(dict(name=s['name'], file='', pivot=[0.5, 0.5], size=[0, 0], source=dict(sheet='none', component=-1),
                                      rotation=0.0, offset=[0, 0], scale=1.0, hideParent=False, upright=False, anchorParent=False, sortingOrder=0))
                    continue
                fn = f"{p['name']}{'' if len(sprites) == 1 else '_' + s['name']}.png"
                Image.fromarray(s['rgba']).save(os.path.join(cdir, fn))
                h, w = s['rgba'].shape[:2]
                pn = ((s['pivot'][0] - s['x0']) / w, 1 - (s['pivot'][1] - s['y0']) / h)
                vrot = 0.0
                if vi > 0 and s['end'] is not None and sprites[0]['end'] is not None and sprites[0]['pivot'] is not None:
                    # align this variant's fingers with the base variant's
                    b = sprites[0]
                    vrot = ang(b['end'][0] - b['pivot'][0], b['end'][1] - b['pivot'][1]) - ang(s['end'][0] - s['pivot'][0], s['end'][1] - s['pivot'][1])
                    vrot = (vrot + 180) % 360 - 180
                v = dict(name=s['name'], file=f'{char}/{fn}', pivot=[round(pn[0], 4), round(pn[1], 4)],
                         size=[w, h], source=dict(sheet=s['src'][0], component=s['src'][1]),
                         rotation=round(vrot, 2), offset=[0, 0], scale=1.0, hideParent=False,
                         upright=False, anchorParent=False, sortingOrder=0)
                if char == 'Wraith' and p['comp'] == 'atlas':
                    hid, ox, oy, rr, sc = LOOM[s['name']]
                    side = p.get('side', 0)
                    v.update(offset=[ox * side, oy], scale=sc, hideParent=hid, rotation=rr,
                             upright=True, anchorParent=True, sortingOrder=40)
                vlist.append(v)
            entries.append(dict(name=p['name'], parent=parent or '', localPosition=[round(lp[0], 4), round(lp[1], 4)],
                                localRotation=round(lr, 2), order=p['order'], group=p.get('group') or '',
                                side=p.get('side', 0), sway=p.get('sway', 0), variants=vlist))
        manifest['characters'].append(dict(name=char, sheet=spec['sheet'], parts=entries))
        print(char, len(entries), 'parts')

    with open(os.path.join(out, 'puppet_manifest.json'), 'w') as f:
        json.dump(manifest, f, indent=1)


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2])
