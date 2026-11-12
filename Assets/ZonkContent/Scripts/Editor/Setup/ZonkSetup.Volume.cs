using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Zonk.UI;
using Zonk.UI.Views;

namespace Zonk.Editor.Setup
{
    /// <summary>
    /// Ползунок громкости в стиле комикса (деталь Parts/VolumeSlider): слева значок (динамик, нота), справа сверху
    /// подпись и проценты, снизу жёлоб с золотой заливкой и ручкой-костью. Рисунки — zonk_ui.py (volume_slider).
    /// Стоит в окнах настроек и паузы: «Звуки» и «Музыка». Выключателей нет: ползунок в 0 — выключено.
    /// Деталь создаётся один раз; правки префаба руками не затираются.
    /// </summary>
    public static partial class ZonkSetup
    {
        public const float VolumeRowHeight = 144f;
        private const float VolumeIconSize = 88f;
        private const float VolumeTrackHeight = 64f;
        private const float VolumeKnobSize = 88f;
        private const float VolumeLabelGap = 28f;

        /// <summary>Высота панели паузы: заголовок, «Продолжить», два ползунка, правила, выход, сдаться.</summary>
        public const float PausePanelHeight = 860f;

        /// <summary>Метка новой детали: у первой версии (без значка, простые прямоугольники) её нет.</summary>
        private const string VolumeIconName = "Icon";

        private static readonly string[] VolumeSprites =
        {
            "UI_Slider_Track", "UI_Slider_Fill", "UI_Slider_Knob", "UI_Icon_Sound", "UI_Icon_Music",
        };

        /// <summary>
        /// Импорт рисунков ползунка. Нарисованы вдвое крупнее экрана (Pixels Per Unit 200): после сжатия чётко.
        /// Жёлоб — 9-slice 64 слева и справа (на экране 32), заливка — Filled.
        /// </summary>
        private static void ImportVolumeSprites()
        {
            ComicSprite("UI_Slider_Track", new Vector4(64, 0, 64, 0), 200f, 1024);
            ComicSprite("UI_Slider_Fill", 0, 200f, 1024);
            ComicSprite("UI_Slider_Knob", 0, 200f, 256);
            ComicSprite("UI_Icon_Sound", 0, 200f, 256);
            ComicSprite("UI_Icon_Music", 0, 200f, 256);
        }

        private static bool VolumeSpritesReady()
        {
            foreach (var name in VolumeSprites)
            {
                if (ComicSpriteAsset(name) == null)
                    return false;
            }

            return true;
        }

