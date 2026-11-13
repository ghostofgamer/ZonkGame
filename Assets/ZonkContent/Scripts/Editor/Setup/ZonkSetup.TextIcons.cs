using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Zonk.Editor.Setup
{
    /// <summary>
    /// Значки внутри текста (TextMeshPro, тег &lt;sprite name="…"&gt;): звезда, сердце, разбитое сердце, щит, спасательный
    /// круг (заряды спасения от Зонка), жетон. Символов нет в шрифте, поэтому — картинки одного набора UiConfig.Icons.
    /// Заливка белая (красится цветом текста, tint=1), контур и детали тёмные — комикс.
    /// Каждый значок — свой файл в Art/Sprites/TextIcons (звезда — Art/Sprites/Star.png): свою картинку можно положить
    /// поверх и перезапустить генератор, набор соберётся заново. Набор правится на месте (ссылки на него не рвутся).
    /// </summary>
    public static partial class ZonkSetup
    {
        private const string TextIconsFolder = Root + "/Art/Sprites/TextIcons";
        private const int TextIconSize = 64;

        /// <summary>Имя в теге, файл, рисовалка (u, v от −1 до 1, v вверх → 0 пусто, 1 заливка, 2 тёмная деталь).</summary>
        private static readonly (string name, string file, Func<float, float, int> shape)[] TextIcons =
        {
            ("star", Root + "/Art/Sprites/Star.png", StarShape),
            ("heart", TextIconsFolder + "/Heart.png", HeartShape),
            ("heart_broken", TextIconsFolder + "/HeartBroken.png", HeartBrokenShape),
            ("shield", TextIconsFolder + "/Shield.png", ShieldShape),
            ("save", TextIconsFolder + "/Save.png", SaveShape),
            ("token", TextIconsFolder + "/Token.png", TokenShape),
        };

        private static void BuildIconSprites(Zonk.UI.UiConfig ui)
        {
            if (ui == null)
                return;

            EnsureFolder(Root + "/Art/Sprites");
            EnsureFolder(TextIconsFolder);
            // Звезда первой версии — белый силуэт без контура (на белом слове «недорисованная»): перерисовать с контуром.
            var starPath = TextIcons[0].file;
            if (File.Exists(starPath) && !HasInk(starPath))
                DrawTextIcon(starPath, StarShape);
            foreach (var icon in TextIcons)
            {
                if (icon.shape != null && !File.Exists(icon.file))
                    DrawTextIcon(icon.file, icon.shape);
            }

            var assetPath = Root + "/Art/Sprites/Icons.asset";
            var icons = AssetDatabase.LoadAssetAtPath<TMPro.TMP_SpriteAsset>(assetPath);
            if (icons != null && !string.IsNullOrEmpty(SpriteAssetVersion(icons)) && HasAllTextIcons(icons) && SheetIsFresh(icons))
            {
                if (ui.Icons != icons)
                {
                    ui.Icons = icons;
                    EditorUtility.SetDirty(ui);
                }

                return;
            }

            var sheetPath = Root + "/Art/Sprites/IconsSheet.png";
            WriteIconSheet(sheetPath);
            var sheet = AssetDatabase.LoadAssetAtPath<Texture2D>(sheetPath);

            var created = icons == null;
            if (created)
            {
                icons = ScriptableObject.CreateInstance<TMPro.TMP_SpriteAsset>();
                icons.name = "Icons";
            }

            icons.spriteSheet = sheet;
            icons.spriteGlyphTable.Clear();
            icons.spriteCharacterTable.Clear();
            for (var i = 0; i < TextIcons.Length; i++)
            {
                var size = TextIconSize;
                var glyph = new TMPro.TMP_SpriteGlyph((uint)i,
                    new UnityEngine.TextCore.GlyphMetrics(size, size, 0f, size * 0.82f, size),
                    new UnityEngine.TextCore.GlyphRect(i * size, 0, size, size), 1f, 0);
                icons.spriteGlyphTable.Add(glyph);
                // Звезда — ещё и символом ★ (старые тексты), остальные — только по имени.
                var unicode = i == 0 ? 0x2605u : 0xE000u + (uint)i;
                icons.spriteCharacterTable.Add(new TMPro.TMP_SpriteCharacter(unicode, glyph) { name = TextIcons[i].name });
            }

            var material = icons.material;
            if (material == null)
            {
                material = new Material(Shader.Find("TextMeshPro/Sprite")) { name = "Icons Material" };
                icons.material = material;
            }

            material.SetTexture(TMPro.ShaderUtilities.ID_MainTex, sheet);

            if (created)
            {
                AssetDatabase.CreateAsset(icons, assetPath);
                AssetDatabase.AddObjectToAsset(material, icons);
            }

            // Версия формата обязательна: без неё TextMeshPro считает набор старым и «обновляет» его, стирая таблицы.
            var serialized = new SerializedObject(icons);
            serialized.FindProperty("m_Version").stringValue = "1.1.0";
            serialized.ApplyModifiedPropertiesWithoutUndo();

            icons.UpdateLookupTables();
            EditorUtility.SetDirty(material);
            EditorUtility.SetDirty(icons);
            AssetDatabase.SaveAssetIfDirty(icons);

            ui.Icons = icons;
            EditorUtility.SetDirty(ui);
        }

        private static bool HasAllTextIcons(TMPro.TMP_SpriteAsset icons)
        {
            if (icons.spriteSheet == null || icons.spriteCharacterTable.Count != TextIcons.Length)
                return false;
            for (var i = 0; i < TextIcons.Length; i++)
            {
                if (icons.spriteCharacterTable[i].name != TextIcons[i].name)
                    return false;
            }

            return true;
        }

        /// <summary>Лист старше какой-то из картинок значков (её заменили) — собрать заново.</summary>
        private static bool SheetIsFresh(TMPro.TMP_SpriteAsset icons)
        {
            var sheetPath = AssetDatabase.GetAssetPath(icons.spriteSheet);
            if (string.IsNullOrEmpty(sheetPath) || !File.Exists(sheetPath))
                return false;
            var sheetTime = File.GetLastWriteTimeUtc(sheetPath);
            foreach (var icon in TextIcons)
            {
                if (File.Exists(icon.file) && File.GetLastWriteTimeUtc(icon.file) > sheetTime)
                    return false;
            }

            return true;
        }

        /// <summary>Лист значков в ряд, по TextIconSize на значок; картинку другого размера масштабирует.</summary>
        private static void WriteIconSheet(string sheetPath)
        {
            var size = TextIconSize;
            var pixels = new Color[size * TextIcons.Length * size];
            for (var i = 0; i < TextIcons.Length; i++)
            {
                var source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                source.LoadImage(File.ReadAllBytes(TextIcons[i].file));
                for (var y = 0; y < size; y++)
                for (var x = 0; x < size; x++)
                    pixels[y * size * TextIcons.Length + i * size + x] =
                        source.GetPixelBilinear((x + 0.5f) / size, (y + 0.5f) / size);
                UnityEngine.Object.DestroyImmediate(source);
            }

            SavePng(sheetPath, TextureFrom(size * TextIcons.Length, size, pixels));
            if (AssetImporter.GetAtPath(sheetPath) is TextureImporter importer)
            {
                importer.textureType = TextureImporterType.Default;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }
        }

        /// <summary>
        /// Значок по рисовалке: сглаживание 4×4 на пиксель, вокруг заливки тёмный контур (расширение формы на OutlineWidth).
        /// </summary>
        private static void DrawTextIcon(string path, Func<float, float, int> shape)
        {
            DrawShapeIcon(path, shape, TextIconSize, 0.085f);
        }

        private static void DrawShapeIcon(string path, Func<float, float, int> shape, int size, float outline)
        {
            const int samples = 4;
            var ink = new Color(0.09f, 0.07f, 0.06f, 1f);
            var pixels = new Color[size * size];
            var ring = new Vector2[12];
            for (var i = 0; i < ring.Length; i++)
            {
                var angle = i * Mathf.PI * 2f / ring.Length;
                ring[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * outline;
            }

            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                float fill = 0f, dark = 0f, cover = 0f;
                for (var sy = 0; sy < samples; sy++)
                for (var sx = 0; sx < samples; sx++)
                {
                    var u = ((x + (sx + 0.5f) / samples) / size) * 2f - 1f;
                    var v = ((y + (sy + 0.5f) / samples) / size) * 2f - 1f;
                    var kind = shape(u, v);
                    if (kind == 1)
                    {
                        fill++;
                        cover++;
                        continue;
                    }

                    if (kind == 2)
                    {
                        dark++;
                        cover++;
                        continue;
                    }

                    // Снаружи: контур, если рядом заливка.
                    for (var r = 0; r < ring.Length; r++)
                    {
                        if (shape(u + ring[r].x, v + ring[r].y) != 0)
                        {
                            dark++;
                            cover++;
                            break;
                        }
                    }
                }

                var total = (float)(samples * samples);
                var alpha = cover / total;
                var color = cover > 0f ? Color.Lerp(ink, Color.white, fill / cover) : Color.clear;
                color.a = alpha;
                pixels[y * size + x] = color;
            }

            SavePng(path, TextureFrom(size, size, pixels));
        }

        // Рисовалки: 0 — пусто, 1 — заливка (красится цветом текста), 2 — тёмная деталь внутри.

        /// <summary>Пятиконечная звезда (лучом вверх), чуть меньше клетки — место под контур.</summary>
        private static int StarShape(float u, float v)
        {
            // Десять вершин: лучи (радиус 0.88) и впадины (0.40) через 36°, луч вверх; прямые грани.
            var y = v + 0.06f;
            var inside = false;
            for (int i = 0, j = 9; i < 10; j = i++)
            {
                var ai = Mathf.PI * 0.5f + i * Mathf.PI / 5f;
                var aj = Mathf.PI * 0.5f + j * Mathf.PI / 5f;
                var ri = i % 2 == 0 ? 0.88f : 0.40f;
                var rj = j % 2 == 0 ? 0.88f : 0.40f;
                float xi = Mathf.Cos(ai) * ri, yi = Mathf.Sin(ai) * ri;
                float xj = Mathf.Cos(aj) * rj, yj = Mathf.Sin(aj) * rj;
                if ((yi > y) != (yj > y) && u < (xj - xi) * (y - yi) / (yj - yi) + xi)
                    inside = !inside;
            }

            return inside ? 1 : 0;
        }

        /// <summary>Есть ли в картинке тёмный контур (непрозрачные тёмные пиксели).</summary>
        private static bool HasInk(string path)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                texture.LoadImage(File.ReadAllBytes(path));
                foreach (var pixel in texture.GetPixels32())
                {
                    if (pixel.a > 200 && pixel.r < 60 && pixel.g < 60 && pixel.b < 60)
                        return true;
                }

                return false;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }

        private static bool InHeart(float u, float v)
        {
            var x = u * 1.32f;
            var y = v * 1.32f + 0.18f;
            var a = x * x + y * y - 1f;
            return a * a * a - x * x * y * y * y <= 0f;
        }

        private static int HeartShape(float u, float v)
        {
            if (!InHeart(u, v))
                return 0;
            // Блик слева сверху — тёмным не рисуется, только контур формы.
            return 1;
        }

        /// <summary>Разбитое сердце: две половины, раздвинутые зигзагом трещины.</summary>
        private static int HeartBrokenShape(float u, float v)
        {
            var crack = 0.12f * Mathf.Sign(Mathf.Sin(v * 9f)) * Mathf.Abs(Mathf.Sin(v * 9f));
            var gap = 0.09f;
            if (u < crack - gap)
                return InHeart(u + gap, v) ? 1 : 0;
            if (u > crack + gap)
                return InHeart(u - gap, v - 0.06f) ? 1 : 0;
            return 0;
        }

        private static int ShieldShape(float u, float v)
        {
            if (v > 0.78f || v < -0.9f)
                return 0;
            var halfWidth = v >= 0.05f ? 0.72f : 0.72f * Mathf.Sqrt(Mathf.Max(0f, (v + 0.9f) / 0.95f));
            if (Mathf.Abs(u) > halfWidth)
                return 0;
            // Полоса посередине — деталь.
            return Mathf.Abs(u) < 0.07f && v < 0.68f && v > -0.78f ? 2 : 1;
        }

        /// <summary>Линия трещины: зигзаг сверху вниз около x = 0 (v от верха сердца к низу).</summary>
        private static float CrackX(float v)
        {
            return 0.11f * Mathf.Sin(v * 9f);
        }

        /// <summary>Сердце с тёмной трещиной посередине — за миг до раскола.</summary>
        private static int HeartCrackedShape(float u, float v)
        {
            if (!InHeart(u, v))
                return 0;
            return v < 0.62f && Mathf.Abs(u - CrackX(v)) < 0.045f ? 2 : 1;
        }

        /// <summary>Щит с трещинами от удара: зигзаг сверху и отходящая ветка.</summary>
        private static int ShieldCrackedShape(float u, float v)
        {
            var kind = ShieldShape(u, v);
            if (kind != 1)
                return kind;
            var main = Mathf.Abs(u - 0.18f - 0.1f * Mathf.Sin(v * 11f)) < 0.04f && v > -0.35f;
            var branch = v < 0.25f && v > -0.15f && Mathf.Abs(v - 0.05f + (u - 0.2f) * 0.7f) < 0.035f && u > 0.2f;
            return main || branch ? 2 : 1;
        }

        /// <summary>
        /// Эмблема проигрыша (забег, башня): картинки 256 px — сердце целое, с трещиной, расколотое; щит целый и треснувший.
        /// Деталь Parts/LossEmblem, UiConfig.LossEmblemPrefab. Свою картинку можно положить поверх файла в
        /// Art/Sprites/Emblems — деталь возьмёт её. Готовую деталь генератор не пересоздаёт.
        /// </summary>
        private static void BuildLossEmblem(Zonk.UI.UiConfig ui)
        {
            if (ui == null)
                return;

            const string folder = Root + "/Art/Sprites/Emblems";
            EnsureFolder(folder);
            var shapes = new (string file, Func<float, float, int> shape)[]
            {
                ("Heart", HeartShape), ("HeartCracked", HeartCrackedShape), ("HeartBroken", HeartBrokenShape),
                ("Shield", ShieldShape), ("ShieldCracked", ShieldCrackedShape),
            };
            var sprites = new Sprite[shapes.Length];
            for (var i = 0; i < shapes.Length; i++)
            {
                var path = folder + "/Emblem_" + shapes[i].file + ".png";
                if (!File.Exists(path))
                    DrawShapeIcon(path, shapes[i].shape, 256, 0.05f);
                sprites[i] = SpriteAt(path);
            }

            var part = Part("LossEmblem", () =>
            {
                var root = UiRect("LossEmblem", null);
                root.sizeDelta = new Vector2(340f, 340f);
                var image = root.gameObject.AddComponent<UnityEngine.UI.Image>();
                image.sprite = sprites[0];
                image.preserveAspect = true;
                image.raycastTarget = false;
                var view = root.gameObject.AddComponent<Zonk.UI.Views.LossEmblemView>();
                view.EditorSetup(image, sprites[0], sprites[1], sprites[2], sprites[3], sprites[4]);
                return root.gameObject;
            });

            if (ui.LossEmblemPrefab == null && part != null)
            {
                ui.LossEmblemPrefab = part.GetComponent<Zonk.UI.Views.LossEmblemView>();
                EditorUtility.SetDirty(ui);
            }
        }

        /// <summary>Спасательный круг: кольцо, разделённое на четыре сектора тёмными швами.</summary>
        private static int SaveShape(float u, float v)
        {
            var r = Mathf.Sqrt(u * u + v * v);
            if (r > 0.86f || r < 0.42f)
                return 0;
            var diagonal = Mathf.Min(Mathf.Abs(u - v), Mathf.Abs(u + v)) / 1.4142f;
            return diagonal < 0.06f ? 2 : 1;
        }

        /// <summary>Жетон: диск с вдавленным кольцом и ромбом в середине.</summary>
        private static int TokenShape(float u, float v)
        {
            var r = Mathf.Sqrt(u * u + v * v);
            if (r > 0.86f)
                return 0;
            if (r > 0.6f && r < 0.68f)
                return 2;
            var diamond = Mathf.Abs(u) + Mathf.Abs(v);
            if (diamond < 0.34f && diamond > 0.22f)
                return 2;
            return 1;
        }
    }
}
