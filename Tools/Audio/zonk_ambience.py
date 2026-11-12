"""Фон окружения локаций синтезом: бесшовные петли для прослушивания до ввода в игру.

Запуск (Python из Blender, в нём есть numpy):
    "P:/ProgramFiles/Others/Blender/3.6/python/bin/python.exe" -I Tools/Audio/zonk_ambience.py

Выход: Assets/ZonkContent/Art/Audio/Trial/ambience/<локация>_<буква>_<что>.wav (44.1 кГц, 16 бит, моно, LOOP секунд).
Всё считается «по кругу»: шум фильтруется в частотах (круговая свёртка), события заворачиваются через конец петли,
медленные волны укладываются в петлю целое число раз — поэтому стык петли не слышен, склейка не нужна.
Громкость всех вариантов выровнена (RMS), чтобы сравнивать звук, а не громкость. Прослушивание —
Tools/Audio/make_ambience_page.py -> listen_ambience.html. В игру ничего не подключается: это отдельный шаг после выбора.
"""

import math
import os
import wave

import numpy as np

RATE = 44100
LOOP = 24.0                       # длина петли, секунд: в браузере петля целиком в памяти (моно 24 с ≈ 4,6 МБ)
N = int(RATE * LOOP)
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, "Assets", "ZonkContent", "Art", "Audio", "Trial", "ambience")
FREQS = np.fft.rfftfreq(N, 1.0 / RATE)
T = np.arange(N) / RATE


# ---------- кирпичики (всё по кругу) ----------

def rng(seed):
    return np.random.default_rng(seed)


def shaped_noise(seed, shape):
    """Шум с заданной АЧХ: shape(f) -> множитель. Круговой: петля без стыка."""
    spec = np.fft.rfft(rng(seed).standard_normal(N))
    x = np.fft.irfft(spec * shape(FREQS), N)
    return x / (np.abs(x).max() + 1e-9)


def band(lo, hi, soft=0.5):
    """Полоса lo…hi Гц с мягкими краями (soft — доля октавы)."""
    def shape(f):
        f = np.maximum(f, 1.0)
        low = 1.0 / (1.0 + (lo / f) ** (2.0 / soft))
        high = 1.0 / (1.0 + (f / hi) ** (2.0 / soft))
        return low * high
    return shape


def pinkish(slope):
    """Наклон спектра: 0.5 — розовый, 1.0 — коричневый."""
    return lambda f: 1.0 / np.maximum(f, 20.0) ** slope


def mul(*shapes):
    return lambda f: np.prod([s(f) for s in shapes], axis=0)


def lfo(cycles, phase=0.0):
    """Медленное колебание 0…1, целое число раз за петлю (стык без скачка)."""
    return 0.5 + 0.5 * np.cos(2 * np.pi * cycles * T / LOOP + phase)


def smooth_random(seed, points, power=1.0):
    """Плавная случайная кривая 0…1 по кругу: points узлов, сглаживание косинусом."""
    values = rng(seed).random(points) ** power
    pos = T / LOOP * points
    i = np.floor(pos).astype(int) % points
    j = (i + 1) % points
    k = (1 - np.cos(np.pi * (pos - np.floor(pos)))) * 0.5
    return values[i] * (1 - k) + values[j] * k


def add(buf, sig, start, gain=1.0):
    """Событие в петлю с заворотом через конец."""
    s = int(start * RATE) % N
    n = len(sig)
    first = min(n, N - s)
    buf[s:s + first] += sig[:first] * gain
    if n > first:
        rest = sig[first:]
        while len(rest):
            m = min(len(rest), N)
            buf[:m] += rest[:m] * gain
            rest = rest[m:]


def env(duration, attack, decay):
    t = np.arange(int(RATE * duration)) / RATE
    return np.clip(t / max(attack, 1e-4), 0, 1) * np.exp(-t * decay)


def burst(seed, duration, lo, hi, attack, decay):
    """Короткий шумовой щелчок или всплеск в полосе (фильтр в частотах, по длине события)."""
    n = int(RATE * duration)
    f = np.fft.rfftfreq(n, 1.0 / RATE)
    x = np.fft.irfft(np.fft.rfft(rng(seed).standard_normal(n)) * band(lo, hi, 0.6)(f), n)
    x /= np.abs(x).max() + 1e-9
    return x * env(duration, attack, decay)


def tone(duration, f0, f1, decay, harmonics=((1, 1.0),), attack=0.002, curve=1.0):
    """Тон со скольжением высоты f0 -> f1 (curve > 1 — быстрее в начале) и спадом."""
    n = int(RATE * duration)
    u = (np.arange(n) / n) ** (1.0 / curve)
    freq = f0 + (f1 - f0) * u
    phase = 2 * np.pi * np.cumsum(freq) / RATE
    out = sum(a * np.sin(phase * h) for h, a in harmonics)
    return out * env(duration, attack, decay)


