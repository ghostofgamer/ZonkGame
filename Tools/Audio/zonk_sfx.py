"""Звуки игры синтезом: пробные варианты для прослушивания до ввода в игру.

Запуск (Python из Blender, в нём есть numpy):
    "P:/ProgramFiles/Others/Blender/3.6/python/bin/python.exe" -I Tools/Audio/zonk_sfx.py

Выход: Assets/ZonkContent/Art/Audio/Trial/<событие>/<событие>_<буква>_<откуда>.wav (44.1 кГц, 16 бит, моно).
Каждое событие — несколько вариантов: свой синтез (A, B, C) и кандидаты из паков Asset Store (D и дальше, PICKS).
Автор слушает (Tools/Audio/make_listen_page.py -> listen.html) и выбирает.
В игру ничего не подключается: это делается отдельным шагом после выбора.
"""

import os
import wave

import numpy as np

RATE = 44100
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, "Assets", "ZonkContent", "Art", "Audio", "Trial")


# ---------- кирпичики ----------

def t_axis(duration):
    return np.arange(int(RATE * duration)) / RATE


def env_exp(t, decay, attack=0.001):
    """Быстрый подъём и экспоненциальный спад (decay — во сколько раз за секунду, в «е»)."""
    a = np.clip(t / attack, 0.0, 1.0) if attack > 0 else 1.0
    return a * np.exp(-t * decay)


def modal(duration, partials, seed=0):
    """Удар по предмету: сумма затухающих синусов. partials — (частота, громкость, спад)."""
    t = t_axis(duration)
    rng = np.random.default_rng(seed)
    out = np.zeros_like(t)
    for freq, amp, decay in partials:
        phase = rng.uniform(0, 2 * np.pi)
        out += amp * np.sin(2 * np.pi * freq * t + phase) * env_exp(t, decay, 0.0005)
    # Хвост к нулю, чтобы обрезанный звук не щёлкал в конце.
    fade = min(len(out), int(RATE * 0.03))
    out[-fade:] *= np.linspace(1.0, 0.0, fade)
    return out


def noise(duration, seed=0):
    return np.random.default_rng(seed).uniform(-1.0, 1.0, int(RATE * duration))


def biquad_bandpass(x, freq, q):
    """Полосовой фильтр (RBJ). Медленно в цикле, но звуки короткие."""
    w0 = 2 * np.pi * freq / RATE
    alpha = np.sin(w0) / (2 * q)
    b0, b1, b2 = alpha, 0.0, -alpha
    a0, a1, a2 = 1 + alpha, -2 * np.cos(w0), 1 - alpha
    b0, b1, b2, a1, a2 = b0 / a0, b1 / a0, b2 / a0, a1 / a0, a2 / a0
    y = np.zeros_like(x)
    x1 = x2 = y1 = y2 = 0.0
    for i in range(len(x)):
        xi = x[i]
        yi = b0 * xi + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2
        x2, x1, y2, y1 = x1, xi, y1, yi
        y[i] = yi
    return y


def lowpass(x, cutoff):
    """Однополюсный ФНЧ; cutoff может быть массивом (фильтр открывается со временем)."""
    cutoff = np.broadcast_to(np.asarray(cutoff, dtype=float), x.shape)
    k = 1.0 - np.exp(-2 * np.pi * cutoff / RATE)
    y = np.zeros_like(x)
    acc = 0.0
    for i in range(len(x)):
        acc += (x[i] - acc) * k[i]
        y[i] = acc
    return y


def highpass(x, cutoff):
    return x - lowpass(x, cutoff)


def sweep_sine(duration, f_from, f_to, curve=1.0):
    """Синус с плавной сменой высоты (curve > 1 — быстрее в начале)."""
    t = t_axis(duration)
    u = (t / duration) ** (1.0 / curve)
    freq = f_from + (f_to - f_from) * u
    return np.sin(2 * np.pi * np.cumsum(freq) / RATE)


def place(total, *parts):
    """Склеивает куски по времени: parts — (начало в секундах, сигнал, громкость)."""
    out = np.zeros(int(RATE * total))
    for start, sig, gain in parts:
        s = int(RATE * start)
        n = min(len(sig), len(out) - s)
        out[s:s + n] += sig[:n] * gain
    return out


def marimba(freq, duration, decay=14.0):
    """Деревянный брусок: основной тон и высокие обертоны, которые гаснут быстрее."""
    return modal(duration, [
        (freq, 1.0, decay),
        (freq * 3.93, 0.35, decay * 2.5),
        (freq * 9.2, 0.12, decay * 5.0),
    ])


def bell(freq, duration, decay=6.0, seed=0):
    """Металл (монета, колокольчик): негармоничные обертоны."""
    return modal(duration, [
        (freq, 1.0, decay),
        (freq * 2.76, 0.55, decay * 1.6),
        (freq * 5.40, 0.30, decay * 2.4),
        (freq * 8.93, 0.18, decay * 3.2),
    ], seed)


def finish(x, peak_db=-3.0, fade_ms=4.0):
    """Срез тишины в конце, мягкий хвост, нормализация пика."""
    x = np.asarray(x, dtype=float)
    level = np.abs(x)
    above = np.nonzero(level > level.max() * 0.002)[0]
    if len(above):
        x = x[: above[-1] + 1]
    fade = min(len(x), int(RATE * fade_ms / 1000))
    if fade > 1:
        x[-fade:] *= np.linspace(1.0, 0.0, fade)
    x[: min(len(x), 16)] *= np.linspace(0.0, 1.0, min(len(x), 16))
    return x / (np.abs(x).max() + 1e-9) * (10 ** (peak_db / 20))


def save(name, x):
    """name — «событие/файл»: каждое событие в своей подпапке Trial."""
    path = os.path.join(OUT, name + ".wav")
    os.makedirs(os.path.dirname(path), exist_ok=True)
    data = (np.clip(x, -1, 1) * 32767).astype("<i2")
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(RATE)
        w.writeframes(data.tobytes())
    print(f"{name}.wav  {len(x) / RATE * 1000:.0f} мс")


# ---------- звуки шага 1: интерфейс ----------

def click_a():
    """Деревянный щелчок: короткий удар по дощечке, под таверну."""
    body = modal(0.06, [(1750, 1.0, 140), (4030, 0.5, 220), (6900, 0.25, 320)], seed=1)
    tick = highpass(noise(0.004, 2), 2500) * env_exp(t_axis(0.004), 900)
    return finish(place(0.06, (0, body, 1.0), (0, tick, 0.6)), -4)