        private static GameObject VolumeSliderPart()
        {
            return Part("VolumeSlider", () =>
            {
                if (!VolumeSpritesReady())
                    ImportVolumeSprites();

                var root = UiRect("VolumeSlider", null);
                root.sizeDelta = new Vector2(576f, VolumeRowHeight);

                var icon = UiRect(VolumeIconName, root).gameObject.AddComponent<Image>();
                icon.sprite = ComicSpriteAsset("UI_Icon_Sound");
                icon.preserveAspect = true;
                icon.raycastTarget = false;
                Corner(icon.rectTransform, new Vector2(0f, 0.5f), new Vector2(VolumeIconSize, VolumeIconSize), Vector2.zero);

                // Справа от значка: сверху подпись и проценты, снизу ползунок.
                var body = UiRect("Body", root);
                body.anchorMin = Vector2.zero;
                body.anchorMax = Vector2.one;
                body.offsetMin = new Vector2(VolumeIconSize + 16f, 0f);
                body.offsetMax = Vector2.zero;

                var label = Text("Label", body, _ui.BoldFont, 32, _ui.Palette.Text);
                label.alignment = TextAlignmentOptions.BottomLeft;
                AutoSize(label, 18, 32);
                label.textWrappingMode = TextWrappingModes.NoWrap;
                TopStrip(label.rectTransform, 0f, 0.72f);

                var value = Text("Value", body, _ui.BoldFont, 30, _ui.Palette.Gold);
                value.alignment = TextAlignmentOptions.BottomRight;
                AutoSize(value, 18, 30);
                value.textWrappingMode = TextWrappingModes.NoWrap;
                TopStrip(value.rectTransform, 0.72f, 1f);
                value.rectTransform.offsetMax = new Vector2(-8f, 0f);

                // Ползунок: прозрачная подложка на всю его высоту — попасть пальцем легко.
                var sliderRect = UiRect("Slider", body);
                sliderRect.anchorMin = new Vector2(0f, 0f);
                sliderRect.anchorMax = new Vector2(1f, 0f);
                sliderRect.pivot = new Vector2(0.5f, 0f);
                sliderRect.anchoredPosition = Vector2.zero;
                sliderRect.sizeDelta = new Vector2(0f, VolumeTrackHeight);
                var hit = sliderRect.gameObject.AddComponent<Image>();
                hit.color = new Color(0f, 0f, 0f, 0f);

                var track = UiRect("Track", sliderRect).gameObject.AddComponent<Image>();
                track.sprite = ComicSpriteAsset("UI_Slider_Track");
                track.type = Image.Type.Sliced;
                track.color = new Color(0.36f, 0.26f, 0.18f, 1f);
                track.raycastTarget = false;
                Stretch(track.rectTransform);

                // Заливка — на всю длину жёлоба, Image Filled: долю до середины ручки ставит VolumeSliderView.
                var fill = UiRect("Fill", sliderRect).gameObject.AddComponent<Image>();
                SetupVolumeFill(fill);

                // Ручка-кость не выходит за жёлоб: область ручки уже на полручки с каждой стороны.
                var handleArea = UiRect("Handle Slide Area", sliderRect);
                Stretch(handleArea);
                handleArea.offsetMin = new Vector2(VolumeKnobSize * 0.5f, 0f);
                handleArea.offsetMax = new Vector2(-VolumeKnobSize * 0.5f, 0f);
                var knob = UiRect("Knob", handleArea).gameObject.AddComponent<Image>();
                knob.sprite = ComicSpriteAsset("UI_Slider_Knob");
                knob.preserveAspect = true;
                knob.rectTransform.anchorMin = new Vector2(0f, 0.5f);
                knob.rectTransform.anchorMax = new Vector2(0f, 0.5f);
                knob.rectTransform.sizeDelta = new Vector2(VolumeKnobSize, VolumeKnobSize);
                knob.rectTransform.anchoredPosition = new Vector2(2f, 6f);   // тень кости справа снизу: центр грани — над жёлобом

                var slider = sliderRect.gameObject.AddComponent<Slider>();
                slider.fillRect = null;
                slider.handleRect = knob.rectTransform;
                slider.targetGraphic = knob;
                slider.transition = Selectable.Transition.ColorTint;
                var colors = slider.colors;
                colors.highlightedColor = Color.white;
                colors.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
                slider.colors = colors;
                slider.navigation = new Navigation { mode = Navigation.Mode.None };
                slider.direction = Slider.Direction.LeftToRight;
                slider.minValue = 0f;
                slider.maxValue = 1f;
                slider.value = 1f;

                // Компонент — на объекте ползунка: отпускание пальца приходит туда, где нажали.
                var view = sliderRect.gameObject.AddComponent<VolumeSliderView>();
                view.EditorSetup(slider, label, value, icon, fill);
                return root.gameObject;
            });
        }

        private static void SetupVolumeFill(Image fill)
        {
            fill.sprite = ComicSpriteAsset("UI_Slider_Fill");
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillOrigin = (int)Image.OriginHorizontal.Left;
            fill.fillAmount = 1f;
            fill.color = _ui.Palette.Gold;
            fill.raycastTarget = false;
            Stretch(fill.rectTransform);
        }

