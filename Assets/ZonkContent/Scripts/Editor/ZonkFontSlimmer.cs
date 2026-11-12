using TMPro;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Zonk.Editor
{
    /// <summary>
    /// Перед сборкой очищает динамические шрифты игры полностью: глифы, атлас и таблицы кернинга. Стандартная очистка TMP
    /// перед сборкой (Clear Dynamic Data On Build) убирает глифы и атлас, но оставляет пары кернинга, накопленные в редакторе:
    /// у FiraSans их было 30 тыс. (13,7 МБ YAML), у Rubik — 6 и 3 тыс. В игре кернинг для нужных букв достраивается сам
    /// (Get Font Features At Runtime). Меню Zonk/Setup/Slim Fonts — то же вручную (после него шрифты в git легче).
    /// </summary>
    public sealed class ZonkFontSlimmer : IPreprocessBuildWithReport
    {
        private const string FontsFolder = "Assets/ZonkContent/Art/Fonts";

        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            Slim(false);
        }

        [MenuItem("Zonk/Setup/Slim Fonts", priority = 30)]
        public static void SlimMenu()
        {
            Slim(true);
        }

        private static void Slim(bool log)
        {
            var count = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:TMP_FontAsset", new[] { FontsFolder }))
            {
                var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(guid));
                if (font == null || font.atlasPopulationMode != AtlasPopulationMode.Dynamic)
                    continue;

                font.ClearFontAssetData(true);
                EditorUtility.SetDirty(font);
                count++;
            }

            AssetDatabase.SaveAssets();
            if (log)
                Debug.Log($"[Zonk] Fonts slimmed (glyphs, atlas, kerning): {count}");
        }
    }
}
