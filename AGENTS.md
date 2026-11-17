# Base: шаблон игр, структура и правила

Шаблон на Unity 6000.3 (URP) для мобильных и казуальных игр под площадки: Яндекс Игры (WebGL),
Игры ВКонтакте (WebGL, VK Bridge), RuStore (Android). Заготовка VK Play (vkplay.ru, свой API) есть, но площадка не планируется.
Площадка выбирается на этапе сборки. Каждая новая игра создаётся копией шаблона (GitHub: «Use this template»),
поэтому всё в `Assets/Scripts` не зависит от конкретной игры и называется нейтрально: `Base.*`.

- **Код шаблона** (`Assets/Scripts`, сборки `Base.*`) в игре не переименовывается. Исправления, сделанные в игре,
  которые касаются шаблона, переносятся в шаблон, и наоборот.
- **Код игры** живёт в `Assets/<Название>Content` (у Зонка `Assets/ZonkContent`) со своей сборкой (asmdef) и своим пространством имён.
  Он ссылается на `Base.Core`, `Base.Services`, `Base.Platform.Abstractions`, UniTask, Zenject. Сборки шаблона
  на код игры не ссылаются. Сборку игры нужно добавить в `Assets/link.xml` (`preserve="all"`), иначе Zenject
  в IL2CPP-сборке не создаст её классы.
- **Что своё у каждой игры**: список в README, раздел «Новая игра из шаблона».

## Игра: Зонк

Этот репозиторий: игра «Зонк: Кости Фортуны» (Farkle), созданная из шаблона. Правила шаблона выше и ниже действуют без изменений.
Подробное устройство игры и порядок добавления контента: README, раздел «Игра».

- `ZonkInstaller` (MonoInstaller) подключён в `Assets/Resources/ProjectContext.prefab` после `PlatformInstaller`:
  в нём сервисы игры на всё время работы и миграции сохранений (`ISaveMigration`). Сервисы одной сцены
  биндятся в `SceneContext` этой сцены (`TableInstaller`).
- Название, имя APK и пакет `ru.ghostofgamer.zonk` заданы в `Assets/Scripts/Editor/ProjectIdentity.cs`.
  Пакет после публикации в RuStore не менять.
- Игры ВКонтакте: ID 54765957 в `vk-hosting-config.json`.
- Правки в `Assets/Scripts` касаются шаблона: переносить в репозиторий шаблона GameBase.

### Рамки работы в игре (читать перед каждой задачей)

**Куда класть файлы.** Всё своё у игры лежит в `Assets/ZonkContent`, чтобы не смешиваться со скачанными ассетами
(Asset Store, пакеты). Сторонние ассеты в `ZonkContent` не кладутся.

```
Assets/ZonkContent/
  Scripts/
    Core/          Zonk.Core.asmdef: правила, ZonkMatch, ИИ, модификаторы, симулятор, расчёт этажей забега (Modes). Без UnityEngine: пойдёт на сервер
    Runtime/       Zonk.asmdef: Configs, Progress, Presentation, MatchFlow, Table, UI, Boot, Utils, Analytics (все события игры), ZonkInstaller
                   режимы: кампания, игра вдвоём, «Бесконечный забег» (EndlessRunState), башня (TowerState)
    Editor/        Zonk.Editor.asmdef: Setup (генератор), реестр и валидатор контента, окно баланса, инспекторы
    Tests/         Zonk.Tests.asmdef: EditMode-тесты
  Configs/<вид>/   ассеты-конфиги: подпапка на каждый вид (Dice, Cosmetics/Slots, Cosmetics/Items, Opponents, Ai, ...)
  Localization/    Texts.csv (все языки) и TextsSheet.asset (ссылка на Google Таблицу)
  Art/             Models, Textures, Materials, Shaders (Zonk/Toon), Fonts, Sprites, Audio
  Prefabs/<вид>/   одна папка префабов, внутри по видам: Dice, Cups, Table, Lamps, Environments, Accessories, UI, Characters, Rims (рамки лотка), Hands (рука), Sleeves, Wrist, HandLooks (облик руки)
  Scenes/          Bootstrap (первая в сборке), Table
Tools/Blender/     скрипты моделей (Blender в фоне), выход в ZonkContent/Art; Source/ — исходники автора (Arms.fbx), вне Assets
Tools/Audio/       звуки: синтез и подготовка кандидатов из паков (Python из Blender), страница прослушивания listen.html
```

**Код.**
- Только UniTask, корутин нет. Асинхронный метод возвращает `UniTask`/`UniTask<T>` и принимает `CancellationToken`.
- **Анимации: DOTween** (`Assets/Plugins/Demigiant`, бесплатная версия, ставится из Asset Store, не через OpenUPM).
  Твин ждётся через `await tween.AwaitAsync(ct)` (`Zonk.Utils.TweenAwait`): отмена токена убивает твин.
  Модули DOTween (`DOTweenModuleUI` и др.) из asmdef-сборок не видны, поэтому UI-твины пишутся через ядро:
  `DOTween.To(getter, setter, …)`. Появление и скрытие окон задаются конфигами `UiTransitionConfig`, не кодом окна.
- **Производительность (телефоны и браузер).** В WebGL сборщик мусора останавливает всю игру, поэтому код, который
  работает каждый кадр, на каждый бросок или событие партии, не создаёт объектов: рабочие списки и массивы — поля,
  очищаемые перед использованием; без LINQ, замыканий, `GetComponent` и сборки строк в таких местах. Текст на экране
  меняется, только если изменилось значение. Частые всплывающие объекты — из пулов (`UiKit.RentToast`). Анимации —
  готовые `Animate.*` (без замыканий), сглаживание — поля `AnimateEase`. Списки по `IReadOnlyList` — `for`, не `foreach` (перебор через интерфейс создаёт объект). В цикле на каждый кадр —
  `UniTask.Yield()` без токена и проверка `ct.IsCancellationRequested`, без `SuppressCancellationThrow` (создаёт объект).
  Редкое (открытие окна) может выделять память.
- Зависимости через конструктор (Zenject), у MonoBehaviour через `[Inject]`. Поиска объектов по сцене нет:
  ссылки в сцене проставляет генератор через `EditorSetup(...)`.
- **Один MonoBehaviour или ScriptableObject на файл, имя файла = имя класса.** Иначе Unity создаёт ассеты без скрипта
  (валидатор это ловит). Вспомогательные [Serializable]-классы и enum можно держать рядом.
- В генераторе плавный порог — `Smooth01`, не `Mathf.SmoothStep` (тот смешивает свои два числа).
- Комментарии и документация на русском, идентификаторы на английском.

**Настройки только в конфигах.** Любое число, которое захочется подкрутить (цены, награды, тайминги, пороги ИИ,
вероятности, цвета, размеры), живёт в ScriptableObject-конфиге, а не в константе или разбросанных полях.
- Контент — `ContentConfig` со строковым `Id` (в сохранении только ID, после выпуска не менять).
  Реестр `ContentDatabase` собирается сам, ассеты подхватываются из `ZonkContent`.
- Общие настройки — `GameConfig`. Конфиги лежат в `ZonkContent/Configs`, **не в `Resources`**
  (Resources целиком грузится в сборку и в память). Тяжёлое — по требованию (Addressables):
  модели предметов стола (локации, столы, стаканы, лампы) — `PrefabPayload.Asset`, грузит `CosmeticAssets` (Acquire/Release),
  каждый предмет своим пакетом (группа `Zonk Cosmetics`). Генератор переводит прямые ссылки `PrefabPayload.Prefab` сам,
  валидатор предупреждает о прямых. Нужное сразу (стаканы партии) держать заранее (`MatchPresenter.PreloadCupsAsync`).
  Окна UI пока прямыми ссылками: лёгкие, а их шрифты и значки иначе копировались бы в каждый пакет.

