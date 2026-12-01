"""
Growth Spurt S4: generates the ORIGINAL procedural assets used by the game (no third-party content).
  Audio  -> Assets/_Project/Audio/Generated/*.wav   (synthesized: size whooshes, fan hum, wind, siren, scrape, chimes)
  Art    -> Assets/_Project/Art/Textures/*.png       (lab wall panels, floor tiles, steel plate, hazard stripes + normal maps)
  UI     -> Assets/_Project/Art/UI/*.png             (button sprite, size icons, game icon)
Run from the GrowthSpurt project folder:  python Tools/generate_s4_assets.py
Everything is deterministic (fixed seeds), so re-running gives the same files.
Needs numpy, scipy and Pillow.
"""
import os
import wave

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Assets", "_Project")
AUDIO = os.path.join(ROOT, "Audio", "Generated")
TEX = os.path.join(ROOT, "Art", "Textures")
UI = os.path.join(ROOT, "Art", "UI")
SR = 44100


# ============================================================================ audio helpers

def write_wav(name, x, stereo=False):
    os.makedirs(AUDIO, exist_ok=True)
    x = np.asarray(x, dtype=np.float64)
    peak = np.max(np.abs(x)) or 1.0
    x = x / peak * 0.89  # -1 dBFS
    data = (x * 32767).astype(np.int16)
    with wave.open(os.path.join(AUDIO, name), "wb") as w:
        w.setnchannels(2 if stereo else 1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(data.tobytes())
    print("audio", name, f"{len(x) / SR / (2 if stereo else 1):.2f}s")


def t_axis(seconds):
    return np.arange(int(SR * seconds)) / SR


def periodic_noise(seconds, lo, hi, seed, tilt=0.0):
    """Band-limited noise that loops seamlessly (built in the frequency domain)."""
    n = int(SR * seconds)
    rng = np.random.default_rng(seed)
    f = np.fft.rfftfreq(n, 1 / SR)
    spec = (rng.normal(size=f.size) + 1j * rng.normal(size=f.size))
    band = ((f >= lo) & (f <= hi)).astype(float)
    with np.errstate(divide="ignore"):
        shape = np.where(f > 0, (f / max(lo, 1.0)) ** (-tilt), 0.0)
    spec *= band * shape
    x = np.fft.irfft(spec, n)
    return x / (np.max(np.abs(x)) or 1)


def noise(seconds, seed):
    return np.random.default_rng(seed).normal(size=int(SR * seconds))


def env_adsr(n, a, d, s, r):
    e = np.ones(n) * s
    ia, idd, ir = int(a * SR), int(d * SR), int(r * SR)
    e[:ia] = np.linspace(0, 1, ia, endpoint=False)
    e[ia:ia + idd] = np.linspace(1, s, idd, endpoint=False)
    if ir > 0:
        e[-ir:] *= np.linspace(1, 0, ir)
    return e


def sweep_filter(x, f0, f1, q=4.0):
    """Time-varying resonant band-pass (state-variable filter) sweeping f0 -> f1."""
    n = len(x)
    fc = np.geomspace(f0, f1, n)
    y = np.zeros(n)
    low = band = 0.0
    damp = 1.0 / q
    for i in range(n):
        f = 2 * np.sin(np.pi * fc[i] / SR)
        high = x[i] - low - damp * band
        band += f * high
        low += f * band
        y[i] = band
    return y


def chirp(t, f0, f1):
    f = np.geomspace(f0, f1, len(t))
    return np.sin(2 * np.pi * np.cumsum(f) / SR)


def bell(freq, seconds, decay=3.0):
    t = t_axis(seconds)
    partials = [(1, 1.0), (2.0, 0.45), (3.01, 0.22), (4.2, 0.12)]
    x = sum(a * np.sin(2 * np.pi * freq * m * t) * np.exp(-decay * m * t) for m, a in partials)
    attack = np.minimum(1, t / 0.004)
    return x * attack


def place(out, x, at):
    i = int(at * SR)
    out[i:i + len(x)] += x[: max(0, len(out) - i)]


# ============================================================================ audio assets

def make_audio():
    # Grow: rising whoosh (filtered noise sweep) + rising "power" chirp.
    t = t_axis(0.5)
    e = env_adsr(len(t), 0.05, 0.1, 0.8, 0.22)
    whoosh = sweep_filter(noise(0.5, 1), 300, 3500, q=3) * e
    tone = chirp(t, 220, 880) * env_adsr(len(t), 0.02, 0.15, 0.5, 0.25) * 0.35
    write_wav("sfx_size_grow.wav", whoosh + tone)

    # Shrink: falling whoosh + falling chirp.
    whoosh = sweep_filter(noise(0.5, 2), 3500, 300, q=3) * e
    tone = chirp(t, 880, 240) * env_adsr(len(t), 0.02, 0.15, 0.5, 0.25) * 0.35
    write_wav("sfx_size_shrink.wav", whoosh + tone)

    # Fan hum: seamless 2 s loop. Motor tone + harmonics, blade-rate pulsing air.
    sec = 2.0
    t = t_axis(sec)
    motor = (np.sin(2 * np.pi * 60 * t) + 0.5 * np.sin(2 * np.pi * 120 * t) + 0.25 * np.sin(2 * np.pi * 180 * t))
    air = periodic_noise(sec, 150, 1800, 3, tilt=0.6)
    blades = 0.65 + 0.35 * np.sin(2 * np.pi * 12 * t)  # 12 Hz: integer cycles in 2 s => seamless
    write_wav("loop_fan_hum.wav", 0.5 * motor + 0.9 * air * blades)

    # Wind gust: 2.2 s swell of filtered noise with a rising then falling pitch.
    t = t_axis(2.2)
    swell = np.sin(np.pi * np.clip(t / 2.2, 0, 1)) ** 1.5
    g = sweep_filter(noise(2.2, 4), 250, 900, q=2) + 0.6 * sweep_filter(noise(2.2, 5), 900, 400, q=1.5)
    write_wav("sfx_wind_gust.wav", g * swell)

    # Wind warning: three short rising beeps.
    out = np.zeros(int(SR * 0.9))
    for i, f in enumerate((660, 780, 900)):
        tt = t_axis(0.12)
        place(out, np.sign(np.sin(2 * np.pi * f * tt)) * 0.3 * env_adsr(len(tt), 0.005, 0.03, 0.7, 0.04), i * 0.25)
    write_wav("sfx_wind_warning.wav", out)

    # Alarm siren: seamless 2 s loop, smooth two-tone sweep (period 1 s).
    t = t_axis(2.0)
    f = 700 + 250 * np.sin(2 * np.pi * 1.0 * t)
    phase = 2 * np.pi * np.cumsum(f) / SR
    # mean 700 Hz over a whole number of sweep periods => exactly 1400 cycles in 2 s, so the loop is seamless
    s = np.sin(phase) + 0.3 * np.sin(2 * phase) + 0.15 * np.sin(3 * phase)
    write_wav("loop_alarm_siren.wav", s)

    # Crate scrape: seamless 1 s loop of gritty low noise with stick-slip pulses.
    t = t_axis(1.0)
    grit = periodic_noise(1.0, 80, 2500, 6, tilt=0.9)
    pulses = 0.6 + 0.4 * np.abs(np.sin(2 * np.pi * 9 * t)) ** 3
    write_wav("loop_crate_scrape.wav", grit * pulses)

    # Checkpoint chime: two bright bell notes (E6, B6).
    out = np.zeros(int(SR * 1.2))
    place(out, bell(1318.5, 1.0, 2.5), 0.0)
    place(out, bell(1975.5, 1.0, 2.5) * 0.8, 0.11)
    write_wav("sfx_checkpoint.wav", out)

    # Victory jingle: rising major arpeggio + final chord, bell/synth timbre (C major).
    out = np.zeros(int(SR * 2.6))
    notes = [523.25, 659.25, 783.99, 1046.5]
    for i, f in enumerate(notes):
        place(out, bell(f, 1.2, 1.8), i * 0.13)
    for f in (523.25, 659.25, 783.99, 1046.5, 1318.5):
        place(out, bell(f, 2.0, 1.1) * 0.6, 0.62)
    write_wav("sfx_victory_jingle.wav", out)

    # Respawn: reverse-ish "materialize" sweep.
    t = t_axis(0.7)
    r = sweep_filter(noise(0.7, 7), 4000, 400, q=6) * env_adsr(len(t), 0.25, 0.1, 0.7, 0.3)
    r += chirp(t, 1200, 300) * 0.25 * env_adsr(len(t), 0.3, 0.1, 0.6, 0.25)
    write_wav("sfx_respawn.wav", r)

    # Timed-door tick: short dry click with a tonal body.
    t = t_axis(0.08)
    tick = (np.sin(2 * np.pi * 2200 * t) * 0.5 + noise(0.08, 8) * 0.5) * np.exp(-t * 70)
    write_wav("sfx_tick.wav", tick)

    # Updraft whoosh for entering the column (soft rising air).
    t = t_axis(0.9)
    write_wav("sfx_updraft_enter.wav", sweep_filter(noise(0.9, 9), 300, 1500, q=2) * env_adsr(len(t), 0.1, 0.2, 0.6, 0.4))


# ============================================================================ texture helpers

def save_img(folder, name, arr_or_img):
    os.makedirs(folder, exist_ok=True)
    img = arr_or_img if isinstance(arr_or_img, Image.Image) else Image.fromarray(np.clip(arr_or_img, 0, 255).astype(np.uint8))
    img.save(os.path.join(folder, name))
    print("image", name, img.size)


def normal_from_height(h, strength=4.0):
    """Tangent-space normal map (OpenGL style, Unity default) from a 0..1 height field that tiles."""
    dx = (np.roll(h, -1, axis=1) - np.roll(h, 1, axis=1)) * strength
    dy = (np.roll(h, -1, axis=0) - np.roll(h, 1, axis=0)) * strength
    n = np.dstack([-dx, dy, np.ones_like(h)])
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    return ((n * 0.5 + 0.5) * 255).astype(np.uint8)


def tile_noise(size, scale, seed):
    """Smooth tileable value noise in 0..1."""
    rng = np.random.default_rng(seed)
    g = rng.random((scale, scale))
    img = Image.fromarray((g * 255).astype(np.uint8)).resize((size, size), Image.BICUBIC)
    a = np.asarray(img, dtype=np.float64) / 255
    # make it wrap: blend with rolled copy
    return (a + np.roll(np.roll(a, size // 2, 0), size // 2, 1)) / 2


def seams(size, cells, width, bevel):
    """Height field for a grid of panels: 1 on the panel, 0 in the seams, with a bevel."""
    h = np.ones((size, size))
    cell = size / cells
    yy, xx = np.mgrid[0:size, 0:size]
    for coord in (xx, yy):
        d = np.abs(((coord + cell / 2) % cell) - cell / 2)  # distance to nearest seam line
        h = np.minimum(h, np.clip((d - width) / bevel, 0, 1))
    return h


# ============================================================================ textures

def make_textures():
    S = 512
    # Wall panels: light gray, 2x2 panels per tile (tile = 2 m => 1 m panels), seams + rivets + a horizontal stripe.
    h = seams(S, 2, 2.5, 4)
    yy, xx = np.mgrid[0:S, 0:S]
    rivets = np.zeros((S, S))
    for cx in (24, S // 2 - 24, S // 2 + 24, S - 24):
        for cy in (24, S // 2 - 24, S // 2 + 24, S - 24):
            rivets = np.maximum(rivets, np.clip(1 - np.hypot(xx - cx, yy - cy) / 5, 0, 1))
    n = tile_noise(S, 16, 1)
    base = 0.86 + 0.05 * (n - 0.5)
    alb = base * (0.55 + 0.45 * h) - 0.08 * rivets
    alb = np.dstack([alb * 0.97, alb * 0.99, alb * 1.02]) * 255
    save_img(TEX, "T_LabWall_A.png", alb)
    save_img(TEX, "T_LabWall_N.png", normal_from_height(h * 0.6 + rivets * 0.4 + n * 0.03, 3.0))

    # Floor: dark rubberized tiles, 2x2 per tile, faint scuffs.
    h = seams(S, 2, 3, 3)
    n = tile_noise(S, 32, 2)
    scuff = tile_noise(S, 8, 3)
    alb = (0.17 + 0.05 * (n - 0.5) + 0.03 * (scuff - 0.5)) * (0.6 + 0.4 * h)
    alb = np.dstack([alb, alb * 1.03, alb * 1.08]) * 255
    save_img(TEX, "T_LabFloor_A.png", alb)
    save_img(TEX, "T_LabFloor_N.png", normal_from_height(h * 0.7 + n * 0.05, 3.0))

    # Steel diamond plate (platforms, walkways).
    d = np.zeros((S, S))
    cell = S / 8
    for i in range(9):
        for j in range(9):
            cx, cy = i * cell, j * cell
            u, v = xx - cx, yy - cy
            for sgn in (1, -1):
                ru = (u * 0.7071 + sgn * v * 0.7071)
                rv = (-sgn * u * 0.7071 + v * 0.7071)
                d = np.maximum(d, np.clip(1 - (np.abs(ru) / 18) ** 2 - (np.abs(rv) / 4) ** 2, 0, 1) * ((i + j) % 2 == (0 if sgn > 0 else 1)))
    n = tile_noise(S, 24, 4)
    alb = (0.33 + 0.06 * (n - 0.5) + 0.1 * d)
    alb = np.dstack([alb * 0.95, alb * 1.0, alb * 1.07]) * 255
    save_img(TEX, "T_SteelPlate_A.png", alb)
    save_img(TEX, "T_SteelPlate_N.png", normal_from_height(d * 0.8 + n * 0.05, 3.0))

    # Hazard stripes (yellow / near-black, 45 degrees, tileable).
    stripe = (((xx + yy) // (S // 8)) % 2).astype(float)
    wear = tile_noise(S, 32, 5)
    y = np.array([0.98, 0.78, 0.1])
    k = np.array([0.08, 0.08, 0.09])
    alb = stripe[..., None] * y + (1 - stripe[..., None]) * k
    alb *= (0.85 + 0.15 * wear)[..., None]
    save_img(TEX, "T_Hazard_A.png", alb * 255)


# ============================================================================ UI + icon

def rounded_rect(size, radius, fill=255):
    img = Image.new("L", (size * 4, size * 4), 0)
    ImageDraw.Draw(img).rounded_rectangle([0, 0, size * 4 - 1, size * 4 - 1], radius * 4, fill=fill)
    return img.resize((size, size), Image.LANCZOS)


def robot_silhouette(draw, cx, base_y, h, color):
    """Simple robot: head, visor, body, arms, legs. h = total height in px."""
    w = h * 0.5
    head_h = h * 0.26
    body_h = h * 0.38
    leg_h = h * 0.3
    top = base_y - h
    draw.rounded_rectangle([cx - w * 0.38, top, cx + w * 0.38, top + head_h], radius=h * 0.06, fill=color)
    draw.rounded_rectangle([cx - w * 0.5, top + head_h + h * 0.03, cx + w * 0.5, top + head_h + h * 0.03 + body_h], radius=h * 0.07, fill=color)
    draw.rounded_rectangle([cx - w * 0.36, base_y - leg_h, cx - w * 0.08, base_y], radius=h * 0.04, fill=color)
    draw.rounded_rectangle([cx + w * 0.08, base_y - leg_h, cx + w * 0.36, base_y], radius=h * 0.04, fill=color)
    draw.rounded_rectangle([cx - w * 0.72, top + head_h + h * 0.06, cx - w * 0.56, top + head_h + body_h * 0.85], radius=h * 0.04, fill=color)
    draw.rounded_rectangle([cx + w * 0.56, top + head_h + h * 0.06, cx + w * 0.72, top + head_h + body_h * 0.85], radius=h * 0.04, fill=color)
    return top, head_h, w


def make_ui():
    os.makedirs(UI, exist_ok=True)
    # 9-slice button: white rounded rect (64 px, 14 px radius); Unity border 20.
    rr = rounded_rect(64, 14)
    img = Image.merge("RGBA", (Image.new("L", rr.size, 255),) * 3 + (rr,))
    save_img(UI, "UI_Button.png", img)

    # Size icon: robot silhouette (white on transparent), used for the S / N / B pips.
    size = 256
    mask = Image.new("L", (size * 4, size * 4), 0)
    d = ImageDraw.Draw(mask)
    top, head_h, w = robot_silhouette(d, size * 2, size * 4 - 40, size * 4 - 80, 255)
    # cut the visor out
    d.rounded_rectangle([size * 2 - w * 0.28, top + head_h * 0.3, size * 2 + w * 0.28, top + head_h * 0.62], radius=20, fill=0)
    mask = mask.resize((size, size), Image.LANCZOS)
    img = Image.merge("RGBA", (Image.new("L", mask.size, 255),) * 3 + (mask,))
    save_img(UI, "UI_SizeRobot.png", img)

    # Game icon (512): three robots small -> big on a teal-to-navy gradient, rounded square.
    S = 512
    yy = np.linspace(0, 1, S)[:, None]
    top_c, bot_c = np.array([40, 190, 170]), np.array([18, 28, 58])
    grad = (top_c * (1 - yy) + bot_c * yy)[:, None, :].repeat(S, axis=1).reshape(S, S, 3)
    icon = Image.fromarray(grad.astype(np.uint8)).convert("RGBA")
    big = Image.new("RGBA", (S * 4, S * 4), (0, 0, 0, 0))
    d = ImageDraw.Draw(big)
    ground = S * 4 - 300
    d.rectangle([0, ground, S * 4, ground + 26], fill=(255, 214, 60, 255))
    for cx, h, col in ((560, 420, (225, 235, 245, 255)), (930, 760, (240, 246, 252, 255)), (1440, 1260, (255, 255, 255, 255))):
        top, head_h, w = robot_silhouette(d, cx, ground, h, col)
        d.rounded_rectangle([cx - w * 0.28, top + head_h * 0.3, cx + w * 0.28, top + head_h * 0.62], radius=h * 0.03, fill=(60, 230, 200, 255))
    big = big.resize((S, S), Image.LANCZOS)
    icon = Image.alpha_composite(icon, big)
    mask = rounded_rect(S, 96)
    out = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    out.paste(icon, (0, 0), mask)
    save_img(UI, "Icon_GrowthSpurt.png", out)


if __name__ == "__main__":
    make_audio()
    make_textures()
    make_ui()
