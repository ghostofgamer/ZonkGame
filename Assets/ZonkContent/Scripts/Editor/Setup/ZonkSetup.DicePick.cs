using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Zonk.UI.Views;
using Zonk.UI.Windows;

namespace Zonk.Editor.Setup
{
    /// <summary>
    /// Ряд «Мои кости» в кампании и в игре вдвоём (решение автора 13.11): кости крупными картинками вплотную, без рамки
    /// кнопки; нажатие открывает окно выбора DiePickWindow со всеми открытыми костями вместо перебора по одной.
    /// </summary>
    public static partial class ZonkSetup
    {
        /// <summary>Сторона кости в ряду кампании (запас по высоте окна около 38 px, ряд был 84).</summary>
        private const float CampaignDieSize = 100f;

        /// <summary>Промежуток между костями в ряду.</summary>
        private const float LoadoutDieSpacing = 10f;

        /// <summary>Сторона плитки кости в ряду кампании (решение автора 16.11, макет A2): в запасе по высоте окна (~122).</summary>
        private const float CampaignTileSize = 116f;

        /// <summary>Промежуток между плитками.</summary>
        private const float DieTileSpacing = 12f;

        /// <summary>Отступ светлой середины плитки от края рамки.</summary>
        private const float DieTileFillInset = 7f;

        /// <summary>Поле вокруг кости на плитке, доля стороны.</summary>
        private const float DieTileIconInset = 0.11f;

        /// <summary>
        /// Плитка места кости (Parts/DieSlot): рамка UI_Plate (цвет по виду кости), светлая середина, кость, знак мастерства
        /// в правом нижнем углу. Цвета рамки и середины — в компоненте детали.
        /// </summary>
        private static DieSlotView DieSlotPart()
        {
            return Part("DieSlot", () =>
            {
                var root = UiRect("DieSlot", null);
                root.sizeDelta = new Vector2(CampaignTileSize, CampaignTileSize);
                var frame = root.gameObject.AddComponent<Image>();
                frame.sprite = ComicSpriteAsset("UI_Plate");
                frame.type = Image.Type.Sliced;
                var button = root.gameObject.AddComponent<Button>();
                button.targetGraphic = frame;
                var colors = button.colors;
                colors.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.6f);
                colors.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
                button.colors = colors;

                var fill = UiRect("Fill", root).gameObject.AddComponent<Image>();
                fill.sprite = ComicSpriteAsset("UI_Plate");
                fill.type = Image.Type.Sliced;
                fill.raycastTarget = false;
                Stretch(fill.rectTransform);
                fill.rectTransform.offsetMin = new Vector2(DieTileFillInset, DieTileFillInset);
                fill.rectTransform.offsetMax = new Vector2(-DieTileFillInset, -DieTileFillInset);

                var icon = UiRect("Icon", root).gameObject.AddComponent<Image>();
                icon.preserveAspect = true;
                icon.raycastTarget = false;
                Stretch(icon.rectTransform);
                icon.rectTransform.anchorMin = new Vector2(DieTileIconInset, DieTileIconInset);
                icon.rectTransform.anchorMax = new Vector2(1f - DieTileIconInset, 1f - DieTileIconInset);

                // Знак мастерства — заголовочным шрифтом с чернильным контуром: читается и на светлой плитке.
                var label = Text("Mastery", root, _ui.DisplayFont, 28, _ui.Palette.Gold);
                ComicText(label, false);
                AutoSize(label, 14, 28);
                label.alignment = TextAlignmentOptions.BottomRight;
                Stretch(label.rectTransform);
                label.margin = new Vector4(0f, 0f, 10f, 6f);

                var buttonView = root.gameObject.AddComponent<UiButtonView>();
                buttonView.EditorSetup(button, label, frame);
                root.gameObject.AddComponent<UiPress>();

                var view = root.gameObject.AddComponent<DieSlotView>();
                view.EditorSetup(buttonView, frame, fill, icon);
                view.SetSpecial(false);
                return root.gameObject;
            }).GetComponent<DieSlotView>();
        }