**Расширяемость.** Новое добавляется, а не переписывается.
- Контент добавляется ассетом без кода: кость, скин, предмет, аватар и рамка игрока, слот косметики, соперник, грозная версия босса, глава, фраза, режим.
- Личные правила игрока (находки режима) — `PlayerSetup.Modifiers`: очки комбинаций, штраф за Зонк, страховка
  (`ZonkKeep`), добавка за горячие кости (`HotDiceBonus`) и за длинный ход (`BankBonus`); пороги и цель общие.
  Ещё у игрока: фора `PlayerSetup.StartScore` и заряды спасения `ZonkSaves` (Зонк не кончает ход — сгорает заряд,
  бросок заново, `RollOutcome.ZonkSaved`). Всё только на игрока и только в режимах-рогаликах.
- Находка «Бесконечного забега» — строка `EndlessRunConfig.Perks` (ID, редкость, вес, стаки, тактика) и наследник
  `RunPerk` (`[SerializeReference]`); новая находка — класс и строка, без правки прогресса. Гружёные кости забега —
  `DieConfig.RunOnly` (нет в магазине, наборе игрока, мастерстве и балансе).
- Выбираемое в ассете поведение — наследник базового класса с `[SerializeReference, SubclassSelector]`:
  `ScoringRule`, `MatchModifier` (с описанием для игрока: `DescriptionKey`/`DescriptionArgs`), `AiSelectionPolicy`, `AiRiskPolicy`, `Reward`, `PriceOption`, `CosmeticApplier`,
  `CosmeticPayload`, `QuestGoal`, `QuestCondition`, `StarCondition`, `AtmosphereEffect`. Новый класс сам появляется в списке инспектора.
- Долгие цели игрока: уровень (`IPlayerLevel`), статистика (`IPlayerRecords`), сундук (`IChestService`), достижения
  (`IAchievements`, цели — наследники `AchievementGoal`), сезонный путь (`ISeasonPass`, сезон — ассет `SeasonConfig`).
  Всё начисляется в `MatchAftermath` после партии против соперника; партии вдвоём не считаются.
  Уровень ограничен `PlayerLevelConfig.MaxLevel` (сейчас 50), опыт сверх предела не копится. Расширение — обновлением:
  поднять предел и добавить рубежи. Вещи за уровень — только рубежами (`GiveAtLevel`), подсказка «за уровень N» — из рубежа,
  вещи на пройденных уровнях выдаёт `IPlayerLevel.GrantMissedItems`. Достижение выше предела прячется (`AchievementGoal.IsReachable`).
- Таланты (ITalents, узлы — ассеты TalentConfig): эффект читается в месте действия через ITalents.Value(TalentEffect) с
  [InjectOptional]; новый эффект — значение TalentEffect и одно чтение. Таланты не дают силы в обычной партии (только выгода,
  удобство, облик, рогалики). Talents читает уровень и достижения из разделов сохранения (не из сервисов — зависимость по кругу).
- Прогресс игрока из партии (задания, мастерство) идёт событиями: `MatchRunner` и состояния режимов сообщают
  `IQuestService.Report` и `IDieMastery.AddPoints`, окна только показывают. Партии вдвоём прогресс не копят.
  Новое действие для заданий — `QuestEvent.CustomEvent("тег")` в месте действия и ассет с `CustomEventGoal`, без нового класса.
- Несколько мест одного слота (безделушки): `CosmeticSlotConfig.ExtraSpots` + якоря с `CosmeticAnchor.Spot`; вещь ставится
  через `ILoadout.EquipAt`, одна вещь — одно место; места открывает талант `DecorSpotsExtra`.
- Кости игрока — наборы `ILoadout` (окно «Мои кости», `DiceWindow`): новый режим берёт активный набор через
  `ParticipantFactory.LocalPlayer`, своё окно выбора костей не заводит (вход — `DiceWindow.EditAsync`). Ряд костей в окне — `DiceLoadoutView` на плитках `Parts/DieSlot` (рамка золотая у особой кости): нажатие открывает `DiePickWindow` (все кости сразу). Значки костей печатаются обрезанными до кубика (`TrimToSquare`).
- Состояние стола — `ITableState` + строка в `TableInstaller`. Игрок партии — `IPlayerController` (человек, ИИ, сеть).
- Базовые классы расширять виртуальными методами с пустой реализацией, чтобы старые наследники не ломались.

**Правила игры и честность.**
- Результат броска решает ГСЧ партии (`ZonkMatch`), физика только проигрывает его (`DiceRollSimulator` + `DieFaces.Correction`).
- ИИ видит только открытое состояние, у него свой ГСЧ. Правила боссов действуют на обоих игроков и видны до партии.
- Баланс проверяется симулятором (`Zonk/Balance Simulator`, `SimulationTests`): особые кости 47–53% побед в наборе
  «2 особые + 4 обычные» против обычных.

**Свет и атмосфера.** Общий свет локации (солнце, окружающий свет, туман, фон, сила ламп, эффекты вроде дождя
и молний) — профиль `LightingProfileConfig` в `PrefabPayload.Lighting` локации, переход делает `LightingDirector`.
Источники света — `Light` в префабах с компонентом `SceneLight`. Для телефонов и браузера: у ламп и огней теней нет
(узор — cookie), тени только от солнца с Medium, постобработка выключена (включается в профиле с уровня High),
1–3 источника на сцену. Новый эффект атмосферы — наследник `AtmosphereEffect`, ужимается по уровню качества.

**Стиль: комикс.** Все непрозрачные объекты — шейдер `Zonk/Toon` (`Art/Shaders`): ступени света, растр точками в тенях,
кромка, резкий блик, контур. Всё считается в материале, без постобработки. Настройки — `ToonStyleConfig`
(`GameConfig.ToonStyle`, у локации свой — `LightingProfileConfig.ToonStyle`), выставляет `ToonStyleService` глобально.
Материал задаёт только `_OutlineScale` и `_RimScale` (большим плоскостям 0). Генератор переводит материалы `Art` на Toon
сам (`Zonk/Art/Materials: URP Lit` — обратно). Текстуры под стиль — ровные цветовые пятна и тёмные линии, без мелкого шума.
Текстуры игры импортируются через `ConfigureTexture` генератора: не больше нужного размера (стаканы и столы 1024; столы 2048 пробовали — вес вдвое, на глаз без разницы), Crunch, мип-уровни.

