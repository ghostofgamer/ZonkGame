# -*- coding: utf-8 -*-
"""
Текстуры интерфейса «Зонка» в стиле комикса: чернильный контур, жёсткая тень, растр точками, неровный край от руки.

Заливка белая: цвет детали задаёт Image.color (палитра UiConfig), контур и тень остаются чёрными.
Огонь и искра — цветные, их не красят.

Запуск (фоном):
    blender --background --factory-startup --python Tools/Blender/zonk_ui.py
Результат: Art/Sprites/UI_*.png (идут в общий атлас) и Art/Sprites/Comic/UI_Burst_*.png (большие, вне атласа).
Подключает генератор (ZonkSetup.Skin): тип Sprite, границы 9-slice.
Размеры кратны 4 (сжатие DXT в браузере). Границы заданы здесь и в ZonkSetup.Skin: менять вместе.
"""

import math
import os
import sys

import bpy
import numpy as np

sys.dont_write_bytecode = True

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
SPRITES = os.path.join(ROOT, "Assets", "ZonkContent", "Art", "Sprites")
OUT = SPRITES

INK = np.array([0.082, 0.063, 0.047])
RED = np.array([0.878, 0.212, 0.173])
ORANGE = np.array([0.961, 0.502, 0.102])
GOLD = np.array([1.0, 0.776, 0.180])
PALE = np.array([1.0, 0.93, 0.62])


def smooth(edge, value, width=1.0):
    """1 внутри (value < edge), 0 снаружи, край сглажен на width пикселей."""
    return np.clip((edge - value) / width + 0.5, 0.0, 1.0)


def grid(width, height):
    y, x = np.mgrid[0:height, 0:width]
    return x + 0.5, y + 0.5


def rounded_box(x, y, left, top, right, bottom, radius):
    """Расстояние до скруглённого прямоугольника: меньше нуля внутри."""
    cx, cy = (left + right) * 0.5, (top + bottom) * 0.5
    hx, hy = (right - left) * 0.5 - radius, (bottom - top) * 0.5 - radius
    qx, qy = np.abs(x - cx) - hx, np.abs(y - cy) - hy
    return np.hypot(np.maximum(qx, 0), np.maximum(qy, 0)) + np.minimum(np.maximum(qx, qy), 0) - radius


def dots(x, y, period, radius, angle=0.0):
    """Растр: 1 в кружке. При angle=0 узор повторяется с периодом period (нужно для плиток 9-slice)."""
    c, s = math.cos(angle), math.sin(angle)
    u, v = x * c + y * s, -x * s + y * c
    du = (u % period) - period * 0.5
    dv = (v % period) - period * 0.5
    return smooth(radius, np.hypot(du, dv))


def compose(*layers):
    """Слои снизу вверх: (цвет RGB или массив, альфа). Обычное наложение с непрозрачным результатом по альфе."""
    shape = layers[0][1].shape
    rgb = np.zeros(shape + (3,))
    alpha = np.zeros(shape)
    for color, a in layers:
        color = np.asarray(color)
        out = a + alpha * (1 - a)
        safe = np.where(out > 0, out, 1)
        rgb = (color * a[..., None] + rgb * (alpha * (1 - a))[..., None]) / safe[..., None]
        alpha = out
    return np.dstack([rgb, alpha])


def save(name, image, folder=None):
    """Сохранить массив (сверху вниз) в PNG. Цвет считается линейным значением sRGB: без пересчёта."""
    height, width = image.shape[:2]
    data = np.flipud(image).astype(np.float32).ravel()
    bitmap = bpy.data.images.new(name, width, height, alpha=True)
    bitmap.colorspace_settings.name = "Non-Color"
    bitmap.pixels.foreach_set(data)
    bitmap.filepath_raw = os.path.join(folder or OUT, name + ".png")
    bitmap.file_format = "PNG"
    bitmap.save()
    bpy.data.images.remove(bitmap)
    print("[zonk_ui]", name, width, "x", height)


def button():
    """Кнопка 128×128, граница 9-slice 40, плитка серединки кратна 8 (Image Tiled: точки не тянутся)."""
    size, ink, shadow, radius = 128, 8.0, 10.0, 24.0
    x, y = grid(size, size)
    # Неровность только в углах: края периодичны, иначе плитки дадут ступеньки.
    body = rounded_box(x, y, 5, 4, size - 5, size - 5 - shadow, radius)
    drop = rounded_box(x, y, 5, 4 + shadow, size - 5, size - 5, radius)
    outside = np.maximum(smooth(0, body), smooth(0, drop))
    fill_mask = smooth(-ink, body)

    shade = np.full((size, size), 0.90)
    band = y >= 90  # только в нижней границе 9-slice: в плитке серединки полоса повторялась бы на всю кнопку
    shade = np.where(band, 0.76, shade)  # нижняя тень-ступень
    grey = shade * (1 - 0.34 * dots(x, y, 8, 2.1) * band)
    grey = np.where((y > 4 + ink + 4) & (y < 4 + ink + 10), 1.0, grey)  # блик сверху
    color = np.dstack([grey, grey, grey])
    return compose((INK, outside), (color, fill_mask))


def panel():
    """Панель окна 192×192, граница 9-slice 64: растр только в углах, серединка ровная и тянется без искажений."""
    size, ink, radius = 192, 7.0, 22.0
    x, y = grid(size, size)
    body = rounded_box(x, y, 4, 4, size - 12, size - 12, radius)
    drop = rounded_box(x, y, 12, 12, size - 4, size - 4, radius)
    fill_mask = smooth(-ink, body)
    corner = np.maximum(np.clip(1 - (x + y) / 110, 0, 1), np.clip(((x + y) - (2 * size - 110)) / 110, 0, 1))
    grey = 1 - 0.32 * dots(x, y, 9, 3.2) * (corner > 0.05)
    color = np.dstack([grey, grey, grey])
    return compose((INK, np.maximum(smooth(0, body), smooth(0, drop))), (color, fill_mask))


def plate():
    """Табличка и строка списка 96×96, граница 9-slice 32: контур и короткая тень."""
    size, ink, radius = 96, 5.0, 15.0
    x, y = grid(size, size)
    body = rounded_box(x, y, 3, 3, size - 8, size - 8, radius)
    drop = rounded_box(x, y, 8, 8, size - 3, size - 3, radius)
    color = np.ones((size, size, 3))
    return compose((INK, np.maximum(smooth(0, body), smooth(0, drop))), (color, smooth(-ink, body)))


def ribbon():
    """Лента заголовка 256×96, граница 9-slice 72 слева и справа: концы скошены, с тенью."""
    width, height, ink = 256, 96, 6.0
    x, y = grid(width, height)

    def shape(dx, dy):
        slant = (y - dy) * 0.22
        left = (14 + dx) + slant - x
        right = x - (width - 22 + dx) + slant - height * 0.22
        top, bottom = (10 + dy) - y, y - (height - 18 + dy)
        return np.maximum.reduce([left, right, top, bottom])

    body = shape(0, 0)
    drop = shape(7, 8)
    grey = 1 - 0.25 * dots(x, y, 8, 2.0) * (y > height - 18 - ink - 14)
    color = np.dstack([grey, grey, grey])
    return compose((INK, np.maximum(smooth(0, body), smooth(0, drop))), (color, smooth(-ink, body)))