def reverb(x, seconds, wet, seed=99, damp=3000):
    """Комната: круговая свёртка с затухающим шумом (хвост заворачивается — петля без стыка)."""
    n = int(RATE * seconds)
    ir = rng(seed).standard_normal(n) * np.exp(-np.arange(n) / RATE * 6.9 / seconds)
    full = np.zeros(N)
    full[:n] = ir
    spec_ir = np.fft.rfft(full) * (1.0 / (1.0 + (FREQS / damp) ** 2))
    wet_sig = np.fft.irfft(np.fft.rfft(x) * spec_ir, N)
    wet_sig *= np.sqrt(np.mean(x ** 2) / (np.mean(wet_sig ** 2) + 1e-12))
    return x * (1 - wet) + wet_sig * wet


def filt(x, shape):
    return np.fft.irfft(np.fft.rfft(x) * shape(FREQS), N)


def events(seed, rate_per_s, cluster=0.0):
    """Случайные моменты событий в петле (пуассон), cluster — доля событий парами-тройками рядом."""
    r = rng(seed)
    times = list(np.sort(r.random(r.poisson(rate_per_s * LOOP)) * LOOP))
    extra = []
    for t in times:
        if r.random() < cluster:
            for _ in range(r.integers(1, 3)):
                extra.append(t + r.uniform(0.02, 0.12))
    return sorted(times + extra), r


def level(x, rms_db=-24.0):
    """Выровнять громкость по RMS, пик не выше −1 дБ."""
    x = x - np.mean(x)
    x = x * (10 ** (rms_db / 20) / (np.sqrt(np.mean(x ** 2)) + 1e-12))
    peak = np.abs(x).max()
    if peak > 0.89:
        x *= 0.89 / peak
    return x


def save(name, x):
    os.makedirs(OUT, exist_ok=True)
    path = os.path.join(OUT, name + ".wav")
    data = (np.clip(x, -1, 1) * 32767).astype("<i2")
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(RATE)
        w.writeframes(data.tobytes())
    print(f"{name}.wav  {LOOP:.0f} с")


# ---------- слои ----------

def pop(seed, size=1.0):
    """Потрескивание полена: короткий мягкий щелчок с «телом» дерева (полоса 400–2500 Гц, спад за миллисекунды),
    не шумовой всплеск — тот звучит как рвущаяся бумага."""
    r = rng(seed)
    n = int(RATE * 0.03)
    t = np.arange(n) / RATE
    body = np.sin(2 * np.pi * r.uniform(700, 1600) * t) * np.exp(-t * r.uniform(250, 450))
    tick = burst(seed, 0.03, 500, 2500, 0.0004, r.uniform(500, 900))
    return (body * 0.6 + tick * 0.5) * size


def crackle(seed, size=1.0):
    """Треск углей: очень короткий сухой щелчок (несколько миллисекунд) в полосе 1,2–6 кГц. Короткий — значит
    «трещит»; длинный шумовой всплеск звучит как рвущаяся бумага."""
    r = rng(seed)
    return burst(seed, 0.015, 800, 4000, 0.0003, r.uniform(500, 900)) * size


def embers(seed, rate=35.0):
    """Угли: плотное мелкое потрескивание — десятки крошечных тихих щелчков в секунду, «шипение» очага.
    Именно оно слышится как огонь; ровный шум без щелчков звучит как ветер."""
    out = np.zeros(N)
    times, r = events(seed, rate)
    for i, t in enumerate(times):
        add(out, burst(seed * 7000 + i % 997, 0.008, 900, 4000, 0.0003, r.uniform(700, 1300)), t, r.uniform(0.1, 0.4))
    return out


def flutter_bed(seed, gusty=False):
    """Трепет пламени: глухой низкий шорох, который быстро и неровно колышется (8–20 раз в секунду), как язык огня."""
    low = shaped_noise(seed, band(70, 400, 0.6))
    flick = smooth_random(seed + 1, int(LOOP * 14), power=1.5)              # быстрые неровные всплески
    swell = 0.6 + 0.4 * smooth_random(seed + 2, 10)
    if gusty:
        # Огонь не сильный: почти всё время тихо, изредка разгорается порывом тяги (редкие пики кривой).
        swell = 0.25 + 0.75 * smooth_random(seed + 3, 8, power=4.0)
    return low * flick * swell


def sap(seed, count=2):
    """Шипение смолы в полене: тихое «пшш» на полсекунды, редко."""
    out = np.zeros(N)
    r = rng(seed)
    for c in range(count):
        add(out, burst(seed * 10 + c, 0.7, 3000, 8000, 0.08, 4.0), r.uniform(0, LOOP), r.uniform(0.3, 0.5))
    return out


def fire_bed(seed, flutter, ember_rate=35.0, gusty=False, ember_db=-35.0):
    """Подложка очага: угли (потрескивание) и шипение смолы; flutter > 0 — трепет пламени под ними
    (gusty — тихий, изредка разгорается)."""
    # Шипение смолы убрано (автор 12.11: «непонятные пшики»).
    out = level(embers(seed + 40, ember_rate), ember_db)
    if flutter > 0:
        out += level(flutter_bed(seed + 42, gusty), -30) * flutter
    return out