**Модели.** Локации с настоящей комнатой: свет запекается в Blender (`zonk_room.py`, `zonk_tavern.py`, общее — `bake_location`), материал `Zonk/Baked`, живые части (огонь, свечи, ореолы) добавляет генератор (`ApplyBakedRoom`). Бюджет: до 6 тыс. треугольников (сейчас около 6,2 тыс. у таверны), текстуры 2048 и 1024, без источников света. Камера партии видит заднюю стену примерно до высоты 1 м: главное ставить ниже. Камера магазина стоит на z −8.4: комната не короче FRONT −9.5. Ночной вариант — `BakedTint` профиля. Сцены делаются по одной: снимок автору, правки, принято, потом следующая. Предметов мало, но заметных. Текстуры группами через `bake_location(groups=...)`: до 8 на сцену, одна 2048 на пол, остальные 1024 и меньше. Импорт `BakedMaterial`: Crunch 95, сдвиг мипов −0.7, анизотропии нет (все телефоны). Вода — `Zonk/Water`, не запекается. Камера партии смотрит сверху: на z 4 выше примерно 1.4 м над столом ничего не видно, в меню на дальнем плане около 2.5 м. Высокое дерево с кроной ставить ниже этого, иначе в кадре останется столб. Рука соперника лежит на x −2.2, z 2.3, рукав уходит к z 3.5: предметы рядом ставить не выше стола. Листья на ветру — `Zonk/BakedSway`, силу задаёт цвет вершин (R гнётся, G фаза листа, B дрожь кончиков), сетки `Sway*`. Живность не запекается: модель со скелетом и палитрой OppKit (`zonk_beach_life.py`, `zonk_ship_life.py`), кости крутит код (`ParrotPerch`, `CrabScuttle`, `RatScurry`), повороты в осях объекта, без аниматора. Открытое море — тот же `Zonk/Water` с `_OpenSea` (`M_Water_Storm`). Открытые ленты в запекании разворачивать гранями внутрь сцены (`facing` в `strip`, `zonk_ship.py`): `Zonk/Baked` рисует только лицевую сторону, она же и запекается. Ощущение декорации идёт от формы: выгнутые борта и продолжение корабля за каютой, не от света. Небо сцен с нуля — круг без стыков (`sky_dome` в `zonk_ship.py`), а не три стены. Гладкое при малом числе граней: шар с малым числом граней выглядит кристаллом, цветку хватает купола лицом к камерам (`bloom` в `zonk_garden.py`), листве — мазки цветом (`dab_mat`). Детали, которые пересекаются, не качать разной фазой: откроются щели с чёрным запечённым нутром (`crown_wind`). `image_mat` дважды переводит цвет (темнее `mat` с тем же значением): то, что должно совпасть с текстурой, делать тоже через `image_mat`. Особая кость может иметь свою модель (`DieConfig.LookMesh`, `Tools/Blender/zonk_dice.py`): ребро 0.3, то же
соглашение граней и атлас; модель — только вид, коллайдер — куб. Вторая часть меша (подмеш) — накладки другим материалом
(`DieConfig.LookAccent`: оковка, камни, кайма); накладки только у рёбер и на углах — середину грани до 0.10 занимают точки. Кость: грани 1 = +Y, 6 = −Y, 2 = +Z, 5 = −Z, 3 = +X, 4 = −X, UV-атлас 3×2 (сверху 1 2 3, снизу 4 5 6),
точки в текстуре. Стакан: дочерний `Mouth` в горле. Лампы — `zonk_lamps.py` (маркер `LightPoint`,
светящийся слот `_Glow`), узоры сукна — `zonk_felt.py` (плитка 256 бесшовная или полотно 1024×640 во всё сукно). Заглушки из примитивов живут в префабах и заменяются в конфигах предметов.
Рамки лотка — `zonk_rims.py` (слот `rim`, якорь «Rim» в лотке): внутренний край по стенкам лотка 1.6 × 1.0,
наружу не дальше 1.75 × 1.15 (у углов стаканы, дальше отложенные кости), скрипт это проверяет.
Рука — `zonk_arms.py` из модели автора `Tools/Blender/Source/Arms.fbx`: правая кисть с куском предплечья, срез закрыт тёмной заглушкой,
ладонью вниз (−Y), пальцами вперёд (+Z), центр ладони в нуле; кости `Forearm`, `Palm`, `<Палец>1..3`, якорь `Wrist`.
Пальцы гнёт код (`HandView` + `HandGrip`, числа в `HandConfig`), аниматора нет. Сменил масштаб в скрипте — поправь длины `HandConfig`.
Сжатие на стакане — `HandConfig.GripSqueeze`, свой хват стакана — `HandConfig.CupGrips`.
Облик руки — слоты: «Кисть» (`hand_look`, `zonk_hands.py`: перчатки и особые руки — меш на скелете руки, кости привязывает
`HandView` по именам; `HandLookPart.HidesHand` прячет руку, первый материал — кожа игрока), «Рукав» (`hand_sleeve`, `zonk_sleeves.py`),
«Запястье» (`hand_wrist`, `zonk_wrist.py`), «Кожа» (`hand_skin`: 6 тонов бесплатно, только в профиле — не продавать).
Общее — `zonk_handkit.py`: замер предплечья, палитра плоских цветов (без растянутых текстур и размытия), детали объёмом,
выгрузка в осях руки (якоря в корне префаба руки без смещения). Зоны: запястье s 0…0.15 (вещи не выше `WRIST_MAX_ADD`),
край рукава не ближе 0.16. Сменил руку или `SCALE` — перезапусти все три скрипта. Превью целых рук — `zonk_looks_preview.py`.
Во вкладке 15 вещей и все способы получения; вещь босса — `ProgressPriceOption` `hint.beat_<босс>` + награда за первую победу.
Столы (`zonk_tables.py`): детали режутся по сетке 1 м, плитка 256 повторяется каждый метр — без растяжения; дерево —
`comic_grain` (ровные тона и тонкие линии волокон, не плавная волна: она под углом сливается в муть).
Рельеф стаканов — карты нормалей `<Имя>_N.png` (вдвое меньше цвета) из `zonk_normals.py`: строятся из готовой
текстуры (тёмные линии — канавки), подключает генератор (`ZonkSetup.NormalMaps`, `_BumpMap` + `_NORMALMAP` в `Zonk/Toon`).
Перерисовал текстуру — перезапустить `zonk_normals.py`. Кромка Toon считается по нормали поверхности, не по рельефу.
У столов и других больших плоскостей кромки нет (`ToonFlat`, `ToonNoRim`): под острым углом она заливает плоскость светлым.
На столах и безделушках карты нормалей не дали разницы — не делать.

**Тексты.** Ни одной строки в коде: всё через `ILocalization` по ключу из `Localization/Texts.csv`
(столбцы `key,ru,en,tr,es,pt,de,fr`). Новый ключ сразу на всех языках. Источник — Google Таблица,
скачивание `Base/Localization/Download Sheets`.

**Вёрстка UI под любой экран.** В браузере экран бывает квадратным, узким, вертикальным или сверхшироким,
за край ничего выходить не должно.
- `CanvasScaler`: Scale With Screen Size, 1920×1080, режим **Expand**: канвас всегда не меньше 1920×1080 по обеим осям.
- Окна и панели не больше **1760×1000**, чтобы оставался запас на безопасную зону.
- Элемент у края привязывается якорями к своему углу или краю (кошелёк — к правому верхнему углу, кнопки хода — к низу
  по центру). Растягиваемые полосы — якорями stretch. Позиция от центра экрана — только для центральных окон.
- Корень UI сцены — объект с `UiSafeArea` (вырезы и системные панели телефона). Окна создаются внутри него.
- 3D-камера расширяет вертикальный угол на экранах уже 16:9 (`CameraRig.FitFov`), ракурсы ставятся под 16:9.
- Длинный текст: автоподбор размера TMP и перенос, а не выход за рамку. Проверять на самом длинном языке (de, fr, pt).
- Символы вне шрифта (★ и другие значки) не пишутся в текст напрямую — будет квадрат: значок добавляется в
  `UiConfig.Icons` и вставляется тегом `<sprite name="…">` (пример — `StarsText`). Новый значок — строка в
  `ZonkSetup.TextIcons` (картинка в `Art/Sprites/TextIcons`, набор собирается сам); сердца, щиты, спасения, жетоны — `ModeIcons`.
  Надпись со значками готовит `StarsText.Prepare`.
