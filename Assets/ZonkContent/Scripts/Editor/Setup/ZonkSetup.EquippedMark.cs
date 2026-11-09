using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Zonk.UI.Views;

namespace Zonk.Editor.Setup
{
    /// <summary>
    /// Отметка надетого в ячейке облика (Parts/AppearanceCell) и карточке магазина (Parts/ShopCard): золотой обод
    /// (UI_Frame_Selected, 9-slice), значок-галочка на розетке (UI_Icon_Check) и искра (UI_Spark). Рисунки — zonk_ui.py.
    /// Галочка покачивается и пульсирует, искра мерцает (UiSway), только что надетое «влетает» (Celebrate в коде детали).
    /// Детали генератор не пересоздаёт, поэтому старая отметка (голый зелёный квадрат) заменяется здесь,
    /// из Zonk/Setup/Apply Comic UI. Повторный запуск ничего не меняет.
    /// </summary>
    public static partial class ZonkSetup
    {
        private const float MarkFrameBorder = 44f;

        // Обод: 44 пикселя рисунка → около 20 единиц холста.
        private const float MarkFrameDensity = 2.2f;

        /// <summary>Отметка ячейки облика: обод вокруг всей ячейки, галочка в правом нижнем углу, искра в левом верхнем.</summary>
        private static GameObject CellEquippedMark(Transform parent)
        {
            var frame = UiRect("Equipped", parent).gameObject.AddComponent<Image>();
            Stretch(frame.rectTransform);
            frame.rectTransform.offsetMin = new Vector2(-5f, -5f);
            frame.rectTransform.offsetMax = new Vector2(5f, 5f);
            frame.sprite = MarkSprite("UI_Frame_Selected", MarkFrameBorder);
            frame.type = Image.Type.Sliced;
            frame.fillCenter = false;
            frame.pixelsPerUnitMultiplier = MarkFrameDensity;
            frame.color = _ui.Palette.Gold;
            frame.raycastTarget = false;

            MarkCheck(frame.transform, new Vector2(1f, 0f), new Vector2(58f, 58f), new Vector2(14f, -14f));
            MarkSpark(frame.transform, new Vector2(0f, 1f), new Vector2(32f, 32f), new Vector2(-6f, 6f));
            frame.gameObject.SetActive(false);
            return frame.gameObject;
        }

        /// <summary>Отметка карточки магазина: галочка в правом верхнем углу (над иконкой), рядом искра.</summary>
        private static GameObject CardEquippedMark(Transform parent)
        {
            var holder = UiRect("Equipped", parent);
            Corner(holder, new Vector2(1f, 1f), new Vector2(60f, 60f), new Vector2(-4f, -4f));
            MarkCheck(holder, new Vector2(0.5f, 0.5f), new Vector2(60f, 60f), Vector2.zero);
            MarkSpark(holder, new Vector2(0f, 0f), new Vector2(26f, 26f), new Vector2(-14f, -6f));
            holder.gameObject.SetActive(false);
            return holder.gameObject;
        }

        private static void MarkCheck(Transform parent, Vector2 anchor, Vector2 size, Vector2 offset)
        {
            var check = UiRect("Check", parent).gameObject.AddComponent<Image>();
            Corner(check.rectTransform, anchor, size, offset);
            check.sprite = MarkSprite("UI_Icon_Check", 0f);
            check.preserveAspect = true;
            check.raycastTarget = false;
            check.gameObject.AddComponent<UiSway>().EditorSetup(7f, 0f, 0.08f, 0.8f, 0f);
        }

        private static void MarkSpark(Transform parent, Vector2 anchor, Vector2 size, Vector2 offset)
        {
            var spark = UiRect("Spark", parent).gameObject.AddComponent<Image>();
            Corner(spark.rectTransform, anchor, size, offset);
            spark.sprite = MarkSprite("UI_Spark", 0f);
            spark.preserveAspect = true;
            spark.raycastTarget = false;
            spark.gameObject.AddComponent<UiSway>().EditorSetup(25f, 0f, 0.45f, 1.3f, 0.3f);
        }

        /// <summary>Спрайт отметки; если ещё не настроен импорт (Build Everything до Apply Comic UI) — настроить.</summary>
        private static Sprite MarkSprite(string name, float border)
        {
            var path = ComicSprites + "/" + name + ".png";
            if (!(AssetImporter.GetAtPath(path) is TextureImporter importer))
            {
                Debug.LogError("[Zonk] No texture " + path + ": run Tools/Blender/zonk_ui.py");
                return null;
            }

            if (importer.textureType != TextureImporterType.Sprite || !Mathf.Approximately(importer.spriteBorder.x, border))
                ComicSprite(name, border, 100f, 128);
            return ComicSpriteAsset(name);
        }

        /// <summary>Заменить старую отметку (зелёный квадрат) в деталях AppearanceCell и ShopCard.</summary>
        private static void UpgradeEquippedMarks()
        {
            UpgradeMark<AppearanceCellView>("AppearanceCell", CellEquippedMark);
            UpgradeMark<ShopCardView>("ShopCard", CardEquippedMark);
        }

        private static void UpgradeMark<T>(string part, System.Func<Transform, GameObject> build) where T : Component
        {
            var path = PartsFolder + "/" + part + ".prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null || SkipIfLocked(path))
                return;

            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var view = root.GetComponent<T>();
                if (view == null)
                    return;

                var old = root.transform.Find("Equipped");
                if (old != null && old.Find("Check") != null)
                    return;

                var index = old != null ? old.GetSiblingIndex() : root.transform.childCount;
                if (old != null)
                    Object.DestroyImmediate(old.gameObject);

                var mark = build(root.transform);
                mark.transform.SetSiblingIndex(Mathf.Min(index, root.transform.childCount - 1));

                var serialized = new SerializedObject(view);
                serialized.FindProperty("_equipped").objectReferenceValue = mark;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, path);
                Debug.Log("[Zonk] Equipped mark: " + part);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }
}