def star_points(seed, rays, cx, cy, rx, ry):
    rng = np.random.RandomState(seed)
    points = []
    for i in range(rays * 2):
        angle = math.pi * 2 * i / (rays * 2) + (rng.rand() - 0.5) * 0.07
        k = (0.86 + rng.rand() * 0.14) if i % 2 == 0 else (0.62 + rng.rand() * 0.08)
        points.append((cx + math.cos(angle) * rx * k, cy + math.sin(angle) * ry * k))
    return np.array(points)


def polygon_sdf(x, y, points):
    """Знаковое расстояние до многоугольника (меньше нуля внутри)."""
    best = np.full(x.shape, 1e9)
    inside = np.zeros(x.shape, dtype=bool)
    count = len(points)
    for i in range(count):
        ax, ay = points[i]
        bx, by = points[(i + 1) % count]
        ex, ey = bx - ax, by - ay
        wx, wy = x - ax, y - ay
        t = np.clip((wx * ex + wy * ey) / (ex * ex + ey * ey), 0, 1)
        best = np.minimum(best, np.hypot(wx - ex * t, wy - ey * t))
        crossing = ((ay <= y) & (y < by)) | ((by <= y) & (y < ay))
        inside ^= crossing & (x < ax + (y - ay) / (ey if ey != 0 else 1e-6) * ex)
    return np.where(inside, -best, best)


def burst(seed):
    """Плашка-взрыв 1024×440: заливка белая (цвет — Image.color), растр, контур, сдвинутая тень."""
    width, height = 1024, 440
    x, y = grid(width, height)
    points = star_points(seed, 17, width * 0.49, height * 0.48, width * 0.48, height * 0.46)
    sdf = polygon_sdf(x, y, points)
    drop_sdf = polygon_sdf(x - 13, y - 17, points)
    ink = 9.0
    mask = smooth(-ink, sdf)
    grey = 1 - 0.26 * dots(x, y, 13, 3.6, math.radians(30))
    color = np.dstack([grey, grey, grey])
    return compose((INK, np.maximum(smooth(0, sdf), smooth(0, drop_sdf))), (color, mask))


FLAME_W, FLAME_H, FLAME_FRAMES = 96, 120, 8


def tongue(x, y, cx, base, height, width, frame, seed, tilt):
    """Язык пламени: 1 внутри. Форма зациклена по кадрам."""
    phase = math.pi * 2 * frame / FLAME_FRAMES
    t = np.clip((base - y) / height, 0.0, 1.0)
    wobble = (np.sin(phase + t * 6 + seed) * 0.26 + np.sin(phase * 2 + t * 11 + seed * 2) * 0.12) * width * t + tilt * t * t * width
    half = width * (1 - t) ** 0.8 * (t + 0.05) ** 0.32 * 1.35
    distance = np.abs(x - cx - wobble) - half
    return np.where((y <= base) & (y >= base - height), distance, 1e3)


def flame_frame(x, y, frame):
    h = FLAME_H
    phase = math.pi * 2 * frame / FLAME_FRAMES
    tall = h * (0.84 + 0.09 * math.sin(phase))
    left_h = h * (0.60 + 0.10 * math.sin(phase + 2))
    right_h = h * (0.54 + 0.10 * math.sin(phase + 4))
    outer = np.minimum.reduce([
        tongue(x, y, FLAME_W * 0.30, h - 8, left_h, 15, frame, 1.7, -0.5),
        tongue(x, y, FLAME_W * 0.70, h - 8, right_h, 14, frame, 4.1, 0.5),
        tongue(x, y, FLAME_W * 0.50, h - 6, tall, 25, frame, 0.4, 0.0),
    ])
    mid = tongue(x, y, FLAME_W * 0.50, h - 8, tall * 0.72, 17, frame, 0.4, 0.0)
    core = tongue(x, y, FLAME_W * 0.50, h - 8, tall * 0.42, 9, frame, 0.9, 0.0)
    return compose((INK, smooth(4.5, outer)), (RED, smooth(0, outer)), (ORANGE, smooth(0, mid)), (GOLD, smooth(0, core)))


def flame_frames():
    """Огонь: 8 кадров по 96×120, отдельными файлами. Цветной, не красится."""
    for frame in range(FLAME_FRAMES):
        x, y = grid(FLAME_W, FLAME_H)
        save("UI_Flame_%d" % frame, flame_frame(x, y, frame))


def spark():
    """Искра 32×32: ромб с контуром (огонёк, монетка на лету, блик)."""
    size = 32
    x, y = grid(size, size)
    star = (np.abs(x - 16) ** 0.7 + np.abs(y - 16) ** 0.7)
    outer = smooth(6.6, star, 0.4)
    inner = smooth(4.6, star, 0.4)
    centre = smooth(2.8, star, 0.4)
    return compose((INK, outer), (ORANGE, inner), (PALE, centre))


def capsule(x, y, ax, ay, bx, by, r):
    """Расстояние до отрезка-капсулы (толстой линии): меньше нуля внутри."""
    px, py, vx, vy = x - ax, y - ay, bx - ax, by - ay
    t = np.clip((px * vx + py * vy) / (vx * vx + vy * vy), 0, 1)
    return np.hypot(px - vx * t, py - vy * t) - r


def question_mark(x, y, cx, cy, s):
    """Знак вопроса высотой ~s: дуга сверху, крючок к середине, ножка, точка. Расстояние (меньше нуля внутри)."""
    w = 0.1 * s
    ox, oy, r = cx, cy - 0.2 * s, 0.2 * s
    ring = np.abs(np.hypot(x - ox, y - oy) - r) - w
    angle = np.arctan2(y - oy, x - ox)
    ring = np.where(angle > 0.7, 1e3, ring)                                   # без нижней левой четверти
    ex, ey = ox + r * np.cos(0.7), oy + r * np.sin(0.7)
    hook = capsule(x, y, ex, ey, cx, cy + 0.06 * s, w)
    stem = capsule(x, y, cx, cy + 0.06 * s, cx, cy + 0.14 * s, w)
    dot = np.hypot(x - cx, y - (cy + 0.42 * s)) - w * 1.15
    return np.minimum(np.minimum(np.minimum(ring, hook), stem), dot)