def spaced(times, min_gap):
    """Оставить события не чаще min_gap секунд (с учётом стыка петли): треск с паузами, а не «треск за треском»."""
    kept = []
    for t in times:
        if not kept or t - kept[-1] >= min_gap:
            kept.append(t)
    if len(kept) > 1 and kept[0] + LOOP - kept[-1] < min_gap:
        kept.pop()
    return kept


def fire(seed=1, crackle_rate=5.0, crackle_gain=(0.25, 0.6), pop_rate=1.5, snap_rate=0.1, cluster=0.25, flutter=0.0,
         ember_rate=35.0, gusty=False, min_gap=0.0, ember_db=-35.0):
    """Очаг: ровный тёплый гул пламени, сухие короткие щелчки треска (иногда парой-тройкой), мягкие потрескивания
    полена и изредка щелчок погромче. Сила треска — crackle_rate (в секунду) и crackle_gain (громкость)."""
    out = fire_bed(seed, flutter, ember_rate, gusty, ember_db)
    times, r = events(seed + 4, crackle_rate, cluster=cluster)
    if min_gap > 0:
        times = spaced(times, min_gap)
    for i, t in enumerate(times):
        add(out, crackle(seed * 3000 + i), t, r.uniform(*crackle_gain))
    # Потрескивания с тоном убраны (автор 12.11: звучат как капли): только сухой треск, изредка щелчок полена.
    times, r = events(seed + 5, snap_rate)
    for i, t in enumerate(times):
        add(out, crackle(seed * 2500 + i, 1.0), t, 0.55)
        add(out, crackle(seed * 2600 + i, 0.7), t + 0.03, 0.45)
    return out


FIRE_SOFT = dict(crackle_rate=1.5, crackle_gain=(0.1, 0.25), pop_rate=2.5, snap_rate=0.08, cluster=0.1)
FIRE_MEDIUM = dict(crackle_rate=5.0, crackle_gain=(0.25, 0.6), pop_rate=1.5, snap_rate=0.1, cluster=0.25)
# Выбор автора 12.11: треск тише и реже («слишком, как электрический»), трепет пламени и угли — да.
FIRE_GENTLE = dict(crackle_rate=2.5, crackle_gain=(0.15, 0.4), pop_rate=1.5, snap_rate=0.08, cluster=0.15, flutter=1.0)
# Выбор автора 12.11: треск всегда, но с паузами (огонь не сильный), «ветер» — изредка.
# Второй заход: «треск за треском мешает» — треск раз в 2–4 с (не чаще 1,5 с), угли почти не слышны.
FIRE_CALM = dict(crackle_rate=0.45, crackle_gain=(0.2, 0.45), pop_rate=0.25, snap_rate=0.04, cluster=0.0, flutter=0.8,
                 ember_rate=4.0, gusty=True, min_gap=1.5, ember_db=-44.0)
FIRE_GENTLER = dict(crackle_rate=1.5, crackle_gain=(0.1, 0.3), pop_rate=1.2, snap_rate=0.06, cluster=0.1, flutter=1.0)
FIRE_LIVELY = dict(crackle_rate=9.0, crackle_gain=(0.3, 0.8), pop_rate=1.5, snap_rate=0.2, cluster=0.4)


def murmur(seed=10, voices=7):
    """Гул зала: несколько «голосов» — полосы речи с рваным слоговым ритмом, приглушённые расстоянием."""
    out = np.zeros(N)
    for v in range(voices):
        r = rng(seed + v)
        formant = r.uniform(350, 900)
        voice = shaped_noise(seed * 10 + v, band(formant * 0.6, formant * 1.8, 0.35))
        syll = smooth_random(seed * 20 + v, int(LOOP * r.uniform(3.5, 5.5)), power=2.0)
        talk = smooth_random(seed * 30 + v, int(LOOP / 3), power=0.5) > 0.35      # фразы и паузы
        out += voice * syll * talk * r.uniform(0.5, 1.0)
    out = filt(out, band(150, 1800))
    times, r = events(seed + 50, 0.12)
    for i, t in enumerate(times):                                    # стук кружек
        add(out, tone(0.4, 2300, 2280, 14, ((1, 1.0), (2.7, 0.4), (5.2, 0.2))), t, 0.25)
    return out


def waves(seed=20, period=6.0, bright=1.0, depth=1.0):
    """Волны: низкий гул моря и накаты с шипением пены, накат раз в period секунд (целое число за петлю)."""
    cycles = round(LOOP / period)
    swell = lfo(cycles) ** 2.0 * (0.7 + 0.3 * smooth_random(seed, cycles * 2))
    low = shaped_noise(seed + 1, mul(pinkish(1.0), band(40, 400))) * (0.35 + 0.65 * swell) * depth
    foam = shaped_noise(seed + 2, band(700 * bright, 7000 * bright)) * np.roll(swell, int(RATE * 0.6)) ** 1.5
    return low * 0.8 + foam * 0.45 * bright


