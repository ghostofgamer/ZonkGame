"""Страница выбора фоновой музыки: Tools/Audio/listen_music.html (открыть в браузере, файлы — с диска).

Запуск: "P:/ProgramFiles/Others/Blender/3.6/python/bin/python.exe" -I Tools/Audio/make_music_page.py
Кандидаты по локациям — из паков в Assets/AddedAssets/Music. Громкость на странице выровнена по замеру (RMS),
чтобы сравнивать треки, а не их громкость. Кнопка «стык» играет последние секунды и переход на начало:
так слышно, ровно ли трек зацикливается. Страница локальная, никуда не выкладывается.
"""
import html
import json
import os

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
MUSIC = os.path.join(ROOT, "Assets", "AddedAssets", "Music")
OUT = os.path.join(ROOT, "Tools", "Audio", "listen_music.html")

CR = "Casual & Relaxing Game Music/"
FM = "Fantasy Music FREE Pack/WAV/"
TV = "Fantasy Tavern Music Pack/ChrisGruchacz_Fantasy_Tavern_Music_Pack/Music/"
FC = "FC Pirate Music Pack [Lite]/Music/"
PR = "Pirate Music Pack/mp3/"
FA = "The ancient forest of the fairies/"

# Трек: путь, длительность (с), громкость RMS (дБ, замер 12.11), пак.
TRACKS = {
    "revelers": (TV + "Reveler's_Dance_60_second_loop.wav", 60, -15.7, "Fantasy Tavern"),
    "traveler": (TV + "Traveler's-Tale_82_second_loop.wav", 82, -21.8, "Fantasy Tavern"),
    "journey": (TV + "The-Journey-Home_68_second_loop.wav", 68, -21.1, "Fantasy Tavern"),
    "inn": (FC + "Adventure Inn Full Mix.wav", 107, -28.5, "FC Pirate Lite"),
    "happy": (CR + "Happy.wav", 52, -19.3, "Casual & Relaxing"),
    "forest_cr": (CR + "Forest.wav", 64, -23.8, "Casual & Relaxing"),
    "mystery": (CR + "Mystery.wav", 43, -22.5, "Casual & Relaxing"),
    "darkness": (CR + "Darkness.wav", 77, -26.3, "Casual & Relaxing"),
    "spacewalk": (CR + "Space Walk.wav", 72, -23.8, "Casual & Relaxing"),
    "town": (FM + "Town 1.wav", 55, -18.5, "Fantasy Music FREE"),
    "exploration": (FM + "Exploration 6.wav", 38, -17.0, "Fantasy Music FREE"),
    "dungeon": (FM + "Dungeon 3 from Deluxe Edition.wav", 221, -20.0, "Fantasy Music FREE"),
    "fairydust": (FA + "03 Fairy dust.wav", 49, -26.5, "Ancient Forest of the Fairies"),
    "evil": (FA + "04 The ancient evil.wav", 63, -29.8, "Ancient Forest of the Fairies"),
    "fairyforest": (FA + "05 The fairy forest.wav", 45, -33.9, "Ancient Forest of the Fairies"),
    "moonlight": (FA + "07 Catching the moonlight.wav", 93, -24.8, "Ancient Forest of the Fairies"),
    "shimmering": (FA + "08 Shimmering patches of green.wav", 69, -36.9, "Ancient Forest of the Fairies"),
    "stones": (FA + "09 Games with stones.wav", 54, -27.3, "Ancient Forest of the Fairies"),
}
for i, (sec, rms) in enumerate([(181, -26.9), (159, -24.4), (170, -27.1), (177, -28.6),
                                (123, -27.7), (160, -25.9), (162, -27.9), (144, -25.2)], 1):
    TRACKS[f"pirate{i}"] = (PR + f"Pirate {i}.mp3", sec, rms, "Pirate Music Pack")

# Локация -> кандидаты. Один трек может стоять у двух локаций, но лучше, чтобы у каждой был свой.
LOCATIONS = [
    ("tavern", "Таверна (и ночная)", ["revelers", "traveler", "journey", "inn"]),
    ("ship", "Корабль", [f"pirate{i}" for i in range(1, 9)] + ["inn"]),
    ("home", "Дом (и полночь)", ["happy", "town", "forest_cr", "spacewalk"]),
    ("beach", "Пляж (и закат)", ["happy", "exploration", "spacewalk", "town"]),
    ("garden", "Сад", ["fairyforest", "shimmering", "fairydust", "forest_cr"]),
    ("attic", "Чердак", ["mystery", "stones", "moonlight", "fairydust"]),
    ("basement", "Подвал («бандитский»)", ["darkness", "dungeon", "evil", "mystery"]),
]

TARGET_DB = -30.0  # к этой громкости тянем все; тише — играет на полную


def volume(rms):
    return round(min(1.0, 10 ** ((TARGET_DB - rms) / 20)), 3)


