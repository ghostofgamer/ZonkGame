# Иконка через генератор картинок

Композиция найдена (автор, 17.11): **стакан качнули на зрителя, горлышко смотрит на нас, кости летят в лицо — каждая ближе и крупнее.**
Наш 3D-рендер `Tools/Icon/out/v11_toward.png` — эскиз композиции, не финал: генератор рисует картинку уровня художника.
Яндекс разрешает заранее сгенерированные ИИ-материалы (требования, п. 1.23).

## Порядок

1. Открыть генератор (Midjourney, Шедеврум, Kandinsky, ChatGPT/DALL·E, Flux — любой).
2. Если умеет картинку-образец (image prompt / «по референсу» / img2img) — **приложить `v11_toward.png`**: так сохранится композиция.
3. Вставить промпт ниже (английский точнее понимают почти все; русский — для Шедеврума и Kandinsky).
4. Сгенерировать 8–16 вариантов, лучшие (сколько угодно) сохранить в `Tools/Icon/candidates/` (PNG или JPG, любое имя без пробелов).
5. Написать мне — я прогоню `Zonk/Art/Review Icon Candidates`: лист проверки на каждый (512…48 px, серый, круг маски),
   оценю по `ICON_RULES.md`, скажу, какие проходят и что поправить в промпте. Повторяем, пока не будет идеальной.

## Промпт (английский)

```
Mobile game app icon, premium casual game art, comic book style illustration.
A big brown leather dice cup tilted toward the viewer, its open mouth facing the camera,
three white dice with black pips bursting out of the cup and flying straight at the viewer,
each die closer and bigger than the previous one, strong forced perspective,
the nearest die huge in the foreground showing a single pip.
Warm golden light exploding from the cup's mouth, dynamic motion trails behind the dice,
radial comic speed lines, rich orange and golden background with subtle halftone dots.
Bold clean dark outlines, cel shading with 2-3 tones, crisp highlights,
bright rim light separating the cup from the background, vibrant saturated colors, high contrast.
Centered composition, all key elements inside the central circle, square 1:1,
no text, no letters, no frame, no border.
```

**Не нужно (negative prompt, если генератор принимает):**
```
text, letters, numbers, watermark, logo, signature, frame, border, rounded corners,
blurry, photorealistic photo, extra dice, more than six pips, wrong pips, playing cards,
casino chips, money, coins, hands, people, dark background, dull colors
```

**Midjourney:** в конце `--ar 1:1 --stylize 250` ; эскиз — ссылкой в начале промпта, вес образца `--iw 1.5`
(больше — ближе к нашей композиции, меньше — свободнее рисунок).

## Промпт (русский: Шедеврум, Kandinsky)

```
Иконка мобильной игры, яркая иллюстрация в стиле комикса, работа профессионального художника.
Большой коричневый кожаный стакан для костей наклонён прямо на зрителя, его открытое горлышко смотрит на нас,
из стакана вылетают три белые игральные кости с чёрными точками и летят прямо в зрителя,
каждая следующая ближе и крупнее, сильная перспектива, ближняя кость огромная на переднем плане, на ней одна точка.
Из горлышка вырывается тёплый золотой свет, за костями следы движения, радиальные комиксные линии скорости,
насыщенный оранжево-золотой фон с лёгким растром из точек. Чёткий тёмный контур, мультяшная заливка в 2–3 тона,
яркие блики, контровой свет отделяет стакан от фона, сочные цвета, высокий контраст.
Композиция по центру, квадрат, без текста, без букв, без рамки.
```

## Опыт генераций (17.11)

- ГигаЧат (Kandinsky): лучше всех понял идею — кости летят на зрителя, каждая крупнее, комикс. Провал: нарисовал **кофейную кружку с ручкой**,
  кружка обрезана краем. Лечится словами «cylindrical leather DICE CUP, dice shaker, NO handle, not a mug, whole cup visible».
  Удачную картинку лучше править в том же диалоге («то же, но вместо кружки — кожаный стакан для костей без ручки»).
- Шедеврум: красивый фон-взрыв, но стакан стоит как цветочный горшок, кости сидят в нём — перспективы «на зрителя» нет.
- Скачивать: правой кнопкой по самой картинке → «Сохранить картинку как…» (Ctrl+S сохраняет страницу, не картинку).

## Что я проверяю в каждом кандидате (кроме общего чек-листа)