def click_b():
    """Мягкий «поп»: пузырёк, высота быстро падает. Комикс, мультяшно."""
    t = t_axis(0.07)
    pop = sweep_sine(0.07, 900, 380, curve=2.5) * env_exp(t, 55, 0.002)
    return finish(pop, -5)


def click_c():
    """Нажатие и отпускание пластиковой кнопки: два коротких щелчка."""
    def snap(freq, seed):
        n = biquad_bandpass(noise(0.02, seed), freq, 4.0)
        return n * env_exp(t_axis(0.02), 380)
    return finish(place(0.07, (0, snap(3200, 3), 1.0), (0.035, snap(2400, 4), 0.55)), -5)


def tab_a():
    """Вкладка: лёгкий высокий деревянный тик, тише и короче щелчка кнопки."""
    body = modal(0.04, [(2600, 1.0, 200), (5900, 0.4, 320)], seed=5)
    return finish(body, -8)


def tab_b():
    """Вкладка: шелест страницы — короткий шум, фильтр открывается и закрывается."""
    d = 0.11
    t = t_axis(d)
    shape = np.sin(np.pi * t / d) ** 2
    x = lowpass(noise(d, 6), 1500 + 5000 * shape) * shape
    return finish(highpass(x, 900), -9)


def page(d, lo, hi, hp, seed):
    """Шелест страницы: шум, фильтр открывается к середине и закрывается. d — длина, lo..hi — полоса, hp — срез низа."""
    t = t_axis(d)
    shape = np.sin(np.pi * t / d) ** 2
    return highpass(lowpass(noise(d, seed), lo + (hi - lo) * shape) * shape, hp)


def tab_b1():
    """B1: короче и резче — быстрый светлый «фш»."""
    return finish(page(0.06, 2500, 9000, 1800, 41), -9)


def tab_b2():
    """B2: мягче и глуше — ниже по тону, длиннее, без шипения."""
    return finish(page(0.13, 600, 2600, 400, 42), -10)


def tab_b3():
    """B3: шелест с лёгким бумажным щелчком в начале (край страницы)."""
    tick = biquad_bandpass(noise(0.012, 43), 3500, 3.0) * env_exp(t_axis(0.012), 500)
    return finish(place(0.12, (0, tick, 0.9), (0.006, page(0.09, 1200, 6000, 900, 44), 1.0)), -9)


def tab_b4():
    """B4: перелистнули — два быстрых шелеста подряд, второй тише."""
    return finish(place(0.15, (0, page(0.06, 1500, 7000, 1000, 45), 1.0), (0.06, page(0.07, 1200, 5500, 900, 46), 0.6)), -9)


def tab_c():
    """Вкладка: одна короткая нота маримбы."""
    return finish(marimba(1046.5, 0.18, 22), -8)


def open_a():
    """Окно: мягкий взмах снизу вверх и хлопок карточки в конце."""
    d = 0.24
    t = t_axis(d)
    shape = np.clip(t / d, 0, 1) ** 1.6
    swish = lowpass(noise(d, 7), 400 + 4500 * shape) * np.sin(np.pi * shape) * 0.8
    pop = sweep_sine(0.06, 520, 300, 2.0) * env_exp(t_axis(0.06), 60, 0.002)
    return finish(place(0.32, (0, highpass(swish, 300), 0.7), (0.2, pop, 1.0)), -6)


def open_b():
    """Окно: две ноты маримбы вверх (до — соль)."""
    return finish(place(0.4, (0, marimba(523.3, 0.3, 12), 0.8), (0.07, marimba(784.0, 0.33, 11), 1.0)), -6)


def open_c():
    """Окно: карточка ложится на стол — мягкий шорох и глухой стук."""
    d = 0.09
    t = t_axis(d)
    rustle = lowpass(noise(d, 8), 3000) * np.sin(np.pi * t / d)
    thud = modal(0.12, [(180, 1.0, 45), (410, 0.4, 70)], seed=9)
    return finish(place(0.22, (0, highpass(rustle, 600), 0.35), (0.07, thud, 1.0)), -6)


def coin_a():
    """Монета: металлический звон, два касания (дзынь-дзынь)."""
    return finish(place(0.6, (0, bell(2093, 0.5, 9, 10), 1.0), (0.085, bell(2349, 0.5, 9, 11), 0.7)), -5)


def coin_b():
    """Монеты: горсть падает в кучку — несколько звонов вразнобой."""
    rng = np.random.default_rng(12)
    parts = []
    start = 0.0
    for i in range(5):
        freq = rng.uniform(1900, 3000)
        parts.append((start, bell(freq, 0.25, 22, 20 + i), 1.0 - i * 0.12))
        start += rng.uniform(0.03, 0.06)
    return finish(place(0.5, *parts), -5)


def coin_c():
    """Награда: две яркие ноты колокольчика вверх (ми — ля)."""
    return finish(place(0.7, (0, bell(1318.5, 0.5, 7, 30), 0.8), (0.09, bell(1760, 0.6, 6, 31), 1.0)), -5)


# ---------- звуки шага 2: награды (синтез — вариант A для сравнения с паками) ----------

def levelup_a():
    """Новый уровень: маримба вверх до — ми — соль — до и звонкий колокольчик сверху."""
    notes = [523.3, 659.3, 784.0, 1046.5]
    parts = [(i * 0.08, marimba(f, 0.5, 9), 0.8) for i, f in enumerate(notes)]
    parts.append((0.32, bell(2093, 0.9, 4, 50), 0.5))
    return finish(place(1.3, *parts), -4)


def badge_a():
    """Значок: два светлых колокольчика (соль — до)."""
    return finish(place(0.8, (0, bell(1568, 0.6, 6, 51), 0.8), (0.1, bell(2093, 0.7, 5, 52), 1.0)), -5)


def chest_a():
    """Сундук: мерцание (быстрые высокие звоны) и тёплый аккорд маримбы."""
    rng = np.random.default_rng(53)
    parts = [(i * 0.035, bell(rng.uniform(2600, 4200), 0.3, 14, 60 + i), 0.35) for i in range(8)]
    parts += [(0.25, marimba(f, 0.9, 5), 0.7) for f in (392.0, 523.3, 659.3)]
    return finish(place(1.3, *parts), -4)


def unlock_a():
    """Вещь получена: три ноты колокольчика вверх (до — ми — соль)."""
    parts = [(i * 0.07, bell(f, 0.6, 7, 70 + i), 0.9) for i, f in enumerate((1046.5, 1318.5, 1568.0))]
    return finish(place(0.9, *parts), -5)