def surf(seed=30):
    """Прибой на берегу: накат, гребень разбивается (шипение), откат с шорохом по песку."""
    out = waves(seed, period=8.0, bright=1.2, depth=0.6)
    r = rng(seed + 9)
    for k in range(int(LOOP / 8.0)):
        t = k * 8.0 + r.uniform(1.5, 2.5)
        crash = burst(seed * 100 + k, 2.8, 500, 9000, 0.12, 1.6)
        add(out, crash, t, 0.9)
    return out


def gulls(seed=40, count=4):
    """Чайки вдалеке: «кья-кья» — скольжение высоты вверх-вниз с обертонами, по 2–4 крика."""
    out = np.zeros(N)
    r = rng(seed)
    for c in range(count):
        t0 = r.uniform(0, LOOP)
        base = r.uniform(1100, 1500)
        for k in range(r.integers(2, 5)):
            call = tone(0.32, base * 1.25, base * 0.85, 7, ((1, 1.0), (2, 0.5), (3, 0.25)), attack=0.03, curve=0.6)
            call *= 1 + 0.3 * np.sin(np.arange(len(call)) / RATE * 2 * np.pi * 30)   # хрипотца
            add(out, call, t0 + k * r.uniform(0.33, 0.45), r.uniform(0.5, 1.0))
    return reverb(filt(out, band(600, 5000)), 1.2, 0.35)


def creak(seed, duration, f0, f1, resonances=(420, 950, 1800)):
    """Скрип дерева: рваная пульсация (трение) через резонансы доски, высота ползёт."""
    n = int(RATE * duration)
    r = rng(seed)
    freq = np.linspace(f0, f1, n) * (1 + 0.15 * np.sin(np.linspace(0, r.uniform(4, 9), n)))
    phase = np.cumsum(freq) / RATE
    pulses = (np.mod(phase, 1.0) < 0.12).astype(float) * (0.6 + 0.4 * r.random(n))
    f = np.fft.rfftfreq(n, 1.0 / RATE)
    shape = sum(band(rf * 0.85, rf * 1.15, 0.3)(f) * (1.0 / (i + 1)) for i, rf in enumerate(resonances))
    x = np.fft.irfft(np.fft.rfft(pulses) * shape, n)
    x /= np.abs(x).max() + 1e-9
    k = np.sin(np.linspace(0, np.pi, n)) ** 0.7
    return x * k


def creaks(seed=50, count=4, low=25, high=60, resonances=(420, 950, 1800)):
    out = np.zeros(N)
    r = rng(seed)
    for c in range(count):
        d = r.uniform(0.7, 1.6)
        f0 = r.uniform(low, high)
        add(out, creak(seed * 10 + c, d, f0, f0 * r.uniform(0.7, 1.4), resonances), r.uniform(0, LOOP), r.uniform(0.5, 1.0))
    return out


def wind(seed=60, low=250, high=1100, gust=1.0):
    """Ветер: свист — несколько узких полос, громкость которых плавно переходит одна в другую (высота «гуляет»)."""
    out = np.zeros(N)
    centers = np.geomspace(low, high, 6)
    for i, c in enumerate(centers):
        out += shaped_noise(seed + i, band(c * 0.9, c * 1.1, 0.25)) * smooth_random(seed * 7 + i, 10, power=2.0)
    body = shaped_noise(seed + 20, mul(pinkish(0.8), band(80, 1500))) * 0.5
    return (out * 0.8 + body) * (0.4 + 0.6 * smooth_random(seed + 30, 8) * gust)


def rain(seed=70, heavy=1.0, roof=False):
    """Дождь: ровный шелест (розовый шум выше 400 Гц) и отдельные капли; на крыше — глухие удары по дереву."""
    out = shaped_noise(seed, mul(pinkish(0.5), band(400, 9000))) * (0.85 + 0.15 * smooth_random(seed + 1, 12))
    times, r = events(seed + 2, 25 * heavy)
    for i, t in enumerate(times):
        add(out, burst(seed * 3000 + i, 0.03, 2000, 8000, 0.0003, 250), t, r.uniform(0.1, 0.35))
    if roof:
        times, r = events(seed + 3, 18 * heavy)
        for i, t in enumerate(times):
            add(out, burst(seed * 4000 + i, 0.05, 150, 900, 0.0005, 90), t, r.uniform(0.15, 0.4))
    return out


def drips(seed=80, rate=0.6):
    """Капли в подвале: «плинк» с подъёмом высоты (пузырёк) и долгое эхо каменного свода."""
    out = np.zeros(N)
    times, r = events(seed, rate)
    for i, t in enumerate(times):
        f = r.uniform(700, 1600)
        add(out, tone(0.09, f, f * 1.6, 45, ((1, 1.0), (2.1, 0.15))), t, r.uniform(0.4, 1.0))
    return reverb(out, 2.4, 0.55, seed + 1, damp=2500)


def room_tone(seed=90, hum=0.0):
    """Тишина комнаты: очень тихий шум и, если нужно, гул (в подвале — далёкая труба)."""
    out = shaped_noise(seed, mul(pinkish(1.0), band(30, 2000))) * 0.15
    if hum:
        out += np.sin(2 * np.pi * 55 * T) * 0.05 * hum * (0.7 + 0.3 * lfo(3))
    return out


