"""Страница выбора фона окружения: Tools/Audio/listen_ambience.html (открыть в браузере, файлы — с диска).

Запуск: "P:/ProgramFiles/Others/Blender/3.6/python/bin/python.exe" -I Tools/Audio/make_ambience_page.py
Кандидаты — Art/Audio/Trial/ambience (делает zonk_ambience.py). Петли играют по кругу; «стык» — последние 4 секунды
и переход на начало. Галочка «с музыкой» включает под фон выбранный трек локации — так, как будет в игре.
"""
import html
import json
import os

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
TRIAL = os.path.join(ROOT, "Assets", "ZonkContent", "Art", "Audio", "Trial", "ambience")
MUSIC = os.path.join(ROOT, "Assets", "AddedAssets", "Music")
OUT = os.path.join(ROOT, "Tools", "Audio", "listen_ambience.html")

TAVERN_MUSIC = "Fantasy Tavern Music Pack/ChrisGruchacz_Fantasy_Tavern_Music_Pack/Music/Reveler's_Dance_60_second_loop.wav"
SCENES = [
    ("fire", "Очаг — подложка под треском (выбранный пойдёт в таверну и дом)", TAVERN_MUSIC),
    ("tavern", "Таверна", TAVERN_MUSIC),
    ("tavernnight", "Ночная таверна", TAVERN_MUSIC),
    ("ship", "Корабль (дождь — ниже, играет вместе)", "FC Pirate Music Pack Lite/Music/Adventure Inn Full Mix.wav"),
    ("beach", "Пляж", "Fantasy Music FREE Pack/WAV/Town 1.wav"),
    ("beachsunset", "Пляж на закате", "Fantasy Music FREE Pack/WAV/Town 1.wav"),
    ("garden", "Сад", "Casual & Relaxing Game Music/Forest.wav"),
    ("attic", "Чердак", "Casual & Relaxing Game Music/Mystery.wav"),
    ("basement", "Подвал", "Casual & Relaxing Game Music/Darkness.wav"),
    ("home", "Дом (и полночь)", "Casual & Relaxing Game Music/Happy.wav"),
    ("rain", "Дождь грозы: A — корабль (палуба), B — полночь дома (окно и крыша)", None),
]

NAMES = {
    "fire_chatter": "очаг и бурчание разговоров", "fire_chatter_laugh": "очаг, разговоры, смешок, кружки",
    "fire_chatter_crickets": "очаг, разговоры, сверчки за окном", "waves_creak": "волны и редкий скрип досок (трещотка)",
    "waves_rigging": "волны и стук такелажа (блоки, канаты)", "waves": "только волны", "surf_gulls": "прибой и чайки",
    "surf_gulls_crickets": "прибой, чайки, сверчки", "birds_brook_frog": "ручей, листва, птицы, лягушка",
    "wind_beams": "ветер и скрип балок", "wind_beams_pigeons": "ветер, скрип балок, голуби",
    "drips_hum_rats": "гул, капли, крыса", "fire": "очаг", "calm": "спокойный огонь: треск всегда, с паузами; тяга изредка разгорается",
    "gentler": "то же, треск ещё реже", "ship": "ровный дождь на палубе", "home": "ливень по окну и крыше",
}


def url(path):
    return "file:///" + path.replace("\\", "/")


files = sorted(f for f in os.listdir(TRIAL) if f.endswith(".wav"))
sections = []
for scene, title, music in SCENES:
    rows = []
    for name in files:
        if not name.startswith(scene + "_"):
            continue
        _, letter, what = name[:-4].split("_", 2)
        rows.append(
            f'<div class=track data-scene="{scene}" data-letter="{letter}">'
            f'<label><input type=radio name="{scene}" value="{html.escape(name[:-4])}"> <b>{letter}</b></label>'
            f'<button class=play data-src="{html.escape(url(os.path.join(TRIAL, name)))}">▶</button>'
            f'<button class=seam>стык</button>'
            f'<span class=name>{html.escape(NAMES.get(what, what))}</span></div>')
    none = (f'<div class=track><label><input type=radio name="{scene}" value="-"> <b>—</b></label>'
            f'<span class=name>без фона</span></div>')
    music_attr = f' data-music="{html.escape(url(os.path.join(MUSIC, music)))}"' if music else ""
    sections.append(f'<section{music_attr}><h2>{html.escape(title)}</h2>{"".join(rows)}{none}</section>')

