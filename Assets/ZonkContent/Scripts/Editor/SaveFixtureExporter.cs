using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Zonk.Configs;

namespace Zonk.Editor
{
    /// <summary>
    /// Снимок выпуска для теста совместимости (SaveCompatibilityTests): сохранение игрока из редактора и список всех ID контента.
    /// Запускать в день каждого выпуска (меню Zonk/Saves/Export Release Fixture или CLI ExportCli), файлы — в git.
    /// Тест потом проверяет, что любое будущее обновление читает сохранение этого выпуска без потерь и не теряет ни одного ID.
    /// Сохранение берётся из заглушки площадки (PlayerPrefs редактора): сначала поиграть в редакторе, чтобы разделы были заполнены.
    /// </summary>
    public static class SaveFixtureExporter
    {
        public const string Folder = "Assets/ZonkContent/Scripts/Tests/Saves";

        // Ключ StubCloudSaveService (Base.Platform.Stub): сохранение редактора.
        private const string StubSaveKey = "base.stub.save";

        [MenuItem("Zonk/Saves/Export Release Fixture", priority = 40)]
        public static void ExportMenu()
        {
            Export();
        }

        /// <summary>Unity -batchmode -quit -projectPath . -executeMethod Zonk.Editor.SaveFixtureExporter.ExportCli</summary>
        public static void ExportCli()
        {
            if (!Export())
                EditorApplication.Exit(1);
        }

        private static bool Export()
        {
            var version = PlayerSettings.bundleVersion;
            var save = PlayerPrefs.GetString(StubSaveKey, string.Empty);
            if (string.IsNullOrEmpty(save))
            {
                Debug.LogError("[Saves] No editor save (PlayerPrefs '" + StubSaveKey + "'): play in the editor first");
                return false;
            }

            var guid = AssetDatabase.FindAssets("t:" + nameof(ContentDatabase)).FirstOrDefault();
            var database = guid != null ? AssetDatabase.LoadAssetAtPath<ContentDatabase>(AssetDatabase.GUIDToAssetPath(guid)) : null;
            if (database == null)
            {
                Debug.LogError("[Saves] ContentDatabase not found: run Zonk/Setup/Build Everything");
                return false;
            }

            var ids = database.Items.Where(i => i != null && !string.IsNullOrEmpty(i.Id)).Select(i => i.Id).Distinct().OrderBy(i => i);

            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, "save_" + version + ".json"), save);
            File.WriteAllLines(Path.Combine(Folder, "content_ids_" + version + ".txt"), ids);
            AssetDatabase.Refresh();
            Debug.Log("[Saves] Release fixture " + version + " exported to " + Folder);
            return true;
        }
    }
}
