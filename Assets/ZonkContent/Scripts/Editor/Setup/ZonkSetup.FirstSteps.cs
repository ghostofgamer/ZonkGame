using UnityEditor;
using UnityEngine;
using Zonk.UI.Views;
using Zonk.UI.Windows;

namespace Zonk.Editor.Setup
{
    public static partial class ZonkSetup
    {
        /// <summary>
        /// Первые шаги (04.12): значок «!» заданий качается и «дышит» (UiSway), такие же значки — на «Кампании»,
        /// «Моих костях» и «Магазине» (MainMenuWindow.SetAttention). Значки — копии значка заданий: тот же вид и место
        /// у правого края кнопки. Все поля пишутся одним SerializedObject. Повторный запуск ничего не меняет.
        /// </summary>
        private static void UpgradeMenuAttention()
        {
            var path = Prefabs + "/UI/MainMenuWindow.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null || SkipIfLocked(path))
                return;

            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var window = root.GetComponent<MainMenuWindow>();
                var source = window != null ? window.EditorQuestsBadge : null;
                if (source == null)
                    return;

                var changed = false;
                if (source.GetComponent<UiSway>() == null)
                {
                    // Покачивание ±10° и «дыхание» 12%: заметно издалека, но не мельтешит.
                    source.AddComponent<UiSway>().EditorSetup(10f, 0f, 0.12f, 1.1f, 0f);
                    changed = true;
                }

                var serialized = new SerializedObject(window);
                changed |= AddAttentionBadge(serialized, "_campaignBadge", "_campaign", source, 0.33f);
                changed |= AddAttentionBadge(serialized, "_diceBadge", "_dice", source, 0.66f);
                changed |= AddAttentionBadge(serialized, "_shopBadge", "_shop", source, 0.5f);
                if (!changed)
                    return;

                serialized.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, path);
                Debug.Log("[Zonk] MainMenuWindow: first steps badges added");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>Копия значка заданий на кнопке buttonField, если поле значка пустое. phase — сдвиг качания, чтобы значки не шли в такт.</summary>
        private static bool AddAttentionBadge(SerializedObject serialized, string badgeField, string buttonField, GameObject source, float phase)
        {
            var badge = serialized.FindProperty(badgeField);
            var button = serialized.FindProperty(buttonField);
            if (badge == null || button == null || badge.objectReferenceValue != null || !(button.objectReferenceValue is UiButtonView view))
                return false;

            var copy = Object.Instantiate(source, view.transform, false);
            copy.name = "Badge";
            copy.SetActive(false);
            var sway = copy.GetComponent<UiSway>();
            if (sway != null)
                sway.EditorSetup(10f, 0f, 0.12f, 1.1f, phase);
            badge.objectReferenceValue = copy;
            return true;
        }

        /// <summary>
        /// Пороги шагов обучения по ходу главы 1 (07.12): сколько соперников кампании побеждено (обучение засчитывает Витю).
        /// Звёзды — после первой победы в кампании, энергия — со второй, ставка — с третьей. Опытным игрокам после обновления
        /// не объясняем (верхний порог). Босс, сундук и новая глава — без порога: случаются один раз сами.
        /// </summary>
        private static void TutorialWins(Zonk.Configs.TutorialStep step)
        {
            // Шаги главы объясняют, а не только ведут: текст остаётся вместе со стрелкой.
            step.KeepText = step.Trigger >= Zonk.Configs.TutorialTrigger.RulesBook;
            switch (step.Trigger)
            {
                case Zonk.Configs.TutorialTrigger.RulesBook: step.MaxWins = 2; break;
                case Zonk.Configs.TutorialTrigger.CampaignStars: step.MinWins = 2; step.MaxWins = 4; break;
                case Zonk.Configs.TutorialTrigger.CampaignEnergy: step.MinWins = 2; step.MaxWins = 5; break;
                case Zonk.Configs.TutorialTrigger.CampaignStake: step.MinWins = 3; step.MaxWins = 6; break;
                case Zonk.Configs.TutorialTrigger.ChapterNext: step.MaxWins = 6; break;
            }
        }
    }
}
