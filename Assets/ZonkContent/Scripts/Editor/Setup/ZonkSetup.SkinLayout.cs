using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Zonk.UI.Views;

namespace Zonk.Editor.Setup
{
    /// <summary>
    /// Вёрстка под комикс-оформление и палец: мелкий материал, табло партии, меню. Правит готовые префабы, поэтому
    /// работает и у окон из снимков. Повторный запуск ничего не меняет, заблокированные префабы не трогает.
    /// </summary>
    public static partial class ZonkSetup
    {
        private static Material DisplaySmallMaterial(TMP_FontAsset font)
        {
            var path = Fonts + "/" + DisplayFontName + " Comic Small.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null)
                return material;

            material = new Material(font.material) { name = DisplayFontName + " Comic Small" };
            material.EnableKeyword("OUTLINE_ON");
            material.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.14f);
            material.SetColor(ShaderUtilities.ID_OutlineColor, Ink);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        /// <summary>Подложка растёт по тексту внутри. Снизу и справа отступ больше: там тень таблички.</summary>
        private static void FitPlateToText(GameObject plate)
        {
            var layout = plate.AddComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(30, 36, 14, 22);
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            var fitter = plate.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }

        /// <summary>Крупная надпись на подложке: Toast на любом фоне читается. Переиспользуемая деталь.</summary>
        private static UiLabelPlate LabelPlatePart(GameObject plate)
        {
            return Part("LabelPlate", () =>
            {
                var root = (GameObject)PrefabUtility.InstantiatePrefab(plate);
                root.name = "LabelPlate";
                PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                FitPlateToText(root);
                var group = root.AddComponent<CanvasGroup>();
                group.blocksRaycasts = false;
                group.interactable = false;

                var label = UiText("Label", root.transform, _ui.DisplayFont, 60f, Color.white);
                ComicText(label);
                label.textWrappingMode = TextWrappingModes.NoWrap;
                label.overflowMode = TextOverflowModes.Overflow;

                root.AddComponent<UiLabelPlate>().EditorSetup(label, group);
                return root;
            }).GetComponent<UiLabelPlate>();
        }

