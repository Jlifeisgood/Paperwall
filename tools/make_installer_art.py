# Pictures of the installer, drawn from scratch: a seamless loop of moving light and the program icon.  python tools/make_installer_art.py
import numpy as np, os
from PIL import Image, ImageDraw
ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'); W, H, N = 720, 440, 90
y, x = np.mgrid[0:H, 0:W].astype(np.float32); u, v = x/W, y/H; asp = W/H; R = np.random.default_rng(3); grain = R.standard_normal((H, W, 1)).astype(np.float32)
P = [((1.0, .55, .30), .22, .30, .16, .12, 1, 0.0, .50), ((.62, .20, .85), .74, .28, .14, .16, -1, 1.3, .60), ((.95, .28, .50), .50, .72, .22, .10, 1, 2.6, .50), ((.22, .20, .85), .86, .82, .12, .14, -1, 4.0, .60), ((.40, .16, .70), .10, .86, .12, .12, 1, 5.0, .55)]
for i in range(N):
    t = 2*np.pi*i/N; a = u + .035*np.sin(v*5.3+t) + .018*np.sin(v*11-t+u*3); b = v + .035*np.cos(u*4.7-t); c = np.zeros((H, W, 3), np.float32) + np.array((.030, .022, .055), np.float32)
    for col, cx, cy, rx, ry, d, ph, s in P:
        g = np.exp(-(((a-cx-rx*np.cos(d*t+ph))*asp)**2 + (b-cy-ry*np.sin(d*t+ph))**2)/(s*s*.32)); c += np.array(col, np.float32)*(g*.42)[..., None]
    c *= (1.0-.62*np.clip(np.hypot((u-.5)*1.25, v-.5)/.75, 0, 1)**1.6)[..., None]*.80   # quiet edges and a darker middle: text lies on it
    c *= (1-.42*np.exp(-(((u-.5)*asp)**2+(v-.55)**2)/.16))[..., None]
    e = np.minimum(np.minimum(u, 1-u)*asp, np.minimum(v, 1-v)); w = .055+.035*np.sin(u*6.3+t)*np.cos(v*5+t); c += np.array((.80, .45, .95), np.float32)*(np.clip(1-e/w, 0, 1)**2*.34)[..., None]
    Image.fromarray((np.clip(c + grain*.006, 0, 1)**(1/1.12)*255).astype(np.uint8)).save(f'{ROOT}/installer/frames/f{i:02}.jpg', quality=88, subsampling=0)
def icon(s):   # the same mark as in the tray and in the greeting
    k = 8 if s < 100 else 4; n = s*k; yy, xx = np.mgrid[0:n, 0:n]/n; an = np.radians(60); g = np.clip(((xx-.5)*np.cos(an)+(yy-.5)*np.sin(an))/.94+.5, 0, 1)[..., None]
    rgb = (1-g)*np.array((255, 200, 120))+g*np.array((150, 70, 200)); al = (np.hypot(xx-.5, yy-.5) < .47)*255; im = Image.fromarray(np.dstack([rgb, al]).astype(np.uint8), 'RGBA'); d = ImageDraw.Draw(im); r, w = .235*n, .085*n
    d.arc([n/2-r-w/2, n/2-r-w/2, n/2+r+w/2, n/2+r+w/2], 200, 480, fill=(255, 255, 255, 245), width=int(w))
    for q in (200, 480): cx, cy = n/2+r*np.cos(np.radians(q)), n/2+r*np.sin(np.radians(q)); d.ellipse([cx-w/2, cy-w/2, cx+w/2, cy+w/2], fill=(255, 255, 255, 245))
    return im.resize((s, s), Image.LANCZOS)
sz = [256, 128, 64, 48, 40, 32, 24, 20, 16]; ims = [icon(s) for s in sz]; ims[0].save(f'{ROOT}/installer/paperwall.ico', sizes=[(s, s) for s in sz], append_images=ims[1:]); print('done', sum(os.path.getsize(f'{ROOT}/installer/frames/{f}') for f in os.listdir(f'{ROOT}/installer/frames'))//1024, 'KB')