def rules_book():
    """Книжка правил 256×256: обложка с растром в тени, корешок, обрез страниц, золотой «?» с контуром, жёсткая тень."""
    size, ink = 256, 7.0
    x, y = grid(size, size)
    cover = rounded_box(x, y, 52, 26, 206, 214, 14)
    shadow = rounded_box(x, y, 64, 38, 218, 226, 14)
    pages = rounded_box(x, y, 190, 36, 224, 204, 8)
    spine = (x < 80)
    red, red_dark, cream = np.array([0.84, 0.2, 0.16]), np.array([0.55, 0.1, 0.08]), np.array([0.98, 0.93, 0.8])
    shade = (x + y) > 300                                                     # тень обложки — растр
    cover_rgb = np.where(spine[..., None], red_dark, red)
    cover_rgb = np.where((shade & (dots(x, y, 9, 2.6) > 0.5))[..., None], red_dark, cover_rgb)
    lines = ((y.astype(int) // 8) % 2 == 0)
    page_rgb = np.where(lines[..., None], cream, cream * 0.86)
    mark = question_mark(x, y, 132, 112, 128)
    gold_rgb = np.where((y < 80)[..., None], np.array([1.0, 0.92, 0.5]), GOLD)                # блик сверху
    return compose((INK, smooth(0, shadow)),
                   (INK, smooth(0, pages)), (page_rgb, smooth(-5, pages)),
                   (INK, smooth(0, cover)), (cover_rgb, smooth(-ink, cover)),
                   (INK, smooth(0, mark - 7)), (gold_rgb, smooth(0, mark)))


def close_icon():
    """Кнопка «закрыть» 128×128: красный круг с контуром и жёсткой тенью, белый крест с контуром, блик. Без текста."""
    size = 128
    x, y = grid(size, size)
    circle = np.hypot(x - 61, y - 59) - 50
    drop = np.hypot(x - 67, y - 66) - 50
    a, b = 17, 17
    cross = np.minimum(capsule(x, y, 61 - a, 59 - b, 61 + a, 59 + b, 7.5), capsule(x, y, 61 - a, 59 + b, 61 + a, 59 - b, 7.5))
    shine = np.abs(np.hypot(x - 61, y - 59) - 38) - 3.5
    shine = np.where((np.arctan2(y - 59, x - 61) > -2.7) & (np.arctan2(y - 59, x - 61) < -1.9), shine, 1e3)
    red = np.where((((x - 61) + (y - 59)) > 30)[..., None] & (dots(x, y, 7, 1.9) > 0.5)[..., None],
                   np.array([0.62, 0.12, 0.09]), np.array([0.88, 0.2, 0.15]))
    return compose((INK, smooth(0, drop)), (INK, smooth(0, circle)), (red, smooth(-6, circle)),
                   (np.array([1.0, 0.75, 0.68]), smooth(0, shine)),
                   (INK, smooth(0, cross - 5)), (np.array([1.0, 1.0, 1.0]), smooth(0, cross)))


def plus_icon_gold():
    """«Есть что потратить» на вкладке талантов 128×128: тот же плюс, круг золотисто-оранжевый (не красный — не ошибка)."""
    size = 128
    x, y = grid(size, size)
    circle = np.hypot(x - 61, y - 59) - 50
    drop = np.hypot(x - 67, y - 66) - 50
    plus = np.minimum(capsule(x, y, 61, 59 - 25, 61, 59 + 25, 9), capsule(x, y, 61 - 25, 59, 61 + 25, 59, 9))
    shine = np.abs(np.hypot(x - 61, y - 59) - 38) - 3.5
    shine = np.where((np.arctan2(y - 59, x - 61) > -2.7) & (np.arctan2(y - 59, x - 61) < -1.9), shine, 1e3)
    gold = np.where((((x - 61) + (y - 59)) > 30)[..., None], np.array([0.93, 0.5, 0.08]), np.array([1.0, 0.72, 0.16]))
    return compose((INK, smooth(0, drop)), (INK, smooth(0, circle)), (gold, smooth(-6, circle)),
                   (np.array([1.0, 0.95, 0.7]), smooth(0, shine)),
                   (INK, smooth(0, plus - 5)), (np.array([1.0, 1.0, 1.0]), smooth(0, plus)))


def plus_icon():
    """Значок «есть свободные очки» 128×128: зелёный круг с контуром и тенью, белый плюс с контуром, блик."""
    size = 128
    x, y = grid(size, size)
    circle = np.hypot(x - 61, y - 59) - 50
    drop = np.hypot(x - 67, y - 66) - 50
    plus = np.minimum(capsule(x, y, 61, 59 - 25, 61, 59 + 25, 9), capsule(x, y, 61 - 25, 59, 61 + 25, 59, 9))
    shine = np.abs(np.hypot(x - 61, y - 59) - 38) - 3.5
    shine = np.where((np.arctan2(y - 59, x - 61) > -2.7) & (np.arctan2(y - 59, x - 61) < -1.9), shine, 1e3)
    green = np.where((((x - 61) + (y - 59)) > 30)[..., None] & (dots(x, y, 7, 1.9) > 0.5)[..., None],
                     np.array([0.12, 0.45, 0.2]), np.array([0.25, 0.72, 0.3]))
    return compose((INK, smooth(0, drop)), (INK, smooth(0, circle)), (green, smooth(-6, circle)),
                   (np.array([0.75, 1.0, 0.75]), smooth(0, shine)),
                   (INK, smooth(0, plus - 5)), (np.array([1.0, 1.0, 1.0]), smooth(0, plus)))


def regular_star(cx, cy, r_out, r_in, rays=5, rot=-math.pi / 2):
    pts = []
    for i in range(rays * 2):
        r = r_out if i % 2 == 0 else r_in
        a = rot + math.pi * i / rays
        pts.append((cx + math.cos(a) * r, cy + math.sin(a) * r))
    return pts


def star_icon(fill, dark, light):
    """Звезда 64×64: острые лучи, чернильный контур, жёсткая тень, светлая грань сверху-слева."""
    size = 64
    x, y = grid(size, size)
    star = polygon_sdf(x, y, regular_star(31, 33, 28, 12))
    drop = polygon_sdf(x, y, regular_star(34, 36, 28, 12))
    left = (x - 31) * 0.8 + (y - 33) < -2                                      # верхне-левая половина светлее
    rgb = np.where(left[..., None], light, fill)
    rgb = np.where(((x - 31) + (y - 33) > 10)[..., None] & (dots(x, y, 5, 1.2) > 0.5)[..., None], dark, rgb)
    return compose((INK, smooth(0, drop)), (INK, smooth(0, star)), (rgb, smooth(-3.5, star)))


def gold_star():
    return star_icon(GOLD, GOLD * 0.7, np.array([1.0, 0.92, 0.55]))


def gray_star():
    return star_icon(np.array([0.58, 0.58, 0.62]), np.array([0.42, 0.42, 0.46]), np.array([0.74, 0.74, 0.78]))


def coin_icon():
    """Монета 64×64: золотой круг с контуром, внутренний ободок, звезда-чекан, блик, жёсткая тень."""
    size = 64
    x, y = grid(size, size)
    r = np.hypot(x - 30, y - 30)
    disc, drop = r - 26, np.hypot(x - 33, y - 33) - 26
    rim = np.abs(r - 18) - 1.6
    mark = polygon_sdf(x, y, regular_star(30, 31, 11, 5))
    shine = capsule(x, y, 17, 25, 22, 16, 2.4)
    gold = np.where(((x - 30) + (y - 30) > 14)[..., None] & (dots(x, y, 5, 1.2) > 0.5)[..., None], GOLD * 0.72, GOLD)
    return compose((INK, smooth(0, drop)), (INK, smooth(0, disc)), (gold, smooth(-3.5, disc)),
                   (GOLD * 0.62, smooth(0, rim)), (GOLD * 0.62, smooth(0, mark)), (np.array([1.0, 0.97, 0.8]), smooth(0, shine)))


def energy_icon():
    """Энергия 64×64: зелёная молния с контуром, жёсткая тень, растр в тени, светлый блик по левой грани."""
    size = 64
    x, y = grid(size, size)
    bolt = [(37, 3), (12, 36), (28, 36), (21, 61), (52, 23), (35, 23), (45, 3)]
    shadow = [(px + 3, py + 3) for px, py in bolt]
    shape = polygon_sdf(x, y, np.array(bolt))
    drop = polygon_sdf(x, y, np.array(shadow))
    shine = np.minimum(capsule(x, y, 36, 9, 22, 30, 2.0), capsule(x, y, 27, 42, 25, 49, 1.6))
    green = np.where((((x - 30) + (y - 32)) > 10)[..., None] & (dots(x, y, 5, 1.2) > 0.5)[..., None],
                     np.array([0.16, 0.55, 0.2]), np.array([0.36, 0.86, 0.3]))
    return compose((INK, smooth(0, drop)), (INK, smooth(0, shape)), (green, smooth(-3.5, shape)),
                   (np.array([0.85, 1.0, 0.7]), smooth(0, shine)))


def trophy_icon():
    """Кубок 128×128 белый (цвет редкости задаёт Image.color): чаша, ручки, ножка, подставка, контур, растр в тени."""
    size = 128
    x, y = grid(size, size)
    bowl = np.maximum(rounded_box(x, y, 34, 14, 94, 74, 26), y - 72)                 # чаша, сверху срезана ровно
    bowl = np.minimum(bowl, rounded_box(x, y, 34, 14, 94, 40, 4))
    handles = np.minimum(np.abs(np.hypot(x - 32, y - 36) - 13) - 4, np.abs(np.hypot(x - 96, y - 36) - 13) - 4)
    stem = rounded_box(x, y, 56, 70, 72, 96, 3)
    base = rounded_box(x, y, 38, 94, 90, 110, 5)
    body = np.minimum(np.minimum(np.minimum(bowl, handles), stem), base)
    drop = np.minimum(np.minimum(np.minimum(rounded_box(x - 5, y - 5, 34, 14, 94, 74, 26), stem + 0), base), handles)
    shade = (x > 70)
    grey = np.where((shade & (dots(x, y, 6, 1.6) > 0.5))[..., None], np.array([0.72, 0.72, 0.72]), np.array([1.0, 1.0, 1.0]))
    shine = capsule(x, y, 46, 24, 46, 52, 3.5)
    star = polygon_sdf(x, y, regular_star(64, 42, 12, 5))
    return compose((INK, smooth(0, np.minimum(body, rounded_box(x, y, 40, 99, 96, 116, 5)))), (INK, smooth(0, body)),
                   (grey, smooth(-4.5, body)), (np.array([0.8, 0.8, 0.8]), smooth(0, star)),
                   (np.array([1.0, 1.0, 1.0]), smooth(0, shine)))


def chest_icon():
    """Сундук 256×256: доски с линиями, золотые полосы, замок, крышка дугой, контур, жёсткая тень, растр в тени."""
    size = 256
    x, y = grid(size, size)
    wood, wood_dark, gold, gold_dark = np.array([0.6, 0.34, 0.16]), np.array([0.4, 0.21, 0.09]), GOLD, GOLD * 0.7
    box = rounded_box(x, y, 30, 110, 226, 222, 10)
    lid = np.maximum(np.hypot((x - 128) / 1.0, (y - 118) * 1.55) - 100, y - 112)
    body = np.minimum(box, lid)
    drop = np.minimum(rounded_box(x, y, 40, 120, 236, 232, 10), np.maximum(np.hypot(x - 138, (y - 128) * 1.55) - 100, y - 122))
    planks = (((y - 110).astype(int) // 28) % 2 == 0) & (y > 112)
    rgb = np.where(planks[..., None], wood, wood * 0.88)
    rgb = np.where(((x > 150) & (dots(x, y, 9, 2.4) > 0.5))[..., None], wood_dark, rgb)
    seams = np.abs(((y - 110) % 28) - 14) > 12.8
    rgb = np.where((seams & (y > 112))[..., None], wood_dark, rgb)
    bands = np.minimum(np.abs(x - 70) - 11, np.abs(x - 186) - 11)
    rim = np.abs(y - 112) - 7
    lock = rounded_box(x, y, 108, 98, 148, 146, 6)
    hole = np.minimum(np.hypot(x - 128, y - 116) - 6, rounded_box(x, y, 125, 116, 131, 132, 2))
    band_rgb = np.where((x > 150)[..., None], gold_dark, gold)
    inside = smooth(-6, body)
    return compose((INK, smooth(0, drop)), (INK, smooth(0, body)), (rgb, inside),
                   (INK, smooth(0, np.maximum(bands - 3, body))), (band_rgb, smooth(0, np.maximum(bands, body + 6))),
                   (INK, smooth(0, np.maximum(rim - 3, body))), (gold, smooth(0, np.maximum(rim, body + 6))),
                   (INK, smooth(0, lock + 4)), (gold, smooth(0, lock)), (INK, smooth(0, hole)))


# ---------- Монета, энергия, сундук v2 (13.11): 256 px, ровные тона без растра (растр в мелком значке читался грязью) ----------

GOLD_DARK = np.array([0.86, 0.55, 0.08])
GOLD_LIGHT = np.array([1.0, 0.93, 0.55])
WOOD = np.array([0.66, 0.38, 0.17])
WOOD_DARK = np.array([0.47, 0.25, 0.1])
WOOD_LIGHT = np.array([0.8, 0.5, 0.25])
WHITE = np.array([1.0, 1.0, 1.0])


def coin_icon_v2():
    """Монета 256×256: толстый контур, тень со сдвигом, тёмный полумесяц справа снизу, ободок, выпуклая звезда, блик-дуга."""
    size = 256
    x, y = grid(size, size)
    cx, cy, r = 122, 122, 104
    disc = np.hypot(x - cx, y - cy) - r
    drop = np.hypot(x - cx - 12, y - cy - 12) - r
    # Тёмный полумесяц: всё, что вне сдвинутого влево-вверх круга.
    crescent = np.maximum(disc, -(np.hypot(x - cx + 30, y - cy + 30) - r))
    rim = np.abs(np.hypot(x - cx, y - cy) - 76) - 5
    star = polygon_sdf(x, y, regular_star(cx, cy + 2, 50, 22))
    star_shadow = polygon_sdf(x, y, regular_star(cx + 5, cy + 7, 50, 22))
    angle = np.arctan2(y - cy, x - cx)                                         # блик дугой сверху слева: от −157° до −72°
    shine = np.maximum(np.maximum(np.abs(np.hypot(x - cx, y - cy) - 87) - 3, (angle + 1.25) * 40), -(angle + 2.75) * 40)
    sparkle_a = np.hypot(x - 142, y - 37) - 4.5
    return compose((INK, smooth(0, drop)), (INK, smooth(0, disc)), (GOLD, smooth(-11, disc)),
                   (GOLD_DARK, smooth(0, np.maximum(crescent, disc + 11))),
                   (INK, smooth(0, rim)),
                   (GOLD_DARK, smooth(0, star_shadow)), (INK, smooth(0, star - 0)), (GOLD_LIGHT, smooth(-6, star)),
                   (WHITE, smooth(0, shine)), (WHITE, smooth(0, sparkle_a)))


def energy_icon_v2():
    """Молния 256×256: зелёная, толстый контур, тень, тёмная правая грань ровным тоном, блик по левой."""
    size = 256
    x, y = grid(size, size)
    k = 4.0
    bolt = [(37 * k, 3 * k), (12 * k, 36 * k), (28 * k, 36 * k), (21 * k, 61 * k), (52 * k, 23 * k), (35 * k, 23 * k), (45 * k, 3 * k)]
    shape = polygon_sdf(x, y, np.array(bolt))
    drop = polygon_sdf(x - 7, y - 7, np.array(bolt))
    green, green_dark, green_light = np.array([0.36, 0.86, 0.3]), np.array([0.18, 0.6, 0.2]), np.array([0.85, 1.0, 0.7])
    rgb = np.where((((x - 120) + (y - 128)) > 40)[..., None], green_dark, green)
    shine = np.minimum(capsule(x, y, 140, 40, 92, 118, 7), capsule(x, y, 108, 168, 100, 196, 6))
    return compose((INK, smooth(0, drop)), (INK, smooth(0, shape)), (rgb, smooth(-11, shape)),
                   (green_light, smooth(0, np.maximum(shine, shape + 14))))


def _chest_parts(x, y, open_lid):
    """Общие части сундука: корпус, доски, оковка, уголки, замок. open_lid — крышка откинута назад."""
    body = rounded_box(x, y, 34, 124, 222, 230, 14)
    if open_lid:
        # Откинутая крышка: внутренняя сторона за корпусом, выше и уже.
        lid = np.maximum(np.hypot((x - 128) / 1.0, (y - 92) * 2.2) - 96, y - 98)
        lid = np.minimum(lid, rounded_box(x, y, 32, 88, 224, 108, 8))
    else:
        lid = np.maximum(np.hypot(x - 128, (y - 128) * 1.45) - 98, y - 128)
    return body, lid


def chest_icon_v2(open_lid=False):
    """
    Сундук 256×256: выпуклая крышка, доски тёмными швами, золотая оковка (две полосы и обод), уголки, большой замок;
    тень правой трети — ровным тоном. Открытый: крышка откинута, внутри золото и свет.
    """
    size = 256
    x, y = grid(size, size)
    body, lid = _chest_parts(x, y, open_lid)
    whole = np.minimum(body, lid)
    drop = np.minimum(rounded_box(x, y, 44, 134, 232, 240, 14), lid + 0)
    layers = [(INK, smooth(0, np.minimum(drop, whole))), (INK, smooth(0, whole))]

    # Дерево: доски корпуса горизонтально, на крышке — вертикально; правая треть темнее.
    right = (x > 168)
    wood = np.where(right[..., None], WOOD_DARK, WOOD)
    if open_lid:
        inner_lid = np.where(right[..., None], WOOD_DARK * 0.8, WOOD_DARK)
        layers.append((inner_lid, smooth(-9, lid)))
    else:
        layers.append((wood, smooth(-9, lid)))
        lid_seams = np.minimum(np.abs(x - 100) - 2.5, np.abs(x - 156) - 2.5)
        layers.append((INK, smooth(0, np.maximum(lid_seams, lid + 9))))
        lid_shine = capsule(x, y, 60, 104, 92, 70, 5)
        layers.append((WOOD_LIGHT, smooth(0, np.maximum(lid_shine, lid + 12))))
    layers.append((wood, smooth(-9, body)))
    seams = np.minimum(np.abs(y - 160) - 2.5, np.abs(y - 194) - 2.5)
    layers.append((INK, smooth(0, np.maximum(seams, body + 9))))

    if open_lid:
        # Внутри: тёмная щель, горка монет и свет.
        mouth = np.maximum(np.hypot((x - 128) / 1.0, (y - 126) * 3.2) - 86, -1e3)
        layers.append((INK, smooth(0, mouth)))
        pile = np.maximum(np.hypot((x - 128) / 1.0, (y - 128) * 2.0) - 72, y - 128)
        layers.append((INK, smooth(-0, pile + 0)))
        layers.append((GOLD, smooth(-5, pile)))
        for cx_, cy_ in ((98, 112), (128, 104), (156, 114), (114, 120), (142, 122)):
            coin = np.hypot(x - cx_, (y - cy_) * 1.6) - 13
            layers.append((INK, smooth(0, coin)))
            layers.append((GOLD_LIGHT, smooth(-3.5, coin)))

    # Оковка: две вертикальные полосы, обод по краю крышки, уголки снизу.
    bands = np.minimum(np.abs(x - 72) - 12, np.abs(x - 184) - 12)
    target = body if open_lid else whole
    band_mask = np.maximum(bands, target + 4)
    layers.append((INK, smooth(0, band_mask - 4)))
    layers.append((np.where(right[..., None], GOLD_DARK, GOLD), smooth(0, band_mask)))
    rim = rounded_box(x, y, 30, 116, 226, 136, 6)
    layers.append((INK, smooth(0, rim)))
    layers.append((np.where(right[..., None], GOLD_DARK, GOLD), smooth(-4.5, rim)))
    for cx_ in (34, 222):
        corner = np.maximum(rounded_box(x, y, cx_ - 22, 206, cx_ + 22, 232, 8), body + 0)
        layers.append((INK, smooth(0, corner - 4)))
        layers.append((GOLD_DARK if cx_ > 128 else GOLD, smooth(0, corner)))

    # Замок: щит с замочной скважиной.
    lock = polygon_sdf(x, y, np.array([(104, 122), (152, 122), (152, 160), (128, 182), (104, 160)]))
    layers.append((INK, smooth(0, lock - 5)))
    layers.append((GOLD_LIGHT, smooth(0, lock)))
    hole = np.minimum(np.hypot(x - 128, y - 142) - 7, rounded_box(x, y, 124, 142, 132, 164, 2))
    if not open_lid:
        layers.append((INK, smooth(0, hole)))
    return compose(*layers)


def glow_rays():
    """Лучи за призом 256×256: белые клинья с мягким спадом к краю (цвет — Image.color). Вместо сплошного квадрата."""
    size = 256
    x, y = grid(size, size)
    dx, dy = x - 128, y - 128
    r = np.hypot(dx, dy) / 128.0
    angle = np.arctan2(dy, dx)
    rays = (np.cos(angle * 12) > 0.35).astype(float)
    fall = np.clip(1.0 - r, 0.0, 1.0) ** 1.4
    core = np.clip(1.0 - r / 0.45, 0.0, 1.0) ** 2
    alpha = np.clip(rays * fall * 0.9 + core * 0.8, 0.0, 1.0)
    return np.dstack([np.ones_like(alpha), np.ones_like(alpha), np.ones_like(alpha), alpha])


def level_badge():
    """Медаль уровня 128×128 белая (золото задаёт Image.color): зубчатый край, контур, ободок, растр в тени, тень."""
    size = 128
    x, y = grid(size, size)
    a = np.arctan2(y - 61, x - 61)
    r = np.hypot(x - 61, y - 61)
    edge = 52 + 4.5 * np.cos(a * 14)
    medal = r - edge
    drop = np.hypot(x - 66, y - 66) - (52 + 4.5 * np.cos(np.arctan2(y - 66, x - 66) * 14))
    ring = np.abs(r - 38) - 2.5
    # Растр только внутри ободка: на лучах точки выглядят как отбитый край.
    grey = np.where(((((x - 61) + (y - 61)) > 34) & (r < 35))[..., None] & (dots(x, y, 7, 1.9) > 0.5)[..., None],
                    np.array([0.7, 0.7, 0.7]), np.array([1.0, 1.0, 1.0]))
    shine = np.abs(r - 45) - 2.5
    shine = np.where((a > -2.6) & (a < -1.9), shine, 1e3)
    return compose((INK, smooth(0, drop)), (INK, smooth(0, medal)), (grey, smooth(-5, medal)),
                   (np.array([0.72, 0.72, 0.72]), smooth(0, ring)), (np.array([1.0, 1.0, 1.0]), smooth(0, shine)))


def check_badge():
    """Отметка «надето» 128×128: золотая розетка с контуром и тенью, зелёный круг, белая галочка с контуром, блик."""
    size = 128
    x, y = grid(size, size)
    rot = -math.pi / 2 + math.pi / 12
    rosette = polygon_sdf(x, y, regular_star(61, 60, 58, 47, rays=12, rot=rot))
    drop = polygon_sdf(x, y, regular_star(66, 66, 58, 47, rays=12, rot=rot))
    circle = np.hypot(x - 61, y - 60) - 38
    tick = np.minimum(capsule(x, y, 42, 61, 56, 75, 8), capsule(x, y, 56, 75, 82, 45, 8))
    a = np.arctan2(y - 60, x - 61)
    shine = np.where((a > -2.7) & (a < -1.9), np.abs(np.hypot(x - 61, y - 60) - 29) - 3, 1e3)
    gold = np.where((((x - 61) + (y - 60)) > 26)[..., None] & (dots(x, y, 7, 1.9) > 0.5)[..., None], GOLD * 0.7, GOLD)
    green = np.where((((x - 61) + (y - 60)) > 22)[..., None] & (dots(x, y, 6, 1.6) > 0.5)[..., None],
                     np.array([0.12, 0.45, 0.2]), np.array([0.25, 0.72, 0.3]))
    return compose((INK, smooth(0, drop)), (INK, smooth(0, rosette)), (gold, smooth(-5, rosette)),
                   (INK, smooth(0, circle)), (green, smooth(-5, circle)),
                   (np.array([0.75, 1.0, 0.75]), smooth(0, shine)),
                   (INK, smooth(0, tick - 5)), (np.array([1.0, 1.0, 1.0]), smooth(0, tick)))


def selected_frame():
    """Обод надетого 128×128, граница 9-slice 44, середина пустая: толстое кольцо с контуром с обеих сторон,
    жёсткая тень, растр в нижне-правой части. Белое — цвет (золото) задаёт Image.color."""
    size, radius, width = 128, 14.0, 15.0
    x, y = grid(size, size)
    inner = rounded_box(x, y, 3 + width, 3 + width, size - 9 - width, size - 9 - width, max(radius - width, 4.0))
    ring = np.maximum(rounded_box(x, y, 3, 3, size - 9, size - 9, radius), -inner)
    drop = np.maximum(rounded_box(x, y, 9, 9, size - 3, size - 3, radius), -inner)
    shade = ((x + y) > size * 1.05) & (dots(x, y, 6, 1.7) > 0.5)
    grey = np.where(shade, 0.72, 1.0)
    return compose((INK, np.maximum(smooth(0, drop), smooth(0, ring))), (np.dstack([grey, grey, grey]), smooth(-4.5, ring)))


# ---------- Ползунок громкости (Parts/VolumeSlider) ----------
# Всё в двойном разрешении (импорт с Pixels Per Unit 200): на экране ровно, без мыла после сжатия.

SLIDER_W, SLIDER_H, SLIDER_INK = 1024, 128, 11.0
SLIDER_TOP, SLIDER_BOTTOM = 10, 104          # капсула жёлоба по высоте; ниже — жёсткая тень


def slider_body(x, y, grow=0.0):
    """Капсула полосы ползунка: общая у жёлоба и заливки, чтобы заливка ложилась ровно в контур."""
    r = (SLIDER_BOTTOM - SLIDER_TOP) * 0.5
    return rounded_box(x, y, 8, SLIDER_TOP, SLIDER_W - 8, SLIDER_BOTTOM, r) - grow


def slider_track():
    """Жёлоб 1024×128, граница 9-slice 64 слева и справа: толстый контур, жёсткая тень вниз, утопленная серединка
    (тень под верхним краем, мелкий растр). Белое — цвет жёлоба задаёт Image.color (тёмный)."""
    x, y = grid(SLIDER_W, SLIDER_H)
    body = slider_body(x, y)
    drop = slider_body(x, y - 12)
    inner = smooth(-SLIDER_INK, body)
    top_shade = smooth(SLIDER_TOP + SLIDER_INK + 16, y, 3)          # тень под верхним краем: жёлоб утоплен
    grey = 1.0 - 0.16 * dots(x, y, 12, 2.2) - 0.35 * top_shade
    color = np.dstack([grey, grey, grey])
    return compose((INK, np.maximum(smooth(0, body), smooth(0, drop))), (color, inner))


def slider_fill():
    """Заливка 1024×128 (Image Filled, слева направо): капсула без контура внутри контура жёлоба. Сверху блик,
    снизу полоса тени с растром. Белое — цвет (золото) задаёт Image.color."""
    x, y = grid(SLIDER_W, SLIDER_H)
    body = slider_body(x, y, -SLIDER_INK)
    mid = (SLIDER_TOP + SLIDER_BOTTOM) * 0.5
    lower = smooth(y, mid + 10, 1.5)                                  # нижняя часть: 1 ниже середины
    grey = 1.0 - 0.18 * lower - 0.14 * lower * dots(x, y, 10, 2.4)
    color = np.dstack([grey, grey, grey])
    shine = capsule(x, y, 60, SLIDER_TOP + SLIDER_INK + 12, SLIDER_W - 60, SLIDER_TOP + SLIDER_INK + 12, 6.0)
    return compose((color, smooth(0, body)), (np.array([1.0, 1.0, 1.0]), smooth(0, shine) * smooth(0, body + 6)))


def face_uv(x, y, origin, u, v):
    """Координаты точки в грани-параллелограмме (origin, рёбра u и v): s, t от 0 до 1 внутри."""
    det = u[0] * v[1] - u[1] * v[0]
    px, py = x - origin[0], y - origin[1]
    return (px * v[1] - py * v[0]) / det, (u[0] * py - u[1] * px) / det


def face_pips(s, t, count, radius):
    """Точки грани по раскладке кости (в координатах грани): расстояние, меньше нуля — точка."""
    spots = {1: [(0.5, 0.5)], 2: [(0.27, 0.27), (0.73, 0.73)], 3: [(0.24, 0.24), (0.5, 0.5), (0.76, 0.76)]}[count]
    return union(*[np.hypot(s - a, t - b) - radius for a, b in spots])


def sparkle(x, y, cx, cy, r):
    """Искра-звёздочка в четыре луча (комиксовый блеск): расстояние, меньше нуля внутри."""
    return polygon_sdf(x, y, regular_star(cx, cy, r, r * 0.3, rays=4, rot=-math.pi / 2))


def slider_knob():
    """Ручка ползунка 192×192 — объёмная кость в изометрии, чуть наклонена (катится): сверху крупная красная
    единица с бликом, слева 2, справа 3. Скруглённый силуэт, толстый контур, чернильные рёбра, грани разной
    светлоты, растр в тени, жёсткая тень, искра блеска у угла. Не красится."""
    size = 192
    x, y = grid(size, size)
    cx, top_y, half, rise, tall = 90, 22, 60, 31, 72                  # вершина, полуширина, подъём ребра, высота
    pivot_x, pivot_y, tilt = 90, 96, math.radians(-10)

    def turn(px, py):
        """Наклон всей кости: точку экрана — в оси кости."""
        c, s_ = math.cos(tilt), math.sin(tilt)
        dx, dy = px - pivot_x, py - pivot_y
        return pivot_x + dx * c + dy * s_, pivot_y - dx * s_ + dy * c

    def hexagon(px, py):
        pts = [(cx, top_y), (cx + half, top_y + rise), (cx + half, top_y + rise + tall),
               (cx, top_y + 2 * rise + tall), (cx - half, top_y + rise + tall), (cx - half, top_y + rise)]
        return polygon_sdf(px, py, pts) - 7.0                          # скругление силуэта

    rx, ry = turn(x, y)
    body = hexagon(rx, ry)
    drop = hexagon(*turn(x - 9, y - 10))
    top = ((cx, top_y), (half, rise), (-half, rise))
    left = ((cx - half, top_y + rise), (half, rise), (0, tall))
    right = ((cx, top_y + 2 * rise), (half, -rise), (0, tall))
    cream = np.array([1.0, 0.97, 0.9])
    layers = [(INK, smooth(0, drop)), (INK, smooth(0, body))]
    for (origin, u, v), shade, count, pip_color in (
            (top, 1.0, 1, RED), (left, 0.86, 2, INK), (right, 0.7, 3, INK)):
        fs, ft = face_uv(rx, ry, origin, u, v)
        inside = np.minimum(np.minimum(fs, 1 - fs), np.minimum(ft, 1 - ft))
        face = smooth(0, -inside * 64 + 0.5) * smooth(0, body + 9)
        color = np.broadcast_to(cream * shade, (size, size, 3))
        if shade < 0.8:                                               # тень справа — растр точками
            color = np.where((dots(x, y, 9, 2.0) > 0.5)[..., None], cream * shade * 0.84, color)
        layers.append((color, face))
        radius = 0.21 if count == 1 else 0.13
        layers.append((pip_color, smooth(0, face_pips(fs, ft, count, radius) * 64) * face))
        if count == 1:                                                # блик на красной точке
            layers.append((np.array([1.0, 0.66, 0.6]), smooth(0, face_pips(fs + 0.07, ft + 0.07, 1, 0.065) * 64) * face))
    mid_x, mid_y = cx, top_y + 2 * rise
    seams = union(capsule(rx, ry, mid_x, mid_y, cx - half, top_y + rise, 3.4),
                  capsule(rx, ry, mid_x, mid_y, cx + half, top_y + rise, 3.4),
                  capsule(rx, ry, mid_x, mid_y, cx, top_y + 2 * rise + tall, 3.4))
    layers.append((INK, smooth(0, seams)))
    # Искра блеска у верхнего левого угла — поверх контура, как в комиксе.
    star = sparkle(x, y, 40, 40, 22)
    layers += [(INK, smooth(0, star - 5)), (np.array([1.0, 1.0, 1.0]), smooth(0, star))]
    small = sparkle(x, y, 18, 70, 10)
    layers += [(INK, smooth(0, small - 4)), (np.array([1.0, 1.0, 1.0]), smooth(0, small))]
    return compose(*layers)


def badge_icon(symbol, fill):
    """Значок-медаль 192×192: цветной круг в золотом ободке, толстый контур и жёсткая тень, растр в нижней части,
    блик дугой, искра; поверх белый символ с чернильным контуром и тенью. symbol(x, y) — расстояние (меньше нуля
    внутри), символ ужат к центру, чтобы стоять внутри ободка."""
    size, cx, cy = 192, 90, 88
    x, y = grid(size, size)
    outer = np.hypot(x - cx, y - cy) - 80
    drop = np.hypot(x - cx - 9, y - cy - 9) - 80
    r = np.hypot(x - cx, y - cy)
    rim = smooth(-7, outer)                                           # всё внутри контура
    disc = smooth(0, r - 64)                                          # цветной круг внутри ободка
    rim_shade = np.where((((x - cx) + (y - cy)) > 50)[..., None], GOLD * 0.78, GOLD)
    shade = (np.hypot(x - cx + 22, y - cy + 22) > 74) & (dots(x, y, 10, 2.6) > 0.5)   # полумесяц тени снизу справа
    color = np.where(shade[..., None], np.asarray(fill) * 0.72, np.asarray(fill))
    a = np.arctan2(y - cy, x - cx)
    shine = np.where((a > -2.8) & (a < -1.8), np.abs(r - 52) - 4.5, 1e3)

    k = 0.86
    sym = lambda px, py: symbol(cx + (px - cx) / k, cy + (py - cy) / k) * k
    body = sym(x, y)
    star = sparkle(x, y, 152, 34, 20)
    return compose((INK, smooth(0, drop)), (INK, smooth(0, outer)), (rim_shade, rim),
                   (INK, smooth(0, np.abs(r - 64) - 2.5) * rim), (color, disc),
                   (np.array([1.0, 1.0, 1.0]), smooth(0, shine) * 0.85),
                   (INK, smooth(0, sym(x - 4, y - 4) - 4.5)), (INK, smooth(0, body - 4.5)),
                   (np.array([1.0, 1.0, 1.0]), smooth(0, body)),
                   (INK, smooth(0, star - 4.5)), (np.array([1.0, 1.0, 1.0]), smooth(0, star)))


def arc(x, y, cx, cy, r, spread, width):
    """Дуга радиуса r вправо от центра (±spread радиан) толщиной width с круглыми концами."""
    a = np.arctan2(y - cy, x - cx)
    band = np.abs(np.hypot(x - cx, y - cy) - r) - width
    ends = np.minimum(np.hypot(x - cx - r * math.cos(spread), y - cy - r * math.sin(spread)),
                      np.hypot(x - cx - r * math.cos(spread), y - cy + r * math.sin(spread))) - width
    return np.where(np.abs(a) < spread, band, ends)


def icon_sound(x, y):
    """Динамик и две толстые волны."""
    box = rounded_box(x, y, 38, 72, 66, 108, 5)
    cone = polygon_sdf(x, y, [(58, 74), (94, 46), (94, 134), (58, 106)])
    # Волны — дуги с круглыми концами (без скачков расстояния: контур не заливает промежуток между ними).
    near = arc(x, y, 96, 90, 24, 0.85, 6.0)
    far = arc(x, y, 96, 90, 50, 0.85, 6.0)
    return union(box, cone, near, far)


def icon_music(x, y):
    """Две ноты с толстым ребром."""
    head_a = np.hypot((x - 64) / 1.3, y - 126) - 15
    head_b = np.hypot((x - 124) / 1.3, y - 112) - 15
    stem_a = capsule(x, y, 79, 122, 79, 54, 6)
    stem_b = capsule(x, y, 139, 108, 139, 40, 6)
    beam = capsule(x, y, 79, 56, 139, 42, 11)
    return union(head_a, head_b, stem_a, stem_b, beam)


# ---------- Значки кнопок меню (96×96, белые с контуром: читаются на любой кнопке) ----------

MENU_ICON = 96


def menu_icon(shape):
    """Белая фигура с чернильным контуром и жёсткой тенью, растр в тени. shape(x, y) — расстояние, меньше нуля внутри."""
    x, y = grid(MENU_ICON, MENU_ICON)
    body = shape(x, y)
    drop = shape(x - 4, y - 4)
    white = np.where((((x - 48) + (y - 48)) > 16)[..., None] & (dots(x, y, 6, 1.5) > 0.5)[..., None],
                     np.array([0.8, 0.8, 0.8]), np.array([1.0, 1.0, 1.0]))
    return compose((INK, smooth(0, drop)), (INK, smooth(0, body)), (white, smooth(-3.2, body)))


def union(*parts):
    result = parts[0]
    for part in parts[1:]:
        result = np.minimum(result, part)
    return result


def cut(shape, hole):
    """Вырез: фигура без отверстия (контур проходит и по краю выреза)."""
    return np.maximum(shape, -hole)


def icon_shop(x, y):
    """Сумка с ручкой."""
    bag = rounded_box(x, y, 18, 36, 78, 84, 8)
    handle = np.abs(np.hypot(x - 48, y - 36) - 15) - 6
    handle = np.where(y > 38, 1e3, handle)
    return union(bag, handle)


def icon_dice(x, y):
    """Кость с пятью точками."""
    die = rounded_box(x, y, 14, 14, 82, 82, 14)
    pips = union(*[np.hypot(x - px, y - py) - 6.5 for px, py in ((32, 32), (64, 32), (48, 48), (32, 64), (64, 64))])
    return cut(die, pips)


def icon_quests(x, y):
    """Лист заданий с галочкой и строками."""
    page = rounded_box(x, y, 20, 10, 76, 86, 8)
    lines = union(capsule(x, y, 44, 32, 64, 32, 3.5), capsule(x, y, 44, 50, 64, 50, 3.5), capsule(x, y, 32, 68, 64, 68, 3.5))
    tick = union(capsule(x, y, 28, 32, 32, 37, 3.2), capsule(x, y, 32, 37, 38, 26, 3.2))
    return cut(page, union(lines, tick))


def icon_hotseat(x, y):
    """Двое: головы и плечи."""
    left = union(np.hypot(x - 31, y - 31) - 15, rounded_box(x, y, 10, 52, 52, 88, 16))
    right = union(np.hypot(x - 65, y - 31) - 15, rounded_box(x, y, 44, 52, 86, 88, 16))
    gap = union(np.hypot(x - 65, y - 31) - 19, rounded_box(x, y, 40, 48, 90, 92, 20))
    return union(cut(left, gap), right)


def icon_leaderboards(x, y):
    """Пьедестал: три ступени, первая выше."""
    return union(rounded_box(x, y, 36, 26, 60, 86, 4), rounded_box(x, y, 12, 46, 38, 86, 4), rounded_box(x, y, 58, 58, 84, 86, 4))


def icon_settings(x, y):
    """Шестерёнка."""
    a = np.arctan2(y - 48, x - 48)
    teeth = np.hypot(x - 48, y - 48) - (30 + 8 * np.clip(np.cos(a * 8) * 2.2, -1, 1))
    return cut(teeth, np.hypot(x - 48, y - 48) - 12)


def icon_tower(x, y):
    """Башня с зубцами."""
    body = rounded_box(x, y, 26, 30, 70, 88, 3)
    top = rounded_box(x, y, 18, 18, 78, 36, 3)
    notches = union(rounded_box(x, y, 31, 8, 41, 26, 2), rounded_box(x, y, 55, 8, 65, 26, 2))
    door = rounded_box(x, y, 40, 62, 56, 92, 7)
    return cut(cut(union(body, top), notches), door)


def icon_endless(x, y):
    """Бесконечность."""
    return np.minimum(np.abs(np.hypot(x - 31, y - 48) - 15) - 6, np.abs(np.hypot(x - 65, y - 48) - 15) - 6)


MENU_ICONS = {"Shop": icon_shop, "Dice": icon_dice, "Quests": icon_quests, "HotSeat": icon_hotseat,
              "Leaderboards": icon_leaderboards, "Settings": icon_settings, "Tower": icon_tower, "EndlessRun": icon_endless}


def menu_icons():
    """Значки кнопок меню: Art/Sprites/Menu/Icon_<кнопка>.png (ZonkSetup ставит их слева от подписи)."""
    folder = os.path.join(SPRITES, "Menu")
    os.makedirs(folder, exist_ok=True)
    for name, shape in MENU_ICONS.items():
        save("Icon_" + name, menu_icon(shape), folder)


def volume_slider():
    """Ползунок громкости (Parts/VolumeSlider), всё вдвое крупнее экрана (Pixels Per Unit 200): жёлоб UI_Slider_Track
    (9-slice 64 слева и справа), заливка UI_Slider_Fill (Filled), ручка-кость UI_Slider_Knob, значки-медали
    UI_Icon_Sound (красная, динамик) и UI_Icon_Music (синяя, ноты) — цветные, не красятся."""
    save("UI_Slider_Track", slider_track())
    save("UI_Slider_Fill", slider_fill())
    save("UI_Slider_Knob", slider_knob())
    save("UI_Icon_Sound", badge_icon(icon_sound, (0.91, 0.27, 0.2)))
    save("UI_Icon_Music", badge_icon(icon_music, (0.22, 0.52, 0.95)))


def main():
    comic = os.path.join(SPRITES, "Comic")
    os.makedirs(comic, exist_ok=True)
    save("UI_Button", button())
    save("UI_Panel", panel())
    save("UI_Plate", plate())
    save("UI_Ribbon", ribbon())
    save("UI_Burst_A", burst(7), comic)
    save("UI_Burst_B", burst(31), comic)
    flame_frames()
    save("UI_Spark", spark())
    save("Icon_RulesBook", rules_book())          # знак вопроса в самой картинке: кнопка без текста
    save("UI_Icon_Close", close_icon())          # закрыть окно: рисунок вместо символа «×» (он стоял не по центру)
    save("UI_Icon_Plus", plus_icon())            # свободные очки талантов у уровня игрока
    save("UI_Icon_PlusGold", plus_icon_gold())   # то же на вкладке «Таланты» профиля (качается, ProfileWindow)
    save("Star_Gold", gold_star())
    save("Star_Gray", gray_star())
    save("Coin", coin_icon_v2())                 # v2 13.11: 256 px, без растра (старый coin_icon — 64 px, мылился)
    save("Energy", energy_icon_v2())             # значок энергии в кошельке (Parts/Wallet)
    menu_icons()                                 # значки кнопок меню (Art/Sprites/Menu)
    save("Trophy", trophy_icon())                # белый: цвет редкости задаёт Image.color
    save("Chest", chest_icon_v2())
    save("ChestOpen", chest_icon_v2(True))       # окно сундука после открытия (ChestConfig.OpenIcon)
    save("UI_Glow", glow_rays())                 # лучи за призом сундука (вместо жёлтого квадрата)
    save("UI_Badge_Level", level_badge())       # подложка номера уровня (Parts/PlayerLevel)
    save("UI_Icon_Check", check_badge())         # отметка надетого (Parts/AppearanceCell, Parts/ShopCard)
    save("UI_Frame_Selected", selected_frame())  # обод надетого, 9-slice 44
    volume_slider()                              # ползунок громкости: жёлоб, заливка, ручка-кость, значки


if __name__ == "__main__" and "--only" in sys.argv:
    # Только названные спрайты (через запятую): остальные не перерисовываются.
    _map = {"Icon_RulesBook": rules_book, "UI_Icon_Close": close_icon, "UI_Icon_Plus": plus_icon, "UI_Icon_PlusGold": plus_icon_gold, "Star_Gold": gold_star,
            "Star_Gray": gray_star, "Coin": coin_icon_v2, "Energy": energy_icon_v2, "Trophy": trophy_icon,
            "Chest": chest_icon_v2, "ChestOpen": lambda: chest_icon_v2(True), "UI_Glow": glow_rays, "UI_Badge_Level": level_badge,
            "UI_Icon_Check": check_badge, "UI_Frame_Selected": selected_frame}
    if "--menu" in sys.argv:
        menu_icons()
    if "--slider" in sys.argv:
        volume_slider()
    for _name in [n for n in sys.argv[sys.argv.index("--only") + 1].split(",") if n]:
        save(_name, _map[_name]())
elif __name__ == "__main__":
    main()