        /// <summary>Строка соперника: золотая рамка выбранного, как у карточки магазина.</summary>
        private static void UpgradeOpponentRowPart()
        {
            var path = PartsFolder + "/OpponentRow.prefab";
            if (IsLocked(path) || AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
                return;

            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                // Рамка поверх всего в строке: портрет и звёзды её не перекрывают.
                var existing = FindDeep(root.transform, "Selection");
                if (existing != null)
                {
                    if (existing.GetSiblingIndex() != root.transform.childCount - 1)
                    {
                        existing.SetAsLastSibling();
                        PrefabUtility.SaveAsPrefabAsset(root, path);
                    }

                    return;
                }

                var frameRect = UiRect("Selection", root.transform);
                Stretch(frameRect);
                frameRect.SetAsLastSibling();
                var frame = frameRect.gameObject.AddComponent<Image>();
                frame.sprite = ComicSpriteAsset("UI_Plate");
                frame.type = Image.Type.Sliced;
                frame.fillCenter = false;
                frame.pixelsPerUnitMultiplier = 2.5f;
                frame.color = _ui.Palette.Gold;
                frame.raycastTarget = false;
                frameRect.gameObject.SetActive(false);
                root.GetComponent<OpponentRowView>().EditorSetupSelection(frameRect.gameObject);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>Блок «Дальше»: светлая табличка с целью игрока. Переиспользуемая деталь.</summary>
        private static UiLabelPlate NextGoalPart()
        {
            return Part("NextGoal", () =>
            {
                var root = UiRect("NextGoal", null);
                root.sizeDelta = new Vector2(800f, 112f);
                var image = root.gameObject.AddComponent<Image>();
                image.sprite = ComicSpriteAsset("UI_Plate");
                image.type = Image.Type.Sliced;
                image.color = Paper;
                image.raycastTarget = false;
                var group = root.gameObject.AddComponent<CanvasGroup>();
                group.blocksRaycasts = false;
                group.interactable = false;
                Height(root, 112f);

                var label = UiText("Label", root, _ui.BoldFont, 26f, Ink);
                AutoSize(label, 16f, 26f);
                label.fontSharedMaterial = _ui.BoldFont.material;
                label.rectTransform.anchorMin = Vector2.zero;
                label.rectTransform.anchorMax = Vector2.one;
                label.rectTransform.offsetMin = new Vector2(22f, 18f);
                label.rectTransform.offsetMax = new Vector2(-26f, -10f);

                root.gameObject.AddComponent<UiLabelPlate>().EditorSetup(label, group);
                return root.gameObject;
            }).GetComponent<UiLabelPlate>();
        }

        /// <summary>Итоги партии: крупный счёт, блок «Дальше», плашка-взрыв поверх окна.</summary>
        private static void UpgradeResults(GameObject burst)
        {
            var path = Prefabs + "/UI/ResultsWindow.prefab";
            if (IsLocked(path) || AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
                return;

            var goalPart = NextGoalPart();
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var window = root.GetComponent<Zonk.UI.Windows.ResultsWindow>();
                var title = FindDeep(root.transform, "Title");
                var buttons = FindDeep(root.transform, "Menu");
                if (window == null || title == null || buttons == null)
                    return;

                var column = (RectTransform)title.parent;
                var row = buttons.parent;
                if (FindDeep(root.transform, "Headline") == null)
                {
                    var headline = UiText("Headline", column, _ui.DisplayFont, 86f, Color.white);
                    ComicText(headline, false);
                    Height(headline, 96f);
                    headline.transform.SetSiblingIndex(title.GetSiblingIndex() + 1);

                    var goal = (GameObject)PrefabUtility.InstantiatePrefab(goalPart.gameObject, column);
                    goal.name = "NextGoal";
                    goal.transform.SetSiblingIndex(row.GetSiblingIndex());

                    if (column.parent is RectTransform panel && panel.sizeDelta.y > 0f)
                        panel.sizeDelta = new Vector2(panel.sizeDelta.x, 1000f);

                    var burstObject = Nest(burst, root.transform, "ComicBurst");
                    Place((RectTransform)burstObject.transform, new Vector2(0.5f, 0.62f), new Vector2(1000f, 430f));
                    burstObject.SetActive(false);

                    window.EditorSetupProgress(burstObject.GetComponent<ComicBurstView>(), headline, goal.GetComponent<UiLabelPlate>());
                }

                // Пустое место — над «Дальше», а кнопки всегда внизу окна: при коротких итогах они не висят в середине.
                if (FindDeep(root.transform, "Spacer") == null)
                {
                    var goalRow = FindDeep(root.transform, "NextGoal");
                    var spacer = UiRect("Spacer", column);
                    spacer.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1f;
                    spacer.SetSiblingIndex(goalRow != null ? goalRow.GetSiblingIndex() : row.GetSiblingIndex());
                }

                // Полоса опыта крупнее: это главное на экране итогов после счёта.
                var level = FindDeep(root.transform, "PlayerLevel");
                if (level != null)
                {
                    Height(level.GetComponent<RectTransform>(), 92f);
                    var caption = FindDeep(level, "Caption");
                    if (caption != null)
                    {
                        var captionText = caption.GetComponent<TMPro.TMP_Text>();
                        captionText.fontSizeMin = 18f;
                        captionText.fontSizeMax = 30f;
                    }
                }

                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>Карточка магазина: иконка главная, выбор — золотая рамка, а не бледная заливка поверх всего.</summary>
        private static void UpgradeShopCardPart()
        {
            var path = PartsFolder + "/ShopCard.prefab";
            if (IsLocked(path) || AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
                return;

            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var icon = FindDeep(root.transform, "Icon") as RectTransform;
                var selection = FindDeep(root.transform, "Selection");
                var name = FindDeep(root.transform, "Name") as RectTransform;
                var price = FindDeep(root.transform, "Price") as RectTransform;
                var state = FindDeep(root.transform, "State") as RectTransform;
                if (icon == null || selection == null || name == null || price == null || state == null || Mathf.Approximately(icon.sizeDelta.x, 128f))
                    return;

                Corner(icon, new Vector2(0.5f, 1f), new Vector2(128f, 128f), new Vector2(0f, -8f));
                Anchor(name, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 84f), new Vector2(-28f, 36f));
                Anchor(price, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 56f), new Vector2(-28f, 28f));
                Anchor(state, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 32f), new Vector2(-28f, 26f));
                state.GetComponent<TMPro.TMP_Text>().color = _ui.Palette.Text;

                // Рамка тонкая и под текстом: толстая закрывала «Есть» и «Выбрано».
                var frame = selection.GetComponent<Image>();
                frame.sprite = ComicSpriteAsset("UI_Plate");
                frame.type = Image.Type.Sliced;
                frame.fillCenter = false;
                frame.pixelsPerUnitMultiplier = 2.5f;
                frame.color = _ui.Palette.Gold;
                selection.SetAsFirstSibling();
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>Строка с фиксированной высотой не должна расти: горизонтальная раскладка сообщает гибкую высоту (кнопки итогов выросли на всё окно).</summary>
        private static bool FixStretchingRows(GameObject root)
        {
            var changed = false;
            foreach (var layout in root.GetComponentsInChildren<LayoutElement>(true))
            {
                if (layout.preferredHeight > 0f && layout.flexibleHeight < 0f && layout.GetComponent<HorizontalLayoutGroup>() != null)
                {
                    layout.flexibleHeight = 0f;
                    changed = true;
                }
            }

            return changed;
        }

        /// <summary>
        /// Табличка игрока в партии: аватар с рамкой игрока аккаунта на месте портрета (копия Parts/PlayerAvatar, скрыта —
        /// включает HudPlayerPanel.ShowOwnAvatar). Рамка выходит за табличку, как в меню. Повторный запуск ничего не меняет.
        /// </summary>
        private static void UpgradeHudPanelAvatar()
        {
            var path = PartsFolder + "/HudPlayerPanel.prefab";
            if (IsLocked(path) || AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
                return;

            var avatarPart = PlayerAvatarPart();
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var panel = root.GetComponent<HudPlayerPanel>();
                if (panel == null || root.transform.Find("Avatar") != null)
                    return;

                var avatar = (GameObject)PrefabUtility.InstantiatePrefab(avatarPart, root.transform);
                avatar.name = "Avatar";
                var rect = (RectTransform)avatar.transform;
                Corner(rect, new Vector2(0f, 0.5f), new Vector2(92f, 92f), new Vector2(16f, 0f));
                var layout = avatar.GetComponent<LayoutElement>();
                if (layout != null)
                    layout.ignoreLayout = true;
                // В партии аватар не кнопка: нажатие по табличке ничего не делает.
                var button = avatar.GetComponent<Button>();
                if (button != null)
                    button.enabled = false;
                var hit = avatar.GetComponent<Image>();
                if (hit != null)
                    hit.raycastTarget = false;
                avatar.SetActive(false);

                panel.EditorSetupAvatar(avatar.GetComponent<PlayerAvatarView>());
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>Портрет соперника в партии — в рамке комикса (у босса золотой, цвета в детали). Повторный запуск ничего не меняет.</summary>
        private static void UpgradeHudPortraitFrame()
        {
            var path = PartsFolder + "/HudPlayerPanel.prefab";
            if (IsLocked(path) || AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
                return;

            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var panel = root.GetComponent<HudPlayerPanel>();
                var portrait = root.transform.Find("Portrait") as RectTransform;
                if (panel == null || portrait == null || root.transform.Find("PortraitFrame") != null)
                    return;

                var frameRect = UiRect("PortraitFrame", root.transform);
                frameRect.anchorMin = portrait.anchorMin;
                frameRect.anchorMax = portrait.anchorMax;
                frameRect.pivot = portrait.pivot;
                frameRect.anchoredPosition = portrait.anchoredPosition - new Vector2(4f, 0f);
                frameRect.sizeDelta = portrait.sizeDelta + new Vector2(8f, 8f);
                frameRect.SetSiblingIndex(portrait.GetSiblingIndex() + 1);
                var frame = frameRect.gameObject.AddComponent<Image>();
                frame.sprite = ComicSpriteAsset("UI_Plate");
                frame.type = Image.Type.Sliced;
                frame.fillCenter = false;
                frame.pixelsPerUnitMultiplier = 2.2f;
                frame.raycastTarget = false;
                frameRect.gameObject.SetActive(false);

                panel.EditorSetupPortraitFrame(frame);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>
        /// Итоги: список строк (счёт, звёзды, достижения) сжимается и обрезается, если не влезает, — кнопки всегда
        /// остаются в окне. Повторный запуск ничего не меняет.
        /// </summary>
        private static void UpgradeResultsLines()
        {
            var path = Prefabs + "/UI/ResultsWindow.prefab";
            if (IsLocked(path) || AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
                return;

            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var lines = FindDeep(root.transform, "Lines") as RectTransform;
                if (lines == null || lines.GetComponent<RectMask2D>() != null)
                    return;

                lines.gameObject.AddComponent<RectMask2D>();
                var layout = lines.GetComponent<LayoutElement>() ?? lines.gameObject.AddComponent<LayoutElement>();
                layout.minHeight = 120f;
                layout.flexibleHeight = 0f;
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>
        /// Итоги: колонка ужимается целиком (UiFitHeight), если строк, значков и полосы опыта больше, чем влезает в панель
        /// (телефон 17.11: кнопки уходили под экран). Повторный запуск ничего не меняет.
        /// </summary>
        private static void UpgradeResultsFit()
        {
            var path = Prefabs + "/UI/ResultsWindow.prefab";
            if (IsLocked(path) || AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
                return;

            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var window = root.GetComponent<Zonk.UI.Windows.ResultsWindow>();
                var title = FindDeep(root.transform, "Title");
                if (window == null || title == null || title.parent.GetComponent<UiFitHeight>() != null)
                    return;

                var fit = title.parent.gameObject.AddComponent<UiFitHeight>();
                window.EditorSetupFit(fit);
                PrefabUtility.SaveAsPrefabAsset(root, path);
                Debug.Log("[Zonk] ResultsWindow: column fits panel height");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>
        /// Кошелёк значками: монета и молния перед числами вместо слов «Монеты:», «Энергия:» (Parts/Wallet, рисунки —
        /// Coin и Energy из zonk_ui.py). Повторный запуск ничего не меняет.
        /// </summary>
        private static void UpgradeWalletIcons()
        {
            var path = PartsFolder + "/Wallet.prefab";
            if (IsLocked(path) || AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
                return;

            var coinSprite = SpriteAt(Root + "/Art/Sprites/Coin.png");
            var energySprite = SpriteAt(Root + "/Art/Sprites/Energy.png");
            if (coinSprite == null || energySprite == null)
            {
                Debug.LogWarning("[Zonk] Wallet icons: нет Coin.png или Energy.png (Tools/Blender/zonk_ui.py)");
                return;
            }

            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var view = root.GetComponent<WalletView>();
                var coins = FindDeep(root.transform, "Coins");
                var energy = FindDeep(root.transform, "Energy");
                if (view == null || coins == null || energy == null || view.HasIcons)
                    return;

                var row = coins.parent.GetComponent<HorizontalLayoutGroup>();
                if (row != null)
                {
                    row.childForceExpandWidth = false;
                    row.spacing = 10f;
                    row.padding = new RectOffset(16, 18, 8, 8);
                }

                var coinIcon = WalletIcon("CoinIcon", coins, coinSprite);
                var energyIcon = WalletIcon("EnergyIcon", energy, energySprite);
                foreach (var label in new[] { coins, energy })
                {
                    var text = label.GetComponent<TMP_Text>();
                    text.alignment = TextAlignmentOptions.Left;
                    text.enableAutoSizing = true;
                    text.fontSizeMin = 18f;
                    text.fontSizeMax = 34f;
                    var element = label.GetComponent<LayoutElement>() ?? label.gameObject.AddComponent<LayoutElement>();
                    element.flexibleWidth = 1f;
                }

                // Число энергии чуть уже числа монет: «10/5» короче «15577».
                coins.GetComponent<LayoutElement>().flexibleWidth = 1.3f;
                view.EditorSetupIcons(coinIcon, energyIcon);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static Image WalletIcon(string name, Transform before, Sprite sprite)
        {
            var icon = UiRect(name, before.parent).gameObject.AddComponent<Image>();
            icon.sprite = sprite;
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            icon.transform.SetSiblingIndex(before.GetSiblingIndex());
            var element = icon.gameObject.AddComponent<LayoutElement>();
            element.minWidth = element.preferredWidth = 46f;
            element.flexibleWidth = 0f;
            return icon;
        }

        /// <summary>
        /// Нажатие кнопки — вдавливание с пружиной (UiPress): на детали Parts/Button (все копии получают сами) и на кнопках
        /// окон, собранных не из детали. Заблокированные префабы не трогаются. Повторный запуск ничего не меняет.
        /// </summary>
        private static void UpgradeButtonPress()
        {
            var partPath = PartsFolder + "/Button.prefab";
            AddPressTo(partPath, null);
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { Prefabs + "/UI" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (path != partPath)
                    AddPressTo(path, partPath);
            }
        }

        private static void AddPressTo(string path, string partPath)
        {
            if (IsLocked(path) || AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
                return;

            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var changed = false;
                foreach (var view in root.GetComponentsInChildren<UiButtonView>(true))
                {
                    if (view.GetComponent<UiPress>() != null)
                        continue;

                    // Копия детали Parts/Button получит компонент из самой детали.
                    if (partPath != null && PrefabUtility.IsPartOfPrefabInstance(view))
                    {
                        var source = PrefabUtility.GetCorrespondingObjectFromOriginalSource(view.gameObject);
                        if (source != null && AssetDatabase.GetAssetPath(source) == partPath)
                            continue;
                    }

                    view.gameObject.AddComponent<UiPress>();
                    changed = true;
                }

                if (changed)
                    PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>Кнопки меню со значками (Art/Sprites/Menu/Icon_&lt;кнопка&gt;.png из zonk_ui.py): значок слева, подпись правее.</summary>
        private static readonly string[] MenuIconButtons = { "EndlessRun", "Tower", "Shop", "Dice", "Quests", "HotSeat", "Leaderboards", "Settings" };

        /// <summary>Значки на кнопках меню. Повторный запуск ничего не меняет; кнопка без рисунка остаётся как была.</summary>
        private static void UpgradeMainMenuIcons()
        {
            var path = Prefabs + "/UI/MainMenuWindow.prefab";
            if (IsLocked(path) || AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
                return;

            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var changed = false;
                foreach (var name in MenuIconButtons)
                {
                    var button = FindDeep(root.transform, name);
                    var sprite = SpriteAt(Root + "/Art/Sprites/Menu/Icon_" + name + ".png");
                    if (button == null || sprite == null || button.Find("Icon") != null)
                        continue;

                    var icon = UiRect("Icon", button).gameObject.AddComponent<Image>();
                    icon.sprite = sprite;
                    icon.preserveAspect = true;
                    icon.raycastTarget = false;
                    var rect = icon.rectTransform;
                    rect.anchorMin = new Vector2(0f, 0.5f);
                    rect.anchorMax = new Vector2(0f, 0.5f);
                    rect.pivot = new Vector2(0f, 0.5f);
                    rect.sizeDelta = new Vector2(62f, 62f);
                    rect.anchoredPosition = new Vector2(16f, 2f);

                    var view = button.GetComponent<UiButtonView>();
                    if (view != null && view.Label != null)
                        view.Label.margin = new Vector4(70f, view.Label.margin.y, 6f, view.Label.margin.w);
                    changed = true;
                }

                if (changed)
                    PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>
        /// Выбранный талант: золотой обод поверх узла, а не золотая плашка под ним (просвечивала, белое название не читалось).
        /// Повторный запуск ничего не меняет.
        /// </summary>
        private static void UpgradeTalentSelection()
        {
            var path = PartsFolder + "/TalentNode.prefab";
            if (IsLocked(path) || AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
                return;

            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var selected = root.transform.Find("Selected") as RectTransform;
                var image = selected != null ? selected.GetComponent<Image>() : null;
                if (image == null || !image.fillCenter && selected.GetSiblingIndex() == root.transform.childCount - 1)
                    return;

                image.sprite = ComicSpriteAsset("UI_Plate");
                image.type = Image.Type.Sliced;
                image.fillCenter = false;
                image.pixelsPerUnitMultiplier = 2.2f;
                image.color = _ui.Palette.Gold;
                selected.offsetMin = new Vector2(-6f, -6f);
                selected.offsetMax = new Vector2(6f, 6f);
                selected.SetAsLastSibling();
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>
        /// Игра вдвоём: кнопка «Стакан» у каждого игрока под строкой скина (листает свои стаканы). Повторный запуск
        /// ничего не меняет.
        /// </summary>
        private static void UpgradeHotSeatCups()
        {
            var path = Prefabs + "/UI/HotSeatSetupWindow.prefab";
            if (IsLocked(path) || AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
                return;

            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var changed = false;
                foreach (var panel in root.GetComponentsInChildren<PlayerSetupPanel>(true))
                {
                    if (panel.HasCup)
                        continue;

                    var skin = FindDeep(panel.transform, "Skin");
                    if (skin == null)
                        continue;

                    // Строка скина (SkinRow) или сама кнопка скина — прямо в столбце панели.
                    var anchor = skin.parent != null && skin.parent.name == "SkinRow" ? skin.parent : skin;
                    var cup = ButtonView("Cup", anchor.parent, 24, _ui.Palette.ButtonMuted);
                    cup.transform.SetSiblingIndex(anchor.GetSiblingIndex() + 1);
                    Height(cup, 64);
                    panel.EditorSetupCup(cup);
                    EditorUtility.SetDirty(panel);
                    changed = true;
                }

                if (changed)
                    PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>
        /// Памятка комбинаций в партии: книжка правил (UiConfig.RulesIcon) внизу слева, правее «Фраз». Нажатие ставит
        /// партию на паузу и открывает правила. Повторный запуск ничего не меняет.
        /// </summary>
        private static void UpgradeHudRulesButton()
        {
            var path = Prefabs + "/UI/MatchHudWindow.prefab";
            if (IsLocked(path) || AssetDatabase.LoadAssetAtPath<GameObject>(path) == null || _ui.RulesIcon == null)
                return;

            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var window = root.GetComponent<Zonk.UI.Windows.MatchHudWindow>();
                if (window == null || window.HasRulesButton)
                    return;

                var rect = UiRect("Rules", root.transform);
                Corner(rect, new Vector2(0f, 0f), new Vector2(96f, 96f), new Vector2(300f, 20f));
                var image = rect.gameObject.AddComponent<Image>();
                image.sprite = _ui.RulesIcon;
                image.preserveAspect = true;
                var button = rect.gameObject.AddComponent<Button>();
                button.targetGraphic = image;
                rect.gameObject.AddComponent<UiPress>();
                window.EditorSetupRules(button);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>
        /// Серые прямоугольники без картинки (фоны списков, тело окна этажа, панели кампании и «Игры вдвоём», строки
        /// правил, поля ввода) — комиксовой табличкой UI_Plate с чернильным контуром, цвет прежний. Прогон 13.11: это
        /// главное, что выпадало из комикс-стиля. Не трогает затемнения (прозрачные), полоски прогресса (низкие),
        /// детали (вложенные префабы — у них свой вид) и заблокированные окна. Повторный запуск ничего не меняет.
        /// </summary>
        private static void UpgradePlainBackgrounds()
        {
            var plate = ComicSpriteAsset("UI_Plate");
            if (plate == null)
                return;

            var changedWindows = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { Prefabs + "/UI" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.Replace('\\', '/').StartsWith(PartsFolder + "/") || IsLocked(path))
                    continue;

                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    if (root.GetComponent<Zonk.UI.UiWindow>() == null)
                        continue;

                    var changed = 0;
                    foreach (var image in root.GetComponentsInChildren<Image>(true))
                    {
                        if (!IsPlainBackground(root, image))
                            continue;

                        image.sprite = plate;
                        image.type = Image.Type.Sliced;
                        image.pixelsPerUnitMultiplier = 1f;
                        // Прокрутка с почти прозрачным фоном (3% белого) — светлой вставкой панели, иначе табличка не видна.
                        if (image.color.a < 0.5f)
                            image.color = _ui.Palette.PanelLight;
                        changed++;
                    }

                    if (changed > 0)
                    {
                        PrefabUtility.SaveAsPrefabAsset(root, path);
                        changedWindows++;
                    }
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }

            if (changedWindows > 0)
                Debug.Log("[Zonk] Plain backgrounds → plates in " + changedWindows + " windows");
        }

        /// <summary>
        /// Профиль: золотисто-оранжевый «плюс» UI_Icon_PlusGold (zonk_ui.py) слева на вкладке «Таланты» — покачивается туда-сюда и слегка «дышит» (UiSway), виден, пока есть
        /// свободные очки (ProfileWindow.RefreshTalentsTab). Решение автора 13.11: не красный «!», а жёлтое и живое, крупнее.
        /// Повторный запуск ничего не меняет.
        /// </summary>
        private static void UpgradeProfileTalentsBadge()
        {
            var path = Prefabs + "/UI/ProfileWindow.prefab";
            var spritePath = Root + "/Art/Sprites/UI_Icon_PlusGold.png";
            var sprite = System.IO.File.Exists(spritePath) ? SpriteAt(spritePath) : null;
            if (IsLocked(path) || sprite == null || AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
                return;

            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var window = root.GetComponent<Zonk.UI.Windows.ProfileWindow>();
                var tab = window != null ? window.TalentsTabTransform : null;
                if (tab == null)
                    return;

                // Уже есть (первый вариант — золотая звезда): заменить картинку и анимацию на «плюс».
                if (window.HasTalentsBadge)
                {
                    var old = window.TalentsBadgeObject.GetComponent<Image>();
                    if (old == null || old.sprite == sprite)
                        return;
                    old.sprite = sprite;
                    ((RectTransform)old.transform).sizeDelta = new Vector2(56f, 56f);
                    var oldSway = old.GetComponent<UiSway>();
                    if (oldSway == null)
                        oldSway = old.gameObject.AddComponent<UiSway>();
                    oldSway.EditorSetup(14f, 0f, 0.07f, 0.7f, 0f);
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    return;
                }

                var badge = UiRect("TalentsBadge", tab);
                badge.anchorMin = badge.anchorMax = new Vector2(0f, 0.5f);
                badge.pivot = new Vector2(0.5f, 0.5f);
                badge.anchoredPosition = new Vector2(34f, 2f);
                badge.sizeDelta = new Vector2(56f, 56f);
                var image = badge.gameObject.AddComponent<Image>();
                image.sprite = sprite;
                image.preserveAspect = true;
                image.raycastTarget = false;
                // Покачивание ±14° и лёгкое «дыхание» 7%, неспешно: заметно, но не мельтешит.
                badge.gameObject.AddComponent<UiSway>().EditorSetup(14f, 0f, 0.07f, 0.7f, 0f);
                badge.gameObject.SetActive(false);
                window.EditorSetupTalentsBadge(badge.gameObject);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>
        /// Кампания: сведения о сопернике были мельче правила (автоподбор до 26, на снимке ~18 при 1080p), хотя у панели
        /// половина места пустая. Теперь 22…34. 07.12: у босса (правило, кости, награды) текст при 22 вылезал под кнопки наборов —
        /// нижняя граница 18, короткие описания по-прежнему крупные. Повторный запуск ничего не меняет.
        /// </summary>
        [MenuItem("Zonk/Setup/Fit Campaign Info Text")]
        public static void UpgradeCampaignInfoText()
        {
            var path = Prefabs + "/UI/CampaignWindow.prefab";
            if (IsLocked(path) || AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
                return;

            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var info = FindDeep(root.transform, "InfoText");
                var text = info != null ? info.GetComponent<TMP_Text>() : null;
                if (text == null || (text.fontSizeMax >= 34f && text.fontSizeMin <= 18f))
                    return;

                text.enableAutoSizing = true;
                text.fontSizeMin = 18f;
                text.fontSizeMax = Mathf.Max(text.fontSizeMax, 34f);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>
        /// Ряды «Мои кости» (кампания, «Игра вдвоём»): на каждой кнопке картинка кости (DieConfig.Icon) вместо слова
        /// «Обычная» ×6 (решение автора 13.11). Знак мастерства — в правом нижнем углу. Повторный запуск ничего не меняет.
        /// </summary>
        private static void UpgradeDiceLoadoutIcons()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { Prefabs + "/UI" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.Replace('\\', '/').StartsWith(PartsFolder + "/") || IsLocked(path))
                    continue;

                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var views = root.GetComponentsInChildren<DiceLoadoutView>(true);
                    var changed = false;
                    foreach (var view in views)
                    {
                        var slots = view.EditorSlots;
                        if (view.HasIcons || slots == null || slots.Length == 0)
                            continue;

                        var icons = new Image[slots.Length];
                        for (var i = 0; i < slots.Length; i++)
                        {
                            if (slots[i] == null)
                                continue;

                            var icon = UiRect("DieIcon", slots[i].transform);
                            icon.anchorMin = Vector2.zero;
                            icon.anchorMax = Vector2.one;
                            icon.offsetMin = new Vector2(6f, 8f);
                            icon.offsetMax = new Vector2(-6f, -4f);
                            var image = icon.gameObject.AddComponent<Image>();
                            image.preserveAspect = true;
                            image.raycastTarget = false;
                            icons[i] = image;

                            // Подпись (знак мастерства) — поверх картинки, в правом нижнем углу.
                            var label = slots[i].Label;
                            if (label != null)
                            {
                                icon.SetSiblingIndex(label.transform.GetSiblingIndex());
                                label.alignment = TextAlignmentOptions.BottomRight;
                                label.margin = new Vector4(0f, 0f, 10f, 6f);
                            }
                        }

                        view.EditorSetupIcons(icons);
                        changed = true;
                    }

                    if (changed)
                        PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }
        }

        private static bool IsPlainBackground(GameObject root, Image image)
        {
            if (image.sprite != null || image.gameObject == root || PrefabUtility.IsPartOfPrefabInstance(image))
                return false;
            // Прокручиваемые области (списки, тело окна этажа) — всегда, даже почти прозрачные: это и были серые поля.
            if (image.GetComponent<ScrollRect>() != null && image.color.a > 0.01f)
                return true;
            if (image.color.a < 0.85f)
                return false;

            // Затемнение окна: растянуто на весь корень.
            var rect = image.rectTransform;
            if (rect.parent == root.transform && rect.anchorMin == Vector2.zero && rect.anchorMax == Vector2.one)
                return false;

            var name = image.gameObject.name;
            if (name.Contains("Dim") || name.Contains("Shade") || name.Contains("Fill") || name.Contains("Bar") ||
                name.Contains("Glow") || name.Contains("Portrait") || name.Contains("Icon") || name.Contains("Track"))
                return false;

            // Прокручиваемые области и поля ввода — всегда; прочее — только крупные панели (полоски прогресса низкие).
            if (image.GetComponent<ScrollRect>() != null || image.GetComponent<TMP_InputField>() != null)
                return true;
            if (image.GetComponent<Mask>() != null || image.GetComponent<RectMask2D>() != null)
                return false;
            var size = rect.rect.size;
            return size.x >= 160f && size.y >= 50f;
        }

        /// <summary>
        /// Правила партии на столе (башня, забег, боссы): табличка у левого края под табличкой счёта, видна всю партию.
        /// Растёт по тексту вниз; без правил скрыта. Повторный запуск ничего не меняет.
        /// </summary>
        private static void UpgradeHudRulesStrip()
        {
            var path = Prefabs + "/UI/MatchHudWindow.prefab";
            if (IsLocked(path) || AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
                return;

            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var window = root.GetComponent<Zonk.UI.Windows.MatchHudWindow>();
                if (window == null || window.HasRulesStrip)
                    return;

                var plate = Nest(PlatePart(), root.transform, "RulesPlate");
                var rect = (RectTransform)plate.transform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
                // Ниже таблички счёта и таблички очков хода (−224 и её 96 по высоте).
                rect.anchoredPosition = new Vector2(24f, -340f);
                rect.sizeDelta = new Vector2(420f, 80f);
                var image = plate.GetComponent<Image>();
                if (image != null)
                    image.color = _ui.Palette.Panel;

                var layout = plate.AddComponent<VerticalLayoutGroup>();
                layout.padding = new RectOffset(24, 28, 12, 18);
                layout.childAlignment = TextAnchor.UpperLeft;
                layout.childControlWidth = true;
                layout.childControlHeight = true;
                layout.childForceExpandWidth = true;
                layout.childForceExpandHeight = false;
                var fitter = plate.AddComponent<ContentSizeFitter>();
                fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
                var group = plate.AddComponent<CanvasGroup>();
                group.blocksRaycasts = false;
                group.interactable = false;

                var text = UiText("RulesText", plate.transform, _ui.BoldFont, 24f, _ui.Palette.Text);
                text.alignment = TextAlignmentOptions.TopLeft;
                text.textWrappingMode = TextWrappingModes.Normal;

                window.EditorSetupRulesStrip(plate, text);
                plate.SetActive(false);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>
        /// Магазин: стрелки «‹ ›» по краям ленты вкладок — видно, что лента листается (крайняя вкладка обрезалась без
        /// подсказки). Повторный запуск ничего не меняет.
        /// </summary>
        private static void UpgradeShopTabArrows()
        {
            var path = Prefabs + "/UI/ShopWindow.prefab";
            if (IsLocked(path) || AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
                return;

            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var window = root.GetComponent<Zonk.UI.Windows.ShopWindow>();
                var strip = FindDeep(root.transform, "Tabs");
                if (window == null || strip == null || window.HasTabArrows || strip.GetComponent<ScrollRect>() == null)
                    return;

                var row = strip.parent;
                var left = ButtonView("TabsLeft", row, 30, _ui.Palette.Button);
                left.transform.SetSiblingIndex(strip.GetSiblingIndex());
                var right = ButtonView("TabsRight", row, 30, _ui.Palette.Button);
                right.transform.SetSiblingIndex(strip.GetSiblingIndex() + 1);
                foreach (var arrow in new[] { left, right })
                    Width(arrow, 64, 0);
                left.SetText("<");
                right.SetText(">");
                window.EditorSetupTabArrows(left, right);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>
        /// Итоги: «Удвоить за рекламу» — в ряду с «Меню» и «Ещё раз», а не отдельной строкой: при победе со значками
        /// и блоком «Дальше» она вылезала ниже панели. Повторный запуск ничего не меняет.
        /// </summary>
        private static void UpgradeResultsDoubleInRow()
        {
            var path = Prefabs + "/UI/ResultsWindow.prefab";
            if (IsLocked(path) || AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
                return;

            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var menu = FindDeep(root.transform, "Menu");
                var doubleReward = FindDeep(root.transform, "Double");
                if (menu == null || doubleReward == null || doubleReward.parent == menu.parent)
                    return;

                doubleReward.SetParent(menu.parent, false);
                doubleReward.SetAsLastSibling();
                var element = doubleReward.GetComponent<LayoutElement>();
                if (element != null)
                {
                    element.minHeight = element.preferredHeight = -1f;
                    element.flexibleWidth = 1.3f;
                }

                var view = doubleReward.GetComponent<UiButtonView>();
                if (view != null && view.Label != null)
                {
                    view.Label.enableAutoSizing = true;
                    view.Label.fontSizeMin = 16f;
                    view.Label.fontSizeMax = 28f;
                }

                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>
        /// Подпись плашки-взрыва на тёмной подложке («ТВОЙ ХОД!» сливалась с жёлтой и голубой плашкой). Подложка
        /// включается вместе с подписью (ComicBurstView). Повторный запуск ничего не меняет.
        /// </summary>
        private static void UpgradeBurstCaptionPlate()
        {
            var path = PartsFolder + "/ComicBurst.prefab";
            if (IsLocked(path) || AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
                return;

            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var view = root.GetComponent<ComicBurstView>();
                var caption = FindDeep(root.transform, "Caption") as RectTransform;
                if (view == null || caption == null || view.HasCaptionPlate)
                    return;

                var plate = UiRect("CaptionPlate", caption.parent);
                plate.SetSiblingIndex(caption.GetSiblingIndex());
                plate.anchorMin = caption.anchorMin;
                plate.anchorMax = caption.anchorMax;
                plate.offsetMin = new Vector2(-14f, -6f);
                plate.offsetMax = new Vector2(14f, 6f);
                var image = plate.gameObject.AddComponent<Image>();
                image.sprite = ComicSpriteAsset("UI_Plate");
                image.type = Image.Type.Sliced;
                image.color = new Color(Ink.r, Ink.g, Ink.b, 0.92f);
                image.raycastTarget = false;
                plate.gameObject.SetActive(false);

                // Текст поверх подложки — с отступами внутри неё.
                var text = caption.GetComponent<TMP_Text>();
                if (text != null)
                {
                    text.margin = new Vector4(10f, 2f, 10f, 2f);
                    text.color = Color.white;
                }

                view.EditorSetupCaptionPlate(plate.gameObject);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>
        /// Подпись на плашке-взрыве («Твой ход!», «+1000», награда за уровень): белая заглавными и крупнее — золотая 34
        /// терялась на голубой и оранжевой плашке. Повторный запуск ничего не меняет.
        /// </summary>
        private static void UpgradeBurstCaption()
        {
            var path = PartsFolder + "/ComicBurst.prefab";
            if (IsLocked(path) || AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
                return;

            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var caption = FindDeep(root.transform, "Caption");
                var text = caption != null ? caption.GetComponent<TMP_Text>() : null;
                if (text == null || text.fontSizeMax >= 60f)
                    return;

                text.color = Color.white;
                text.fontStyle |= FontStyles.UpperCase;
                text.enableAutoSizing = true;
                text.fontSizeMin = 24f;
                text.fontSizeMax = 60f;
                text.rectTransform.anchorMin = new Vector2(0.18f, 0.12f);
                text.rectTransform.anchorMax = new Vector2(0.82f, 0.33f);
                text.rectTransform.offsetMin = text.rectTransform.offsetMax = Vector2.zero;
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>Статус на карточке магазина («Есть», «Выбрано») жирный и крупнее: был мелкий и серый. Повторный запуск ничего не меняет.</summary>
        private static void UpgradeShopCardState()
        {
            var path = PartsFolder + "/ShopCard.prefab";
            if (IsLocked(path) || AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
                return;

            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var state = FindDeep(root.transform, "State") as RectTransform;
                var text = state != null ? state.GetComponent<TMP_Text>() : null;
                if (text == null || text.font == _ui.BoldFont)
                    return;

                text.font = _ui.BoldFont;
                text.fontSharedMaterial = _ui.BoldFont.material;
                text.enableAutoSizing = true;
                text.fontSizeMin = 16f;
                text.fontSizeMax = 24f;
                state.sizeDelta = new Vector2(state.sizeDelta.x, 30f);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>Меню: панель по высоте кнопок, 800 (было 860 и пустая полоса внизу). Повторный запуск ничего не меняет.</summary>
        private static void UpgradeMainMenuFit()
        {
            var path = Prefabs + "/UI/MainMenuWindow.prefab";
            if (IsLocked(path) || AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
                return;

            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var campaign = FindDeep(root.transform, "Campaign");
                if (campaign == null || FindDeep(root.transform, "MenuRow1") == null)
                    return;

                var panel = (RectTransform)campaign.parent.parent;
                // 860 — исходная (пустая полоса), 752 — первая подгонка (нижний ряд впритык к краю).
                if (!Mathf.Approximately(panel.sizeDelta.y, 860f) && !Mathf.Approximately(panel.sizeDelta.y, 752f))
                    return;

                panel.sizeDelta = new Vector2(panel.sizeDelta.x, 800f);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>
        /// Кампания: панель 960 в высоту, сверху кошелёк (до 88 от края) налезал на кнопку следующей главы. Панель ниже
        /// на 36: сверху 96, снизу 24. Повторный запуск ничего не меняет.
        /// </summary>
        private static void UpgradeCampaignBelowWallet()
        {
            var path = Prefabs + "/UI/CampaignWindow.prefab";
            if (IsLocked(path) || AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
                return;

            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var panel = root.transform.Find("Panel") as RectTransform;
                if (panel == null || root.transform.Find("Wallet") == null || !Mathf.Approximately(panel.anchoredPosition.y, 0f))
                    return;

                panel.anchoredPosition = new Vector2(panel.anchoredPosition.x, -36f);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>Значок заработанного в итогах: светлая табличка, картинка слева, название и награда. Переиспользуемая деталь.</summary>
        private static ResultBadgeView ResultBadgePart()
        {
            return Part("ResultBadge", () =>
            {
                var root = UiRect("ResultBadge", null);
                root.sizeDelta = new Vector2(430f, 84f);
                var image = root.gameObject.AddComponent<Image>();
                image.sprite = ComicSpriteAsset("UI_Plate");
                image.type = Image.Type.Sliced;
                image.color = Paper;
                image.raycastTarget = false;

                var icon = UiRect("Icon", root).gameObject.AddComponent<Image>();
                icon.preserveAspect = true;
                icon.raycastTarget = false;
                Corner(icon.rectTransform, new Vector2(0f, 0.5f), new Vector2(64f, 64f), new Vector2(12f, 2f));

                var title = UiText("Title", root, _ui.BoldFont, 24f, Ink);
                title.fontSharedMaterial = _ui.BoldFont.material;
                title.alignment = TextAlignmentOptions.Left;
                AutoSize(title, 14f, 24f);
                title.rectTransform.anchorMin = new Vector2(0f, 0.42f);
                title.rectTransform.anchorMax = new Vector2(1f, 1f);
                title.rectTransform.offsetMin = new Vector2(86f, 0f);
                title.rectTransform.offsetMax = new Vector2(-14f, -8f);

                var detail = UiText("Detail", root, _ui.Font, 20f, new Color(0.55f, 0.36f, 0.05f, 1f));
                detail.alignment = TextAlignmentOptions.Left;
                AutoSize(detail, 12f, 20f);
                detail.rectTransform.anchorMin = new Vector2(0f, 0f);
                detail.rectTransform.anchorMax = new Vector2(1f, 0.44f);
                detail.rectTransform.offsetMin = new Vector2(86f, 8f);
                detail.rectTransform.offsetMax = new Vector2(-14f, 0f);

                var view = root.gameObject.AddComponent<ResultBadgeView>();
                view.EditorSetup(icon, title, detail);
                return root.gameObject;
            }).GetComponent<ResultBadgeView>();
        }

        /// <summary>
        /// Итоги: сетка значков заработанного (2 в ряд) под строками счёта, шаблон — копия Parts/ResultBadge.
        /// Картинки значков — в UiConfig. Повторный запуск ничего не меняет.
        /// </summary>
        private static void UpgradeResultsBadges()
        {
            if (_ui != null && _ui.BadgeAchievement == null)
            {
                _ui.BadgeAchievement = SpriteAt(Root + "/Art/Sprites/Trophy.png");
                _ui.BadgeChest = SpriteAt(Root + "/Art/Sprites/Chest.png");
                _ui.BadgeQuest = SpriteAt(Root + "/Art/Sprites/UI_Icon_Check.png");
                _ui.BadgeMastery = _ui.DieFaces != null && _ui.DieFaces.Length > 5 ? _ui.DieFaces[5] : null;
                EditorUtility.SetDirty(_ui);
            }

            var path = Prefabs + "/UI/ResultsWindow.prefab";
            if (IsLocked(path) || AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
                return;

            var part = ResultBadgePart();
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var window = root.GetComponent<Zonk.UI.Windows.ResultsWindow>();
                var lines = FindDeep(root.transform, "Lines") as RectTransform;
                if (window == null || lines == null || FindDeep(root.transform, "Badges") != null)
                    return;

                var badges = UiRect("Badges", lines.parent);
                badges.SetSiblingIndex(lines.GetSiblingIndex() + 1);
                var grid = badges.gameObject.AddComponent<GridLayoutGroup>();
                grid.cellSize = new Vector2(430f, 84f);
                grid.spacing = new Vector2(14f, 12f);
                grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                grid.constraintCount = 2;
                grid.childAlignment = TextAnchor.UpperCenter;

                var template = (GameObject)PrefabUtility.InstantiatePrefab(part.gameObject, badges);
                template.name = "BadgeTemplate";
                template.SetActive(false);

                window.EditorSetupBadges(badges, template.GetComponent<ResultBadgeView>());
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>Только шаги партии, итогов и кошелька, без полного Apply Comic UI (из консоли или меню).</summary>
        [MenuItem("Zonk/Setup/Upgrade Match HUD and Results", priority = 5)]
        public static void UpgradeHudAndResultsMenu()
        {
            _ui = AssetDatabase.LoadAssetAtPath<Zonk.UI.UiConfig>(ConfigsFolder + "/Ui/UiConfig.asset");
            UpgradeHudPanelAvatar();
            UpgradeHudPortraitFrame();
            UpgradeResultsLines();
            UpgradeWalletIcons();
            UpgradeResultsBadges();
            UpgradeResultsFit();
            UpgradeCampaignBelowWallet();
            UpgradeButtonPress();
            UpgradeMainMenuFit();
            UpgradeMainMenuIcons();
            UpgradeShopCardState();
            UpgradeTalentSelection();
            UpgradeHotSeatCups();
            UpgradeBurstCaption();
            UpgradeHudRulesButton();
            UpgradeShopTabArrows();
            UpgradeResultsDoubleInRow();
            UpgradeBurstCaptionPlate();
            UpgradeHudRulesStrip();
            UpgradePlainBackgrounds();
            UpgradeCampaignInfoText();
            UpgradeProfileTalentsBadge();
            UpgradeDiceLoadoutIcons();
            UpgradeDiceLoadoutPlain();
            UpgradeDiceLoadoutTiles();
            UpgradeCampaignCards();
            UpgradeResultsCompact();
            AssetDatabase.SaveAssets();

            // Обычная кость без иконки: снять только её (принятые иконки остальных не трогаются).
            var standard = AssetDatabase.LoadAssetAtPath<Zonk.Configs.DieConfig>(ConfigsFolder + "/Dice/Die_standard.asset");
            if (standard != null && standard.Icon == null)
                BakeStandardDieIconMenu();
        }

        /// <summary>Табличка игрока: крупный счёт. Деталь генератор не пересоздаёт, поэтому правится здесь.</summary>
        private static void UpgradeHudPanelPart()
        {
            var path = PartsFolder + "/HudPlayerPanel.prefab";
            if (IsLocked(path) || AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
                return;

            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var score = FindDeep(root.transform, "Score");
                var playerName = FindDeep(root.transform, "Name");
                if (score == null || playerName == null || Mathf.Approximately(score.GetComponent<TMP_Text>().fontSize, 60f))
                    return;

                var scoreText = score.GetComponent<TMP_Text>();
                scoreText.fontSize = 60f;
                scoreText.font = _ui.DisplayFont;
                scoreText.fontSharedMaterial = _ui.DisplayMaterial;
                Height(scoreText, 66f);
                var nameText = playerName.GetComponent<TMP_Text>();
                nameText.fontSizeMax = 26f;
                Height(nameText, 34f);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>
        /// Партия: очки хода — на табличке под тем, кто ходит (верх экрана свободен для соперника и его аксессуаров),
        /// подсказка выше огня на кнопке, «Фразы» и «Сдаться» под палец.
        /// </summary>
        private static void UpgradeHudLayout()
        {
            var path = Prefabs + "/UI/MatchHudWindow.prefab";
            if (IsLocked(path) || AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
                return;

            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var window = root.GetComponent<Zonk.UI.Windows.MatchHudWindow>();
                var plate = root.transform.Find("TurnPlate") as RectTransform;
                if (window == null || plate == null)
                    return;

                // Ниже таблички счёта: огонь над очками хода её не закрывает.
                var turnOffset = new Vector2(24f, -224f);
                Corner(plate, new Vector2(0f, 1f), new Vector2(300f, 96f), turnOffset);

                if (root.transform.Find("Turn") is RectTransform turn)
                {
                    turn.SetParent(plate, false);
                    turn.anchorMin = Vector2.zero;
                    turn.anchorMax = Vector2.one;
                    turn.pivot = new Vector2(0.5f, 0.5f);
                    turn.offsetMin = new Vector2(14f, 12f);
                    turn.offsetMax = new Vector2(-18f, -8f);
                    var turnText = turn.GetComponent<TMP_Text>();
                    turnText.enableAutoSizing = true;
                    turnText.fontSizeMin = 18f;
                    turnText.fontSizeMax = 52f;
                }

                // Подсказка на подложке, подложка растёт по тексту.
                GameObject hintPlate = null;
                var existingPlate = root.transform.Find("HintPlate");
                if (existingPlate != null)
                    hintPlate = existingPlate.gameObject;
                else if (root.transform.Find("Hint") is RectTransform hint)
                {
                    hintPlate = Nest(PlatePart(), root.transform, "HintPlate");
                    var hintRect = (RectTransform)hintPlate.transform;
                    hintRect.anchorMin = hintRect.anchorMax = hintRect.pivot = new Vector2(0.5f, 0f);
                    hintRect.anchoredPosition = new Vector2(0f, 198f);
                    hintPlate.transform.SetSiblingIndex(hint.GetSiblingIndex());
                    FitPlateToText(hintPlate);

                    hint.SetParent(hintRect, false);
                    var hintText = hint.GetComponent<TMP_Text>();
                    hintText.enableAutoSizing = false;
                    hintText.fontSize = 30f;
                    hintText.textWrappingMode = TextWrappingModes.NoWrap;
                    hintText.outlineWidth = 0f;
                    hintText.font = _ui.BoldFont;
                    hintText.fontSharedMaterial = _ui.BoldFont.material;
                }

                window.EditorSetupHudLayout(hintPlate, turnOffset);

                if (root.transform.Find("Surrender") is RectTransform surrender)
                    Corner(surrender, new Vector2(1f, 0f), new Vector2(260f, 88f), new Vector2(-24f, 24f));
                if (root.transform.Find("Phrases") is RectTransform phrases)
                    Corner(phrases, new Vector2(0f, 0f), new Vector2(260f, 88f), new Vector2(24f, 24f));

                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>Меню под палец: шире, большая главная кнопка, остальное парами. Ссылки окна на кнопки не меняются.</summary>
        private static void UpgradeMainMenu()
        {
            var path = Prefabs + "/UI/MainMenuWindow.prefab";
            if (IsLocked(path) || AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
                return;

            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var campaign = FindDeep(root.transform, "Campaign");
                if (campaign == null || FindDeep(root.transform, "MenuRow1") != null)
                    return;

                var column = (RectTransform)campaign.parent;
                Corner((RectTransform)column.parent, new Vector2(0f, 0.5f), new Vector2(780f, 860f), new Vector2(48f, -30f));

                var title = FindDeep(root.transform, "Title");
                if (title != null)
                {
                    var titleText = title.GetComponent<TMP_Text>();
                    Height(titleText, 110f);
                    // Справа значок правил: заголовок на него не наезжает.
                    titleText.margin = new Vector4(0f, 0f, 110f, 0f);
                    titleText.enableAutoSizing = true;
                    titleText.fontSizeMin = 30f;
                    titleText.fontSizeMax = 64f;
                }

                var main = campaign.GetComponent<UiButtonView>();
                Height(main, 132f);
                if (main.Label != null)
                {
                    main.Label.enableAutoSizing = true;
                    main.Label.fontSizeMax = 60f;
                    main.Label.fontSharedMaterial = _ui.DisplayMaterial;
                }

                var pairs = new[]
                {
                    new[] { "EndlessRun", "Tower" },
                    new[] { "Shop", "Dice" },
                    new[] { "Quests", "HotSeat" },
                    new[] { "Leaderboards", "Settings" },
                };
                for (var i = 0; i < pairs.Length; i++)
                {
                    var row = Row(column, 14f);
                    row.name = "MenuRow" + (i + 1);
                    Height(row, 102f);
                    foreach (var name in pairs[i])
                    {
                        var button = FindDeep(root.transform, name);
                        if (button == null)
                            continue;

                        button.SetParent(row, false);
                        var view = button.GetComponent<UiButtonView>();
                        if (view != null && view.Label != null)
                        {
                            view.Label.enableAutoSizing = true;
                            view.Label.fontSizeMin = 20f;
                            view.Label.fontSizeMax = 38f;
                        }
                    }
                }

                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }
}
