"""Страница прослушивания пробных звуков: Tools/Audio/listen.html (открыть в браузере, файлы — с диска).

Запуск: "P:/ProgramFiles/Others/Blender/3.6/python/bin/python.exe" -I Tools/Audio/make_listen_page.py
Страница локальная, никуда не выкладывается (звуки паков Asset Store распространять нельзя).
"""
import html
import os

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
TRIAL = os.path.join(ROOT, "Assets", "ZonkContent", "Art", "Audio", "Trial")
OUT = os.path.join(ROOT, "Tools", "Audio", "listen.html")

TITLES = {"click": "Щелчок кнопки", "tab": "Вкладка", "open": "Открытие окна", "coin": "Монета / покупка",
          "levelup": "Новый уровень", "badge": "Значок в итогах (достижение, задание, сундук)",
          "chest": "Открытие сундука (приз)", "unlock": "Вещь получена",
          "zonk": "Зонк (ход сгорел)", "bank": "Запись очков", "hot": "Горячие кости",
          "win": "Победа", "lose": "Поражение",
          "rattle": "Тряска в стакане (автоброс)", "cuphit": "Стук костей о стакан (трясёшь сам) — набор ударов",
          "tablehit": "Удар кости о стол — набор ударов", "keep": "Отложить кость",
          "slam": "Соперник бьёт кулаком по столу", "whoosh": "Взмах (бросок, смена мест)",
          "thunder": "Гром (грозовая локация)", "chestshake": "Тряска сундука (0.8 с, до открытия)",
          "chestopen": "Открытие сундука — новые (защёлка, скрип, крышка, монеты)"}
TITLES["chest"] = "Открытие сундука — старые (сейчас в игре C)"
# Сначала новый шаг: принятое раньше — ниже.
ORDER = ["thunder", "chestshake", "chestopen","rattle", "cuphit", "tablehit", "keep", "slam", "whoosh", "zonk", "bank", "hot", "win", "lose", "levelup", "badge", "chest", "unlock", "click", "tab", "open", "coin"]

rows = []
for event in sorted(os.listdir(TRIAL), key=lambda e: ORDER.index(e) if e in ORDER else 99):
    folder = os.path.join(TRIAL, event)
    if not os.path.isdir(folder):
        continue
    buttons = []
    for name in sorted(f for f in os.listdir(folder) if f.endswith(".wav")):
        url = "file:///" + os.path.join(folder, name).replace("\\", "/")
        label = name[:-4].split("_", 1)[1]
        buttons.append(f'<button data-src="{html.escape(url)}">{html.escape(label)}</button>')
    rows.append(f"<h2>{TITLES.get(event, event)}</h2><div class=row>{''.join(buttons)}</div>")

page = f"""<!doctype html><meta charset=utf-8><title>Звуки Зонка</title>
<style>
body{{font:16px system-ui,sans-serif;background:#1f1a16;color:#f3e6d0;margin:24px}}
h2{{margin:20px 0 8px;font-size:18px}}
.row{{display:flex;flex-wrap:wrap;gap:8px}}
button{{font:inherit;padding:10px 14px;border-radius:8px;border:2px solid #000;background:#f0b44a;color:#1a1a1a;cursor:pointer}}
button.on{{background:#ffd98a}}
p{{opacity:.75}}
</style>
<h1>Пробные звуки</h1>
<p>Буква — имя варианта. synth — синтез, minimal / casual / hints / collect — паки Asset Store.</p>
{''.join(rows)}
<script>
document.querySelectorAll('button').forEach(b=>b.onclick=()=>{{
  document.querySelectorAll('button.on').forEach(x=>x.classList.remove('on'));
  b.classList.add('on'); new Audio(b.dataset.src).play();
}});
</script>"""

with open(OUT, "w", encoding="utf-8") as f:
    f.write(page)
print(OUT)