- Кости настоящие: на грани не больше 6 точек, противоположные грани в сумме 7, точки ровные (генераторы часто ошибаются).
- Стакан читается как стакан для костей (не кружка, не ведро) и виден в 48 px.
- Нет случайных букв, подписей, водяных знаков, лишних рук.
- Стиль близок к игре (комикс, контур), чтобы иконка не обещала другую игру.

## Решение автора (17.11): иконка — стакан стоймя и кости, баннеры — стакан бросает на нас

Лиса нет в игре — персонажа на иконке не делаем. Иконка — вариант Шедеврума «стакан стоймя, крупные кости вокруг» (выбор жены
автора, лучший в каталоге 48–64 px), доработать сочность: кости не проходят сквозь стакан, все кости в кадре с полем, блеск.
Баннеры и обложки — композиция «стакан наклонён на зрителя, кости летят в лицо, каждая крупнее».

### Иконка, доработка (Шедеврум)
```
Mobile game app icon, juicy premium casual game art, glossy cartoon style.
A brown leather dice cup standing upright in the center, three-quarter view, golden light bursting out of its open mouth.
Four big white dice with black pips flying out of the cup around it, each die clearly in front of or above the cup,
no die overlapping or passing through the cup walls, clean separation between dice and cup.
Glossy dice with shiny highlights and correct pips, opposite faces sum to seven.
Deep red to orange radial burst background with a bright yellow glow in the center, strong rim light on the cup,
thick dark outlines, vibrant saturated colors, very high contrast.
All dice fully inside the image with empty space around them, nothing touches the edges.
Square, no text, no frame, no handle.
```

### Баннер / обложка (Шедеврум: широкий формат 16:9, если есть выбор; Яндекс — 800×470 и 1560×520)
```
Wide horizontal game banner, juicy premium casual game art, glossy cartoon comic style.
On the right side a big brown leather dice cup tilted toward the viewer, its open mouth facing the camera,
golden light exploding from the mouth. Five white dice with black pips burst out of the cup and fly straight at the viewer,
each die closer and bigger than the previous one, the nearest die huge in the foreground, motion trails, strong perspective.
Deep red to orange radial burst background with speed lines and halftone dots, thick dark outlines, vibrant saturated colors, high contrast.
The left third of the image is calm background without objects, free space for a game title.
No text, no letters, no frame, no handle, not a mug.
```
Название игры на обложку ставлю я сам (шрифт игры): генераторы пишут буквы с ошибками.

## Опыт генераций (18.11)

- ГигаЧат для иконки окончательно не годится: рисунок «от руки» (тонкие штрихи, кости плывут), почти всегда белые поля или рамка-картина,
  на правки в том же диалоге перерисовывает композицию хуже. Полезное от него — идея фона: тёмно-бордовые углы, взрыв, звёздочки, искры.
- Фразы «простые формы, без мелких деталей» дают плоскую бледную картинку — не писать.
- Кости плывут → «идеальный куб с острыми рёбрами, ровные грани».
- Дальше только Шедеврум, основа `base_shedevrum_1818` + три кости (крупнее) + фон «взрыв, звёзды, искры»:
```
Comic book style, bold thick dark outlines, cel shading, mobile game app icon, juicy and vibrant.
A brown leather dice cup standing upright in the center, golden light bursting out of its open mouth.
Three big white dice with black pips flying out of the cup around it, each die fully in front of or above the cup,
no die overlapping the cup, perfect cubes with sharp edges, big round pips, glossy highlights.
Background: dark burgundy almost black corners, sharp contrasting rays from the center alternating deep red and bright yellow,
comic explosion burst behind the cup, golden sparks and small comic stars around the dice, halftone dots.
Very high contrast, saturated colors. All objects inside the image with margin.
Square, no text, no frame.
```

### Итог 18.11: Bing Image Creator (MAI-Image-2.6-Flash) — лучший
- Felo, Leonardo (бесплатно только Auto-модель: по цветному наброску копирует его, без наброска кости — каша), ГигаЧат — хуже.
- Bing даёт 4 варианта сразу, плакатный комикс. Рабочий промпт — «стакан наклонён на 35° в момент броска, одна огромная кость
  спереди, две меньше позади, каждая гранью к зрителю (5 и 1), no numbers» (в разговоре 18.11).
- Выбор автора: `candidates/bing_best.jpg`. Точки исправлены стиранием лишних (`scripts/erase_pips.ps1`: заливка пятна,
  заполнение диффузией) → `bing_best_fixed.png`: большая 5/3/1, верхняя 4/2/1, малая 1/2/4. Лист проверки — `bing_best_check.png`.
- Генераторы не знают правил кости: просить грани к зрителю и числа, остальное чинить стиранием.