- **Каждое окно-префаб обязано хорошо выглядеть на любом разрешении. Образец — `Prefabs/UI/RulesWindow`.**
  - Корень окна растянут на весь родитель (stretch), в нём затемнение; содержимое — дочерняя `Panel` по центру,
    не больше 1760×1000.
  - Внутри панели всё на якорях: заголовок растянут по ширине верхнего края, кнопка «закрыть» в правом верхнем углу,
    колонки — якорями к левому и правому краю панели, кнопки листания к нижним углам.
  - Списки — `ScrollRect` с `VerticalLayoutGroup` + `ContentSizeFitter`, строки на `LayoutElement` (минимальная высота,
    гибкая ширина), чтобы список рос, а не вылезал.
  - Текст — TMP с автоподбором размера и переносом.
  - Перед готовностью окно проверяется в окне Game на 16:9, 21:9, 4:3, 1:1 и 9:16 и на самом длинном языке.

**Магазин и монетизация.** У каждого предмета один способ получения: монеты, реклама, покупка или «за игру»
(уровень, сундук, достижение, босс, сезон — `ProgressPriceOption` с подсказкой). Во вкладке 10–15 вещей, и в каждой есть все четыре способа (проверяет валидатор). 3 / 3 / 3 / 3 — стартовая раскладка v5, не догма:
новые вещи добавляются то платные, то бесплатные, по месту. Цена выставляется галочками в инспекторе (`PriceDrawer`); раскладка генератора — `ZonkSetup.ShopLayout`
(применяется один раз, ручные правки не затираются). Новый предмет — свой конфиг: иконка, цена, порядок. Деньги — только за внешний вид, удобство и время, не за победу: особые кости сбалансированы.
Товар за деньги — `PurchasePriceOption` (постоянный) или `CoinPackConfig` (расходуемый), в `MonetizationConfig` попадает сам;
выдача оплаченного — только через `ShopService.SyncPurchases`. Новый товар — завести ID в консолях площадок (список в README).

**Соперник.** Дымная тень: шейдер `Zonk/ShadowSmoke`, текстуры `zonk_smoke.py`, числа в материале `M_ShadowSmoke`. Профессию показывают детали `zonk_oppkit.py` (голова, грудь, предмет на столе), дым общий; соперник — строка в `ZonkSetup.OpponentKit`, меню `Zonk/Art/Apply Opponent Kit`. Шапка не ниже линии глаз (`check_eyes`, образец — ушанка), грудь в полосе 0.12…−0.40 (ниже закрывает стол), предмет лежит на z=0, в руку не берётся, на лоток не заходит (`settle_on_table` доворачивает сам, `WARN table` — уменьшить модель). Вторая безделушка игрока стоит на том же месте: тогда предмет не ставится. Листы проверки — `--preview`.

**Звук.** Звуки событий — `SoundConfig` (`GameConfig.Sound`): событие `Sfx` → клипы (несколько — вразнобой) и громкость;
без клипов звучит синтез-заглушка `ProceduralSounds`. Новое событие — значение в конец `Sfx` (в конфиге хранится числом).
Щелчок кнопки даёт `UiPress` (на детали `Parts/Button`), открытие окна — `UiService` (молчащее окно — `PlaysOpenSound`):
в коде окна `Sfx.Click` на кнопку не вызывать, будет двойной. Звук монет — только кошелёк (`WalletView`: прибавка и трата);
`Sfx.Coin` в месте выдачи — лишь там, где кошелька на экране нет. Не монеты (уровень, вещь, сундук) — не `Sfx.Coin`. Звуки вводятся по шагам: варианты в `Art/Audio/Trial`
(`Tools/Audio/zonk_sfx.py`, прослушивание `Tools/Audio/listen.html`), автор выбирает, выбранное — в `Art/Audio/Sfx` и строкой
в `ZonkSetup.SoundDefaults`. Паки звуков и музыки Asset Store — в `Assets/AddedAssets/Sounds/<пак>` и `Assets/AddedAssets/Music/<пак>` (решение автора 11.11, 12.11), не в `ZonkContent`; в сборку идёт только то, на что ссылается `SoundConfig`.
Музыка — трек у локации (`PrefabPayload.Music`, Addressables, группа `Zonk Audio`), играет `MusicPlayer` в сцене стола (переход между треками,
в памяти один трек); новый трек — строка в `ZonkSetup.MusicDefaults`, импорт — `ZonkMusicImport` (моно, Streaming). Приглушение под
важный звук — `SoundConfig.Entry.MusicDuck`, общие числа музыки — `SoundConfig`. Кандидаты — `Tools/Audio/listen_music.html`.
Громкость — ползунки «Звуки» и «Музыка» (`IGameSettings.SoundVolume`/`MusicVolume`, `Parts/VolumeSlider`, `UiWindow.BindVolume`), выключателей нет (0 — выключено),
группы громкости — в коде (`SoundPlayer`, `MusicPlayer`), не AudioMixer: в WebGL его нет. Новый звук мимо `SoundPlayer` не заводить.
Фон окружения — петля у локации (`PrefabPayload.Ambience`, синтез `zonk_ambience.py`, файлы `Art/Audio/Ambience`, канал
`LoopChannel.Ambience` того же `MusicPlayer`); дорожка поверх фона (дождь) — `MusicPlayer.PlayOverlay` из эффекта.
Длинный звук одной локации (гром) — ссылкой Addressables в её эффекте (`LightningEffect.Thunder`), не в `SoundConfig`.
В путях ассетов Addressables нет квадратных скобок (`[Lite]`): в редакторе они читаются как вложенный ассет и загрузка падает.
Генератор, ставящий в окно больше одного поля: все поля через один `SerializedObject` (`EditWindowPrefab` пишет одно поле — второе, выставленное мимо него, затрётся).
Туман: в `GraphicsSettings` отсев Custom, оставлен только Exponential (`LightingDirector` включает туман кодом, в сценах он выключен —
при Automatic варианты с туманом выбрасывались бы). Новый режим тумана — сначала включить его там.
Сохранение: `RequestSave` можно звать часто — `SaveStore` пишет не чаще раза в 30 с, VK держит бюджет вызовов сам; `SaveNowAsync` — только
на важном (покупка, выход).
Лидерборды: `SubmitScoreAsync` возвращает, записала ли площадка; «пропущено» (аноним, сеть) — не «отправлено»: `PlayerStats` держит очередь.
Настройки игрока (`IGameSettings`) в `Construct`/`Awake` не читать: сохранение может быть ещё не загружено (`ISaveStore.IsLoaded`).

**Обучение.** Первый запуск: в меню одна кнопка, партия `TutorialState` с заданными бросками (`TutorialConfig`). Шаги с целью — только при `TutorialDirector.Guided`; остальные подсказки — один раз в обычных партиях. Новый шаг с целью не должен ломать другие режимы: добавлять в `IsGuidedStep`.

