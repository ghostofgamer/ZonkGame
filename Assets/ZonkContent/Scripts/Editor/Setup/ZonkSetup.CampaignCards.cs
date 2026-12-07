using System;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Zonk.UI.Views;
using Object = UnityEngine.Object;

namespace Zonk.Editor.Setup
{
    /// <summary>
    /// Кампания карточками (03.12, отзыв автора: «полоска, квадратная иконка вылезает за рамку»): сетка карточек
    /// Parts/OpponentCard — круглый портрет в кольце, имя, звёзды, ярлык босса, зелёный штамп с галочкой у побеждённого.
    /// Итоги коротко: победа, счёт, звёзды и крупные кнопки; строки, значки и опыт — по «Подробнее».
    /// Картинки рисуются здесь (белые, цвет — Image.color), детали и перестройка окон — один раз.
    /// </summary>
    public static partial class ZonkSetup
    {
        private const string CardSpriteFolder = Root + "/Art/Sprites";

        private static Sprite CircleSprite() => DrawnSprite("UI_Circle", 256, (x, y) => new Color(1f, 1f, 1f, Disk(x, y, 0.96f)));

        /// <summary>Кольцо рамки портрета: белое (красится цветом), по краям чернильная линия комикса.</summary>
        private static Sprite RingSprite() => DrawnSprite("UI_Ring", 256, (x, y) =>
        {
            var outer = Disk(x, y, 0.98f);
            var hole = Disk(x, y, 0.80f);
            var paint = Disk(x, y, 0.92f) - Disk(x, y, 0.86f);
            var value = Mathf.Lerp(Ink.r, 1f, Mathf.Clamp01(paint));
            return new Color(value, value, value, Mathf.Clamp01(outer - hole));
        });

        /// <summary>Штамп «пройден»: двойное кольцо и галочка, потёртости как у резиновой печати.</summary>
        private static Sprite StampSprite() => DrawnSprite("UI_Stamp", 256, (x, y) =>
        {
            // Толстое кольцо и жирная галочка: штамп читается и на маленькой карточке телефона.
            var ring = Disk(x, y, 0.97f) - Disk(x, y, 0.78f);
            var inner = Disk(x, y, 0.70f) - Disk(x, y, 0.64f);
            const float soft = 0.025f;
            var check = Mathf.Max(Segment(x, y, -0.44f, 0.04f, -0.12f, -0.30f, 0.26f, soft),
                Segment(x, y, -0.12f, -0.30f, 0.48f, 0.40f, 0.26f, soft));
            var shape = Mathf.Clamp01(Mathf.Max(Mathf.Max(ring, inner), check));
            // Потёртости: редкие мелкие пятна без краски, одинаковые при каждом запуске.
            var wear = Smooth01(0.78f, 0.84f, ValueNoise(x * 11f + 3f, y * 11f + 7f, 41)) * 0.7f;
            return new Color(1f, 1f, 1f, shape * (1f - wear));
        });

        /// <summary>Замок закрытого соперника: дужка сверху, корпус снизу со скважиной, чернильный контур. y вверх.</summary>
        private static Sprite LockSprite() => DrawnSprite("UI_Lock", 128, (x, y) =>
        {
            const float soft = 0.03f;
            // Корпус: нижняя половина картинки.
            var body = RoundRect(x, y + 0.30f, 0.66f, 0.50f, 0.14f, soft);
            var bodyIn = RoundRect(x, y + 0.30f, 0.54f, 0.38f, 0.08f, soft);
            // Дужка: полукольцо над корпусом и две ножки до него.
            var arc = Mathf.Clamp01(Disk(x, y - 0.20f, 0.58f) - Disk(x, y - 0.20f, 0.34f)) * Smooth01(0.17f, 0.23f, y);
            var legs = Mathf.Max(RoundRect(x - 0.46f, y - 0.05f, 0.12f, 0.18f, 0f, soft), RoundRect(x + 0.46f, y - 0.05f, 0.12f, 0.18f, 0f, soft));
            var shackle = Mathf.Max(arc, legs);
            var keyhole = Mathf.Max(Disk(x, y + 0.20f, 0.13f), RoundRect(x, y + 0.40f, 0.05f, 0.16f, 0f, soft));
            var alpha = Mathf.Clamp01(Mathf.Max(body, shackle));
            // Дужка — металл (белый), корпус — белый с чернильной каймой и тёмной скважиной.
            var fill = Mathf.Max(Mathf.Clamp01(bodyIn - keyhole), shackle * (1f - body));
            var value = Mathf.Lerp(Ink.r, 1f, fill);
            return new Color(value, value, value, alpha);
        });