        /// <summary>
        /// Деталь со старой заливкой (её тянул Slider через fillRect, край заливки уезжал от ручки): заливка — Image Filled
        /// на весь жёлоб, Slider её больше не двигает. Один раз: у новой детали заливка уже Filled.
        /// </summary>
        private static void UpgradeVolumeFill()
        {
            var path = PartsFolder + "/VolumeSlider.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null || SkipIfLocked(path))
                return;

            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var view = root.GetComponentInChildren<VolumeSliderView>(true);
                var fillTransform = FindDeep(root.transform, "Fill");
                var fill = fillTransform != null ? fillTransform.GetComponent<Image>() : null;
                if (view == null || fill == null || fill.type == Image.Type.Filled)
                    return;

                var slider = view.Slider;
                var track = FindDeep(root.transform, "Track");
                var area = fill.transform.parent;
                fill.transform.SetParent(slider.transform, false);
                fill.transform.SetSiblingIndex(track != null ? track.GetSiblingIndex() + 1 : 0);
                if (area != null && area != slider.transform && area.name == "Fill Area")
                    Object.DestroyImmediate(area.gameObject);
                SetupVolumeFill(fill);
                slider.fillRect = null;

                var fields = new SerializedObject(view);
                fields.FindProperty("_fill").objectReferenceValue = fill;
                fields.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(slider);
                PrefabUtility.SaveAsPrefabAsset(root, path);
                Debug.Log("[Zonk] Parts/VolumeSlider: fill is Image Filled");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>Полоса над ползунком (подпись или проценты): от left до right по ширине, высота — строка минус ползунок.</summary>
        private static void TopStrip(RectTransform rect, float left, float right)
        {
            rect.anchorMin = new Vector2(left, 1f);
            rect.anchorMax = new Vector2(right, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = Vector2.zero;
            // Зазор над жёлобом: ручка-кость выше жёлоба и не должна заходить на подпись и проценты.
            rect.sizeDelta = new Vector2(0f, VolumeRowHeight - VolumeTrackHeight - VolumeLabelGap);
        }

        /// <summary>Копия Parts/VolumeSlider в столбце окна со своим значком (переопределение в копии).</summary>
        private static VolumeSliderView VolumeRow(string name, Transform parent, string iconSprite)
        {
            var row = Nest(VolumeSliderPart(), parent, name);
            Height(row.transform, VolumeRowHeight);
            var view = row.GetComponentInChildren<VolumeSliderView>(true);
            if (view != null && view.Icon != null)
                view.Icon.sprite = ComicSpriteAsset(iconSprite);
            return view;
        }

        // ---------- Переход готовых окон на ползунки ----------

        /// <summary>Только ползунки громкости: без полного Build Everything.</summary>
        [MenuItem("Zonk/Setup/Volume Sliders", priority = 9)]
        public static void UpgradeVolumeSlidersMenu()
        {
            if (_ui == null)
                _ui = AssetDatabase.LoadAssetAtPath<UiConfig>(ConfigsFolder + "/Ui/UiConfig.asset");
            if (_ui == null)
            {
                Debug.LogError("[Zonk] UiConfig not found: run Zonk/Setup/Build Everything");
                return;
            }

            UpgradeVolumeSliders();
            // Шрифт комикса подписям детали (в Build Everything это делает ApplyComicSkin).
            SkinPrefab(PartsFolder + "/VolumeSlider.prefab", ComicColorMap());
            AssetDatabase.SaveAssets();
        }

        private static readonly string[] VolumeWindows = { "SettingsWindow", "PauseWindow" };

        /// <summary>
        /// Окна настроек и паузы: кнопки «Звук/Музыка: вкл/выкл» и ползунки первой версии убираются, на их место —
        /// два комиксовых ползунка (звуки и музыка). Деталь первой версии (без значка) пересоздаётся. Повторно ничего
        /// не делает: у окна оба ползунка новой детали и нет старых строк.
        /// </summary>
        private static void UpgradeVolumeSliders()
        {
            ImportVolumeSprites();
            var part = AssetDatabase.LoadAssetAtPath<GameObject>(PartsFolder + "/VolumeSlider.prefab");
            var oldPart = part != null && IsOldVolumePart(part);

            var places = new Dictionary<string, int>();
            foreach (var name in VolumeWindows)
            {
                var index = RemoveOldSoundRows(name, oldPart);
                if (index >= 0)
                    places[name] = index;
            }

            if (oldPart)
            {
                AssetDatabase.DeleteAsset(PartsFolder + "/VolumeSlider.prefab");
                Debug.Log("[Zonk] Parts/VolumeSlider: comic version");
            }

            foreach (var pair in places)
                InsertVolumeRows(pair.Key, pair.Value);

            UpgradeVolumeFill();
        }

        /// <summary>
        /// Деталь прошлой версии — пересоздать: без значка (первая), со старым размером значка или ручки (вторая,
        /// мелкая и мутная). Ручные правки в детали этим теряются — пока деталь новая, это допустимо.
        /// </summary>
        private static bool IsOldVolumePart(GameObject part)
        {
            var icon = part.transform.Find(VolumeIconName) as RectTransform;
            if (icon == null || !Mathf.Approximately(icon.sizeDelta.x, VolumeIconSize) ||
                !Mathf.Approximately(((RectTransform)part.transform).sizeDelta.y, VolumeRowHeight))
                return true;

            var view = part.GetComponentInChildren<VolumeSliderView>(true);
            var knob = view != null && view.Slider != null ? view.Slider.handleRect : null;
            return knob == null || !Mathf.Approximately(knob.sizeDelta.x, VolumeKnobSize);
        }

        /// <summary>Убрать старые строки звука; вернуть место (номер в столбце) для ползунков или −1 (менять нечего).</summary>
        private static int RemoveOldSoundRows(string window, bool oldPart)
        {
            var path = Prefabs + "/UI/" + window + ".prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null || SkipIfLocked(path))
                return -1;

            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var component = root.GetComponent<UiWindow>();
                if (component == null)
                    return -1;

                var fields = new SerializedObject(component);
                var soundField = fields.FindProperty("_soundVolume");
                var musicField = fields.FindProperty("_musicVolume");
                var bound = soundField != null && soundField.objectReferenceValue != null &&
                            musicField != null && musicField.objectReferenceValue != null;

                // Кнопки-выключатели убираются всегда; свои ползунки — если это первая версия или привязан не один.
                var rows = new List<Transform>();
                AddRow(root.transform, "Sound", rows);
                AddRow(root.transform, "Music", rows);
                if (oldPart || !bound)
                {
                    AddRow(root.transform, "SoundVolume", rows);
                    AddRow(root.transform, "MusicVolume", rows);
                }

                if (rows.Count == 0 && bound)
                    return -1;

                var index = -1;
                foreach (var row in rows)
                {
                    if (index < 0 || row.GetSiblingIndex() < index)
                        index = row.GetSiblingIndex();
                }

                if (index < 0)
                    index = DefaultVolumeIndex(root.transform);

                foreach (var row in rows)
                    Object.DestroyImmediate(row.gameObject);

                PrefabUtility.SaveAsPrefabAsset(root, path);
                return index;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void AddRow(Transform root, string name, List<Transform> rows)
        {
            var row = FindDeep(root, name);
            if (row != null && !rows.Contains(row))
                rows.Add(row);
        }

        /// <summary>Нет старых строк: ползунки под «Продолжить» (пауза) или под языком (настройки).</summary>
        private static int DefaultVolumeIndex(Transform root)
        {
            var anchor = FindDeep(root, "Resume");
            if (anchor == null)
                anchor = FindDeep(root, "Language");
            if (anchor == null)
                anchor = FindDeep(root, "Title");
            return anchor != null ? anchor.GetSiblingIndex() + 1 : 0;
        }

        private static void InsertVolumeRows(string window, int index)
        {
            var path = Prefabs + "/UI/" + window + ".prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var title = FindDeep(root.transform, "Title");
                var column = title != null ? title.parent : null;
                var component = root.GetComponent<UiWindow>();
                if (column == null || component == null)
                    return;

                var sound = VolumeRow("SoundVolume", column, "UI_Icon_Sound");
                var soundRow = sound.transform.parent.parent;   // Slider -> Body -> копия детали
                soundRow.SetSiblingIndex(Mathf.Clamp(index, 0, column.childCount - 1));
                var music = VolumeRow("MusicVolume", column, "UI_Icon_Music");
                music.transform.parent.parent.SetSiblingIndex(soundRow.GetSiblingIndex() + 1);

                var fields = new SerializedObject(component);
                fields.FindProperty("_soundVolume").objectReferenceValue = sound;
                fields.FindProperty("_musicVolume").objectReferenceValue = music;
                fields.ApplyModifiedPropertiesWithoutUndo();

                // Пауза — панель постоянной высоты: ползунки выше кнопок (в пределах 1000 по правилам вёрстки).
                if (window == "PauseWindow" && column.parent is RectTransform panel && panel.sizeDelta.y > 0f &&
                    panel.sizeDelta.y < PausePanelHeight)
                    panel.sizeDelta = new Vector2(panel.sizeDelta.x, PausePanelHeight);

                PrefabUtility.SaveAsPrefabAsset(root, path);
                Debug.Log("[Zonk] " + window + ": volume sliders (sound, music)");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }
}