**Детали UI.** Всё, что повторяется (кнопка, подложка окна, кошелёк, табличка игрока, звёзды, строка соперника,
условие звезды, карточка товара, строки заданий и рекордов, уровень игрока, аватар, строка статистики, ячейка облика, ползунок громкости, место кости), — префаб-деталь в `Prefabs/UI/Parts`, в окнах — вложенная
копия. Детали — исходники вида: генератор создаёт их один раз и не пересоздаёт. Новая повторяющаяся часть окна —
сразу деталь (`ZonkSetup.Parts`), компонент в `UI/Views`, данные — из конфигов (иконка, цена, название), спрайты — в `UiConfig`.
В коде окна деталь необязательна: без неё окно работает старым способом (для старых префабов и снимков).

**Комикс-оформление.** Текстуры — `zonk_ui.py` (заливка белая, цвет — `Image.color`), детали — `ZonkSetup.Skin`, меню `Zonk/Setup/Apply Comic UI`.
Анимация детали — `SpriteFlipbook` (смена кадров) и `UiSway` (качание, подпрыгивание, пульсация), можно вместе; числа в префабе. Эффект редкий и привязан к событию.

**Окна.** Каждое окно — префаб в `Prefabs/UI` с компонентом-наследником `UiWindow`. Открывается
`IUiService.OpenAsync<T>(ct, setup)` (создаётся из префаба), закрывается `IUiService.CloseAsync` (удаляется):
в памяти только видимое, это важно для телефонов. Повторяющиеся элементы — неактивные шаблоны в префабе
(`UiButtonView.Spawn`), общие части — компоненты в `UI/Views`. Новое — только префабом-деталью, кодом ничего не создаётся: мимолётные надписи тоже детали (`Parts/Toast`, `Parts/Popup`, берутся из пула `UiKit`), кодом пока только облачко реплики. Новое окно добавляется в генератор `ZonkSetup.Windows`, в `UiConfig.Windows` попадает само. Шаг обучения с целью — `TutorialDirector.ShowPointing` (затемнение, круг, стрелка, надпись `TutorialStep.CaptionKey`), нажатия не блокирует. Кнопка «Назад» Android и Escape нажимает `BackButton` верхнего окна (`UiBackButton`): у нового окна с кнопкой закрытия переопределить это свойство.

**Сцены и генератор.** `Zonk/Setup/Build Everything` создаёт недостающие ассеты и пересоздаёт сцены.
Новый объект сцены добавляется в генератор, а не руками в сцену, иначе он пропадёт при следующей генерации.
Тестовая сборка с читами — `Base/Build/Cheats/…` (define `GAME_CHEATS`, `CheatInput`: три пальца или F7 — победа, четыре или F8 — поражение); в прод только сборка без читов.
Из консоли при закрытом Unity: генератор — `ZonkSetup.BuildEverythingCli`, снимки игры автопилотом — `ZonkShots.CaptureCli`
(`-shotPlan tour|modes|hotseat`, `-shotOut`, `-shotSize`, `-shotLang`; звук 5%), оценка снимков — по `Test/review/RULES.md`.
Фон окна или списка — деталь-табличка (`UI_Plate`), не голый прямоугольник цветом: генератор переводит такие сам (`UpgradePlainBackgrounds`).
- Свой вид окна сохраняется снимком (`Zonk/Setup/Save UI Snapshot`, папка `UiSnapshots/`): пересоздание окон
  возвращает к снимку. Меняя вёрстку окна в генераторе, помнить: у окна со снимком изменение появится, только если
  снимок удалить или добавить новый элемент в префаб руками и сохранить снимок заново.
- Ручные правки защищаются меткой `ZonkLocked` (`Zonk/Setup/Lock or Unlock Selected`): заблокированный префаб окна
  или сцену генератор не удаляет и не пересоздаёт. Поэтому новый элемент окна (кнопка, текст) в коде окна обязан
  переживать его отсутствие (проверка на null), а в журнале README пишется, что добавить руками в заблокированный префаб.
- Цвета и шрифты, которые окна ставят кодом, берутся из `UiConfig` (палитра) — их можно менять без правки префабов.

**После каждой задачи.**
1. Код компилируется (редактор и сборка игры), тесты `Zonk.Tests` проходят.
2. `Zonk/Content/Validate` без ошибок, если трогали контент.
   Если менялись цены, награды или добавлен контент за монеты — проверить `Zonk/Economy Report`.
   Перенастройка уже созданных ассетов — новой таблицей в `ZonkSetup.Economy` (старые не удалять).
3. README: запись в «Журнал изменений» и обновление раздела «Игра», если изменилось устройство.
4. AGENTS.md: обновить, если изменилась структура или правила.
5. `TASKS.md` (корень): сделанное отметить `[x]` и зачеркнуть, найденное по ходу — дописать в нужный раздел.

## Стек и соглашения

- **Анимации: DOTween** (Asset Store, `Assets/Plugins/Demigiant`), ожидание твинов через UniTask.
- **Async: только UniTask.** Корутины не используются. Все асинхронные методы возвращают `UniTask` / `UniTask<T>`
  и принимают `CancellationToken`. Fire-and-forget только через `.Forget()`.
- **DI: Zenject (Extenject из Asset Store, лежит в `Assets`, сборка `Zenject`).** Не ставить через OpenUPM или git, чтобы не было двух копий. Зависимости через конструктор. Никаких `FindObjectOfType`, синглтонов и статических сервисов.
  Единственный `ProjectContext` живёт в `Assets/Resources/ProjectContext.prefab` (создать: меню `Base/Setup/Create ProjectContext`).
- **Площадка выбирается define:** `BASE_YANDEX`, `BASE_VKGAMES`, `BASE_VKPLAY`, `BASE_RUSTORE`. Ровно один в билде. Без define работает Stub.
- **В редакторе всегда Stub**, независимо от define. SDK площадок работают только в реальном билде.
- Код игры и `Base.Services` работают с площадкой **только через интерфейсы** из `Base.Platform.Abstractions`.
  Прямые ссылки на Yandex/VKGames/VKPlay/RuStore из кода игры запрещены.
- **Качество графики** игра получает только через `IQualityService` (уровни Low/Medium/High).
  Уровень выбирается по `IPlatformService.Device` и включает Quality Level Unity с тем же смыслом.
  Что меняется на уровне (URP-ассет, render scale, ужатие текстур), настраивается в Project Settings > Quality, не в коде.
- **Аналитика только через `IAnalytics`** (`Base.Services.Analytics`): имя события — «папка» (категория), `Path` — вложенные
  папки, `Param` — значения. Имена латиницей в snake_case, в значениях ID контента. Прямые вызовы AppMetrica из игры запрещены.
  События редкие и значимые (не каждый кадр и не каждый бросок).
- **Сохранение только через `ISaveStore`**, не через `ICloudSaveService` напрямую. Каждая система игры берёт свой раздел
  (`Get<T>(key)`, `[Serializable]`-класс для JsonUtility). Переименовать или перенести поле раздела можно только
  вместе с новой `ISaveMigration` (FromVersion = текущая версия раздела). Старые миграции не удалять.
  Добавлять новые поля можно без миграции.
  **Сторож обновлений** — `SaveCompatibilityTests`: сохранение каждого выпуска (`Tests/Saves/save_<версия>.json`) читается без потерь,
  ID контента выпуска (`content_ids_<версия>.txt`) на месте. В день выпуска — `Zonk/Saves/Export Release Fixture` (после игры в редакторе),
  снимки старых выпусков не удалять. Новый раздел сохранения — строка в `SaveCompatibilityTests.Sections` (иначе тест упадёт).