def squeaks(seed=95, count=3):
    """Крыса пищит в углу: короткие высокие «пи-пи»."""
    out = np.zeros(N)
    r = rng(seed)
    for c in range(count):
        t0 = r.uniform(0, LOOP)
        for k in range(r.integers(2, 4)):
            f = r.uniform(3200, 4200)
            add(out, tone(0.06, f, f * 1.15, 30, ((1, 1.0), (2, 0.2)), attack=0.008), t0 + k * 0.09, 0.4)
    return out


def clock(seed=100, tick=1.0):
    """Часы: «тик-так» — два деревянных щелчка разной высоты, ровно раз в секунду (24 за петлю)."""
    out = np.zeros(N)
    count = int(LOOP / tick)
    for k in range(count):
        f = 2600 if k % 2 == 0 else 2150
        click = tone(0.05, f, f * 0.97, 120, ((1, 1.0), (2.3, 0.4), (4.1, 0.2)), attack=0.0005)
        add(out, click, k * tick, 1.0)
        add(out, burst(seed + k, 0.02, 1500, 6000, 0.0002, 300), k * tick, 0.6)
    return reverb(out, 0.6, 0.25, seed + 7)


def birds(seed=110, rate=0.7):
    """Птицы в саду: короткие трели и посвисты — быстрые скольжения высоты 2,5–6 кГц, иногда серией."""
    out = np.zeros(N)
    times, r = events(seed, rate)
    for i, t in enumerate(times):
        kind = r.integers(0, 3)
        base = r.uniform(2500, 5000)
        if kind == 0:                                                # трель
            for k in range(r.integers(4, 9)):
                add(out, tone(0.05, base * 1.2, base, 40, attack=0.004), t + k * 0.06, 0.6)
        elif kind == 1:                                              # посвист вверх-вниз
            add(out, tone(0.25, base * 0.8, base * 1.3, 8, attack=0.02, curve=0.7), t, 0.7)
            add(out, tone(0.2, base * 1.3, base * 0.9, 10, attack=0.02), t + 0.27, 0.6)
        else:                                                        # «чик-чирик»
            for k in range(3):
                add(out, tone(0.07, base, base * 1.5, 30, attack=0.003), t + k * 0.11, 0.55)
    return reverb(out, 0.9, 0.2, seed + 3)


def leaves(seed=120):
    """Шелест листвы на ветру: высокий шорох, который накатывает порывами."""
    return shaped_noise(seed, band(2000, 9000)) * smooth_random(seed + 1, 12, power=2.0)


def brook(seed=130, rate=40):
    """Ручей: много пузырьков (тоны с подъёмом высоты) поверх журчания."""
    out = shaped_noise(seed, band(300, 2500)) * 0.25
    times, r = events(seed + 1, rate)
    for i, t in enumerate(times):
        f = r.uniform(500, 1400)
        add(out, tone(0.03, f, f * 1.8, 90), t, r.uniform(0.1, 0.35))
    return out


def frog(seed=140, count=3):
    """Лягушка у пруда: «ква» — хриплая пульсация около 300 Гц, по 2–3 раза."""
    out = np.zeros(N)
    r = rng(seed)
    for c in range(count):
        t0 = r.uniform(0, LOOP)
        for k in range(r.integers(2, 4)):
            n = int(RATE * 0.22)
            ph = np.cumsum(np.full(n, 28.0)) / RATE
            pulses = (np.mod(ph, 1.0) < 0.3).astype(float)
            croak = pulses * tone(0.22, 320, 280, 6, ((1, 1.0), (2, 0.6), (3, 0.3)), attack=0.02)
            add(out, croak, t0 + k * 0.32, 0.6)
    return out


def crickets(seed=150, count=6):
    """Сверчки ночью: «три-три-три» на 4,5 кГц, каждый со своим ритмом."""
    out = np.zeros(N)
    r = rng(seed)
    for c in range(count):
        f = r.uniform(4200, 5000)
        period = r.uniform(0.5, 0.9)
        gain = r.uniform(0.3, 0.8)
        n = int(RATE * 0.12)
        t = np.arange(n) / RATE
        chirp = np.sin(2 * np.pi * f * t) * (np.sin(2 * np.pi * 45 * t) > 0) * np.sin(np.pi * t / t[-1])
        start = r.uniform(0, period)
        k = 0
        while start + k * period < LOOP:
            if r.random() > 0.15:
                add(out, chirp, start + k * period, gain)
            k += 1
    return out