# ---------- звуки шага 4: партия (синтез — вариант A) ----------

def brass(freq, duration, vibrato=0.0, seed=0):
    """Медный духовой (тромбон): гармоники с убыванием, мягкая атака, вибрато к концу."""
    t = t_axis(duration)
    vib = 1.0 + vibrato * np.clip(t / duration - 0.3, 0, 1) * np.sin(2 * np.pi * 5.5 * t)
    phase = 2 * np.pi * np.cumsum(freq * vib) / RATE
    x = sum(np.sin(k * phase) / k ** 1.3 for k in range(1, 9))
    env = np.clip(t / 0.03, 0, 1) * np.clip((duration - t) / 0.08, 0, 1)
    return lowpass(x * env, 2200)


def zonk_a():
    """Зонк: грустный тромбон «ва-ва-ва-ваааа» (ми-бемоль — ре — ре-бемоль — до)."""
    notes = [(311.1, 0.28), (293.7, 0.28), (277.2, 0.28), (261.6, 0.9)]
    parts, start = [], 0.0
    for i, (f, d) in enumerate(notes):
        parts.append((start, brass(f, d, 0.03 if i == 3 else 0.0), 1.0))
        start += d + 0.03
    # Плотный звук (много гармоник): пик ниже, чтобы на слух не громче остальных.
    return finish(place(start + 0.1, *parts), -14)


def bank_a():
    """Запись очков: две ноты маримбы вверх и звон монетки."""
    return finish(place(0.6, (0, marimba(659.3, 0.3, 12), 0.8), (0.07, marimba(987.8, 0.35, 11), 1.0),
                        (0.12, bell(2637, 0.4, 10, 80), 0.35)), -5)


def hot_a():
    """Горячие кости: быстрая пробежка маримбы вверх на две октавы."""
    notes = [523.3, 659.3, 784.0, 1046.5, 1318.5, 1568.0, 2093.0]
    return finish(place(0.9, *[(i * 0.045, marimba(f, 0.45, 10), 0.8) for i, f in enumerate(notes)]), -4)


def flame(duration, seed):
    """Огненный «вжух»: шум, фильтр открывается вверх, громкость нарастает и спадает."""
    t = t_axis(duration)
    u = t / duration
    shape = np.sin(np.pi * np.clip(u * 1.3, 0, 1)) * (1 - u) ** 0.5
    return highpass(lowpass(noise(duration, seed), 500 + 6000 * u), 250) * shape


def hot_fire():
    """Горячие кости (2): огненный вжух и пробежка маримбы вверх поверх, в конце звонкий колокольчик."""
    notes = [523.3, 659.3, 784.0, 1046.5, 1318.5, 1568.0]
    parts = [(0, flame(0.6, 90), 0.8)]
    parts += [(0.08 + i * 0.05, marimba(f, 0.4, 10), 0.7) for i, f in enumerate(notes)]
    parts.append((0.4, bell(2093, 0.7, 5, 91), 0.5))
    return finish(place(1.1, *parts), -4)


def hot_double():
    """Горячие кости (2): две быстрые пробежки вверх, вторая выше — «ещё раз!»."""
    run1 = [(i * 0.04, marimba(f, 0.3, 12), 0.7) for i, f in enumerate((523.3, 659.3, 784.0, 1046.5))]
    run2 = [(0.22 + i * 0.04, marimba(f, 0.45, 9), 0.8) for i, f in enumerate((784.0, 1046.5, 1318.5, 1568.0, 2093.0))]
    return finish(place(0.9, *run1, *run2), -4)


def win_a():
    """Победа: аккорд-фанфара (до — ми — соль — до) маримбой и колоколом, с повтором в конце."""
    up = [(i * 0.1, marimba(f, 0.6, 7), 0.7) for i, f in enumerate((523.3, 659.3, 784.0))]
    chord = [(0.35, marimba(f, 1.2, 3.5), 0.6) for f in (523.3, 659.3, 784.0, 1046.5)]
    return finish(place(1.7, *up, *chord, (0.35, bell(2093, 1.2, 3, 81), 0.4)), -3)


def lose_a():
    """Поражение: три ноты вниз в миноре (соль — ми-бемоль — до), медленно и глухо."""
    notes = [392.0, 311.1, 261.6]
    return finish(place(1.4, *[(i * 0.28, marimba(f, 0.8, 4.5), 0.9) for i, f in enumerate(notes)]), -5)


SOUNDS = {
    "zonk/zonk_A_synth_trombone": zonk_a,
    "bank/bank_A_synth_marimba": bank_a,
    # 11.11: первый набор горячих костей автору не подошёл — второй (A–F).
    "hot/hot_A_synth_fire": hot_fire,
    "hot/hot_B_synth_double": hot_double,
    "win/win_A_synth_fanfare": win_a,
    "lose/lose_A_synth_minor": lose_a,
    "levelup/levelup_A_synth_marimba": levelup_a,
    "badge/badge_A_synth_bells": badge_a,
    "chest/chest_A_synth_shimmer": chest_a,
    "unlock/unlock_A_synth_bells": unlock_a,
    "click/click_A_synth_wood": click_a, "click/click_B_synth_pop": click_b, "click/click_C_synth_plastic": click_c,
    "tab/tab_A_synth_tick": tab_a, "tab/tab_B_synth_page": tab_b, "tab/tab_C_synth_marimba": tab_c,
    # 11.11: автору нравится B, хочет доработать — варианты B1–B4.
    "tab/tab_B1_page_short": tab_b1, "tab/tab_B2_page_soft": tab_b2,
    "tab/tab_B3_page_tick": tab_b3, "tab/tab_B4_page_double": tab_b4,
    "open/open_A_synth_swish": open_a, "open/open_B_synth_marimba": open_b, "open/open_C_synth_card": open_c,
    "coin/coin_A_synth_ding": coin_a, "coin/coin_B_synth_pile": coin_b, "coin/coin_C_synth_bell": coin_c,
}


# ---------- кандидаты из паков Asset Store ----------
# Файл пака -> имя в Trial. Приводятся к одному виду: моно, 44.1 кГц, без тишины в начале, пик −3…−6 дБ.
# Паки лежат в своих папках в Assets (не в ZonkContent); выбранное потом переносится в игру отдельным шагом.