- **Защита покупок:** права за деньги выдаёт только `IPurchaseFlow`; при запуске `PurchaseFlow` сверяет постоянные права со списком
  площадки (`IPurchaseService.GetPurchasesAsync`, `ListsPermanentPurchases`) и снимает неподтверждённые. Проверка покупки
  перед выдачей — `IPurchaseVerifier` (с сервером — проверка подписи). Новая площадка обязана отличать «не ответила» от «пусто».
- **Реклама и покупки в игре только через общий слой:** `IInterstitialService.TryShowAsync(trigger)` на естественных паузах
  (конец партии, перезапуск), `IRewardService.RequestAsync(placement)` для наград, `IPurchaseFlow` для покупок,
  `IEntitlements` для проверки прав. Прямые вызовы `IAdsService` / `IPurchaseService` из игры запрещены:
  иначе обходятся частота рекламы, `no_ads` и защита покупок. Своё для каждой игры задаётся в `MonetizationConfig`.
- **Stripping Level High + `Assets/link.xml`.** Любая новая сборка, чьи классы биндятся в Zenject или вызываются из JS/Android через reflection, добавляется в `link.xml` с `preserve="all"`.
- Каждое изменение проекта записывается в `README.md` (раздел «Журнал изменений»). Этот файл держим актуальным при изменении структуры.
- Комментарии и документация на русском, идентификаторы на английском.

## Структура

```
Assets/
  Scripts/
    Core/                 Base.Core.asmdef       чистый C# без UnityEngine: локализация
      Localization/         ILocalization, Localization, LocalizationTable: тексты интерфейса, языки ru и en
                            ILocalizationSource, CsvLocalizationParser: тексты игры из CSV (Google Таблица)
    Services/             Base.Services.asmdef   общий слой игры поверх площадки; ссылается на Core и Abstractions
      Debugging/PlatformTestPanel.cs  отладочная панель: кнопка на каждый метод платформенных интерфейсов, UI строится в коде
      Quality/              IQualityService, QualityService, QualityTier: уровень качества по типу устройства
      Haptics/              IHapticsService, HapticsService: короткая вибрация (Android); в браузере и редакторе недоступна
      Analytics/            IAnalytics, Analytics, AnalyticsEvent: события по «папкам» (имя события → Path → Param) поверх IAnalyticsService
      Texts/                TextAssetLocalizationSource: CSV-файл игры как источник ILocalization
      Saves/                ISaveStore, SaveStore, ISaveMigration: сохранение по разделам с версиями поверх ICloudSaveService
      Monetization/         MonetizationConfig    товары, частота рекламы, правила наград: правится в каждой игре
                            IEntitlements         права игрока (no_ads и др.) в разделе сохранения
                            IPurchaseFlow         покупка, выдача, восстановление при запуске
                            IRewardService        награда за рекламу или бесплатно по правилам
                            IInterstitialService  межстраничная реклама по поводу с ограничением частоты
                            AdPauseController     пауза и звук на время рекламы и при потере фокуса
      GameServicesInstaller.cs  биндинги общего слоя, вызывается из PlatformInstaller
    Platform/
      Abstractions/       Base.Platform.Abstractions.asmdef
                            IPlatformService     жизненный цикл SDK, язык, тип устройства, авторизация, GameReady/GameplayStart/Stop
                            IAdsService          interstitial, rewarded, события AdOpened/AdClosed для паузы и звука
                            IPurchaseService     каталог, покупка, pending-покупки, consume
                            ICloudSaveService    один JSON-блоб на игрока
                            ILeaderboardService  submit, top, запись игрока
                            IAnalyticsService    события и свойства игрока (RuStore — AppMetrica, Яндекс и VK — Яндекс Метрика)
                            DeviceKind, DeviceKinds  тип устройства и запасное определение через Unity
                            PlatformId, PlatformDefines
      Stub/               Base.Platform.Stub.asmdef     заглушки: редактор и билды без SDK (PlayerPrefs, мгновенный успех)
      Yandex/             Base.Platform.Yandex.asmdef   define BASE_YANDEX, платформы WebGL+Editor
                            YandexBridge          обмен с JS: номер запроса -> UniTaskCompletionSource
                            YandexBridgeReceiver  GameObject "YandexSdkBridge", принимает SendMessage из JS
                            YandexBridgeDto       классы ответов для JsonUtility
                            YandexSession         общее состояние: язык, авторизация, игрок
        Plugins/            YandexBridge.jslib    вызовы Yandex Games SDK
      VKGames/            Base.Platform.VKGames.asmdef  define BASE_VKGAMES, платформы WebGL+Editor
                            VKGamesBridge         обмен с JS по той же схеме, что у Яндекса
                            VKGamesBridgeReceiver GameObject "VKGamesSdkBridge"
                            VKGamesBridgeDto, VKGamesSession
        Plugins/            VKGamesBridge.jslib   вызовы VK Bridge: реклама, хранилище
      VKPlay/             Base.Platform.VKPlay.asmdef   define BASE_VKPLAY, заглушки с TODO; площадка не планируется (24.09)
        Plugins/            .jslib API VK Play (пока пусто)
      RuStore/            Base.Platform.RuStore.asmdef  define BASE_RUSTORE, платформы Android+Editor
                            RuStoreAdsService    Яндекс Реклама (пакет com.yandex.mobileads), предзагрузка обоих форматов
                            RuStoreAdUnits       идентификаторы рекламных блоков (сейчас демо)
                            RuStoreAppMetrica    запуск AppMetrica до первой сцены, API key приложения
                            RuStoreAnalyticsService  события и свойства игрока в AppMetrica
                            RuStoreLinker.xml    защита сборок Яндекса от стриппинга, только в Android-сборке
        Plugins/Android/    .aar SDK RuStore, когда понадобятся (пока пусто)
      Web/                Base.Platform.Web.asmdef      платформы WebGL+Editor, без define: общее для web-площадок
                            WebMetrikaAnalyticsService  аналитика Яндекс Игр и VK через Яндекс Метрику
        Plugins/            WebMetrika.jslib      вызовы ym(): события «параметрами визитов», свойства игрока
      Installers/         Base.Platform.Installers.asmdef
                            PlatformInstaller    единственное место выбора реализации по define
                            PlatformInitializer  IInitializable, запускает InitializeAsync площадки,
                                                 затем выставляет язык и качество, загружает сохранение,
                                                 затем NotifyGameReady, затем восстанавливает покупки
    Editor/               Base.Editor.asmdef
                            PlatformSwitcher         меню Base/Platform: target, defines, шаблон, плагины
                            PlatformPluginToggler    включает .jslib/.aar только активной площадки
                            PlatformBuildPreprocessor проверка перед любой сборкой, падает при несоответствии
                            BuildScript              меню Base/Build и CLI-точки входа, результат в Builds/<площадка>
                            VKGamesDeployer          меню Base/Deploy: выкладка Builds/VKGames на хостинг VK (dev)
                            ProjectIdentity          имя компании, название, Android-пакет, номер счётчика Метрики; выставляются при переключении и сборке
                            PlatformLinkXml          дополнительный link.xml только для сборки нужной платформы (Android: RuStoreLinker.xml)
                            ProjectContextCreator    меню Base/Setup/Create ProjectContext
      Texts/                LocalizationSheet, LocalizationSheetDownloader: меню Base/Localization/Download Sheets
                            PlatformTestSceneCreator меню Base/Setup/Create Platform Test Scene, создаёт Scenes/PlatformTest.unity
                            PlatformTargets          соответствие площадка -> BuildTarget, шаблон, папка плагинов
  Plugins/Android/        mainTemplate.gradle, settingsTemplate.gradle, gradleTemplate.properties: пользовательские
                          gradle-шаблоны Unity. Единственное исключение из запрета Assets/Plugins: Unity ищет их только здесь.
                          Разделы "Android Resolver" в них пишет EDM4U, руками не править
  WebGLTemplates/
    Yandex/index.html     шаблон для Яндекс Игр: /sdk.js, YaGames.init() и чтение языка на странице
    VKGames/index.html    шаблон для Игр ВКонтакте: VKWebAppInit и параметры запуска на странице
    VKGames/vk-bridge.min.js  VK Bridge 3.0.2 (MIT), своя копия вместо CDN
    VKPlay/index.html     шаблон для VK Play, API ещё не подключён
  Resources/
    ProjectContext.prefab Zenject ProjectContext с PlatformInstaller и ZonkInstaller
    Fonts/Roboto-Regular.ttf  шрифт с кириллицей, Apache 2.0. Встроенный шрифт Unity в WebGL кириллицу не рисует
  Scenes/
    PlatformTest.unity    тестовая сцена с кнопкой на каждый метод площадки; в Build Settings выключена, первой идёт сцена игры
  link.xml                защита сборок Base.* и UniTask от стриппинга
  ZonkContent/           всё своё у игры: Scripts, Configs, Localization, Art, Prefabs, Scenes (см. «Рамки работы в игре»)
Tools/Blender/            zonk_models.py: кость и два первых стакана; zonk_cups.py: семь стаканов разной формы (Art/Models/Cups)
Packages/manifest.json    все сторонние пакеты — через git с тегом версии (без реестров): UniTask 2.5.11, com.yandex.mobileads 8.4.0,
                          адаптер AdRevenue 1.0.0, io.appmetrica.analytics 6.10.0, EDM4U 1.2.189 (пакеты Unity — URP, Addressables 2.8.1 — из реестра Unity). Git-пакеты Unity 6.3 не проверяет
                          на подпись, поэтому нет предупреждений «Signature: Missing». Обновление — сменой тега. Zenject не здесь, а в Assets
                          из Asset Store
vk-hosting-config.json    выкладка Builds/VKGames на хостинг VK, ID игры
```