titles = {s: t for s, t, _ in SCENES}
page = f"""<!doctype html><meta charset=utf-8><title>Фон окружения Зонка</title>
<style>
body{{font:16px system-ui,sans-serif;background:#1f1a16;color:#f3e6d0;margin:24px;max-width:900px}}
h2{{margin:24px 0 8px;font-size:19px}}
.track{{display:flex;align-items:center;gap:10px;padding:6px 8px;border-radius:8px;flex-wrap:wrap}}
.track.on{{background:#3a2e22}}
.track:has(input:checked){{outline:2px solid #f0b44a}}
button{{font:inherit;padding:6px 12px;border-radius:8px;border:2px solid #000;background:#f0b44a;color:#1a1a1a;cursor:pointer}}
button.seam{{background:#b9a27a;font-size:13px}}
#bar{{position:sticky;top:0;background:#1f1a16;padding:8px 0;display:flex;gap:14px;align-items:center;flex-wrap:wrap;z-index:1}}
textarea{{width:100%;height:170px;background:#2a231c;color:inherit;border:1px solid #555;border-radius:8px;font:14px monospace}}
p{{opacity:.75}}
</style>
<h1>Фон окружения: выбор по локациям</h1>
<p>Всё синтезировано (своё, без лицензий), петли по 24 секунды без стыка. ▶ — играть по кругу (ещё раз — стоп),
«стык» — конец петли и переход на начало. Громкость вариантов выровнена. Галочка «с музыкой» — под фоном играет трек
локации, как в игре; ползунок — громкость фона относительно музыки. «—» — сцене фон не нужен.</p>
<div id=bar><button id=stop>■ стоп</button>
<label><input type=checkbox id=withMusic checked> с музыкой</label>
<label>фон <input type=range id=mix min=0 max=100 value=60></label><span id=pos></span></div>
{''.join(sections)}
<h2>Выбор</h2>
<textarea id=out readonly></textarea>
<script>
const TITLES = {json.dumps(titles, ensure_ascii=False)};
const amb = new Audio(); amb.loop = true;
const mus = new Audio(); mus.loop = true; mus.volume = 0.35;
let current = null;
const mixVol = () => +document.getElementById('mix').value / 100;
function stop() {{ amb.pause(); mus.pause(); if (current) current.classList.remove('on'); current = null; }}
function start(row, fromEnd) {{
  if (current === row && !fromEnd) {{ stop(); return; }}
  stop(); current = row; row.classList.add('on');
  amb.src = row.querySelector('.play').dataset.src; amb.volume = mixVol();
  amb.onloadedmetadata = () => {{ if (fromEnd) amb.currentTime = Math.max(0, amb.duration - 4); }};
  amb.play();
  const music = row.closest('section').dataset.music;
  if (music && document.getElementById('withMusic').checked && !fromEnd) {{
    if (mus.src !== music) mus.src = music;
    mus.play();
  }}
}}
document.querySelectorAll('.track').forEach(row => {{
  const play = row.querySelector('.play'); if (!play) return;
  play.onclick = () => start(row, false);
  row.querySelector('.seam').onclick = () => start(row, true);
}});
document.getElementById('stop').onclick = stop;
document.getElementById('mix').oninput = () => amb.volume = mixVol();
document.getElementById('withMusic').onchange = e => {{ if (!e.target.checked) mus.pause(); else if (current) start(current, false); }};
function summary() {{
  const lines = [];
  for (const s in TITLES) {{
    const c = document.querySelector(`input[name="${{s}}"]:checked`);
    lines.push(`${{TITLES[s]}}: ${{c ? (c.value === '-' ? 'без фона' : c.value) : '—'}}`);
  }}
  lines.push(`фон относительно музыки: ${{document.getElementById('mix').value}}%`);
  document.getElementById('out').value = lines.join('\\n');
  try {{ localStorage.setItem('zonk_ambience_pick', JSON.stringify([...document.querySelectorAll('input[type=radio]:checked')].map(i => i.name + '=' + i.value))); }} catch (e) {{}}
}}
try {{
  (JSON.parse(localStorage.getItem('zonk_ambience_pick')) || []).forEach(s => {{
    const [n, v] = s.split('=');
    const i = document.querySelector(`input[name="${{n}}"][value="${{v}}"]`); if (i) i.checked = true;
  }});
}} catch (e) {{}}
document.querySelectorAll('input').forEach(i => i.addEventListener('change', summary));
document.getElementById('mix').addEventListener('input', summary);
summary();
</script>"""

with open(OUT, "w", encoding="utf-8") as f:
    f.write(page)
print(OUT)
