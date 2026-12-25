# Draws the four pictures of the "Scare picture" area (DynamicIslands/scare/*.jpg) from nothing but numbers: every face is a
# height map built of smooth lumps, lit from below, on black. No photo, no downloaded picture, nobody's character.
#   python make_pictures.py [out folder] [mask spirit demon ghost ...]
# 1280 x 720, black at every edge (the game draws them on black, fitted to the screen's height), the face in the middle 4:3.
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

W, H, SS = 1280, 720, int(os.environ.get("SS", "2"))   # SS=1: a quick look
w, h = W * SS, H * SS
Y, X = np.mgrid[0:h, 0:w].astype(np.float32)
X = (X - w / 2) / (h / 2)          # -1.78 .. 1.78
Y = -(Y - h / 2) / (h / 2)         # -1 .. 1, up


def blur(a, r):
    """Gaussian blur, r in units of half the picture's height."""
    k = r * h / 2
    f = max(1, int(k / 6))         # (a wide blur is made small: the same to the eye, much faster)
    lo, hi = float(a.min()), float(a.max())
    if hi - lo < 1e-9:
        return a
    im = Image.fromarray(((a - lo) / (hi - lo)).astype(np.float32), mode="F")
    im = im.resize((w // f, h // f), Image.BILINEAR)
    b = np.asarray(im, dtype=np.float32)
    n = max(1, int(3 * k / f))
    g = np.exp(-0.5 * (np.arange(-n, n + 1) / max(k / f, 1e-3)) ** 2)
    g /= g.sum()
    b = np.apply_along_axis(lambda v: np.convolve(np.pad(v, n, mode="edge"), g, "valid"), 0, b)
    b = np.apply_along_axis(lambda v: np.convolve(np.pad(v, n, mode="edge"), g, "valid"), 1, b)
    b = np.asarray(Image.fromarray(b.astype(np.float32), mode="F").resize((w, h), Image.BICUBIC))
    return b * (hi - lo) + lo


def noise(seed, scale, octaves=5, sx=1.0, sy=1.0):
    """Smooth random field 0..1; scale = lumps over the picture's height."""
    rng = np.random.default_rng(seed)
    out = np.zeros((h, w), np.float32)
    amp, tot = 1.0, 0.0
    for o in range(octaves):
        ny = max(2, int(scale * sy * 2 ** o) + 2)
        nx = max(2, int(scale * sx * 2 ** o * w / h) + 2)
        if ny > h or nx > w:
            break
        g = Image.fromarray(rng.random((ny, nx)).astype(np.float32), mode="F").resize((w, h), Image.BICUBIC)
        out += amp * np.asarray(g)
        tot += amp
        amp *= 0.5
    out /= tot
    return np.clip((out - 0.5) * 1.6 + 0.5, 0, 1)


def step(a, b, v):
    t = np.clip((v - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def lump(cx, cy, a, b, turn=0.0, p=2.0, x=None, y=None):
    """1 in the middle, 0 at the rim of an ellipse, round."""
    x = X if x is None else x
    y = Y if y is None else y
    c, s = np.cos(np.radians(turn)), np.sin(np.radians(turn))
    u, v = (x - cx) * c + (y - cy) * s, -(x - cx) * s + (y - cy) * c
    d = (np.abs(u / a) ** p + np.abs(v / b) ** p)
    return np.sqrt(np.clip(1 - d, 0, 1))


def bump(cx, cy, a, b, turn=0.0, x=None, y=None):
    """A soft hill without a rim."""
    x = X if x is None else x
    y = Y if y is None else y
    c, s = np.cos(np.radians(turn)), np.sin(np.radians(turn))
    u, v = (x - cx) * c + (y - cy) * s, -(x - cx) * s + (y - cy) * c
    return np.exp(-((u / a) ** 2 + (v / b) ** 2))


def light(z, direction, bumpy=1.0):
    """How much light from a direction falls on the height map (0..1), and its shine."""
    gy, gx = np.gradient(z * bumpy * (h / 2))
    n = np.stack([-gx, gy, np.ones_like(z)], -1)
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    d = np.array(direction, np.float32)
    d /= np.linalg.norm(d)
    lam = np.clip(n @ d, 0, 1)
    half = d + np.array([0, 0, 1.0])
    half /= np.linalg.norm(half)
    return lam, np.clip(n @ half, 0, 1)


def paint(*layers):
    """Adds (amount, (r, g, b)) layers."""
    out = np.zeros((h, w, 3), np.float32)
    for a, c in layers:
        out += a[..., None] * np.array(c, np.float32)
    return out


def finish(rgb, name, out, grain=0.02, seed=5):
    """Soft roll-off, black edges, a little grain; saved small."""
    edge = step(1.74, 1.05, np.abs(X)) * step(1.0, 0.74, np.abs(Y))
    rgb = 1 - np.exp(-np.clip(rgb, 0, None) * 1.25)
    rgb *= edge[..., None]
    im = Image.fromarray((np.clip(rgb, 0, 1) * 255).astype(np.uint8)).resize((W, H), Image.LANCZOS)
    a = np.asarray(im).astype(np.float32)
    g = np.random.default_rng(seed).normal(0, 255 * grain, (H, W, 1))
    a = np.clip(a + g * np.clip(a.max(-1, keepdims=True) / 90.0, 0, 1), 0, 255)
    a[:2], a[-2:], a[:, :2], a[:, -2:] = 0, 0, 0, 0
    path = os.path.join(out, name + ".jpg")
    Image.fromarray(a.astype(np.uint8)).save(path, quality=82, optimize=True, progressive=False)
    print(name, os.path.getsize(path) // 1024, "KB")


def cracks(seed, starts, steps=60, size=0.02, wander=0.5):
    """Thin branching lines, as an image 0..1. starts = (x, y, angle, length factor)."""
    im = Image.new("L", (w, h), 0)
    d = ImageDraw.Draw(im)
    rng = np.random.default_rng(seed)
    todo = [(x, y, np.radians(a), l, 3.2) for x, y, a, l in starts]
    while todo:
        x, y, a, l, wd = todo.pop()
        for i in range(int(steps * l)):
            nx, ny = x + np.cos(a) * size, y + np.sin(a) * size
            t = wd * (1 - i / (steps * l)) + 0.8
            d.line([((x * h / 2) + w / 2, -y * h / 2 + h / 2), ((nx * h / 2) + w / 2, -ny * h / 2 + h / 2)], fill=255, width=max(1, int(t * SS / 2)))
            x, y = nx, ny
            a += rng.normal(0, wander)
            if rng.random() < 0.06 and l > 0.2:
                todo.append((x, y, a + rng.choice([-1, 1]) * rng.uniform(0.6, 1.2), l * 0.45, wd * 0.6))
    return np.asarray(im, np.float32) / 255


# ----------------------------------------------------------------------------------------------------------------------
def mask(out):
    """An old porcelain mask hanging in the dark: cracked, one piece gone, narrow smile, and something looking out."""
    t = 7.0                                        # (hangs a little askew)
    c, s = np.cos(np.radians(t)), np.sin(np.radians(t))
    x, y = X * c + Y * s, -X * s + Y * c
    L = lambda cx, cy, a, b, turn=0.0, p=2.0: lump(cx, cy, a, b, turn, p, x, y)
    B = lambda cx, cy, a, b, turn=0.0: bump(cx, cy, a, b, turn, x, y)
    jaw = 1 - 0.30 * step(0.0, -0.85, y)           # narrower towards the chin
    d = (np.abs(x / (0.56 * jaw)) ** 2.3 + np.abs((y - 0.02) / 0.80) ** 2.3)
    face = np.sqrt(np.clip(1 - d, 0, 1))
    z = 0.42 * face
    z += 0.07 * B(0, 0.42, 0.40, 0.18)             # forehead
    z += 0.10 * B(-0.27, -0.10, 0.13, 0.12) + 0.10 * B(0.27, -0.10, 0.13, 0.12)
    z += 0.13 * B(0, -0.02, 0.055, 0.20) + 0.08 * B(0, -0.15, 0.085, 0.06)
    z += 0.05 * (B(-0.23, 0.31, 0.17, 0.035, -12) + B(0.23, 0.31, 0.17, 0.035, 12))
    z += 0.07 * B(0, -0.62, 0.12, 0.09)
    z += 0.035 * (B(0, -0.33, 0.16, 0.03) + B(0, -0.43, 0.13, 0.035))
    z = blur(z, 0.008)
    # holes: two slanting eyes, a thin smile that goes too far up the cheeks
    def eye(cx, turn):
        c2, s2 = np.cos(np.radians(turn)), np.sin(np.radians(turn))
        u, v = (x - cx) * c2 + (y - 0.17) * s2, -(x - cx) * s2 + (y - 0.17) * c2
        lid = 0.075 * np.sqrt(np.clip(1 - (u / 0.155) ** 2, 0, 1))
        return step(0.006, -0.006, np.maximum(v - lid * 0.75, -v - lid)) * (np.abs(u) < 0.155)
    eyes = np.maximum(eye(-0.235, -14), eye(0.235, 14))
    curve = -0.40 + 0.62 * x ** 2 + 0.5 * np.abs(x) ** 3
    smile = step(0.004, -0.004, np.abs(y - curve) - 0.017 * np.sqrt(np.clip(1 - (x / 0.345) ** 2, 0, 1))) * (np.abs(x) < 0.345)
    holes = np.maximum(eyes, smile)
    # a shard is gone from the forehead's right side
    n1 = noise(31, 5, 3)
    shard = step(0.0, 0.02, (x - 0.16) * 0.9 + (y - 0.43) * 1.0 - 0.05 - 0.16 * (n1 - 0.5) - 0.30 * np.abs((x - 0.42) - (y - 0.55) * 0.3) * 0)
    shard *= step(0.0, 0.015, x - 0.13 - 0.10 * (n1 - 0.5) + 0.35 * (y - 0.75))
    shard *= step(0.30, 0.32, y)
    body = step(0.02, 0.10, face) * (1 - shard)
    body_soft = blur(body * (1 - holes), 0.004)
    cr = cracks(11, [(0.13, 0.40, 205, 0.55), (0.30, 0.34, 262, 0.62), (-0.40, 0.52, -60, 0.45), (-0.16, -0.74, 98, 0.40), (0.42, -0.30, 170, 0.30)], wander=0.33)
    cr *= body
    z = z - 0.012 * blur(cr, 0.004) - 0.05 * blur(holes, 0.018) - 0.05 * blur(shard, 0.012)
    rough = noise(7, 60, 3)
    z += 0.0016 * rough
    lam, sh = light(z, (-0.25, -0.75, 0.55))
    rim, rsh = light(z, (0.95, 0.35, 0.25))
    ao = 1 - 0.75 * blur(holes, 0.035)
    dirt = 0.55 + 0.45 * step(0.25, 0.75, noise(3, 4, 5))
    dirt *= 1 - 0.45 * step(0.35, 0.9, noise(13, 9, 5, 2.2, 0.5)) * step(0.35, -0.6, y)
    col = paint((lam * 0.95 * ao * dirt, (1.00, 0.90, 0.72)), (sh ** 38 * 0.55 * ao, (1, 0.95, 0.85)), (rim * 0.20 * ao, (0.45, 0.62, 0.85)))
    col *= (body_soft * (1 - 0.88 * cr))[..., None]
    # old paint: faded red lips, and the glaze worn grey in a thin line under each eye
    lips = step(0.030, 0.010, np.abs(y - curve)) * (np.abs(x) < 0.30) * step(0.32, 0.12, np.abs(x)) * body * (1 - smile)
    col *= 1 - lips[..., None] * np.array([0.25, 0.72, 0.75]) * 0.9
    tears = (np.exp(-((np.abs(x) - 0.235 - 0.02 * np.sin(y * 9)) / 0.007) ** 2) * step(-0.34, -0.05, y) * step(0.10, 0.06, y)) * body
    col *= 1 - tears[..., None] * np.array([0.8, 0.75, 0.68]) * 0.75
    # what looks out: two wet glints, not quite level
    for gx, gy, r, k in ((-0.205, 0.165, 0.021, 1.0), (0.262, 0.172, 0.018, 0.85)):
        g = np.exp(-(((x - gx) ** 2 + (y - gy) ** 2) / r ** 2)) * eyes
        halo = np.exp(-(((x - gx) ** 2 + (y - gy) ** 2) / (r * 2.6) ** 2)) * eyes
        col += paint((g * 1.6 * k, (1.0, 0.93, 0.75)), (halo * 0.25 * k, (0.9, 0.35, 0.12)))
    # the strings it hangs in, and a breath of dust behind
    back = noise(21, 3, 5) * np.exp(-((X / 0.95) ** 2 + (Y / 0.9) ** 2) * 1.6) * 0.05
    col += paint((back * (1 - body), (0.55, 0.6, 0.75)))
    finish(col, "mask", out)


# ----------------------------------------------------------------------------------------------------------------------
def spirit(out):
    """A shape of black smoke bending down over you: only its eyes and the long hands are clear."""
    K = 1.30                                       # (how near it stands)
    XX, YY = X / K, (Y + 0.10) / K
    n1, n2, n3 = noise(41, 2.4, 6), noise(42, 2.4, 6), noise(43, 7, 5)
    x = XX + 0.34 * (n1 - 0.5) * step(0.45, -0.7, YY) + 0.05 * (n3 - 0.5)
    y = YY + 0.16 * (n2 - 0.5)
    # the pale fog behind it, brightest round the head
    fog = np.exp(-((X / 1.00) ** 2 + ((Y - 0.20) / 0.78) ** 2) * 1.2) * (0.35 + 0.85 * noise(44, 2.2, 6, 0.8, 1.2))
    fog *= 0.55 + 0.75 * noise(45, 3, 6, 3.0, 0.45)
    # the body: head, neck, shoulders, a torn cloak - its rim frays into smoke
    fray = noise(46, 5, 6, 2.0, 0.6) - 0.5
    fine = noise(49, 13, 5, 2.4, 0.5) - 0.5
    hd = 1 - (((x - 0.02) / (0.200 - 0.05 * step(0.40, 0.12, y))) ** 2 + ((y - 0.36) / 0.31) ** 2)
    neck = 1 - ((x / 0.10) ** 2 + ((y - 0.08) / 0.20) ** 2)
    sh_w = 0.12 + 0.62 * step(0.20, -0.30, y) + 0.10 * step(-0.2, -1.0, y)
    cloak = np.minimum((sh_w - np.abs(x)) / 0.16, (0.15 - y) / 0.12)
    body = np.maximum(np.maximum(hd * 1.7, neck * 1.6), cloak)
    m = step(-0.25, 0.40, body + 0.75 * fray + 0.65 * fine)
    wisps = step(0.46, 0.80, noise(47, 3.2, 6, 2.6, 0.55)) * np.exp(-((XX / 0.62) ** 2 + ((YY - 0.30) / 0.55) ** 2)) * 0.9
    dark = np.clip(m + wisps * (1 - m), 0, 1)
    col = paint((fog * 0.66 * (1 - dark), (0.50, 0.62, 0.74)))
    # its face shows only where its own eyes light it: sockets, cheekbones, a mouth hanging far too low
    eyes = ((-0.066, 0.372, 0.0150), (0.108, 0.360, 0.0160))
    head = np.sqrt(np.clip(hd, 0, 1))
    B = lambda cx, cy, a, b, turn=0.0: bump(cx, cy, a, b, turn, XX, YY)
    z = 0.22 * head + 0.05 * (B(-0.100, 0.255, 0.045, 0.040, 20) + B(0.135, 0.248, 0.045, 0.040, -20)) + 0.05 * B(0.020, 0.300, 0.018, 0.070)
    z += 0.05 * (B(-0.070, 0.430, 0.075, 0.022, -14) + B(0.112, 0.420, 0.075, 0.022, 14))
    gape = np.clip(1 - (((XX - 0.024) / 0.044) ** 2 + ((YY - 0.105) / 0.092) ** 2), 0, 1)
    z -= 0.06 * np.sqrt(gape)
    z = blur(z, 0.006) + 0.006 * n3
    lam, _ = light(z, (0.05, 0.55, 0.50))
    low, _ = light(z, (0.0, -0.8, 0.4))
    near = sum(np.exp(-(((XX - ex) / 0.105) ** 2 + ((YY - ey) / 0.135) ** 2)) for ex, ey, r in eyes)
    face = (lam * 0.55 + low * 0.35) * near * step(0.1, 0.5, head) * (1 - 0.96 * step(0.02, 0.30, gape))
    col += paint((face * 0.34 * (0.6 + 0.6 * n3), (0.50, 0.74, 0.95)))
    # hands: long thin fingers coming out of the smoke at both sides, towards you
    im = Image.new("L", (w, h), 0)
    d = ImageDraw.Draw(im)
    def limb(pts, r0, r1):
        n = 60
        pts = np.array(pts, float)
        seg = np.linspace(0, len(pts) - 1, n * (len(pts) - 1))
        px = np.interp(seg, range(len(pts)), pts[:, 0])
        py = np.interp(seg, range(len(pts)), pts[:, 1])
        k = np.ones(25) / 25
        px = np.convolve(np.pad(px, 12, mode="edge"), k, "valid")
        py = np.convolve(np.pad(py, 12, mode="edge"), k, "valid")
        joint = len(pts) - 1
        for i in range(len(px)):
            f = i / (len(px) - 1)
            r = (r0 + (r1 - r0) * f) * (1 + 0.22 * np.cos(f * joint * np.pi) ** 10)
            cx, cy = px[i] * h / 2 + w / 2, -py[i] * h / 2 + h / 2
            d.ellipse([cx - r * h / 2, cy - r * h / 2, cx + r * h / 2, cy + r * h / 2], fill=255)
    for sgn, ox, oy in ((-1, -0.62, -0.17), (1, 0.70, -0.10)):
        limb([(ox - sgn * 0.20, oy + 0.42), (ox - sgn * 0.09, oy + 0.20), (ox, oy)], 0.050, 0.046)
        limb([(ox, oy + 0.02), (ox + sgn * 0.015, oy - 0.10)], 0.058, 0.066)
        for a, l in ((-150, 0.27), (-116, 0.45), (-97, 0.52), (-79, 0.48), (-58, 0.36)):
            a = np.radians(a if sgn > 0 else -180 - a)
            bx, by = ox + sgn * 0.012 + 0.052 * np.cos(a), oy - 0.09 + 0.050 * np.sin(a)
            limb([(bx, by), (bx + l * 0.40 * np.cos(a), by + l * 0.38 * np.sin(a)),
                  (bx + l * 0.62 * np.cos(a) - sgn * 0.015, by + l * 0.70 * np.sin(a)), (bx + l * 0.66 * np.cos(a) - sgn * 0.045, by + l * np.sin(a))], 0.0185, 0.0045)
    hand = np.asarray(im, np.float32) / 255
    solid = step(0.26, 0.02, Y - np.where(X < 0, -0.17, -0.10) + 0.25 * fray)      # (the arm is smoke again above the wrist)
    hs = blur(hand, 0.003) * solid
    hz = blur(hand, 0.012) * 0.10 + 0.005 * n3
    hl, _ = light(hz, (0.0, 0.70, 0.40))
    hr, _ = light(hz, (0.0, -0.75, 0.30))
    behind = np.exp(-((np.abs(X) - 0.67) / 0.36) ** 2 - ((Y + 0.42) / 0.40) ** 2) * (0.4 + 0.7 * noise(48, 2.5, 5)) * 0.42
    col += paint((behind * (1 - 0.6 * dark), (0.40, 0.53, 0.66)))
    col *= (1 - 0.96 * hs)[..., None]
    col += paint((hl * hs * 0.17, (0.50, 0.68, 0.85)), (hr * hs * 0.05, (0.5, 0.6, 0.7)))
    # the eyes: small, white, too bright, burning into the smoke
    for ex, ey, r in eyes:
        q = ((XX - ex) / 1.45) ** 2 + (YY - ey) ** 2
        col += paint((np.exp(-q / r ** 2) * 3.2, (0.95, 1.0, 1.0)), (np.exp(-q / (r * 3.0) ** 2) * 0.45, (0.55, 0.80, 1.0)), (np.exp(-q / (r * 9) ** 2) * 0.12, (0.45, 0.70, 1.0)))
    finish(col, "spirit", out)


# ----------------------------------------------------------------------------------------------------------------------
def demon(out):
    """A horned face of burnt stone, lit by the fire in its own throat."""
    ax = np.abs(X)
    n1, n3 = noise(61, 4, 5), noise(62, 16, 5)
    x = X + 0.03 * (n1 - 0.5)
    ax = np.abs(x)
    y = Y
    jaw = 1 - 0.36 * step(0.05, -0.75, y) + 0.06 * bump(0, -0.05, 9, 0.16)
    d = (ax / (0.50 * jaw)) ** 2.4 + np.abs((y + 0.04) / 0.72) ** 2.6
    face = np.sqrt(np.clip(1 - d, 0, 1))
    A = lambda cx, cy, a, b, turn=0.0: bump(cx, cy, a, b, turn, ax, y)
    z = 0.44 * face
    z += 0.17 * A(0.20, 0.235, 0.17, 0.060, 24)        # heavy brows, down to the nose
    z -= 0.17 * A(0.20, 0.10, 0.105, 0.050, 20)        # eye pits
    z += 0.13 * A(0.31, -0.06, 0.12, 0.075, 28)        # cheekbones
    z -= 0.10 * A(0.27, -0.27, 0.075, 0.13, -12)       # hollow cheeks
    z += 0.15 * A(0, 0.02, 0.055, 0.17) + 0.10 * A(0.045, -0.115, 0.050, 0.040)
    z -= 0.09 * A(0.036, -0.145, 0.020, 0.018)
    z += 0.09 * A(0, -0.66, 0.11, 0.08) + 0.05 * A(0, 0.36, 0.03, 0.16)
    for k in range(3):                                 # furrows over the brow
        z += 0.022 * np.exp(-((y - 0.37 - 0.085 * k - 0.28 * ax) / 0.018) ** 2) * step(0.42, 0.10, ax)
    z = blur(z, 0.006)
    # horns: two long curves up and out, ringed
    horn = np.zeros((h, w), np.float32)
    ring = np.zeros((h, w), np.float32)
    ts = np.linspace(0, 1, 90)
    for t in ts:
        hx = 0.255 + 0.44 * np.sin(t * 1.75) ** 1.15
        hy = 0.43 + 0.42 * t ** 1.05 - 0.05 * np.sin(t * 3.1)
        r = 0.112 * (1 - t) ** 0.72 + 0.006
        q = np.sqrt(np.clip(1 - (((X if False else ax) - hx) ** 2 + (y - hy) ** 2) / r ** 2, 0, 1)) * r
        better = q > horn
        ring = np.where(better, t, ring)
        horn = np.maximum(horn, q)
    hz = horn * 1.6 + 0.010 * np.sin(ring * 95) * (horn > 0.004)
    isHorn = step(0.004, 0.02, horn) * step(0.02, 0.10, np.maximum(0.12 - z * 0.25, 0) + horn)
    zz = np.maximum(z, hz + 0.02 * (horn > 0))
    rock = 0.012 * n3 + 0.020 * (noise(63, 9, 5) - 0.5)
    zz = zz + rock * (0.4 + face)
    body = np.clip(step(0.03, 0.16, face) + step(0.004, 0.014, horn), 0, 1)
    # mouth: wide, open, with teeth
    top = -0.285 + 0.34 * ax ** 1.6
    bot = -0.525 + 2.30 * ax ** 1.9
    mw = 0.330
    inside = step(0.0, 0.012, top - y) * step(0.0, 0.012, y - bot) * (ax < mw + 0.05)
    teeth = np.zeros_like(X)
    tz = np.zeros_like(X)
    rng = np.random.default_rng(9)
    for row in (0, 1):
        cx = -0.29
        while cx < 0.29:
            wd = 0.030 + 0.012 * rng.random()
            fang = 0.17 < abs(cx) < 0.215 if row == 0 else 0.12 < abs(cx) < 0.16
            ln = (0.150 if fang else 0.070 + 0.03 * rng.random()) * (1 if row == 0 else 0.85) * (1 - 3.2 * abs(cx) ** 1.6)
            base = (-0.285 + 0.34 * abs(cx) ** 1.6 + 0.015) if row == 0 else (-0.525 + 2.30 * abs(cx) ** 1.9 - 0.012)
            s = (base - y) / ln if row == 0 else (y - base) / ln
            lean = (X - cx - 0.012 * s * np.sign(cx))
            half = wd * 0.62 * np.sqrt(np.clip(1 - s, 0, 1))
            t = step(0.004, -0.004, np.abs(lean) - half) * (s > 0) * (s < 1)
            teeth = np.maximum(teeth, t)
            tz = np.maximum(tz, t * np.sqrt(np.clip(1 - (lean / np.maximum(half, 1e-4)) ** 2, 0, 1)) * 0.022)
            cx += wd * 1.12
    teeth *= step(0.05, 0.16, face)
    gap = inside * (1 - teeth) * step(0.05, 0.16, face)
    zz = zz - 0.06 * blur(inside, 0.016) * (1 - inside)
    lam, sh = light(zz, (0.0, -0.80, 0.42))
    side, _ = light(zz, (-0.85, 0.45, 0.25))
    ao = 1 - 0.6 * blur(A(0.20, 0.10, 0.09, 0.045, 20), 0.02)
    near = np.exp(-((X / 0.60) ** 2 + ((Y + 0.40) / 0.62) ** 2))
    skin = 0.55 + 0.6 * noise(64, 11, 5)
    col = paint((lam * skin * ao * (0.10 + 1.05 * near), (1.00, 0.25, 0.07)), (sh ** 26 * 0.30 * near, (1.0, 0.55, 0.22)), (side * 0.16 * skin * ao, (0.40, 0.46, 0.66)),
                (lam * step(0.004, 0.02, horn) * 0.16 * (1 - near) * (0.6 + 0.4 * np.sin(ring * 95)), (0.9, 0.42, 0.22)))
    # glowing cracks in the skin
    cr = cracks(23, [(0.30, 0.30, 60, 0.28), (-0.33, 0.25, 130, 0.30), (0.36, -0.12, -75, 0.42), (-0.34, -0.16, -110, 0.40), (0.02, 0.62, -85, 0.22)], wander=0.42) * step(0.10, 0.25, face)
    col += paint((cr * 0.9, (1.0, 0.33, 0.05)), (blur(cr, 0.012) * 0.8, (0.9, 0.16, 0.02)))
    col *= (body * (1 - 0.0 * gap))[..., None]
    # the throat's fire, darker at the lips; teeth stand black-brown against it
    fire = np.exp(-((X / 0.22) ** 2 + ((Y + 0.42) / 0.11) ** 2)) * (0.55 + 0.8 * noise(65, 10, 5, 1.6, 0.7))
    col = col * (1 - np.maximum(gap, teeth))[..., None] + paint((gap * fire * 1.7, (1.0, 0.42, 0.06)), (gap * 0.05, (0.8, 0.1, 0.02)))
    tl, ts2 = light(tz, (0.1, 0.5, 0.6))
    col += paint((teeth * (0.10 + 0.32 * tl), (0.92, 0.70, 0.42)))
    col += paint((blur(gap * fire, 0.06) * 0.35, (1.0, 0.30, 0.05)))
    # eyes: burning slits deep under the brow
    c2, s2 = np.cos(np.radians(22)), np.sin(np.radians(22))
    u, v = (ax - 0.195) * c2 + (y - 0.118) * s2, -(ax - 0.195) * s2 + (y - 0.118) * c2
    lid = 0.036 * np.sqrt(np.clip(1 - (u / 0.088) ** 2, 0, 1))
    eye = step(0.004, -0.004, np.abs(v + 0.004) - lid) * (np.abs(u) < 0.088)
    iris = np.exp(-((u / 0.050) ** 2 + (v / 0.045) ** 2))
    slit = np.exp(-(u / 0.0085) ** 2) * step(0.034, 0.026, np.abs(v))
    col = col * (1 - eye)[..., None] + paint((eye * (0.25 + 1.6 * iris) * (1 - 0.96 * slit), (1.0, 0.62, 0.10)))
    col += paint((blur(eye * (1 - eye * 0), 0.030) * 0.55, (1.0, 0.36, 0.04)))
    # embers and smoke round it
    rng = np.random.default_rng(77)
    im = Image.new("L", (w, h), 0)
    dr = ImageDraw.Draw(im)
    for _ in range(90):
        ex, ey = rng.normal(0, 0.62), rng.uniform(-0.9, 0.9)
        r = rng.uniform(0.0015, 0.0050) * h / 2
        px, py = ex * h / 2 + w / 2, -ey * h / 2 + h / 2
        dr.ellipse([px - r, py - r * 1.5, px + r, py + r * 1.5], fill=int(rng.uniform(90, 255)))
    em = np.asarray(im, np.float32) / 255 * (1 - step(0.1, 0.4, face))
    smoke = noise(66, 2.5, 6) ** 2 * np.exp(-((X / 1.0) ** 2 + ((Y + 0.2) / 0.9) ** 2) * 1.5) * (1 - body)
    col += paint((em * 1.1, (1.0, 0.45, 0.08)), (blur(em, 0.010) * 1.2, (1.0, 0.25, 0.03)), (smoke * 0.16, (0.75, 0.20, 0.08)))
    finish(col, "demon", out)


# ----------------------------------------------------------------------------------------------------------------------
def ghost(out):
    """A drowned pale face coming at you out of black water: hollow eyes, a mouth half open, hair that drifts."""
    n1 = noise(81, 2.2, 5)
    t = -9.0                                           # (the head hangs to one side)
    c, s = np.cos(np.radians(t)), np.sin(np.radians(t))
    K = 1.72                                           # (how near it is)
    hx, hy = (X + 0.02) / K, (Y - 0.10) / K
    x, y = hx * c + hy * s, -hx * s + hy * c
    x = x + 0.006 * np.sin(y * 21 + 5 * n1)            # (as seen through moving water)
    B = lambda cx, cy, a, b, turn=0.0: bump(cx, cy, a, b, turn, x, y)
    two = lambda cx, cy, a, b, turn=0.0: B(-cx, cy, a, b, -turn) + B(cx, cy, a, b, turn)
    jaw = 1 - 0.36 * step(0.00, -0.40, y)
    d = np.abs(x / (0.235 * jaw)) ** 2.2 + np.abs((y + 0.01) / 0.375) ** 2.2
    face = np.sqrt(np.clip(1 - d, 0, 1))
    z = 0.21 * face + 0.030 * B(0, 0.20, 0.15, 0.09)
    z += 0.034 * two(0.095, 0.115, 0.070, 0.022, -10)  # brow bones
    z -= 0.110 * two(0.088, 0.045, 0.054, 0.050)       # deep sockets
    z += 0.052 * two(0.128, -0.040, 0.050, 0.030, 24)  # cheekbones
    z -= 0.046 * two(0.118, -0.150, 0.036, 0.075, -14) # sunken cheeks
    z += 0.056 * B(0, 0.000, 0.019, 0.090) + 0.026 * B(0, -0.068, 0.030, 0.020) - 0.03 * two(0.013, -0.082, 0.008, 0.007)
    z += 0.014 * B(0, -0.135, 0.050, 0.016) + 0.016 * B(0, -0.262, 0.044, 0.018) + 0.034 * B(0, -0.320, 0.046, 0.030)
    z = blur(z, 0.007)
    lam, sh = light(z, (0.30, -0.42, 0.62))
    top, _ = light(z, (-0.55, 0.65, 0.35))
    sock = step(0.22, 0.72, two(0.088, 0.047, 0.050, 0.046))
    mw = 0.036 + 0.010 * np.sin(np.clip((y + 0.255) / 0.115, 0, 1) * np.pi)
    mouth = 1 - ((x - 0.002) / mw) ** 2 - np.abs((y + 0.197) / 0.056) ** 2.4
    mouth = step(-0.10, 0.28, mouth)
    veins = cracks(51, [(-0.34, 0.62, -50, 0.40), (0.24, 0.52, -100, 0.32), (0.34, 0.02, -100, 0.30), (-0.42, 0.10, -70, 0.30)], wander=0.45)
    mott = (0.50 + 0.65 * noise(83, 6, 5)) * (0.72 + 0.45 * noise(89, 26, 4))
    f = step(0.05, 0.42, face)
    skin = paint((lam * 0.95 * mott, (0.72, 0.92, 0.95)), (top * 0.22 * mott, (0.30, 0.66, 0.78)), (sh ** 34 * 0.14, (0.9, 1, 1)))
    shade = np.clip(blur(two(0.088, 0.045, 0.066, 0.060), 0.01), 0, 1)
    skin *= (1 - 0.62 * shade)[..., None]
    skin *= (1 - 0.985 * np.maximum(blur(sock, 0.010), blur(mouth, 0.006)))[..., None]
    skin *= (1 - 0.38 * blur(veins, 0.0025))[..., None]
    # hair: parted in the middle, down past the face in long locks, the ends lifted by the water
    def locks(seed, n, spread, bright):
        im = Image.new("L", (w, h), 0)
        dr = ImageDraw.Draw(im)
        rng = np.random.default_rng(seed)
        lock = rng.normal(0, 1, (40, 3))
        order = rng.permutation(n)
        for i in order:
            u = i / n
            sgn = -1 if i % 2 else 1
            g = lock[int(u * 19.99) + (20 if sgn > 0 else 0)]          # (hairs of one lock go the same way)
            a = np.radians(90 - sgn * (3 + 82 * u ** 0.9))
            px0, py0 = 0.232 * np.cos(a), 0.372 * np.sin(a) - 0.01
            px, py = (px0 * c - py0 * s) * K - 0.02, (px0 * s + py0 * c) * K + 0.10
            ang = np.radians(-90) + sgn * np.radians(62 * (1 - u) + 12) + rng.normal(0, 0.05)
            goal = np.radians(-90) + sgn * np.radians(spread * (0.35 + 0.65 * u) + 9 * g[0])
            ln = 1.25 + 0.30 * g[1] + rng.uniform(-0.2, 0.2)
            ph, wl = g[2] * 2 + rng.normal(0, 0.18), 5.2 + 0.8 * g[0]
            pts = []
            for k in range(80):
                pts.append((px * h / 2 + w / 2, -py * h / 2 + h / 2))
                q = k / 80
                sp = max(ln, 0.5) / 80
                aa = ang + 0.42 * q * np.sin(q * wl + ph) + sgn * 0.75 * q ** 2.6
                px += np.cos(aa) * sp
                py += np.sin(aa) * sp
                ang += (goal - ang) * 0.055
            b0 = rng.uniform(0.25, 1.0) * bright
            for k in range(0, 79, 3):                                  # (each hair fades out towards its end)
                dr.line(pts[k:k + 4], fill=int(255 * b0 * (1 - (k / 80) ** 1.6)), width=max(1, SS))
        return np.asarray(im, np.float32) / 255
    hair = locks(8, 1500, 20, 0.75)
    far = blur(locks(9, 700, 44, 0.8), 0.010)
    mass = np.clip(blur(hair, 0.020) * 2.6, 0, 1)                      # (between the hairs it is black)
    sheen = 0.35 + 0.9 * np.exp(-(((Y - 0.45) / 0.20) ** 2)) + 0.45 * np.exp(-(((Y + 0.25) / 0.25) ** 2)) * noise(88, 5, 3)
    # neck, and a thin shift dissolving in the water
    fold = noise(84, 5, 5, 3.2, 0.40)
    nk = step(0.15, 0.09, np.abs(X + 0.075) + 0.02 * np.sin(Y * 9)) * step(-0.36, -0.56, Y)
    cloth_w = 0.18 + 0.75 * step(-0.55, -0.98, Y)
    cloth = step(0.06, -0.10, np.abs(X + 0.07) - cloth_w) * step(-0.60, -0.74, Y + 0.10 * np.abs(X)) * (0.18 + 0.75 * fold ** 1.6)
    glow = np.exp(-(((X + 0.02) / 0.80) ** 2 + ((Y - 0.02) / 0.85) ** 2) * 1.5) * (0.25 + 0.95 * noise(87, 2.2, 6)) * 0.20
    col = paint((glow, (0.18, 0.52, 0.60)), (far * 0.24, (0.36, 0.62, 0.70)))
    under = paint((nk * 0.24 * mott, (0.55, 0.80, 0.85)), (cloth * 0.30, (0.50, 0.76, 0.82)))
    a = np.maximum(nk, step(0.0, 0.3, cloth))[..., None]
    col = col * (1 - 0.8 * a) + under
    col = col * (1 - f)[..., None] + skin * f[..., None]
    col *= (1 - 0.90 * mass)[..., None]
    col += paint((hair * sheen * 0.50, (0.34, 0.56, 0.64)))
    # it is not quite there: the face smears upwards, and the dark shows through it
    lift = np.zeros_like(col)
    for k in range(1, 9):
        lift += np.roll(col, -int(k * 0.022 * h / 2), axis=0) * (1 - k / 9)
    col = col * 0.92 + lift * 0.050
    col *= (0.72 + 0.45 * noise(90, 3, 4, 0.5, 3.0))[..., None]
    # deep in the sockets something still looks at you
    for ex, k in ((-0.084, 1.0), (0.090, 0.8)):
        q = ((x - ex) ** 2 + (y - 0.040) ** 2)
        col += paint((np.exp(-q / 0.0050 ** 2) * 1.5 * k, (0.8, 1.0, 1.0)), (np.exp(-q / 0.016 ** 2) * 0.20 * k, (0.3, 0.85, 1.0)))
    finish(col, "ghost", out)


if __name__ == "__main__":
    here = os.path.dirname(os.path.abspath(__file__))
    folder = sys.argv[1] if len(sys.argv) > 1 else os.path.join(here, "..", "..", "DynamicIslands", "scare")
    os.makedirs(folder, exist_ok=True)
    which = sys.argv[2:] or ["mask", "spirit", "demon", "ghost"]
    for name in which:
        globals()[name](folder)