## Как переключить площадку

Меню `Base/Platform/<площадка>`. Скрипт:
1. переключает активный Build Target (WebGL или Android),
2. ставит define площадки на нужный target и снимает BASE_* с остальных,
3. выставляет WebGL-шаблон (`PROJECT:Yandex` / `PROJECT:VKGames` / `PROJECT:VKPlay`),
4. выставляет сжатие WebGL под хостинг площадки (Яндекс: Brotli, остальные: gzip + Decompression Fallback),
5. включает нативные плагины только этой площадки.

`Base/Build` перед WebGL-сборкой удаляет папку `Builds/<площадка>`, чтобы на хостинг не уехали старые файлы.

`Base/Platform/Show Current` печатает текущее состояние в консоль.

## Как собрать

Меню `Base/Build/<площадка>` или CLI:

```
Unity -batchmode -quit -projectPath . -buildTarget WebGL   -executeMethod Base.Editor.BuildScript.BuildYandex
Unity -batchmode -quit -projectPath . -buildTarget WebGL   -executeMethod Base.Editor.BuildScript.BuildVKGames
Unity -batchmode -quit -projectPath . -buildTarget WebGL   -executeMethod Base.Editor.BuildScript.BuildVKPlay
Unity -batchmode -quit -projectPath . -buildTarget Android -executeMethod Base.Editor.BuildScript.BuildRuStore
```

Сборка через обычное окно Build тоже работает: `PlatformBuildPreprocessor` проверит, что defines, target,
шаблон и плагины согласованы, и остановит сборку с подсказкой, если нет.

## Как добавить SDK площадки

1. Нативные файлы (.jslib, .aar, .jar) класть **только** в `Platform/<площадка>/Plugins`. Никогда в `Assets/Plugins`.
   Исключения: gradle-шаблоны в `Assets/Plugins/Android` (Unity ищет их только там) и SDK, поставляемые UPM-пакетом
   с собственной `.aar` внутри пакета (Яндекс Реклама). Если SDK площадки нужно защитить от стриппинга,
   правила кладутся в `Platform/<площадка>/<Имя>Linker.xml` и подключаются через `PlatformLinkXml`, а не в общий `link.xml`.
2. C#-обёртки класть в `Platform/<площадка>/`, они компилируются только под своим define.
3. Заменить TODO-реализации сервисов в `Platform/<площадка>/` на вызовы SDK, сигнатуры интерфейсов не менять.
4. Для web-площадок раскомментировать подключение SDK в `WebGLTemplates/<площадка>/index.html`.
5. Android-зависимости версионировать явно (EDM4U или `mainTemplate.gradle`), чтобы конфликты ловились на gradle-резолве.
6. После добавления запустить `Base/Platform/<площадка>`, чтобы плагины получили правильные настройки импорта.

## Требования модерации Яндекс Игр

- `sdk.js` подключается **относительным** путём `/sdk.js` для игр на серверах Яндекса.
- **В файлах игры не должно быть абсолютного адреса хранилища SDK Яндекса**, даже в комментарии.
  Консоль разработчика сканирует архив и отклоняет загрузку с ошибкой
  «Файл содержит URL-адрес внутреннего хранилища сервиса». Абсолютный адрес нужен только
  при размещении на своём домене, его вид смотреть в документации, а не хранить в репозитории.
- `YaGames.init()` вызывается **самой страницей** сразу по загрузке скрипта, а не из Unity.
  Промис лежит в `window.ysdkReady`, мост его дожидается. Так платформа видит инициализацию,
  даже если Unity ещё грузится.
- `LoadingAPI.ready()` обязателен. Без него лоадер платформы висит в ожидании,
  и модерация отклоняет игру с формулировкой «SDK не встроено». Сейчас вызывается автоматически
  из `PlatformInitializer` после инициализации.
- **Язык интерфейса определяется автоматически** по `ysdk.environment.i18n.lang` (п. 2.14).
  Обращение к `environment.i18n.lang` происходит **на странице, в `initSDK()`**, сразу после `YaGames.init()`,
  и не зависит от того, успел ли запуститься Unity. Платформа отслеживает именно это обращение:
  на debug-панели индикатор 文 должен стать зелёным **на старте**, красный означает «I18N is not used».
  Мост берёт готовое значение из `window.ysdkLang`.
  `PlatformInitializer` передаёт `IPlatformService.Language` в `ILocalization.SetLanguage`.
  Любой новый текст в UI берётся через `ILocalization.Get(key)`, хардкод строк на русском запрещён.
  Неподдерживаемые языки откатываются на английский.
- Проверять подключение нужно в Консоли разработчика кнопкой «Открыть с debug-панелью»:
  индикатор лоадера слева внизу должен показывать `IT`. `W` значит, что инициализации не было,
  `IF` значит устаревший способ подключения. Индикатор 文 рядом должен быть зелёным.
- **Весь текст в UI только шрифтом с кириллицей** (`Resources/Fonts/Roboto-Regular.ttf`).
  Встроенный шрифт Unity в WebGL рисует латиницу и цифры, а кириллицу нет: русские надписи просто исчезают.
  В редакторе проблема не воспроизводится, поэтому проверять только в браузере.

## Особенности Игр ВКонтакте (VK Bridge)

Документация: раздел games на dev.vk.com. Факты ниже проверены по ней 11 сентября 2026 года.