        /// <summary>
        /// Ряды костей в готовых окнах — плитками Parts/DieSlot (решение автора 16.11): кнопки ряда заменяются копиями
        /// детали. В кампании плитки CampaignTileSize, в игре вдвоём — во всю высоту ряда (панель игрока заполнена).
        /// Повторный запуск ничего не меняет, заблокированные префабы не трогает.
        /// </summary>
        private static void UpgradeDiceLoadoutTiles()
        {
            var part = DieSlotPart();
            if (part == null)
                return;

            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { Prefabs + "/UI" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.Replace('\\', '/').StartsWith(PartsFolder + "/") || IsLocked(path))
                    continue;

                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var changed = false;
                    var campaign = root.GetComponent<CampaignWindow>() != null;
                    foreach (var view in root.GetComponentsInChildren<DiceLoadoutView>(true))
                    {
                        var old = view.EditorSlots;
                        if (view.HasTiles || old == null || old.Length == 0)
                            continue;

                        var row = (RectTransform)view.transform;
                        var rowLayout = row.GetComponent<LayoutElement>();
                        var size = campaign ? CampaignTileSize
                            : rowLayout != null && rowLayout.preferredHeight > 0f ? rowLayout.preferredHeight : 84f;
                        Height(row, size);

                        var layout = row.GetComponent<HorizontalLayoutGroup>();
                        if (layout != null)
                        {
                            layout.childAlignment = TextAnchor.MiddleCenter;
                            layout.childControlWidth = true;
                            layout.childForceExpandWidth = false;
                            layout.spacing = DieTileSpacing;
                        }

                        var slots = new UiButtonView[old.Length];
                        var icons = new Image[old.Length];
                        var tiles = new DieSlotView[old.Length];
                        for (var i = 0; i < old.Length; i++)
                        {
                            var index = old[i] != null ? old[i].transform.GetSiblingIndex() : row.childCount;
                            var tile = Nest(part.gameObject, row, "Die" + (i + 1)).GetComponent<DieSlotView>();
                            tile.transform.SetSiblingIndex(index);
                            Width(tile, size, 0);
                            Height(tile, size);
                            if (old[i] != null)
                                Object.DestroyImmediate(old[i].gameObject);

                            slots[i] = tile.Button;
                            icons[i] = tile.Icon;
                            tiles[i] = tile;
                        }

                        view.EditorSetup(slots);
                        view.EditorSetupIcons(icons);
                        view.EditorSetupTiles(tiles);
                        view.EditorSetupPlain(true);
                        EditorUtility.SetDirty(view);
                        changed = true;
                    }

                    if (changed)
                    {
                        PrefabUtility.SaveAsPrefabAsset(root, path);
                        Debug.Log("[Zonk] " + root.name + ": dice row as tiles");
                    }
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }
        }

        /// <summary>Выбор кости: заголовок «Место N: кость», сетка карточек Parts/ShopCard с прокруткой, «Назад» снизу.</summary>
        private static DiePickWindow BuildDiePick(RectTransform root)
        {
            Dim(root, 0.6f);
            var panel = CenterPanel(root, new Vector2(1440f, 900f));

            var title = Text("Title", panel, _ui.BoldFont, 40, _ui.Palette.Gold);
            AutoSize(title, 24, 40);
            Anchor(title.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -56f), new Vector2(-80f, 80f));

            var list = ScrollBox("Items", panel, out var scroll, out var content);
            list.anchorMin = Vector2.zero;
            list.anchorMax = Vector2.one;
            list.offsetMin = new Vector2(40f, 130f);
            list.offsetMax = new Vector2(-40f, -110f);
            scroll.horizontal = false;
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = Vector2.zero;
            var grid = content.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(210f, 240f);
            grid.spacing = new Vector2(18f, 18f);
            grid.padding = new RectOffset(12, 12, 12, 12);
            grid.childAlignment = TextAnchor.UpperCenter;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var back = ButtonView("Back", panel, 30, _ui.Palette.ButtonMuted);
            Corner((RectTransform)back.transform, new Vector2(0.5f, 0f), new Vector2(360f, 80f), new Vector2(0f, 30f));

            var window = root.gameObject.AddComponent<DiePickWindow>();
            window.EditorSetup(title, content, ShopCardPart(), back);
            return window;
        }

        /// <summary>
        /// Ряды костей в готовых окнах: подложка кнопок прозрачная, кости квадратами вплотную по центру, картинка на всю
        /// кнопку. В кампании ряд выше (CampaignDieSize), в игре вдвоём — прежней высоты (панель игрока заполнена).
        /// Повторный запуск ничего не меняет, заблокированные префабы не трогает.
        /// </summary>
        private static void UpgradeDiceLoadoutPlain()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { Prefabs + "/UI" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.Replace('\\', '/').StartsWith(PartsFolder + "/") || IsLocked(path))
                    continue;

                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var changed = false;
                    var campaign = root.GetComponent<CampaignWindow>() != null;
                    foreach (var view in root.GetComponentsInChildren<DiceLoadoutView>(true))
                    {
                        if (view.IsPlain || !view.HasIcons)
                            continue;

                        var row = (RectTransform)view.transform;
                        var rowLayout = row.GetComponent<LayoutElement>();
                        var size = campaign ? CampaignDieSize
                            : rowLayout != null && rowLayout.preferredHeight > 0f ? rowLayout.preferredHeight : 84f;
                        Height(row, size);

                        var layout = row.GetComponent<HorizontalLayoutGroup>();
                        if (layout != null)
                        {
                            layout.childAlignment = TextAnchor.MiddleCenter;
                            layout.childControlWidth = true;
                            layout.childForceExpandWidth = false;
                            layout.spacing = LoadoutDieSpacing;
                        }

                        var slots = view.EditorSlots;
                        var icons = view.EditorIcons;
                        for (var i = 0; i < slots.Length; i++)
                        {
                            if (slots[i] == null)
                                continue;

                            Width(slots[i], size, 0);
                            if (slots[i].Background != null)
                                slots[i].Background.color = Color.clear;

                            var icon = icons != null && i < icons.Length ? icons[i] : null;
                            if (icon != null)
                            {
                                icon.rectTransform.offsetMin = Vector2.zero;
                                icon.rectTransform.offsetMax = Vector2.zero;
                            }

                            // Знак мастерства — в правом нижнем углу картинки.
                            if (slots[i].Label != null)
                                slots[i].Label.margin = new Vector4(0f, 0f, 4f, 2f);
                        }

                        view.EditorSetupPlain(true);
                        EditorUtility.SetDirty(view);
                        changed = true;
                    }

                    if (changed)
                    {
                        PrefabUtility.SaveAsPrefabAsset(root, path);
                        Debug.Log("[Zonk] " + root.name + ": dice row as plain icons");
                    }
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }
        }
    }
}