# Паки Asset Store (исходники выбранных звуков) — в Assets/AddedAssets/Sounds (музыка — AddedAssets/Music): сторонние ассеты отдельно от игры.
PACKS = os.path.join(ROOT, "Assets", "AddedAssets", "Sounds")
CGS = "Casual Game Sounds U6/CasualGameSounds/DM-CGS-{:02d}.wav"
MIN = "Minimal UI Sounds/{}_Minimal UI Sounds.wav"
HINTS = "HintsStarsLite/{}.wav"
COLL = "Collectables Sound Pack/Collectables Sound Effects Pack/Collectables/Collectable_{:02d}.wav"

PICKS = {
    "click/click_D_minimal_clack": (MIN.format("Clack"), -4),
    "click/click_E_minimal_funny": (MIN.format("Funny Click"), -5),
    "click/click_F_minimal_spacey": (MIN.format("Spacey Click"), -5),
    "click/click_G_casual_21": (CGS.format(21), -5),
    "click/click_H_casual_32": (CGS.format(32), -6),
    "tab/tab_D_minimal_click03": (MIN.format("Click 03"), -8),
    "tab/tab_E_minimal_tiny": (MIN.format("Tiny Click"), -8),
    "tab/tab_F_casual_44": (CGS.format(44), -8),
    "tab/tab_G_casual_01": (CGS.format(1), -8),
    "open/open_D_casual_17": (CGS.format(17), -6),
    "open/open_E_casual_42": (CGS.format(42), -6),
    "open/open_F_casual_13": (CGS.format(13), -6),
    "open/open_G_casual_41": (CGS.format(41), -6),
    "coin/coin_D_casual_15": (CGS.format(15), -5),
    "coin/coin_E_casual_28": (CGS.format(28), -5),
    "coin/coin_F_hints_coinbag": (HINTS.format("Coin Bag Reward"), -5),
    "coin/coin_G_hints_vibescoin": (HINTS.format("Positive Vibes Coin"), -5),
    "coin/coin_H_hints_scorepoint": (HINTS.format("Score Point 2"), -5),
    "coin/coin_I_collect_01": (COLL.format(1), -5),

    # Шаг 2: награды. Третье число — предельная длина в секундах (дальше плавное затухание).
    "levelup/levelup_B_hints_magicscore5": (HINTS.format("Magic Score 5"), -4, 1.8),
    "levelup/levelup_C_hints_brightest": (HINTS.format("Brightest Star 3"), -4, 1.5),
    "levelup/levelup_D_hints_approved": (HINTS.format("Approved 1"), -4, 1.5),
    "levelup/levelup_E_casual_11": (CGS.format(11), -4, 1.8),
    "levelup/levelup_F_casual_12": (CGS.format(12), -4, 1.4),
    "badge/badge_B_hints_bellstar": (HINTS.format("Bell Star 2"), -5, 1.2),
    "badge/badge_C_hints_shimmery": (HINTS.format("Shimmery Reward 5"), -5, 1.0),
    "badge/badge_D_hints_notified": (HINTS.format("Notified 2"), -5, 0.8),
    "badge/badge_E_hints_discovery": (HINTS.format("Discovery 1"), -5, 1.4),
    "badge/badge_F_hints_soloshimmer": (HINTS.format("Solo Shimmer 2"), -5, 1.0),
    "chest/chest_B_hints_cosmicreveal": (HINTS.format("Cosmic Reveal"), -4, 2.2),
    "chest/chest_C_hints_ascending": (HINTS.format("Ascending Mystery 1"), -4, 2.2),
    "chest/chest_D_hints_harp4": (HINTS.format("Harp 4"), -4, 1.4),
    "chest/chest_E_casual_33": (CGS.format(33), -4, 1.2),
    "chest/chest_F_casual_45": (CGS.format(45), -4, 1.2),
    "unlock/unlock_B_hints_unlocked": (HINTS.format("Unlocked Secret"), -5, 1.6),
    "unlock/unlock_C_hints_magicscore8": (HINTS.format("Magic Score 8"), -5, 1.3),
    "unlock/unlock_D_hints_retrostar": (HINTS.format("Retro Star 2"), -5, 1.0),
    "unlock/unlock_E_hints_checkpoint": (HINTS.format("Checkpoint 2"), -5, 1.0),
    "unlock/unlock_F_casual_18": (CGS.format(18), -5, 1.0),

    # Шаг 4: партия.
    "zonk/zonk_B_casual_10": (CGS.format(10), -4, 1.4),
    "zonk/zonk_C_casual_25": (CGS.format(25), -4, 1.4),
    "zonk/zonk_D_casual_23": (CGS.format(23), -4, 1.4),
    "zonk/zonk_E_hints_retrodesc": (HINTS.format("Retro Star Descending 3"), -4, 1.2),
    "zonk/zonk_F_hints_marimbadesc": (HINTS.format("Marimba 3 Notes Descend"), -4, 1.2),
    "bank/bank_B_hints_scorepoint": (HINTS.format("Score Point 2"), -5, 0.8),
    "bank/bank_C_hints_notified": (HINTS.format("Notified 2"), -5, 0.8),
    "bank/bank_D_casual_26": (CGS.format(26), -5, 0.7),
    "bank/bank_E_casual_27": (CGS.format(27), -5, 0.6),
    "bank/bank_F_casual_38": (CGS.format(38), -5, 0.6),
    "hot/hot_C_hints_mellowhint": (HINTS.format("Mellow Hint 2"), -4, 1.3),
    "hot/hot_D_collect_06": (COLL.format(6), -4, 1.2),
    "hot/hot_E_collect_07": (COLL.format(7), -4, 1.0),
    "hot/hot_F_casual_08": (CGS.format(8), -4, 1.0),
    "win/win_B_hints_brightest": (HINTS.format("Brightest Star 3"), -3, 1.6),
    "win/win_C_hints_approved": (HINTS.format("Approved 1"), -3, 1.6),
    "win/win_D_hints_positivevibes": (HINTS.format("Positive Vibes Coin"), -3, 1.2),
    "win/win_E_casual_11": (CGS.format(11), -3, 2.0),
    "win/win_F_casual_12": (CGS.format(12), -3, 1.4),
    "lose/lose_B_casual_43": (CGS.format(43), -5, 1.8),
    "lose/lose_C_casual_48": (CGS.format(48), -5, 1.8),
    "lose/lose_D_casual_49": (CGS.format(49), -5, 1.6),
    "lose/lose_E_casual_02": (CGS.format(2), -5, 0.8),
    "lose/lose_F_hints_mysterious": (HINTS.format("Mysterious Chapter"), -5, 2.0),
}