def voice_phrase(seed, f0, duration):
    """Бурчание одного человека за соседним столом: голосовые импульсы через гласные (форманты), слоги
    с меняющейся высотой и паузами. Слов не разобрать — только интонация, как разговор издалека."""
    r = rng(seed)
    n = int(RATE * duration)
    vowels = [(700, 1150), (450, 900), (350, 2100), (520, 1750), (600, 1000), (400, 1900)]
    syllables = max(2, int(duration * r.uniform(3.5, 5.0)))
    edges = np.sort(r.random(syllables - 1)) * n
    edges = np.concatenate([[0], edges, [n]]).astype(int)
    # Высота: фраза слегка опускается к концу, у слогов свои подъёмы.
    contour = f0 * (1.08 - 0.16 * np.arange(n) / n)
    out = np.zeros(n)
    for s in range(syllables):
        a, b = edges[s], edges[s + 1]
        m = b - a
        if m < int(RATE * 0.06):
            continue
        f = contour[a:b] * (1 + 0.1 * np.sin(np.linspace(0, np.pi, m)) * r.uniform(-1, 1))
        phase = np.cumsum(f * (1 + 0.01 * r.standard_normal(m))) / RATE
        source = 2 * np.mod(phase, 1.0) - 1                                   # пила: голосовые связки
        breath = r.standard_normal(m) * 0.08
        f1, f2 = vowels[r.integers(len(vowels))]
        freqs = np.fft.rfftfreq(m, 1.0 / RATE)
        shape = band(f1 * 0.8, f1 * 1.25, 0.3)(freqs) + 0.6 * band(f2 * 0.85, f2 * 1.2, 0.3)(freqs)
        syl = np.fft.irfft(np.fft.rfft(source + breath) * shape, m)
        k = np.ones(m)
        edge = min(m // 3, int(RATE * 0.04))
        k[:edge] = np.linspace(0, 1, edge)
        k[-edge:] = np.linspace(1, 0, edge)
        out[a:b] += syl / (np.abs(syl).max() + 1e-9) * k * r.uniform(0.6, 1.0)
    return out


def chatter(seed=200, phrase_every=7.0, laughs=0, mugs=0):
    """Разговор в таверне: редкие фразы двух-трёх голосов (низкий, высокий) издалека — за шумом очага,
    приглушённые и с эхом зала. Между фразами тишина, чтобы не было «стены» гула."""
    out = np.zeros(N)
    r = rng(seed)
    voices = [r.uniform(95, 125), r.uniform(105, 140), r.uniform(185, 230)]
    t = r.uniform(0, phrase_every)
    i = 0
    while t < LOOP:
        d = r.uniform(1.0, 2.4)
        add(out, voice_phrase(seed * 50 + i, voices[r.integers(len(voices))], d), t, r.uniform(0.6, 1.0))
        if r.random() < 0.35:                                                # ответ собеседника
            add(out, voice_phrase(seed * 70 + i, voices[r.integers(len(voices))], r.uniform(0.6, 1.4)),
                t + d + r.uniform(0.2, 0.6), r.uniform(0.5, 0.8))
        t += phrase_every * r.uniform(0.7, 1.3)
        i += 1
    for k in range(laughs):                                                  # смешок: «ха-ха-ха» с придыханием
        t0 = r.uniform(0, LOOP)
        for h in range(r.integers(3, 5)):
            add(out, voice_phrase(seed * 90 + k * 10 + h, r.uniform(160, 220), 0.12) * 1.2, t0 + h * 0.16, 0.7)
    for k in range(mugs):
        add(out, tone(0.4, 2300, 2280, 14, ((1, 1.0), (2.7, 0.4), (5.2, 0.2))), r.uniform(0, LOOP), 0.35)
    out = filt(out, band(180, 2600))                                         # издалека: без низа и верха
    return reverb(out, 1.1, 0.4, seed + 1, damp=2200)


def squeak(seed, duration, f0, f1, resonances, rough=0.25):
    """Скрип дерева «скри-и-ип»: трение рывками (частые импульсы 150–500 Гц, частота ползёт), звенят резонансы
    доски. Высокий и мягкий, без низкого рокота."""
    n = int(RATE * duration)
    r = rng(seed)
    freq = np.geomspace(f0, f1, n) * (1 + rough * 0.3 * np.sin(np.linspace(0, r.uniform(6, 14), n)))
    freq *= 1 + 0.05 * r.standard_normal(n).cumsum() / np.sqrt(np.arange(1, n + 1))
    phase = np.cumsum(freq) / RATE
    pulses = np.exp(-np.mod(phase, 1.0) * 18.0) * (0.7 + 0.3 * r.random(n))
    f = np.fft.rfftfreq(n, 1.0 / RATE)
    shape = sum(band(rf * 0.92, rf * 1.08, 0.2)(f) * (0.8 ** i) for i, rf in enumerate(resonances))
    shape = shape * band(250, 6000, 0.5)(f)
    x = np.fft.irfft(np.fft.rfft(pulses - pulses.mean()) * shape, n)
    x /= np.abs(x).max() + 1e-9
    k = np.sin(np.linspace(0, np.pi, n)) ** 1.5
    return x * k


def squeaks_wood(seed, count, low, high, resonances, length=(0.6, 1.3)):
    """Скрип дерева «кр-р-рк»: трещотка — частые неровные щелчки трения (low…high в секунду, рывками), каждый
    звенит резонансами доски. Не тон (тот ноет, как призрак), а сухое потрескивание с нарастанием и спадом."""
    out = np.zeros(N)
    r = rng(seed)
    slots = np.sort(r.random(count)) * LOOP
    f = None
    for c, t0 in enumerate(slots):
        d = r.uniform(*length)
        n = int(RATE * d)
        x = np.zeros(n)
        rate = r.uniform(low, high)
        pos = 0.0
        k = 0
        while pos < d:
            u = pos / d
            hump = np.sin(np.pi * u) ** 0.8
            tick = burst(seed * 1000 + c * 100 + k, 0.012, 900, 4000, 0.0002, r.uniform(350, 600))
            s0 = int(pos * RATE)
            m = min(len(tick), n - s0)
            x[s0:s0 + m] += tick[:m] * hump * r.uniform(0.5, 1.0)
            pos += (1.0 / (rate * (0.6 + 0.8 * hump))) * r.uniform(0.5, 1.6)      # рывками, гуще в середине
            k += 1
        freqs = np.fft.rfftfreq(n, 1.0 / RATE)
        shape = 0.4 + sum(band(rf * 0.9, rf * 1.1, 0.3)(freqs) * (0.7 ** i) for i, rf in enumerate(resonances))
        x = np.fft.irfft(np.fft.rfft(x) * shape, n)
        add(out, x / (np.abs(x).max() + 1e-9), t0, r.uniform(0.6, 1.0))
    return reverb(out, 0.6, 0.2, seed + 2)


def rigging(seed=320, count=5):
    """Такелаж: редкий глухой стук блока о мачту и шлёпок каната — деревянные удары, иногда парой."""
    out = np.zeros(N)
    r = rng(seed)
    for c in range(count):
        t0 = r.uniform(0, LOOP)
        for k in range(r.integers(1, 3)):
            f = r.uniform(380, 620)
            knock = tone(0.18, f, f * 0.96, 28, ((1, 1.0), (2.4, 0.35), (4.7, 0.12)), attack=0.001)
            when = t0 + k * r.uniform(0.15, 0.3)
            gain = r.uniform(0.5, 1.0)
            add(out, knock, when, gain)
            add(out, burst(seed * 50 + c * 5 + k, 0.03, 300, 2000, 0.0005, 120), when, gain * 0.5)
    return reverb(out, 1.0, 0.3, seed + 1)


def pigeons(seed=210, count=2):
    """Голуби под крышей: «гу-гу-уу» — мягкие низкие тона с дрожью."""
    out = np.zeros(N)
    r = rng(seed)
    for c in range(count):
        t0 = r.uniform(0, LOOP)
        for k, (d, f) in enumerate(((0.18, 1.0), (0.18, 1.05), (0.45, 0.92))):
            base = r.uniform(330, 380) * f
            coo = tone(d, base, base * 0.95, 3.0, ((1, 1.0), (2, 0.25)), attack=0.04)
            coo *= 1 + 0.25 * np.sin(np.arange(len(coo)) / RATE * 2 * np.pi * 9)
            add(out, coo, t0 + k * 0.28, 0.5)
    return reverb(filt(out, band(200, 1500)), 0.9, 0.3, seed + 1)


# ---------- варианты по локациям ----------

def mix(*layers):
    """Слои с громкостью относительно фона: у постоянного фона 1.0, редкие события — тише и реже."""
    out = np.zeros(N)
    for sig, gain in layers:
        out += level(sig, -24) * gain
    return out


def tavern_bed(seed):
    return mix((fire(1), 1.0), (room_tone(2), 0.3))


VARIANTS = {
    # Очаг (автор: треск средний — да, гул под ним звучит как ветер — нет): подложка из углей; с трепетом пламени или без.
    "fire_A_calm": lambda: reverb(mix((fire(1, **FIRE_CALM), 1.0), (room_tone(2), 0.25)), 0.5, 0.12),
    # Таверна (выбор автора 12.11: очаг; гул зала — нет): очаг и редкое бурчание разговоров за столами.
    "tavern_A_fire_chatter": lambda: reverb(mix((fire(1, **FIRE_CALM), 1.0), (chatter(200, 7.0), 0.35), (room_tone(2), 0.3)), 0.8, 0.2),
    "tavern_B_fire_chatter_laugh": lambda: reverb(mix((fire(1, **FIRE_CALM), 1.0), (chatter(201, 6.0, laughs=1, mugs=2), 0.4), (room_tone(2), 0.3)), 0.8, 0.2),
    # Ночная таверна: то же и тихие сверчки за окном.
    "tavernnight_A_fire_chatter_crickets": lambda: reverb(mix((fire(1, **FIRE_CALM), 1.0), (chatter(201, 8.0, laughs=1, mugs=1), 0.3), (crickets(150), 0.12), (room_tone(2), 0.3)), 0.8, 0.2),
    # Корабль (волны — да; скрип «ноет» — переделан в трещотку): скрип, стук такелажа или только волны; дождь — петля грозы.
    "ship_A_waves_creak": lambda: mix((waves(20, 6.0, 0.8, 1.0), 1.0), (squeaks_wood(300, 2, 35, 70, (650, 1300, 2400), (0.8, 1.5)), 0.3)),
    "ship_B_waves_rigging": lambda: mix((waves(20, 6.0, 0.8, 1.0), 1.0), (rigging(320, 5), 0.3)),
    "ship_C_waves": lambda: mix((waves(20, 6.0, 0.8, 1.0), 1.0)),
    # Пляж (прибой и чайки — да): чайки реже и тише.
    "beach_A_surf_gulls": lambda: mix((surf(30), 1.0), (gulls(40, 2), 0.3)),
    # Пляж на закате: то же и тихие сверчки.
    "beachsunset_A_surf_gulls_crickets": lambda: mix((surf(30), 1.0), (gulls(42, 1), 0.25), (crickets(151, 5), 0.12)),
    # Сад (птицы, ручей, лягушка — да): птицы и лягушка реже.
    "garden_A_birds_brook_frog": lambda: mix((brook(130), 0.6), (leaves(122), 0.3), (birds(111, 0.3), 0.4), (frog(140, 2), 0.25)),
    # Чердак (ветер — да, скрип не слышен): ветер и редкий слышный скрип балок; с голубями.
    "attic_A_wind_beams": lambda: mix((wind(61, 250, 900), 1.0), (squeaks_wood(302, 3, 25, 55, (480, 1000, 2000), (0.9, 1.7)), 0.45)),
    # Выбор автора 12.11: ветер, балки, голуби; ветер — изредка (порывами), как и остальное.
    "attic_B_wind_beams_pigeons": lambda: mix((wind(61, 250, 900) * (0.08 + 0.92 * smooth_random(64, 6, power=4.0)), 1.0),
                                              (room_tone(96), 0.35),
                                              (squeaks_wood(303, 2, 25, 55, (480, 1000, 2000), (0.9, 1.7)), 0.4),
                                              (pigeons(210, 2), 0.35)),
    # Подвал (капли, гул, крысы — да): капли и писк реже.
    "basement_A_drips_hum_rats": lambda: mix((room_tone(92, hum=1.0), 1.0), (drips(81, 0.3), 0.6), (squeaks(95, 1), 0.2)),
    # Дом (часы — нет, очаг — да): очаг в комнате.
    "home_A_fire": lambda: reverb(mix((fire(5, **FIRE_CALM), 1.0), (room_tone(94), 0.3)), 0.6, 0.15),
    # Полночь дома: гроза за окном (молнии и гром — эффект света), дождя-частиц в комнате нет — ливень по окну
    # и крыше входит в саму петлю вместе с очагом.
    "homemidnight_A_fire_rain": lambda: reverb(mix((fire(5, **FIRE_CALM), 1.0), (rain(73, 1.8, roof=True), 0.7), (room_tone(94), 0.3)), 0.6, 0.15),
    # Дождь грозы поверх фона: корабль — открытая палуба (ровный дождь), полночь дома — в комнате (по окну и крыше).
    "rain_A_ship": lambda: mix((rain(72, 1.0), 1.0)),
    "rain_B_home": lambda: mix((rain(73, 1.8, roof=True), 1.0)),
}


# Выбор автора -> файл игры в Art/Audio/Ambience (подключает генератор: ZonkSetup.AmbienceDefaults, RainDefaults).
PICK = {
    "amb_tavern": "tavern_B_fire_chatter_laugh",        # выбор автора 12.11: очаг, разговоры, кружки
    "amb_tavern_night": "tavernnight_A_fire_chatter_crickets",
    "amb_ship": "ship_A_waves_creak",                   # выбор автора 12.11: волны и редкий скрип
    "amb_beach": "beach_A_surf_gulls",
    "amb_beach_sunset": "beachsunset_A_surf_gulls_crickets",
    "amb_garden": "garden_A_birds_brook_frog",
    "amb_attic": "attic_B_wind_beams_pigeons",          # выбор автора 12.11: ветер, балки, голуби
    "amb_basement": "basement_A_drips_hum_rats",
    "amb_home": "home_A_fire",
    "amb_rain_ship": "rain_A_ship",
    "amb_home_midnight": "homemidnight_A_fire_rain",
}
GAME = os.path.join(ROOT, "Assets", "ZonkContent", "Art", "Audio", "Ambience")


def pick():
    """--pick: выбранные варианты — в Art/Audio/Ambience под именами игры (синтез заново: одинаковый результат)."""
    global OUT
    OUT = GAME
    for game, variant in PICK.items():
        x = level(VARIANTS[variant](), -24)
        save(game, x)


def main():
    if "--pick" in os.sys.argv:
        pick()
        return
    # Прошлые пробы (первый круг) убираются: на странице только текущие варианты.
    if os.path.isdir(OUT):
        for f in os.listdir(OUT):
            if f.endswith(".wav") or f.endswith(".wav.meta"):
                os.remove(os.path.join(OUT, f))
    for name, make in VARIANTS.items():
        save(name, level(make(), -24))


if __name__ == "__main__":
    main()