sections = []
for loc_id, title, keys in LOCATIONS:
    rows = []
    for n, key in enumerate(keys):
        path, sec, rms, pack = TRACKS[key]
        full = os.path.join(MUSIC, path)
        if not os.path.exists(full):
            raise SystemExit(f"нет файла: {full}")
        letter = chr(ord("A") + n)
        name = os.path.splitext(os.path.basename(path))[0].replace("_", " ")
        url = "file:///" + full.replace("\\", "/")
        rows.append(
            f'<div class=track data-loc="{loc_id}" data-key="{key}" data-letter="{letter}">'
            f'<label><input type=radio name="{loc_id}" value="{key}"> <b>{letter}</b></label>'
            f'<button class=play data-src="{html.escape(url)}" data-vol="{volume(rms)}">▶</button>'
            f'<button class=seam title="последние 5 с и переход на начало">стык</button>'
            f'<span class=name>{html.escape(name)}</span>'
            f'<span class=meta>{html.escape(pack)} · {sec // 60}:{sec % 60:02d}</span></div>')
    sections.append(f"<section><h2>{html.escape(title)}</h2>{''.join(rows)}</section>")

names = {k: os.path.splitext(os.path.basename(v[0]))[0].replace("_", " ") for k, v in TRACKS.items()}
titles = {loc: t for loc, t, _ in LOCATIONS}

page = f"""<!doctype html><meta charset=utf-8><title>Музыка Зонка</title>
<style>
body{{font:16px system-ui,sans-serif;background:#1f1a16;color:#f3e6d0;margin:24px;max-width:900px}}
h2{{margin:24px 0 8px;font-size:19px}}
.track{{display:flex;align-items:center;gap:10px;padding:6px 8px;border-radius:8px;flex-wrap:wrap}}
.track.on{{background:#3a2e22}}
.track:has(input:checked){{outline:2px solid #f0b44a}}
button{{font:inherit;padding:6px 12px;border-radius:8px;border:2px solid #000;background:#f0b44a;color:#1a1a1a;cursor:pointer}}
button.seam{{background:#b9a27a;font-size:13px}}
.name{{min-width:240px}}
.meta{{opacity:.6;font-size:14px}}
#bar{{position:sticky;top:0;background:#1f1a16;padding:8px 0;display:flex;gap:12px;align-items:center;z-index:1}}
#pos{{opacity:.7;font-variant-numeric:tabular-nums}}
textarea{{width:100%;height:150px;background:#2a231c;color:inherit;border:1px solid #555;border-radius:8px;font:14px monospace}}
p{{opacity:.75}}
</style>
<h1>Фоновая музыка: выбор по локациям</h1>
<p>▶ — играть с начала (ещё раз — стоп). «Стык» — последние 5 секунд и переход на начало: так слышно, ровно ли трек
зацикливается. Громкость выровнена, чтобы сравнивать музыку, а не громкость. Отметьте по одному треку на локацию —
внизу появится список, его можно скопировать мне.</p>
<div id=bar><button id=stop>■ стоп</button><span id=pos></span></div>
{''.join(sections)}
<h2>Выбор</h2>
<textarea id=out readonly></textarea>
<script>
const NAMES = {json.dumps(names, ensure_ascii=False)};
const TITLES = {json.dumps(titles, ensure_ascii=False)};
const audio = new Audio(); audio.loop = true;
let current = null;
function stop() {{ audio.pause(); if (current) current.classList.remove('on'); current = null; }}
function start(row, fromEnd) {{
  const btn = row.querySelector('.play');
  if (current === row && !fromEnd) {{ stop(); return; }}
  stop(); current = row; row.classList.add('on');
  audio.src = btn.dataset.src; audio.volume = +btn.dataset.vol;
  audio.onloadedmetadata = () => {{ if (fromEnd) audio.currentTime = Math.max(0, audio.duration - 5); }};
  audio.play();
}}
document.querySelectorAll('.track').forEach(row => {{
  row.querySelector('.play').onclick = () => start(row, false);
  row.querySelector('.seam').onclick = () => start(row, true);
}});
document.getElementById('stop').onclick = stop;
setInterval(() => {{
  const t = audio.currentTime | 0, d = audio.duration | 0;
  document.getElementById('pos').textContent = current ? `${{current.dataset.letter}} · ${{(t/60|0)}}:${{String(t%60).padStart(2,'0')}} / ${{(d/60|0)}}:${{String(d%60).padStart(2,'0')}}` : '';
}}, 250);
function summary() {{
  const lines = [];
  for (const loc in TITLES) {{
    const c = document.querySelector(`input[name="${{loc}}"]:checked`);
    lines.push(`${{TITLES[loc]}}: ${{c ? c.closest('.track').dataset.letter + ' — ' + NAMES[c.value] : '—'}}`);
  }}
  document.getElementById('out').value = lines.join('\\n');
  try {{ localStorage.setItem('zonk_music_pick', JSON.stringify([...document.querySelectorAll('input:checked')].map(i => i.name + '=' + i.value))); }} catch (e) {{}}
}}
try {{
  (JSON.parse(localStorage.getItem('zonk_music_pick')) || []).forEach(s => {{
    const [n, v] = s.split('=');
    const i = document.querySelector(`input[name="${{n}}"][value="${{v}}"]`); if (i) i.checked = true;
  }});
}} catch (e) {{}}
document.querySelectorAll('input').forEach(i => i.onchange = summary);
summary();
</script>"""

with open(OUT, "w", encoding="utf-8") as f:
    f.write(page)
print(OUT)
