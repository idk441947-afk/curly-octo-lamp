"""Original foundry effects and cave loops. Run with Python, NumPy and SciPy.
The rendered WAVs are included, so Unity and players never need these tools.
"""
from pathlib import Path
import numpy as np
from scipy.signal import butter, sosfilt, sawtooth
from scipy.io.wavfile import write

dst = Path(__file__).resolve().parents[1] / "Assets/Resources/Audio"
dst.mkdir(exist_ok=True)
rate = 24000
rng = np.random.default_rng(5913)
tau = 2 * np.pi

def start(seconds):
    global x, y
    x = np.arange(round(rate * seconds)) / rate
    y = np.zeros_like(x)

def band(lo, hi):
    return butter(3, (lo, hi), "bandpass", fs=rate, output="sos")

def noise(lo, hi):
    n = sosfilt(band(lo, hi), rng.normal(size=len(x)))
    return n / np.std(n)

def env(at, decay, attack=.002):
    t = np.maximum(x - at, 0)
    return np.minimum(t / attack, 1) * np.exp(-t / decay)

def ding(at, pitch, strength=1, decay=.25):
    for harmonic, volume in [(1, 1), (2.01, .38), (2.995, .15), (4.87, .087)]:
        y[:] += (strength * volume * env(at, decay / np.sqrt(harmonic)) *
                 np.sin(tau * harmonic * pitch * (x - at)))

def echo():
    for delay, gain in [(.083, .18), (.158, .11), (.231, .075), (.334, .043)]:
        n = round(delay * rate)
        y[n:] += y[:-n] * gain

def render(name, peak=.65, room=True):
    if room: echo()
    signal = np.tanh(y * 1.23 / max(.001, np.max(np.abs(y))))
    signal *= np.clip(np.minimum(x, x[-1] - x) / .012, 0, 1)
    write(dst / (name + ".wav"), rate, (signal * peak * 32767).astype(np.int16))

for i, name in enumerate(["Pick", "Crack", "Break", "Drop", "Step", "Jump", "Rustle"]):
    start([.61, .75, 1.1, .5, .38, .48, 1.2][i])
    if i < 4:
        ding(.009, [1560, 913, 627, 422][i], .79, .084)
        ding(.012, [3420, 1213, 811, 698][i], .36, .18)
        y += env(.007, .039) * (noise(200, 1600) + 2 * noise(100, 250))
        for k in range([4, 13, 45, 6][i]):
            at = .027 + rng.exponential(.079 if i != 2 else .19)
            y += (rng.uniform(.16, .77) * env(at, .018) *
                  (noise(160, rng.uniform(220, 1200)) + .46 * noise(900, 7500)))
        if i == 2:
            y += 1.6 * env(.03, .14) * noise(76, 320)
    elif i == 4:
        y += env(.02, .041) * (noise(56, 226) + .26 * noise(520, 3000))
        for at in np.arange(.04, .15, .011):
            y += .24 * env(at, .008) * noise(720, 3700)
    elif i == 5:
        y += env(.01, .08, .13) * noise(180, 1000)
    else:
        for at in rng.uniform(0, .78, 30):
            y += env(at, .045, .023) * noise(500, rng.uniform(880, 8600))
    render(name, .76 if i < 3 else .54)

for name, notes, length, spacing in [
    ("Click", (1130, 1510), .14, .019),
    ("Denied", (206, 153), .34, .105),
    ("Grab", (554, 831), .38, .053),
    ("Buy", (440, 880, 1108), .53, .068),
    ("Sell", (554, 830, 1108, 1660), .77, .059),
    ("Level", (277, 370, 554, 740, 830, 1108), 2, .139),
    ("Chime", (554, 827, 1109), 1.4, .125),
    ("Secret", (370, 554, 622, 739, 1109, 1244), 2.6, .166),
    ("Warp", (698, 554, 440, 349), 1.24, .071)
]:
    start(length)
    for i, f in enumerate(notes):
        ding(.008 + i * spacing, f, 1 - .06 * i, length * .16)
        if length > 1:
            ding(.065 + i * spacing, f / 2.003, .55, length * .28)
    if name == "Warp": y += .58 * noise(190, 900) * env(.005, .2, .19)
    render(name, .41 if length < .5 else .57, length > .4)

start(.68)
for at in (.012, .19):
    y += env(at, .041, .013) * (noise(63, 106) + .41 * np.sin(tau * x * 149))
render("Heart", .66, False)
for name, f, length in [("Roar", 87, 2.4), ("Threat", 67, 1.85), ("Scare", 149, 1.33)]:
    start(length)
    t = x / length
    pitch = f * (.69 + .5*np.sin(tau*t*.7) + .063*np.sin(tau*17*x) + .046*noise(8, 33))
    phase = tau*np.cumsum(pitch)/rate
    throat = sawtooth(phase, .13) + .52*sawtooth(.504*phase) + .21*noise(133, 3500)
    for lo, hi, amp in [(89, 293, 1.2), (403, 645, 1), (953, 1120, .54), (1844, 2340, .35)]:
        y += amp * sosfilt(band(lo, hi), throat)
    if name == "Scare": y += .31 * np.sin(phase * 5.3)
    y *= np.clip((.87-t)*3, 0, 1) * np.minimum(x * (49 if name == "Scare" else 8), 1)
    y *= .8 + .2 * np.sin(phase / 3)
    render(name, .54 if name == "Threat" else .7)

# Match phase at both ends of every loop. Crossfade the moving air over one second.
for stem in range(3):
    start(16)
    air = noise(68, 214) + .21*noise(230, 790) + .1*noise(790, 2260)
    n = rate
    m = np.arange(n) / n
    air[:n] = m * air[:n] + (1-m)*air[-n:]
    x, y = x[:-n], y[:-n]
    y += air[:-n] * (.35+.24*np.sin(tau*x*2/15))
    for i, pitch in enumerate([(110, 164.8, 220, 277.2), (82.4, 123.6, 164.8, 196),
                                (65.4, 98, 130.8, 138.6)][stem]):
        y += (np.cos(tau * x * round(pitch*15)/15 + .2*np.sin(tau*x*7/15)) *
              (.72 + .48*np.cos(tau*x*(i+1)/15)) / (i+1))
    for at in rng.uniform(.8, 13.4, 8):
        y += .27 * env(at, .13, .016) * np.sin(tau*(x-at)*(496 + 179*np.sin(x*6)))
    # Long loops have no room echoes at the seam.
    write(dst / ("Bed%d.wav" % stem), rate, (np.tanh(.61*y)*22000).astype(np.int16))