def read_wav(path):
    """Любой PCM или float wav -> (моно сигнал, частота)."""
    import struct
    with open(path, "rb") as f:
        data = f.read()
    pos, fmt, raw = 12, None, None
    while pos + 8 <= len(data):
        cid = data[pos:pos + 4]
        size = struct.unpack("<I", data[pos + 4:pos + 8])[0]
        body = data[pos + 8:pos + 8 + size]
        if cid == b"fmt ":
            tag, ch, rate, _, _, bits = struct.unpack("<HHIIHH", body[:16])
            if tag == 0xFFFE:
                tag = struct.unpack("<H", body[24:26])[0]
            fmt = (tag, ch, rate, bits)
        elif cid == b"data":
            raw = body
        pos += 8 + size + (size & 1)
    tag, ch, rate, bits = fmt
    if tag == 3:
        x = np.frombuffer(raw[: len(raw) // 4 * 4], "<f4").astype(float)
    elif bits == 16:
        x = np.frombuffer(raw[: len(raw) // 2 * 2], "<i2") / 32768.0
    elif bits == 24:
        b = np.frombuffer(raw[: len(raw) // 3 * 3], np.uint8).reshape(-1, 3).astype(np.int32)
        v = b[:, 0] | (b[:, 1] << 8) | (b[:, 2] << 16)
        x = np.where(v >= 1 << 23, v - (1 << 24), v) / float(1 << 23)
    else:
        x = np.frombuffer(raw[: len(raw) // 4 * 4], "<i4") / float(1 << 31)
    return x[: len(x) // ch * ch].reshape(-1, ch).mean(axis=1), rate


def resample(x, rate):
    """Смена частоты через спектр (обрезка выше новой частоты Найквиста — без наложений)."""
    if rate == RATE:
        return x
    n_out = int(round(len(x) * RATE / rate))
    spec = np.fft.rfft(x)
    keep = n_out // 2 + 1
    out = np.zeros(keep, dtype=complex)
    m = min(keep, len(spec))
    out[:m] = spec[:m]
    return np.fft.irfft(out, n_out) * (n_out / len(x))


def prepare(source, peak_db, max_s=None):
    x, rate = read_wav(os.path.join(PACKS, source))
    x = resample(x, rate)
    level = np.abs(x)
    start = np.nonzero(level > level.max() * 0.003)[0]
    x = x[max(0, start[0] - int(RATE * 0.001)):] if len(start) else x
    if max_s is not None and len(x) > int(RATE * max_s):
        # Длинный хвост: обрезать, последние 0.35 с плавно в ноль.
        x = x[: int(RATE * max_s)].copy()
        fade = int(RATE * 0.35)
        x[-fade:] *= np.linspace(1.0, 0.0, fade) ** 2
    return finish(x, peak_db, fade_ms=8)


# ---------- шаг 5: кости (Kenney Casino Audio, CC0; WAV в Tools/Audio/Packs/KenneyCasino) ----------
# Стук по одному удару (о стенку стакана, о стол) — отдельные удары, вырезанные из записей: в игре
# каждый удар звучит своим вариантом. Для прослушивания набор склеивается в «очередь» ударов (_set).

KENNEY = os.path.join(ROOT, "Tools", "Audio", "Packs", "KenneyCasino")


def kenney(name):
    x, rate = read_wav(os.path.join(KENNEY, name + ".wav"))
    return resample(x, rate)


def hits(x, length=0.09, count=6, min_gap=0.05):
    """Самые сильные отдельные удары записи: начало удара по росту огибающей, вырезка length с затуханием."""
    hop = int(RATE * 0.003)
    env = np.array([np.abs(x[i:i + hop]).max() for i in range(0, len(x) - hop, hop)])
    peak = env.max() + 1e-9
    onsets = []
    for i in range(2, len(env)):
        if env[i] > peak * 0.18 and env[i] > env[i - 2] * 2.0:
            onsets.append((env[i], i * hop))
    onsets.sort(reverse=True)
    chosen = []
    for strength, pos in onsets:
        if all(abs(pos - p) > RATE * min_gap for p in chosen):
            chosen.append(pos)
        if len(chosen) >= count:
            break
    out = []
    n = int(RATE * length)
    for pos in sorted(chosen):
        seg = x[max(0, pos - int(RATE * 0.002)): pos + n].copy()
        tail = int(len(seg) * 0.6)
        seg[-tail:] *= np.linspace(1.0, 0.0, tail) ** 2
        out.append(seg)
    return out


def hit_set(segments, peak_db):
    return [finish(s, peak_db, fade_ms=3) for s in segments]


def preview(segments, seed, gap=(0.09, 0.2)):
    """Очередь ударов набора с неровными паузами и громкостью — как в игре."""
    rng = np.random.default_rng(seed)
    parts, t = [], 0.0
    for _ in range(2):
        for s in segments:
            parts.append((t, s, rng.uniform(0.55, 1.0)))
            t += rng.uniform(*gap)
    return finish(place(t + 0.2, *parts), -4)


def muffle(x, cutoff=2500):
    """Глуше (стук внутри стакана): срезать верх."""
    return lowpass(x, cutoff)


def slam_wood():
    """Удар кулаком по столу: низкий деревянный «бум» и короткий шлепок."""
    body = modal(0.35, [(85, 1.0, 14), (190, 0.6, 22), (420, 0.3, 40)], seed=95)
    slap = lowpass(noise(0.03, 96), 3000) * env_exp(t_axis(0.03), 120)
    return place(0.4, (0, body, 1.0), (0, slap, 0.6))


def slam_a():
    return finish(slam_wood(), -3)


def slam_b():
    """Удар кулаком, и кости на столе подпрыгивают: «бум» и россыпь стуков после."""
    bounce = hits(kenney("dice-throw-3"), 0.08, 4)
    parts = [(0, slam_wood(), 1.0)]
    for i, s in enumerate(bounce):
        parts.append((0.12 + i * 0.07, s, 0.35 - i * 0.05))
    return finish(place(0.7, *parts), -3)


def shake_trim(name):
    """Тряска: запись до 0.85 с (автоматическая тряска 0.55–0.85 с), конец плавно."""
    x = kenney(name)
    n = int(RATE * 0.85)
    if len(x) > n:
        x = x[:n].copy()
        f = int(RATE * 0.2)
        x[-f:] *= np.linspace(1.0, 0.0, f)
    return finish(x, -4)


# Каждый вариант — отдельная функция (вызов лениво): после уборки паков исходников невыбранных вариантов нет,
# такой вариант пропускается, а выбранные по-прежнему пересобираются.

def _shake_hits():
    return hits(kenney("dice-shake-2"), 0.07, 4) + hits(kenney("dice-shake-3"), 0.07, 4)


def dice_sets():
    """Наборы ударов: папка/имя -> функция, дающая список ударов (пишутся по одному и очередью для прослушивания)."""
    return {
        "cuphit/cuphit_A_shake_muffled": lambda: hit_set([muffle(s) for s in _shake_hits()], -6),
        "cuphit/cuphit_B_shake": lambda: hit_set(_shake_hits(), -6),
        "cuphit/cuphit_C_grab": lambda: hit_set(hits(kenney("dice-grab-1"), 0.08, 3) + hits(kenney("dice-grab-2"), 0.08, 3), -6),
        "cuphit/cuphit_D_chips": lambda: hit_set([muffle(kenney(f"chips-collide-{i}"), 4000) for i in range(1, 5)], -6),
        "tablehit/tablehit_A_die": lambda: hit_set([hits(kenney(f"die-throw-{i}"), 0.11, 1)[0] for i in range(1, 5)], -5),
        "tablehit/tablehit_B_dice": lambda: hit_set(hits(kenney("dice-throw-1"), 0.1, 3) + hits(kenney("dice-throw-3"), 0.1, 3), -5),
        "tablehit/tablehit_C_plastic": lambda: hit_set([kenney(f"chips-stack-{i}") for i in (1, 2, 5)], -5),
    }


def dice_singles():
    """Звуки целиком (не наборы): тряска, отложить кость, удар кулаком, взмах. Имя -> функция."""
    return {
        "rattle/rattle_A_shake1": lambda: shake_trim("dice-shake-1"),
        "rattle/rattle_B_shake2": lambda: shake_trim("dice-shake-2"),
        "rattle/rattle_C_shake3": lambda: shake_trim("dice-shake-3"),
        "keep/keep_A_chiplay1": lambda: finish(kenney("chip-lay-1"), -6),
        "keep/keep_B_chiplay3": lambda: finish(kenney("chip-lay-3"), -6),
        "keep/keep_C_chipstack1": lambda: finish(kenney("chips-stack-1"), -6),
        "keep/keep_D_die4": lambda: finish(hits(kenney("die-throw-4"), 0.12, 1)[0], -6),
        "keep/keep_E_grab": lambda: finish(kenney("dice-grab-1"), -6),
        "slam/slam_A_synth_wood": slam_a,
        "slam/slam_B_synth_wood_dice": slam_b,
        "whoosh/whoosh_A_cardslide1": lambda: finish(kenney("card-slide-1"), -6),
        "whoosh/whoosh_B_cardslide5": lambda: finish(kenney("card-slide-5"), -6),
        "whoosh/whoosh_C_cardshove1": lambda: finish(kenney("card-shove-1"), -6),
        "whoosh/whoosh_D_cardfan1": lambda: finish(kenney("card-fan-1"), -6),
        "whoosh/whoosh_E_casual17": lambda: prepare(CGS.format(17), -6),
    }


def try_make(name, make):
    """Вариант без исходника (пак почищен) пропускается."""
    try:
        return make()
    except FileNotFoundError:
        print(f"skip {name}: no source")
        return None


def save_dice():
    for name, make in dice_sets().items():
        segments = try_make(name, make)
        if segments is None:
            continue
        save(name + "_set", preview(segments, abs(hash(name)) % 1000))
        # Удары по одному — для игры; в списке прослушивания не показываются (подпапка parts).
        folder, base = name.split("/")
        for i, s in enumerate(segments, 1):
            save(f"{folder}/parts/{base}_{i}", s)
    for name, make in dice_singles().items():
        x = try_make(name, make)
        if x is not None:
            save(name, x)


# ---------- шаг 6: гром (синтез) и сундук (тряска + открытие) ----------

def brown(duration, seed):
    """«Коричневый» шум: сильный низ, как гул."""
    w = np.random.default_rng(seed).normal(0, 1, int(RATE * duration))
    x = np.cumsum(w)
    x -= lowpass(x, 8)          # убрать уход в сторону (очень медленную составляющую)
    return x / (np.abs(x).max() + 1e-9)


def bursts(duration, times, decays, gains, attack=0.02):
    """Огибающая раскатов: сумма всплесков (время, спад, сила)."""
    t = t_axis(duration)
    env = np.zeros_like(t)
    for start, decay, gain in zip(times, decays, gains):
        u = t - start
        env += np.where(u >= 0, gain * np.clip(u / attack, 0, 1) * np.exp(-np.maximum(u, 0) * decay), 0)
    return env


def crack(duration, seed):
    """Треск молнии: россыпь резких щелчков в первые доли секунды, яркий верх."""
    rng = np.random.default_rng(seed)
    x = np.zeros(int(RATE * duration))
    for _ in range(60):
        pos = int(RATE * rng.exponential(0.05))
        if pos < len(x) - 200:
            x[pos:pos + 200] += rng.normal(0, 1, 200) * np.exp(-np.arange(200) / 25) * rng.uniform(0.3, 1)
    return highpass(x, 900)


def thunder(duration, rolls, crack_gain, cutoff, seed):
    rumble = lowpass(brown(duration, seed), cutoff) * 0.7 + lowpass(noise(duration, seed + 1), cutoff * 2.5) * 0.3
    times, decays, gains = zip(*rolls)
    out = rumble * bursts(duration, times, decays, gains)
    if crack_gain > 0:
        out = place(duration, (0, out / (np.abs(out).max() + 1e-9), 1.0), (0, crack(0.6, seed + 2), crack_gain))
    fade = int(RATE * 0.6)
    out[-fade:] *= np.linspace(1, 0, fade) ** 2
    return out


def thunder_near():
    """Близкий удар: резкий треск и сразу тяжёлый раскат."""
    return finish(thunder(3.5, [(0.0, 2.2, 1.0), (0.35, 1.6, 0.7), (1.1, 1.4, 0.45)], 0.5, 180, 200), -2)


def thunder_far():
    """Далёкий раскат: без треска, мягкий нарастающий гул."""
    return finish(thunder(4.0, [(0.2, 1.3, 0.7), (0.8, 1.0, 1.0), (1.8, 1.2, 0.6)], 0.0, 120, 210), -4)


def thunder_rolling():
    """Долгий перекат: несколько волн гула одна за другой."""
    return finish(thunder(5.0, [(0.0, 1.8, 0.8), (0.6, 1.5, 1.0), (1.4, 1.3, 0.8), (2.3, 1.2, 0.6), (3.2, 1.2, 0.4)],
                          0.25, 150, 220), -3)


def thunder_double():
    """Двойной удар: треск, раскат, ещё треск потише."""
    first = thunder(2.0, [(0.0, 2.5, 1.0), (0.3, 1.8, 0.6)], 0.5, 170, 230)
    second = thunder(3.0, [(0.0, 1.8, 0.7), (0.5, 1.3, 0.5)], 0.3, 150, 240)
    return finish(place(4.0, (0, first, 1.0), (0.9, second, 0.7)), -2)


def wood_knock(seed, base=420):
    """Стук деревянного ящика: короткий низкий удар корпуса."""
    rng = np.random.default_rng(seed)
    f = base * rng.uniform(0.9, 1.1)
    return modal(0.12, [(f, 1.0, 45), (f * 2.3, 0.5, 70), (f * 4.1, 0.2, 110)], seed)


def chest_shake(jingle=True, rattle=False):
    """Тряска сундука 0.8 с: стук на каждом качании, всё громче; внутри звенят монеты (или гремят кости)."""
    parts = []
    swings = 13
    for i in range(swings):
        t = 0.8 * (i + 0.5) / swings
        g = 0.25 + 0.75 * (i / (swings - 1))
        parts.append((t, wood_knock(300 + i), g))
        if jingle and i % 2 == 0:
            parts.append((t + 0.01, bell(np.random.default_rng(400 + i).uniform(2400, 3600), 0.15, 25, 400 + i), 0.25 * g))
    if rattle:
        r = muffle(kenney("dice-shake-3"), 3000)[: int(RATE * 0.85)]
        r = r * np.linspace(0.2, 1.0, len(r))
        parts.append((0, r, 0.6))
    return finish(place(1.0, *parts), -5)


def creak(duration=0.35, seed=500):
    """Скрип крышки: частые «прилипания» (трение), частота растёт, через резонанс дерева."""
    rng = np.random.default_rng(seed)
    x = np.zeros(int(RATE * duration))
    t, pos = 0.0, 0
    while pos < len(x) - 50:
        rate = 35 + 70 * (t / duration)
        x[pos] += rng.uniform(0.6, 1.0)
        t += 1.0 / rate * rng.uniform(0.85, 1.15)
        pos = int(t * RATE)
    y = biquad_bandpass(x, 700, 6) + 0.6 * biquad_bandpass(x, 1500, 8)
    return y * np.sin(np.pi * np.clip(t_axis(duration) / duration, 0, 1)) ** 0.5


def lid_thud(seed=510):
    return modal(0.25, [(140, 1.0, 22), (310, 0.5, 35), (650, 0.2, 60)], seed)


def sparkle(seed, count=10, spread=0.5):
    rng = np.random.default_rng(seed)
    return place(spread + 0.4, *[(rng.uniform(0, spread), bell(rng.uniform(2500, 4500), 0.35, 12, seed + i), 0.3)
                                  for i in range(count)])


def chest_open_a():
    """Крышка скрипнула, откинулась (глухой стук), и блеск сокровища."""
    return finish(place(1.4, (0, creak(), 0.6), (0.3, lid_thud(), 0.9), (0.35, sparkle(520), 0.8),
                        (0.4, marimba(784, 0.8, 5), 0.5), (0.45, marimba(1046.5, 0.8, 5), 0.5)), -4)


def chest_open_pack(name, max_s, thud=True):
    """Стук крышки и звук пака поверх."""
    x = prepare(HINTS.format(name), -4, max_s)
    parts = [(0.08 if thud else 0, x, 1.0)]
    if thud:
        parts.insert(0, (0, lid_thud(530), 0.7))
    return finish(place(max_s + 0.2, *parts), -4)


# 11.11: синтез грома («слишком электрический») и сундука автору не подошёл — функции выше остаются для истории,
# в Trial не пишутся. Сундук — из записей Kenney RPG Audio и Impact Sounds (CC0, Tools/Audio/Packs).

KENNEY_RPG = os.path.join(ROOT, "Tools", "Audio", "Packs", "KenneyRpg")
KENNEY_IMPACT = os.path.join(ROOT, "Tools", "Audio", "Packs", "KenneyImpact")


def pack(folder, name):
    x, rate = read_wav(os.path.join(folder, name + ".wav"))
    return resample(x, rate)


def trim(x, max_s, fade_s=0.15):
    if len(x) <= int(RATE * max_s):
        return x
    x = x[: int(RATE * max_s)].copy()
    f = int(RATE * fade_s)
    x[-f:] *= np.linspace(1, 0, f) ** 2
    return x


def box_shake(knocks, coins, count, seed):
    """Тряска сундука 0.8 с: удары по дереву вразнобой, всё громче; монеты внутри звенят на сильных ударах."""
    rng = np.random.default_rng(seed)
    parts = []
    for i in range(count):
        t = 0.8 * (i + 0.5) / count + rng.uniform(-0.01, 0.01)
        g = 0.3 + 0.7 * (i / (count - 1)) ** 1.3
        parts.append((t, knocks[i % len(knocks)], g))
        if coins is not None and i >= count // 3 and i % 2 == 1:
            start = int(rng.uniform(0, max(1, len(coins) - RATE * 0.15)))
            bit = coins[start:start + int(RATE * 0.15)].copy()
            bit *= np.linspace(1, 0, len(bit))
            parts.append((t + 0.015, bit, 0.5 * g))
    return finish(place(1.05, *parts), -5)


def chest_scene(parts, peak=-4):
    """Открытие: части по времени (время, сигнал, громкость)."""
    end = max(start + len(sig) / RATE for start, sig, _ in parts) + 0.05
    return finish(place(end, *parts), peak)


THUNDER = "ThunderSoundSetVol1/Wav/Thunder_TpopAudio_{:03d}.wav"


def thunder_take(n, max_s=6.0, fade_s=1.4):
    """Запись грома (Thunder Sound Set Vol 1): до max_s секунд, долгий плавный хвост."""
    x, rate = read_wav(os.path.join(PACKS, THUNDER.format(n)))
    x = resample(x, rate)
    level = np.abs(x)
    start = np.nonzero(level > level.max() * 0.01)[0]
    x = x[max(0, start[0] - int(RATE * 0.01)):] if len(start) else x
    if len(x) > int(RATE * max_s):
        x = x[: int(RATE * max_s)].copy()
        f = int(RATE * fade_s)
        x[-f:] *= np.linspace(1, 0, f) ** 2
    return finish(x, -3, fade_ms=50)


def rpg(name):
    return pack(KENNEY_RPG, name)


def impact(kind):
    return [pack(KENNEY_IMPACT, f"{kind}_{i:03d}") for i in range(5)]


def step6_sounds():
    """Гром и сундук: имя -> функция (лениво, см. try_make)."""
    return {
        **{f"thunder/thunder_{c}_rec{n}": (lambda n=n: thunder_take(n)) for c, n in zip("ABCDEF", range(1, 7))},
        "chestshake/chestshake_A_wood_coins": lambda: box_shake(impact("impactWood_light"), rpg("handleCoins"), 9, 600),
        "chestshake/chestshake_B_plank_coins": lambda: box_shake(impact("impactPlank_medium"), rpg("handleCoins"), 9, 601),
        "chestshake/chestshake_C_wood": lambda: box_shake(impact("impactWood_light"), None, 9, 602),
        # Защёлка, скрип, крышка откинулась, монеты.
        "chestopen/chestopen_A_latch_creak_coins": lambda: chest_scene([
            (0, rpg("metalLatch"), 0.4), (0.1, rpg("creak3"), 0.7), (0.32, rpg("bookClose"), 0.6), (0.36, rpg("handleCoins"), 0.8)]),
        # Защёлка, долгий скрип, тяжёлая крышка, блеск (Bell Star).
        "chestopen/chestopen_B_latch_creak_heavy_star": lambda: chest_scene([
            (0, rpg("metalLatch"), 0.4), (0.08, trim(rpg("creak1"), 0.45), 0.7), (0.5, rpg("doorClose_4"), 0.5),
            (0.52, prepare(HINTS.format("Bell Star 2"), -4, 1.1), 0.7)]),
        # Щелчок, скрип, монеты сыплются.
        "chestopen/chestopen_C_click_creak_coins": lambda: chest_scene([
            (0, rpg("metalClick"), 0.5), (0.12, trim(rpg("creak2"), 0.5), 0.6), (0.5, rpg("handleCoins"), 0.8),
            (0.62, rpg("handleCoins2"), 0.6)]),
        # Защёлка и скрип двери (крышка тяжёлая), потом монеты.
        "chestopen/chestopen_D_latch_door_coins": lambda: chest_scene([
            (0, rpg("metalLatch"), 0.4), (0.08, trim(rpg("doorOpen_1"), 0.9), 0.7), (0.7, rpg("handleCoins"), 0.7)]),
        # Защёлка, короткий скрип, крышка, и волшебное «сокровище» (Brightest Star).
        "chestopen/chestopen_E_latch_creak_magic": lambda: chest_scene([
            (0, rpg("metalLatch"), 0.4), (0.1, rpg("creak3"), 0.6), (0.32, rpg("bookClose"), 0.5),
            (0.34, prepare(HINTS.format("Brightest Star 3"), -4, 1.3), 0.8)]),
    }


# ---------- выбор автора: из Trial в игру ----------
# Пробный вариант -> файл в Art/Audio/Sfx (на него ссылается SoundConfig, генератор Zonk/Setup/Sounds).
FINAL_DIR = os.path.join(ROOT, "Assets", "ZonkContent", "Art", "Audio", "Sfx")
FINAL = {
    "click/click_C_synth_plastic": "ui_click",     # 11.11: один щелчок на все кнопки
    "open/open_A_synth_swish": "ui_window_open",   # 11.11
    "coin/coin_F_hints_coinbag": "ui_coin",        # 11.11
    "tab/tab_B2_page_soft": "ui_tab",              # 11.11: мягкий глухой шелест
    "levelup/levelup_B_hints_magicscore5": "reward_levelup",   # 11.11
    "badge/badge_C_hints_shimmery": "reward_badge",            # 11.11
    "chestopen/chestopen_B_latch_creak_heavy_star": "reward_chest",   # 11.11: защёлка, скрип, крышка, блеск (было Ascending Mystery)
    "chestshake/chestshake_B_plank_coins": "reward_chest_shake",      # 11.11: доска и монеты, 0.8 с
    "thunder/thunder_C_rec3": "weather_thunder",                      # 11.11: Thunder Sound Set Vol 1, запись 3
    "unlock/unlock_D_hints_retrostar": "reward_unlock",        # 11.11
    "zonk/zonk_C_casual_25": "match_zonk",                     # 11.11
    "bank/bank_B_hints_scorepoint": "match_bank",              # 11.11
    "win/win_A_synth_fanfare": "match_win",                    # 11.11
    "lose/lose_C_casual_48": "match_lose",                     # 11.11
    "hot/hot_A_synth_fire": "match_hot",                       # 11.11: «ну пусть A будет»
    "rattle/rattle_B_shake2": "dice_rattle",                   # 11.11: подложка автотряски под стуком
    "keep/keep_D_die4": "dice_keep",                           # 11.11
    "slam/slam_A_synth_wood": "match_slam",                    # 11.11: кулак соперника
    "whoosh/whoosh_B_cardslide5": "dice_whoosh",               # 11.11
}
# Наборы ударов (играют вразнобой): все удары набора -> <имя>_<n>.
FINAL_SETS = {
    "cuphit/parts/cuphit_A_shake_muffled": "dice_cuphit",      # 11.11: стук о стакан, 8 ударов
    "tablehit/parts/tablehit_B_dice": "dice_table",            # 11.11: удар о стол, 5 ударов
}


def copy_final():
    import shutil
    os.makedirs(FINAL_DIR, exist_ok=True)
    for trial, final in FINAL.items():
        source = os.path.join(OUT, trial + ".wav")
        if not os.path.exists(source):
            print(f"MISSING {trial}: Sfx/{final}.wav not updated")
            continue
        shutil.copyfile(source, os.path.join(FINAL_DIR, final + ".wav"))
        print(f"-> Sfx/{final}.wav")
    for trial, final in FINAL_SETS.items():
        n = 1
        while os.path.exists(os.path.join(OUT, f"{trial}_{n}.wav")):
            shutil.copyfile(os.path.join(OUT, f"{trial}_{n}.wav"), os.path.join(FINAL_DIR, f"{final}_{n}.wav"))
            n += 1
        print(f"-> Sfx/{final}_1..{n - 1}.wav")


if __name__ == "__main__":
    for name, make in SOUNDS.items():
        save(name, make())
    for name, pick in PICKS.items():
        x = try_make(name, lambda pick=pick: prepare(*pick))
        if x is not None:
            save(name, x)
    save_dice()
    for name, make in step6_sounds().items():
        x = try_make(name, make)
        if x is not None:
            save(name, x)
    copy_final()
