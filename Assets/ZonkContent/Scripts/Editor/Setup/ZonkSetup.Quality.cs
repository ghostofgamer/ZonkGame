using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Zonk.Editor.Setup
{
    /// <summary>
    /// Уровни качества под QualityService (Base.Services.Quality): «Mobile» (телефоны), «Medium» (планшеты), «PC» (компьютеры).
    /// Все три — на рендерере Mobile, принятом по снимкам: вид одинаковый, разница в разрешении, сглаживании, тенях и числе
    /// источников света. Тени — до 12 м: стол в паре метров от камеры, дальше 50 м они только тратили карту теней.
    /// Повторный запуск подгоняет числа и уровни заново, лишнего не создаёт.
    /// </summary>
    public static partial class ZonkSetup
    {
        private const string SettingsFolder = "Assets/Settings";
        private const string LowAsset = SettingsFolder + "/Mobile_RPAsset.asset";
        private const string MediumAsset = SettingsFolder + "/Zonk_Medium_RPAsset.asset";
        private const string HighAsset = SettingsFolder + "/Zonk_High_RPAsset.asset";

        private struct QualityNumbers
        {
            public float RenderScale;
            public int Msaa;
            public int ShadowResolution;
            public bool SoftShadows;
            public int LightsPerObject;
            public float ShadowDistance;
        }

        [MenuItem("Zonk/Setup/Create Quality Levels", priority = 6)]
        public static void CreateQualityLevels()
        {
            if (AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>(LowAsset) == null)
            {
                Debug.LogError("[Zonk] Quality: нет " + LowAsset);
                return;
            }

            CopyIfMissing(LowAsset, MediumAsset);
            CopyIfMissing(LowAsset, HighAsset);

            Tune(LowAsset, new QualityNumbers { RenderScale = 0.8f, Msaa = 2, ShadowResolution = 1024, SoftShadows = false, LightsPerObject = 2, ShadowDistance = 12f });
            Tune(MediumAsset, new QualityNumbers { RenderScale = 1f, Msaa = 2, ShadowResolution = 2048, SoftShadows = false, LightsPerObject = 3, ShadowDistance = 12f });
            Tune(HighAsset, new QualityNumbers { RenderScale = 1f, Msaa = 4, ShadowResolution = 2048, SoftShadows = true, LightsPerObject = 4, ShadowDistance = 12f });

            EnsureLevel("Medium", MediumAsset);
            EnsureLevel("PC", HighAsset);
            AssetDatabase.SaveAssets();
            Debug.Log("[Zonk] Quality levels: " + string.Join(", ", QualitySettings.names));
        }

        private static void CopyIfMissing(string from, string to)
        {
            if (AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>(to) == null)
                AssetDatabase.CopyAsset(from, to);
        }

        private static void Tune(string path, QualityNumbers numbers)
        {
            var asset = AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>(path);
            var serialized = new SerializedObject(asset);
            Set(serialized, "m_RenderScale", numbers.RenderScale);
            SetInt(serialized, "m_MSAA", numbers.Msaa);
            SetInt(serialized, "m_MainLightShadowmapResolution", numbers.ShadowResolution);
            SetBool(serialized, "m_SoftShadowsSupported", numbers.SoftShadows);
            SetInt(serialized, "m_AdditionalLightsPerObjectLimit", numbers.LightsPerObject);
            Set(serialized, "m_ShadowDistance", numbers.ShadowDistance);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
        }

        private static void Set(SerializedObject serialized, string name, float value)
        {
            var property = serialized.FindProperty(name);
            if (property != null)
                property.floatValue = value;
        }

        private static void SetInt(SerializedObject serialized, string name, int value)
        {
            var property = serialized.FindProperty(name);
            if (property != null)
                property.intValue = value;
        }

        private static void SetBool(SerializedObject serialized, string name, bool value)
        {
            var property = serialized.FindProperty(name);
            if (property != null)
                property.boolValue = value;
        }

        /// <summary>
        /// Уровень качества с именем name на этом URP-ассете: нет — копия первого уровня («Mobile») с новым именем.
        /// Публичного API для добавления уровней нет — правится ProjectSettings/QualitySettings.asset.
        /// </summary>
        private static void EnsureLevel(string name, string pipelinePath)
        {
            var pipeline = AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>(pipelinePath);
            var settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0]);
            var levels = settings.FindProperty("m_QualitySettings");
            SerializedProperty level = null;
            for (var i = 0; i < levels.arraySize; i++)
            {
                var candidate = levels.GetArrayElementAtIndex(i);
                if (candidate.FindPropertyRelative("name").stringValue == name)
                    level = candidate;
            }

            if (level == null)
            {
                // Вставка в массив копирует соседний элемент: новый уровень — копия последнего с новым именем.
                levels.InsertArrayElementAtIndex(levels.arraySize - 1);
                level = levels.GetArrayElementAtIndex(levels.arraySize - 1);
                level.FindPropertyRelative("name").stringValue = name;
            }

            level.FindPropertyRelative("customRenderPipeline").objectReferenceValue = pipeline;
            settings.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