- `VKWebAppInit` отправляет **сама страница** сразу при загрузке: VK требует его первым событием
  и не позже 30 секунд после запуска. Промис лежит в `window.vkInitPromise`, мост его дожидается.
- Параметры запуска (`vk_language`, `vk_platform`, `vk_user_id`) страница кладёт в `window.vkLaunchParams`.
  Отдельной авторизации нет, игрок VK известен по `vk_user_id`.
- Аналогов `LoadingAPI.ready` и `GameplayAPI` у VK нет, эти вызовы на VK ничего не делают.
- Реклама: `VKWebAppShowNativeAds` с `interstitial` и `reward`, для rewarded водопад выключен.
  `VKWebAppCheckNativeAds` при отсутствии рекламы только запускает загрузку и отвечает false, поэтому мост
  предзагружает оба формата после инициализации и раз в 30 секунд, а показ вызывает всегда, без проверки.
  Кнопку rewarded в игре показывать по `IAdsService.IsRewardedAvailable` (на VK это «реклама предзагружена»).
  Событий открытия и закрытия у VK нет, мост отправляет `adOpened`/`adClosed` сам вокруг вызова показа.
  Нельзя показывать рекламу сразу после запуска игры.
- Хранилище: значение до ~2000 символов, 1000 ключей и **1000 вызовов в час** на пользователя.
  Мост режет сохранение на куски по 1000 символов и пишет в два чередующихся слота.
- **Лидерборды и покупки требуют своего сервера.** Очки сохраняются только серверным `secure.addAppEvent`,
  покупки подтверждаются обратными вызовами VK на сервер игры. Сейчас оба сервиса на VK недоступны (`IsAvailable = false`).
- Модерация VK: основной язык русский, есть выключение звука, обучение с подсказками, канал поддержки.
- **Выкладка на хостинг VK.** Загрузки архива через сайт, как у Яндекса, у VK нет: только npm-пакет
  `@vkontakte/vk-miniapps-deploy`. Лимит 24 выкладки в сутки, архив до 300 МБ.
  - Для тестов: меню `Base/Build/VK Games + Deploy (dev)` собирает и выкладывает одной кнопкой
    (`VKGamesDeployer`). Выкладывается только режим разработки: без вопросов и без подтверждения на телефоне.
    Игру видят администраторы, если в «Размещении» стоит галочка «Режим разработки». Готовая сборка
    выкладывается отдельно через `Base/Deploy/VK Games (dev)`.
  - Вход в VK нужен один раз: `npx @vkontakte/vk-miniapps-deploy` в PowerShell из корня проекта, открыть ссылку.
    Токен хранится у пользователя (configstore), в проект не попадает. Если Unity сообщит, что нужен вход, повторить.
  - Прод (перед модерацией) выкладывается вручную той же командой из PowerShell: он требует подтверждения с телефона.
  - Конфиг `vk-hosting-config.json` в корне хранит ID игры и путь `Builds/VKGames`.
- **Хостинг VK не отдаёт заголовок `Content-Encoding`** для `.br`/`.gz` (проверено 11.09.2026: `binary/octet-stream`),
  и сборка с обычным сжатием не загружается («Unable to parse … web server … misconfigured»). Поэтому для VK
  сжатие gzip с `Decompression Fallback`: загрузчик Unity распаковывает файлы сам. Сжатие каждой площадки задаёт
  `PlatformTargets.WebGLCompressionFor`, его выставляют `PlatformSwitcher` и `PlatformBuildPreprocessor`.
  У Яндекса Brotli без fallback, их хостинг заголовок отдаёт.
- **Адрес игры на хостинге VK меняется при каждой выкладке**, поэтому `PlayerPrefs`, cookies и localStorage
  после обновления теряются. Всё, что должно сохраниться, хранить через `ICloudSaveService`.
- Игра, пока выключена в настройках, открывается только администраторам и тестировщикам: `https://vk.com/app<ID>`.
  Реклама до модерации показывается в тестовом режиме.

## Особенности RuStore (Android)

Документация: rustore.ru/help. Факты ниже проверены 11 сентября 2026 года.

- **Своей рекламной сети у RuStore нет.** Реклама идёт через Яндекс Рекламу (пакет `com.yandex.mobileads` 8.4.0).
  API версии 8: `InterstitialAdLoader` / `RewardedAdLoader`, `new AdRequest(id)`, события `OnAdShown`,
  `OnAdDismissed`, `OnAdFailedToShow`, `OnRewarded`. Колбэки приходят в главный поток.
  Демо-блоки `demo-interstitial-yandex` / `demo-rewarded-yandex` работают без регистрации,
  свои блоки заводятся в Рекламной сети Яндекса (partner.yandex.ru) и прописываются в `RuStoreAdUnits`.
- Android-зависимости SDK разрешает EDM4U в gradle-шаблоны `Assets/Plugins/Android`.
- **Лидербордов, имени игрока и авторизации у RuStore нет.** Облачное сохранение есть только в GameCenter SDK (бета):
  нужен установленный RuStore с входом и подключённый Pay SDK. Пока сохранение локальное (PlayerPrefs).
- **Платежи (Pay SDK, `ru.rustore.pay`)** только для ИП и юрлиц, заявка подписывается УКЭП. Отложены.
  Pay SDK работает только с `UnityPlayerActivity`, а Unity 6 по умолчанию ставит GameActivity: при подключении переключить.
- Maven-репозиторий SDK RuStore сменил адрес: использовать `https://nexus-external.rustore.ru/repository/maven-rustore-exposed`,
  старый `artifactory-external.vkpartner.ru` не использовать.
- Публикация: APK или AAB, свой ключ подписи. **Идентификатор пакета после публикации не меняется** (`ProjectIdentity`).
  Нужны возрастной рейтинг, описание на русском, 3 скриншота, иконка 512×512. Модерация обычно до 3 рабочих дней.
- Папку `Builds/RuStore/*_BurstDebugInformation_DoNotShip` в магазин не загружать.

## Мост Unity и JavaScript (Яндекс и Игры ВКонтакте)

Все вызовы SDK асинхронные, поэтому мост построен на номерах запросов:

1. C# берёт следующий номер, кладёт `UniTaskCompletionSource` в словарь и зовёт функцию из `.jslib`.
2. JS выполняет вызов SDK и отвечает через `Module.SendMessage("YandexSdkBridge", "OnBridgeResponse", json)`.
3. `YandexBridgeReceiver` отдаёт ответ в `YandexBridge`, тот находит источник по номеру и завершает задачу.

Ответ всегда `{id, ok, result, error}`, где `result` это строка с JSON (JsonUtility не умеет вложенные `object`).
События рекламы идут отдельным каналом `OnBridgeEvent` со строками `adOpened` и `adClosed`.

Имена объектов `YandexSdkBridge` / `VKGamesSdkBridge` и имена методов связаны с `.jslib` строками, менять только вместе.
Механика запросов в `YandexBridge` и `VKGamesBridge` пока продублирована. Когда появится третий web-мост (VK Play),
вынести её в общую сборку.
`Module.SendMessage` используется вместо `window.unityInstance`, потому что доступен сразу и не зависит от загрузки страницы.

## Что не трогать

- `Assets/TutorialInfo`, `Assets/Readme.asset`, `SampleScene`: удалены 09.11 (остатки шаблона Unity).
- `Far.sln`: дубликат, можно удалить. Файлы `.sln` и `.csproj` Unity создаёт сам по имени папки проекта.
