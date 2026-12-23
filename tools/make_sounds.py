# Interface sounds of Paperwall, synthesized from scratch (no samples): python tools/make_sounds.py
# One family: a soft mallet note in A major pentatonic, a little air, a short room.
import numpy as np, wave, os
SR = 44100; R = np.random.default_rng(7); ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..')
N = dict(A3=220., E4=329.63, A4=440., B4=493.88, Cs5=554.37, E5=659.26, Fs5=739.99, A5=880., B5=987.77, Cs6=1108.73, E6=1318.51)
def t(d): return np.arange(int(SR * d)) / SR
def mallet(f, d=.45, v=1., pan=0., soft=1.):   # body + glassy partials that die faster
    x = t(d); s = np.sin(2*np.pi*f*x) * np.exp(-x*9/soft) + .32*np.sin(2*np.pi*f*2.0*x) * np.exp(-x*16/soft) + .10*np.sin(2*np.pi*f*3.98*x) * np.exp(-x*34)
    k = t(.012); s[:len(k)] += .10 * R.standard_normal(len(k)) * np.exp(-k*420); a = int(SR*.0025); s[:a] *= np.linspace(0, 1, a)
    return st(s*v, pan)
def st(s, pan=0.): p = (pan+1)*np.pi/4; return np.stack([s*np.cos(p), s*np.sin(p)], 1) * 1.2
def air(d, f0, f1, v, p0, p1):   # filtered noise that slides from one side to the other
    x = t(d); n = R.standard_normal(len(x)); y = np.zeros(len(x)); lo = bp = 0.
    for i, k in enumerate(np.linspace(0, 1, len(x))):
        w = 2*np.sin(np.pi*(f0*(f1/f0)**k)/SR); lo += w*bp; hi = n[i]-lo-.7*bp; bp += w*hi; y[i] = bp
    y *= np.sin(np.pi*np.linspace(0, 1, len(x))**.7)**2 * v; p = (np.linspace(p0, p1, len(x))+1)*np.pi/4; return np.stack([y*np.cos(p), y*np.sin(p)], 1)
def mix(d, *parts):
    o = np.zeros((int(SR*d), 2))
    for at, s in parts: i = int(SR*at); m = min(len(s), len(o)-i); o[i:i+m] += s[:m]
    return o
def room(s, d=.5, wet=.16):
    x = t(d); ir = R.standard_normal((len(x), 2)) * np.exp(-x*7/d)[:, None]; ir = np.apply_along_axis(lambda c: np.convolve(c, np.ones(9)/9, 'same'), 0, ir); ir /= np.sqrt((ir**2).sum(0)); n = len(s)+len(ir)
    w = np.stack([np.fft.irfft(np.fft.rfft(s[:, c], n)*np.fft.rfft(ir[:, c], n), n)[:len(s)] for c in (0, 1)], 1); return s + wet*w
def pad(fs, d, v):
    x = t(d); s = np.zeros((len(x), 2))
    for i, f in enumerate(fs):
        for c, det in ((0, -.7), (1, .7)): s[:, c] += np.sin(2*np.pi*(f+det)*x + i) + .25*np.sin(2*np.pi*(2*f+det)*x + i*2)
    return s * (np.sin(np.pi*np.clip(x/d, 0, 1)**.55)**1.5)[:, None] * v / len(fs)
def save(s, db, *paths):
    s = s - s.mean(0); f = int(SR*.03); s[-f:] *= np.linspace(1, 0, f)[:, None]; s = s/np.abs(s).max()*10**(db/20)
    for p in paths:
        p = os.path.join(ROOT, p)
        with wave.open(p, 'wb') as w: w.setnchannels(2); w.setsampwidth(2); w.setframerate(SR); w.writeframes((np.clip(s, -1, 1)*32767).astype('<i2').tobytes())
        print(f'{os.path.relpath(p, ROOT):34} {len(s)/SR:.2f} s  peak {db} dB  {os.path.getsize(p)//1024} KB')
n = N; B = 'bridge/sounds/'; I = 'installer/sounds/'
save(room(mix(.5, (0, mallet(n['E5'], v=.8)), (.075, mallet(n['B5'])))), -9, B+'play.wav')
save(room(mix(.5, (0, mallet(n['B5'], v=.8)), (.075, mallet(n['E5'])))), -10, B+'pause.wav')
save(room(mix(.5, (0, air(.26, 700, 2600, .5, -.8, .8)), (.10, mallet(n['A5'], v=.8, pan=.4)))), -10, B+'next.wav')
save(room(mix(.5, (0, air(.26, 2600, 700, .5, .8, -.8)), (.10, mallet(n['Fs5'], v=.8, pan=-.4)))), -10, B+'prev.wav')
save(room(mix(.8, (0, mallet(n['A4'], v=.7, pan=-.4)), (.055, mallet(n['Cs5'], v=.75)), (.11, mallet(n['E5'], v=.8, pan=.2)), (.165, mallet(n['A5'], .6, pan=.5))), .7, .24), -10, B+'mode.wav')
save(room(mix(.3, (0, mallet(n['Cs5'], .25, soft=.6)))), -12, B+'down.wav')
save(room(mix(.3, (0, mallet(n['Fs5'], .25, soft=.6)))), -12, B+'up.wav')
save(room(mix(.3, (0, mallet(n['A5'], .2, soft=.45)), (0, air(.07, 1500, 900, .25, 0, 0)))), -13, B+'tap.wav', I+'tap.wav')
save(room(mix(.55, (0, air(.3, 500, 1800, .25, 0, 0)), (.03, mallet(n['A4'], v=.8)), (.12, mallet(n['E5'])))), -10, B+'on.wav', I+'start.wav')
save(room(mix(.55, (0, mallet(n['E5'], v=.8)), (.09, mallet(n['A4'])))), -11, B+'off.wav')
save(room(mix(3.6, (0, pad([n['A3'], n['E4'], n['A4'], n['Cs5']], 3.5, .9)), *[(.35+i*.17, mallet(n[k], 1.2, .45+.05*i, p, 2.2)) for i, (k, p) in enumerate((('A4', -.5), ('Cs5', .3), ('E5', -.2), ('A5', .4), ('Cs6', -.3), ('E6', 0.)))]), 1.4, .32), -9, B+'welcome.wav')
save(room(mix(2.2, (0, pad([n['A3'], n['E4'], n['Cs5']], 2.1, .55)), (0, mallet(n['A4'], .9, .8, -.3, 1.8)), (.12, mallet(n['E5'], .9, .8, .2, 1.8)), (.24, mallet(n['A5'], 1., .85, -.1, 1.8)), (.42, mallet(n['Cs6'], 1.2, .9, .2, 2.2))), 1., .28), -9, I+'done.wav')
