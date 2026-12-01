"""Render puppets from puppet_manifest.json the way Unity will assemble them (for checking rigs)."""
import json, math, os, sys
import numpy as np
from PIL import Image

def mat(tx, ty, deg, s=1.0):
    r = math.radians(deg); c, sn = math.cos(r) * s, math.sin(r) * s
    return np.array([[c, -sn, tx], [sn, c, ty], [0, 0, 1]])

def render(root, char, pose=None, bg=(60, 100, 60, 255), scale=60, size=(1100, 1000)):
    pose = pose or {}
    man = json.load(open(os.path.join(root, 'puppet_manifest.json')))
    ppu = man['ppu']
    parts = {p['name']: p for p in next(c for c in man['characters'] if c['name']==char)['parts']}
    world = {}
    def W(name):
        if name in world: return world[name]
        p = parts[name]
        extra = pose.get('rot', {}).get(name, 0)
        local = mat(p['localPosition'][0], p['localPosition'][1], p['localRotation'] + extra)
        world[name] = (W(p['parent']) if p['parent'] else np.eye(3)) @ local
        return world[name]
    canvas = Image.new('RGBA', size, bg)
    hidden = set()
    draws = []
    for name, p in parts.items():
        vi = pose.get('variant', {}).get(p['group'] or name, 0)
        vi = min(vi, len(p['variants']) - 1)
        v = p['variants'][vi]
        if v.get('hideParent') and p['parent']:
            hidden.add(p['parent'])
        draws.append((p['order'], name, v))
    for order, name, v in sorted(draws, key=lambda d: (d[2].get('sortingOrder') or d[0])):
        if name in hidden or not v['file']: continue
        if v.get('upright'):
            base = W(parts[name]['parent']) if v.get('anchorParent') else W(name)
            M = mat(base[0, 2] + v['offset'][0], base[1, 2] + v['offset'][1], v['rotation'], v['scale'])
        else:
            M = W(name) @ mat(v['offset'][0], v['offset'][1], v['rotation'], v['scale'])
        img = Image.open(os.path.join(root, v['file'])).convert('RGBA')
        w, h = img.size
        px, py = v['pivot'][0] * w, (1 - v['pivot'][1]) * h   # pivot in image pixels (y down)
        # world (units, y up) -> canvas pixels: x*scale + cx, -y*scale + cy
        cx, cy = size[0] / 2, size[1] * 0.42
        # map image pixel (u,v) -> local units: ((u-px)/ppu, -(v-py)/ppu) -> world via M -> canvas
        A = np.array([[1 / ppu, 0, -px / ppu], [0, -1 / ppu, py / ppu], [0, 0, 1]])
        C = np.array([[scale, 0, cx], [0, -scale, cy], [0, 0, 1]])
        T = C @ M @ A   # image -> canvas
        Ti = np.linalg.inv(T)
        canvas.alpha_composite(img.transform(size, Image.AFFINE, tuple(Ti[:2].flatten()), resample=Image.BICUBIC))
    return canvas

if __name__ == '__main__':
    root = sys.argv[1]
    out = sys.argv[2]
    chars = sys.argv[3].split(',')
    for ch in chars:
        tiles = []
        reach_rot = {'upperArm_L': -100, 'upperArm_R': 100, 'forearm_L': -25, 'forearm_R': 25}
        tiles.append(render(root, ch))
        tiles.append(render(root, ch, dict(rot=reach_rot, variant={'head': 2, 'handL': 1, 'handR': 1})))
        if ch == 'Wraith':
            tiles.append(render(root, ch, dict(rot={'upperArm_L': -40, 'upperArm_R': 40}, variant={'head': 3, 'handL': 4, 'handR': 4})))
        sheet = Image.new('RGB', (sum(t.width for t in tiles), tiles[0].height))
        x = 0
        for t in tiles:
            sheet.paste(t.convert('RGB'), (x, 0)); x += t.width
        sheet.resize((sheet.width // 2, sheet.height // 2)).save(os.path.join(out, f'prev_{ch}.jpg'))
        print('wrote', ch)