        /// <summary>Картинка-спрайт: рисуется один раз (файл есть — берётся он). x, y — от −1 до 1, y вверх.</summary>
        private static Sprite DrawnSprite(string name, int size, Func<float, float, Color> draw)
        {
            var path = CardSpriteFolder + "/" + name + ".png";
            if (!File.Exists(path))
            {
                var pixels = new Color[size * size];
                for (var py = 0; py < size; py++)
                for (var px = 0; px < size; px++)
                {
                    var x = (px + 0.5f) / size * 2f - 1f;
                    // Строка 0 текстуры — низ картинки: y растёт вверх.
                    var y = (py + 0.5f) / size * 2f - 1f;
                    pixels[py * size + px] = draw(x, y);
                }

                SavePng(path, TextureFrom(size, size, pixels));
            }

            return SpriteAt(path);
        }

        private static float Disk(float x, float y, float r)
        {
            return 1f - Smooth01(r - 0.012f, r + 0.012f, Mathf.Sqrt(x * x + y * y));
        }

        private static float RoundRect(float x, float y, float halfW, float halfH, float radius, float soft)
        {
            var qx = Mathf.Max(Mathf.Abs(x) - halfW + radius, 0f);
            var qy = Mathf.Max(Mathf.Abs(y) - halfH + radius, 0f);
            var d = Mathf.Sqrt(qx * qx + qy * qy) - radius;
            return 1f - Smooth01(-soft, soft, d);
        }

        // ---------- Деталь: карточка соперника ----------

        private static readonly Vector2 OpponentCardSize = new Vector2(240f, 222f);

        /// <summary>Карточка соперника: табличка, круглый портрет в кольце, ярлык, имя, звёзды, штамп, замок, рамка выбора.</summary>
        private static OpponentCardView OpponentCardPart()
        {
            var circle = CircleSprite();
            var ringSprite = RingSprite();
            var stampSprite = StampSprite();
            var lockSprite = LockSprite();
            var starsPart = StarsGameObjectPart();
            return Part("OpponentCard", () =>
            {
                var root = UiRect("OpponentCard", null);
                root.sizeDelta = OpponentCardSize;
                var background = root.gameObject.AddComponent<Image>();
                background.sprite = ComicSpriteAsset("UI_Plate");
                background.type = Image.Type.Sliced;
                background.color = _ui.Palette.CardOpponent;
                var button = root.gameObject.AddComponent<Button>();
                button.targetGraphic = background;
                var colors = button.colors;
                colors.disabledColor = Color.white;
                button.colors = colors;

                // Портрет в круге: картинка чуть больше маски, чтобы срезать её квадратную рамку.
                var ring = UiRect("Ring", root).gameObject.AddComponent<Image>();
                ring.sprite = ringSprite;
                ring.raycastTarget = false;
                ring.color = _ui.Palette.CardRing;
                Corner(ring.rectTransform, new Vector2(0.5f, 1f), new Vector2(142f, 142f), new Vector2(0f, -12f));

                var mask = UiRect("PortraitMask", ring.rectTransform).gameObject.AddComponent<Image>();
                mask.sprite = circle;
                mask.raycastTarget = false;
                mask.rectTransform.anchorMin = new Vector2(0.09f, 0.09f);
                mask.rectTransform.anchorMax = new Vector2(0.91f, 0.91f);
                mask.rectTransform.offsetMin = mask.rectTransform.offsetMax = Vector2.zero;
                mask.gameObject.AddComponent<Mask>().showMaskGraphic = true;
                mask.color = Ink;

                var portrait = UiRect("Portrait", mask.rectTransform).gameObject.AddComponent<Image>();
                portrait.preserveAspect = true;
                portrait.raycastTarget = false;
                portrait.rectTransform.anchorMin = new Vector2(-0.12f, -0.12f);
                portrait.rectTransform.anchorMax = new Vector2(1.12f, 1.12f);
                portrait.rectTransform.offsetMin = portrait.rectTransform.offsetMax = Vector2.zero;

                var lockImage = UiRect("Lock", ring.rectTransform).gameObject.AddComponent<Image>();
                lockImage.sprite = lockSprite;
                lockImage.raycastTarget = false;
                lockImage.color = _ui.Palette.Text;
                Place(lockImage.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(64f, 64f));
                lockImage.gameObject.SetActive(false);

                // Ярлык «БОСС» лентой поверх низа кольца.
                var tagPlate = UiRect("TagPlate", root).gameObject.AddComponent<Image>();
                tagPlate.sprite = ComicSpriteAsset("UI_Ribbon");
                tagPlate.type = Image.Type.Sliced;
                tagPlate.color = Ink;
                tagPlate.raycastTarget = false;
                // В левом верхнем углу наискось: не закрывает ни портрет, ни имя.
                Corner(tagPlate.rectTransform, new Vector2(0f, 1f), new Vector2(112f, 32f), new Vector2(4f, -6f));
                tagPlate.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 8f);
                var tag = UiText("Tag", tagPlate.rectTransform, _ui.DisplayFont, 22f, _ui.Palette.Gold);
                ComicText(tag);
                AutoSize(tag, 12f, 22f);
                tag.textWrappingMode = TextWrappingModes.NoWrap;
                Stretch(tag.rectTransform);
                tag.rectTransform.offsetMin = new Vector2(14f, 2f);
                tag.rectTransform.offsetMax = new Vector2(-14f, -2f);
                tagPlate.gameObject.SetActive(false);

                var name = UiText("Name", root, _ui.DisplayFont, 28f, Color.white);
                ComicText(name, false);
                AutoSize(name, 14f, 28f);
                name.textWrappingMode = TextWrappingModes.NoWrap;
                name.rectTransform.anchorMin = new Vector2(0f, 0f);
                name.rectTransform.anchorMax = new Vector2(1f, 0f);
                name.rectTransform.pivot = new Vector2(0.5f, 0f);
                name.rectTransform.sizeDelta = new Vector2(-20f, 38f);
                name.rectTransform.anchoredPosition = new Vector2(0f, 38f);

                var stars = Nest(starsPart, root, "Stars");
                var starsRect = (RectTransform)stars.transform;
                Corner(starsRect, new Vector2(0.5f, 0f), new Vector2(132f, 40f), new Vector2(0f, 4f));
                starsRect.localScale = new Vector3(0.8f, 0.8f, 1f);
                var starsElement = stars.GetComponent<LayoutElement>();
                if (starsElement != null)
                    starsElement.ignoreLayout = true;

                // Штамп «пройден» наискось на правом краю портрета.
                var stamp = UiRect("Stamp", root).gameObject.AddComponent<Image>();
                stamp.sprite = stampSprite;
                stamp.raycastTarget = false;
                stamp.color = _ui.Palette.CardStamp;
                Corner(stamp.rectTransform, new Vector2(1f, 1f), new Vector2(100f, 100f), Vector2.zero);
                stamp.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                stamp.rectTransform.anchoredPosition = new Vector2(-50f, -96f);
                stamp.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 14f);
                stamp.gameObject.SetActive(false);

                var selection = UiRect("Selection", root).gameObject.AddComponent<Image>();
                Stretch(selection.rectTransform);
                selection.rectTransform.offsetMin = new Vector2(-6f, -6f);
                selection.rectTransform.offsetMax = new Vector2(6f, 6f);
                selection.sprite = ComicSpriteAsset("UI_Plate");
                selection.type = Image.Type.Sliced;
                selection.fillCenter = false;
                selection.pixelsPerUnitMultiplier = 2.5f;
                selection.color = _ui.Palette.Gold;
                selection.raycastTarget = false;
                selection.gameObject.SetActive(false);

                var view = root.gameObject.AddComponent<OpponentCardView>();
                view.EditorSetup(button, background, portrait, ring, name, tag, tagPlate.gameObject, stars.GetComponent<StarsView>(),
                    stamp.gameObject, lockImage.gameObject, selection.gameObject);
                return root.gameObject;
            }).GetComponent<OpponentCardView>();
        }

        /// <summary>
        /// Окно кампании: список соперников — сетка карточек (3 в ряд) вместо строк, портрет справа — в круге.
        /// Повторный запуск ничего не меняет.
        /// </summary>
        private static void UpgradeCampaignCards()
        {
            var path = Prefabs + "/UI/CampaignWindow.prefab";
            if (IsLocked(path) || AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
                return;

            var part = OpponentCardPart();
            var circle = CircleSprite();
            var ringSprite = RingSprite();
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var window = root.GetComponent<Zonk.UI.Windows.CampaignWindow>();
                var list = FindDeep(root.transform, "Opponents");
                var content = list != null ? FindDeep(list, "Content") as RectTransform : null;
                if (window == null || content == null || content.GetComponent<GridLayoutGroup>() != null)
                    return;

                var vertical = content.GetComponent<VerticalLayoutGroup>();
                if (vertical != null)
                    Object.DestroyImmediate(vertical);
                var grid = content.gameObject.AddComponent<GridLayoutGroup>();
                grid.cellSize = OpponentCardSize;
                grid.spacing = new Vector2(14f, 14f);
                grid.padding = new RectOffset(10, 10, 12, 12);
                grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                grid.constraintCount = 3;
                grid.childAlignment = TextAnchor.UpperCenter;
                window.EditorSetupCards(part);

                // Портрет в панели описания: тоже круг в кольце (квадрат с рамкой выглядел вставленной картинкой).
                var info = FindDeep(root.transform, "Info");
                var portrait = info != null ? info.Find("Portrait") as RectTransform : null;
                if (portrait != null)
                {
                    var ring = UiRect("PortraitRing", info).gameObject.AddComponent<Image>();
                    ring.sprite = ringSprite;
                    ring.color = _ui.Palette.CardRing;
                    ring.raycastTarget = false;
                    Corner(ring.rectTransform, new Vector2(1f, 1f), new Vector2(196f, 196f), new Vector2(-10f, -10f));
                    ring.transform.SetSiblingIndex(portrait.GetSiblingIndex());

                    var mask = UiRect("PortraitMask", ring.rectTransform).gameObject.AddComponent<Image>();
                    mask.sprite = circle;
                    mask.color = Ink;
                    mask.raycastTarget = false;
                    mask.rectTransform.anchorMin = new Vector2(0.09f, 0.09f);
                    mask.rectTransform.anchorMax = new Vector2(0.91f, 0.91f);
                    mask.rectTransform.offsetMin = mask.rectTransform.offsetMax = Vector2.zero;
                    mask.gameObject.AddComponent<Mask>().showMaskGraphic = true;

                    portrait.SetParent(mask.rectTransform, false);
                    portrait.anchorMin = new Vector2(-0.12f, -0.12f);
                    portrait.anchorMax = new Vector2(1.12f, 1.12f);
                    portrait.pivot = new Vector2(0.5f, 0.5f);
                    portrait.offsetMin = portrait.offsetMax = Vector2.zero;
                }

                PrefabUtility.SaveAsPrefabAsset(root, path);
                Debug.Log("[Zonk] CampaignWindow: opponent cards");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>
        /// Итоги коротко (03.12, отзыв автора: «на телефоне слишком много написано»): строки игроков, значки, опыт и
        /// «Дальше» — в блок подробностей под кнопкой «Подробнее»; кнопки крупнее. Повторный запуск ничего не меняет.
        /// </summary>
        private static void UpgradeResultsCompact()
        {
            var path = Prefabs + "/UI/ResultsWindow.prefab";
            if (IsLocked(path) || AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
                return;

            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var window = root.GetComponent<Zonk.UI.Windows.ResultsWindow>();
                var title = FindDeep(root.transform, "Title");
                var lines = FindDeep(root.transform, "Lines");
                var menu = FindDeep(root.transform, "Menu");
                if (window == null || title == null || lines == null || menu == null || FindDeep(root.transform, "Details") != null)
                    return;

                var column = (RectTransform)title.parent;
                var details = UiRect("Details", column);
                details.SetSiblingIndex(lines.GetSiblingIndex());
                var layout = details.gameObject.AddComponent<VerticalLayoutGroup>();
                layout.spacing = 10f;
                layout.childAlignment = TextAnchor.UpperCenter;
                layout.childControlWidth = true;
                layout.childControlHeight = true;
                layout.childForceExpandWidth = true;
                layout.childForceExpandHeight = false;
                foreach (var name in new[] { "Lines", "Badges", "PlayerLevel", "NextGoal" })
                {
                    var child = FindDeep(column, name);
                    if (child != null && child.parent == column)
                        child.SetParent(details, false);
                }

                // «Подробнее» — небольшая кнопка по центру над пустым местом.
                var toggleRow = UiRect("DetailsRow", column);
                var rewards = FindDeep(column, "Rewards");
                toggleRow.SetSiblingIndex(rewards != null ? rewards.GetSiblingIndex() + 1 : details.GetSiblingIndex());
                // Подробности раскрываются под кнопкой: счёт, звёзды и награда остаются сверху на своих местах.
                details.SetSiblingIndex(toggleRow.GetSiblingIndex() + 1);
                var rowLayout = toggleRow.gameObject.AddComponent<HorizontalLayoutGroup>();
                rowLayout.childAlignment = TextAnchor.MiddleCenter;
                rowLayout.childControlWidth = true;
                rowLayout.childControlHeight = true;
                rowLayout.childForceExpandWidth = false;
                rowLayout.childForceExpandHeight = true;
                Height(toggleRow, 64f);
                var toggle = ButtonView("DetailsToggle", toggleRow, 26, _ui.Palette.ButtonMuted);
                var toggleElement = toggle.GetComponent<LayoutElement>() ?? toggle.gameObject.AddComponent<LayoutElement>();
                toggleElement.preferredWidth = 340f;
                toggleElement.minWidth = 260f;

                // Кнопки крупнее: на телефоне в них попадает большой палец.
                var buttons = menu.parent;
                var buttonsElement = buttons.GetComponent<LayoutElement>() ?? buttons.gameObject.AddComponent<LayoutElement>();
                buttonsElement.minHeight = buttonsElement.preferredHeight = 120f;
                foreach (var view in buttons.GetComponentsInChildren<UiButtonView>(true))
                {
                    if (view.Label == null)
                        continue;

                    view.Label.enableAutoSizing = true;
                    view.Label.fontSizeMin = 20f;
                    view.Label.fontSizeMax = 40f;
                }

                // Колонка не ужимается под строки, которых не видно: под ними место пустое.
                var panel = column.parent as RectTransform;
                window.EditorSetupDetails(details.gameObject, toggle, panel);
                PrefabUtility.SaveAsPrefabAsset(root, path);
                Debug.Log("[Zonk] ResultsWindow: compact with details");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }
}
