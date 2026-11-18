using System;
using System.IO;
using Base.Services.Quality;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Zonk.Configs;
using Zonk.Presentation;
using Object = UnityEngine.Object;

namespace Zonk.Editor
{
    /// <summary>
    /// Иконка игры по правилам Tools/Icon/ICON_RULES.md: стакан и вылетающие кости шейдером Zonk/Toon на фоне-взрыве,
    /// мастер 1024 и лист проверки (размеры 512…48, серый вариант, круг maskable) в Tools/Icon/out.
    /// Числа композиции — в таблице Variants (как таблицы генератора). Меню Zonk/Art/Render App Icon, CLI RenderCli.
    /// </summary>
    public static class ZonkAppIcon
    {
        private const string OutFolder = "Tools/Icon/out";
        private const int Master = 1024;

        /// <summary>Кость в композиции: место, поворот (какая грань к зрителю), размер.</summary>
        [Serializable]
        public struct DieShot
        {
            public Vector3 Position;
            public Vector3 Euler;
            public float Scale;

            public DieShot(Vector3 position, Vector3 euler, float scale)
            {
                Position = position;
                Euler = euler;
                Scale = scale;
            }
        }

        /// <summary>Вариант иконки. Камера в (0, 0, -Distance) смотрит на начало координат.</summary>
        [Serializable]
        public sealed class Variant
        {
            public string Name;
            public string CupPrefab = "Cup_Leather";
            public Vector3 CupPosition;
            public Vector3 CupEuler;
            public float CupScale = 1f;
            public DieShot[] Dice;
            public float Fov = 30f;
            public float Distance = 5f;
            public Vector2 CameraOffset;
            public Vector2 RayCenter = new Vector2(0.55f, 0.55f);
            public int Rays = 18;
            public Color RayA = new Color(1f, 0.48f, 0.10f);
            public Color RayB = new Color(1f, 0.71f, 0.18f);
            public Color Glow = new Color(1f, 0.93f, 0.55f);
            public Color Edge = new Color(0.80f, 0.12f, 0.10f);
            public float OutlineScale = 1.6f;
            public Vector3 LightEuler = new Vector3(40f, -30f, 0f);
            public float LightIntensity = 1.5f;
            public float Dots = 0.5f;
            public bool Burst;
            public Vector2 BurstCenter = new Vector2(0.6f, 0.62f);
            public float BurstInner = 0.22f;
            public float BurstOuter = 0.36f;
            public int BurstSpikes = 14;
            public Color BurstFill = new Color(1f, 0.96f, 0.72f);
            public Color BurstLine = new Color(0.23f, 0.10f, 0.06f);
        }

        /// <summary>
        /// Идея автора (17.11): стакан качнули на зрителя — горлышко смотрит на нас, кости летят в лицо, каждая ближе и крупнее
        /// (перспектива широкой камеры). Путь костей — от горлышка вниз-вправо к камере.
        /// </summary>
        private static readonly DieShot[] TowardDice =
        {
            new DieShot(new Vector3(0.05f, 0.40f, -0.05f), new Vector3(-90f + 35f, 20f, 25f), 1.2f),
            new DieShot(new Vector3(0.47f, 0.12f, -0.6f), new Vector3(15f, -30f, -20f), 1.2f),
            new DieShot(new Vector3(0.02f, -0.2f, -1.4f), new Vector3(-90f + 32f, -38f, 15f), 1.2f),
        };

        // Грани: 1 = +Y, 6 = −Y, 2 = +Z, 5 = −Z, 3 = +X, 4 = −X. Камера смотрит вдоль +Z, к ней обращена −Z.
        // Единица к зрителю: поворот X −90 (+Y → −Z); пятёрка: без поворота.
        public static readonly Variant[] Variants =
        {
            new Variant
            {
                Name = "v11_toward",
                CupPosition = new Vector3(-0.45f, 0.25f, 1.6f),
                CupEuler = new Vector3(-78f, -15f, 0f),
                CupScale = 1.6f,
                Fov = 50f,
                Distance = 3f,
                CameraOffset = new Vector2(-0.08f, 0.15f),
                Rays = 14,
                RayCenter = new Vector2(0.5f, 0.635f),
                RayA = new Color(1f, 0.55f, 0.12f),
                RayB = new Color(1f, 0.69f, 0.20f),
                OutlineScale = 3f,
                Burst = true,
                BurstCenter = new Vector2(0.5f, 0.635f),
                BurstInner = 0.17f,
                BurstOuter = 0.27f,
                BurstFill = new Color(0.90f, 0.18f, 0.12f),
                LightEuler = new Vector3(30f, 25f, 0f),
                Dice = TowardDice,
            },
        };


        [MenuItem("Zonk/Art/Render App Icon", priority = 46)]
        public static void RenderMenu()
        {
            var written = RenderAll();
            EditorUtility.RevealInFinder(written);
        }

        /// <summary>Unity -batchmode -quit -projectPath . -executeMethod Zonk.Editor.ZonkAppIcon.RenderCli</summary>
        public static void RenderCli()
        {
            RenderAll();
        }

        /// <summary>Утверждённая иконка (18.11: Bing, точки исправлены; история — Tools/Icon/AI_PROMPT.md).</summary>
        public const string AppIconPath = "Assets/ZonkContent/Art/Icon/AppIcon.png";

        /// <summary>
        /// Ставит AppIcon.png иконкой по умолчанию в Player Settings (APK RuStore берёт её же — RuStore требует,
        /// чтобы иконка в консоли совпадала с иконкой APK). Импорт без сжатия: иконку площадки ужимают сами.
        /// </summary>
        [MenuItem("Zonk/Art/Apply App Icon", priority = 48)]
        public static void ApplyAppIcon()
        {
            if (AssetImporter.GetAtPath(AppIconPath) is TextureImporter importer)
            {
                importer.textureType = TextureImporterType.Default;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.mipmapEnabled = false;
                importer.maxTextureSize = 1024;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.crunchedCompression = false;
                importer.SaveAndReimport();
            }

            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(AppIconPath);
            if (icon == null)
            {
                Debug.LogError($"[Zonk] Иконка не найдена: {AppIconPath}");
                return;
            }

            PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Zonk] App icon: {AppIconPath}");
        }

        /// <summary>Unity -batchmode -quit -projectPath . -executeMethod Zonk.Editor.ZonkAppIcon.ApplyAppIconCli</summary>
        public static void ApplyAppIconCli()
        {
            ApplyAppIcon();
        }

        private const string CandidatesFolder = "Tools/Icon/candidates";

        /// <summary>
        /// Кандидаты из генератора картинок (Tools/Icon/AI_PROMPT.md): каждый PNG/JPG из Tools/Icon/candidates обрезается до квадрата
        /// по центру, приводится к 1024 и получает лист проверки в Tools/Icon/out/cand_&lt;имя&gt;_review.png.
        /// </summary>
        [MenuItem("Zonk/Art/Review Icon Candidates", priority = 47)]
        public static void ReviewCandidatesMenu()
        {
            ReviewCandidates();
            EditorUtility.RevealInFinder(OutFolder);
        }

        /// <summary>Unity -batchmode -quit -projectPath . -executeMethod Zonk.Editor.ZonkAppIcon.ReviewCandidatesCli</summary>
        public static void ReviewCandidatesCli()
        {
            ReviewCandidates();
        }

        private static void ReviewCandidates()
        {
            Directory.CreateDirectory(CandidatesFolder);
            Directory.CreateDirectory(OutFolder);
            var rows = new System.Collections.Generic.List<Texture2D>();
            var files = Directory.GetFiles(CandidatesFolder);
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            foreach (var file in files)
            {
                var extension = Path.GetExtension(file).ToLowerInvariant();
                if (extension != ".png" && extension != ".jpg" && extension != ".jpeg")
                    continue;

                var source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!source.LoadImage(File.ReadAllBytes(file)))
                {
                    Debug.LogWarning("[Icon] Not an image: " + file);
                    continue;
                }

                // Квадрат по центру: генераторы иногда отдают не 1:1.
                var side = Mathf.Min(source.width, source.height);
                var square = new Texture2D(side, side, TextureFormat.RGB24, false);
                square.SetPixels(source.GetPixels((source.width - side) / 2, (source.height - side) / 2, side, side));
                square.Apply();
                var master = side == Master ? square : Scale(square, Master);

                var name = "cand_" + Path.GetFileNameWithoutExtension(file);
                File.WriteAllBytes(Path.Combine(OutFolder, name + ".png"), master.EncodeToPNG());
                var review = ReviewSheet(master);
                File.WriteAllBytes(Path.Combine(OutFolder, name + "_review.png"), review.EncodeToPNG());
                Debug.Log("[Icon] candidate " + name + " (" + source.width + "x" + source.height + ")");

                Object.DestroyImmediate(review);
                rows.Add(Scale(master, 180));
                if (master != square)
                    Object.DestroyImmediate(master);
                Object.DestroyImmediate(square);
                Object.DestroyImmediate(source);
            }

            if (rows.Count > 0)
                WriteCatalogGrid(rows);
        }

        /// <summary>
        /// Все кандидаты рядом, как в каталоге: строка на кандидата (по алфавиту имён) — 180, 96, 64, 48 px на светлом и тёмном фоне.
        /// Tools/Icon/out/candidates_grid.png.
        /// </summary>
        private static void WriteCatalogGrid(System.Collections.Generic.List<Texture2D> rows)
        {
            var sizes = new[] { 180, 96, 64, 48 };
            const int gap = 16;
            var half = gap;
            foreach (var size in sizes)
                half += size + gap;
            var width = half * 2;
            var height = rows.Count * (180 + gap) + gap;
            var grid = new Texture2D(width, height, TextureFormat.RGB24, false);
            var fill = new Color32[width * height];
            for (var i = 0; i < fill.Length; i++)
                fill[i] = i % width < half ? new Color32(242, 242, 242, 255) : new Color32(30, 30, 30, 255);
            grid.SetPixels32(fill);

            for (var r = 0; r < rows.Count; r++)
            {
                var y = height - (r + 1) * (180 + gap);
                foreach (var side in new[] { 0, half })
                {
                    var x = side + gap;
                    foreach (var size in sizes)
                    {
                        var scaled = size == 180 ? rows[r] : Scale(rows[r], size);
                        Blit(grid, scaled, x, y + (180 - size) / 2);
                        if (scaled != rows[r])
                            Object.DestroyImmediate(scaled);
                        x += size + gap;
                    }
                }
            }

            grid.Apply();
            File.WriteAllBytes(Path.Combine(OutFolder, "candidates_grid.png"), grid.EncodeToPNG());
            Object.DestroyImmediate(grid);
            foreach (var row in rows)
                Object.DestroyImmediate(row);
        }

        private static string RenderAll()
        {
            Directory.CreateDirectory(OutFolder);
            var config = LoadFirst<GameConfig>();
            ToonStyleService.Apply(config != null ? config.ToonStyle : null, QualityTier.High);
            var outline = Shader.PropertyToID("_ZonkToonOutlineWidth");
            var baseOutline = Shader.GetGlobalFloat(outline);
            var dots = Shader.PropertyToID("_ZonkToonDots");
            var baseDots = Shader.GetGlobalVector(dots);

            var last = OutFolder;
            foreach (var variant in Variants)
            {
                Shader.SetGlobalFloat(outline, baseOutline * variant.OutlineScale);
                // Растр на белых костях в 48 px сереет: в иконке он слабее, чем в игре.
                Shader.SetGlobalVector(dots, new Vector4(baseDots.x, baseDots.y, baseDots.z * variant.Dots, baseDots.w));
                var subject = RenderSubject(variant);
                var background = Background(variant);
                var icon = Composite(background, subject);
                Object.DestroyImmediate(subject);
                Object.DestroyImmediate(background);

                last = Path.Combine(OutFolder, variant.Name + ".png");
                File.WriteAllBytes(last, icon.EncodeToPNG());
                var review = ReviewSheet(icon);
                File.WriteAllBytes(Path.Combine(OutFolder, variant.Name + "_review.png"), review.EncodeToPNG());
                Object.DestroyImmediate(review);
                Object.DestroyImmediate(icon);
                Debug.Log("[Icon] " + variant.Name + " → " + last);
            }

            Shader.SetGlobalFloat(outline, baseOutline);
            Shader.SetGlobalVector(dots, baseDots);
            return last;
        }

        // ---------- 3D: стакан и кости, прозрачный фон ----------

        private static Texture2D RenderSubject(Variant variant)
        {
            var scene = EditorSceneManager.NewPreviewScene();
            var target = RenderTexture.GetTemporary(Master, Master, 24, RenderTextureFormat.ARGB32);
            target.antiAliasing = 1;
            try
            {
                var cameraObject = new GameObject("IconCamera");
                SceneManager.MoveGameObjectToScene(cameraObject, scene);
                var camera = cameraObject.AddComponent<Camera>();
                camera.scene = scene;
                camera.targetTexture = target;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0f, 0f, 0f, 0f);
                camera.fieldOfView = variant.Fov;
                camera.allowHDR = false;
                camera.allowMSAA = false;
                camera.nearClipPlane = 0.05f;
                camera.farClipPlane = 50f;
                camera.transform.position = new Vector3(variant.CameraOffset.x, variant.CameraOffset.y, -variant.Distance);
                camera.transform.rotation = Quaternion.identity;

                var lightObject = new GameObject("IconLight");
                SceneManager.MoveGameObjectToScene(lightObject, scene);
                var light = lightObject.AddComponent<Light>();
                light.type = LightType.Directional;
                light.intensity = variant.LightIntensity;
                light.shadows = LightShadows.None;
                lightObject.transform.rotation = Quaternion.Euler(variant.LightEuler);

                var cupPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ZonkContent/Prefabs/Cups/" + variant.CupPrefab + ".prefab");
                if (cupPrefab != null)
                {
                    var cup = Object.Instantiate(cupPrefab);
                    SceneManager.MoveGameObjectToScene(cup, scene);
                    cup.transform.SetPositionAndRotation(variant.CupPosition, Quaternion.Euler(variant.CupEuler));
                    cup.transform.localScale = Vector3.one * variant.CupScale;
                }

                var diePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ZonkContent/Prefabs/Dice/Die.prefab");
                var dieMesh = diePrefab != null ? diePrefab.GetComponentInChildren<MeshFilter>(true).sharedMesh : null;
                var dieMaterial = diePrefab != null ? diePrefab.GetComponentInChildren<MeshRenderer>(true).sharedMaterial : null;
                foreach (var shot in variant.Dice)
                {
                    var die = new GameObject("Die");
                    SceneManager.MoveGameObjectToScene(die, scene);
                    die.AddComponent<MeshFilter>().sharedMesh = dieMesh;
                    die.AddComponent<MeshRenderer>().sharedMaterial = dieMaterial;
                    die.transform.SetPositionAndRotation(shot.Position, Quaternion.Euler(shot.Euler));
                    die.transform.localScale = Vector3.one * shot.Scale;
                }

                camera.Render();
                RenderTexture.active = target;
                var image = new Texture2D(Master, Master, TextureFormat.RGBA32, false);
                image.ReadPixels(new Rect(0, 0, Master, Master), 0, 0);
                image.Apply();
                return image;
            }
            finally
            {
                RenderTexture.active = null;
                RenderTexture.ReleaseTemporary(target);
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        // ---------- Фон: лучи комикс-взрыва, свечение в центре, тёплая виньетка, растр по краям ----------

        private static Texture2D Background(Variant v)
        {
            var image = new Texture2D(Master, Master, TextureFormat.RGBA32, false);
            var pixels = new Color32[Master * Master];
            var center = v.RayCenter * Master;
            var maxRadius = Master * 0.85f;
            for (var y = 0; y < Master; y++)
            {
                for (var x = 0; x < Master; x++)
                {
                    var dx = x - center.x;
                    var dy = y - center.y;
                    var radius = Mathf.Sqrt(dx * dx + dy * dy);
                    var angle = Mathf.Atan2(dy, dx) / (Mathf.PI * 2f) + 0.5f;
                    var ray = Mathf.Repeat(angle * v.Rays, 1f) < 0.5f ? v.RayA : v.RayB;
                    var t = Mathf.Clamp01(radius / maxRadius);
                    var color = Color.Lerp(v.Glow, ray, Smooth(0.08f, 0.38f, t));
                    color = Color.Lerp(color, v.Edge, Smooth(0.55f, 1.05f, t) * 0.85f);

                    // Растр: точки темнее по краям, как в комиксе.
                    var cell = 18f;
                    var cx = Mathf.Repeat(x, cell) - cell * 0.5f;
                    var cy = Mathf.Repeat(y, cell) - cell * 0.5f;
                    var dotRadius = cell * 0.42f * Smooth(0.45f, 1f, t);
                    if (cx * cx + cy * cy < dotRadius * dotRadius)
                        color = Color.Lerp(color, v.Edge * 0.75f, 0.35f);

                    if (v.Burst)
                        color = BurstPixel(v, x, y, color);

                    color.a = 1f;
                    pixels[y * Master + x] = color;
                }
            }

            image.SetPixels32(pixels);
            image.Apply();
            return image;
        }

        /// <summary>Звезда удара, как у плашек «ЗОНК!»: зубчатый многоугольник светлой заливкой с тёмным контуром.</summary>
        private static Color BurstPixel(Variant v, int x, int y, Color color)
        {
            var center = v.BurstCenter * Master;
            var dx = x - center.x;
            var dy = y - center.y;
            var radius = Mathf.Sqrt(dx * dx + dy * dy);
            var angle = Mathf.Repeat(Mathf.Atan2(dy, dx) / (Mathf.PI * 2f), 1f) * v.BurstSpikes * 2f;
            var index = Mathf.FloorToInt(angle);
            var t = angle - index;
            // Чередование внешних и внутренних вершин, у вершин небольшой разброс — от руки, не циркулем.
            var a = Vertex(v, index);
            var b = Vertex(v, index + 1);
            var edge = Mathf.Lerp(a, b, t) * Master;
            const float line = 9f;
            if (radius < edge - line)
                return v.BurstFill;
            if (radius < edge + line * 0.4f)
                return v.BurstLine;
            return color;
        }

        private static float Vertex(Variant v, int index)
        {
            var outer = index % 2 == 0;
            var jitter = Mathf.Sin(index * 12.9898f) * 0.5f + 0.5f;
            return outer ? v.BurstOuter * (0.85f + 0.3f * jitter) : v.BurstInner * (0.9f + 0.15f * jitter);
        }

        private static float Smooth(float from, float to, float t)
        {
            var x = Mathf.Clamp01((t - from) / (to - from));
            return x * x * (3f - 2f * x);
        }

        private static Texture2D Composite(Texture2D background, Texture2D subject)
        {
            var result = new Texture2D(Master, Master, TextureFormat.RGB24, false);
            var bg = background.GetPixels32();
            var fg = subject.GetPixels32();
            var output = new Color32[bg.Length];
            for (var i = 0; i < bg.Length; i++)
            {
                var a = fg[i].a / 255f;
                output[i] = new Color32(
                    (byte)Mathf.RoundToInt(fg[i].r * a + bg[i].r * (1f - a)),
                    (byte)Mathf.RoundToInt(fg[i].g * a + bg[i].g * (1f - a)),
                    (byte)Mathf.RoundToInt(fg[i].b * a + bg[i].b * (1f - a)),
                    255);
            }

            result.SetPixels32(output);
            result.Apply();
            return result;
        }

        // ---------- Лист проверки ----------

        private static Texture2D ReviewSheet(Texture2D icon)
        {
            const int width = 1600;
            const int height = 900;
            var sheet = new Texture2D(width, height, TextureFormat.RGB24, false);
            var fill = new Color32[width * height];
            for (var i = 0; i < fill.Length; i++)
                fill[i] = i % width < width / 2 ? new Color32(242, 242, 242, 255) : new Color32(30, 30, 30, 255);
            sheet.SetPixels32(fill);

            var big = Scale(icon, 512);
            Blit(sheet, big, 24, height - 24 - 512);
            DrawCircle(sheet, 24 + 256, height - 24 - 256, 256 * 0.8f, new Color(0f, 1f, 0.3f));

            var gray = Grayscale(big);
            var small = Scale(gray, 256);
            Blit(sheet, small, 24 + 512 + 24, height - 24 - 256);
            Object.DestroyImmediate(gray);
            Object.DestroyImmediate(small);

            var sizes = new[] { 180, 96, 64, 48 };
            foreach (var half in new[] { 0, 1 })
            {
                var x = half == 0 ? 24 : width / 2 + 24;
                var y = 24;
                foreach (var size in sizes)
                {
                    var scaled = Scale(icon, size);
                    Blit(sheet, scaled, x, y);
                    Object.DestroyImmediate(scaled);
                    x += size + 24;
                }
            }

            var right = Scale(icon, 512);
            Blit(sheet, right, width / 2 + 24, height - 24 - 512);
            Object.DestroyImmediate(right);
            Object.DestroyImmediate(big);
            sheet.Apply();
            return sheet;
        }

        private static Texture2D Scale(Texture2D source, int size)
        {
            var current = source;
            var width = source.width;
            RenderTexture previous = null;
            while (width / 2 >= size)
            {
                width /= 2;
                var rt = RenderTexture.GetTemporary(width, width, 0, RenderTextureFormat.ARGB32);
                rt.filterMode = FilterMode.Bilinear;
                if (previous == null)
                    Graphics.Blit(current, rt);
                else
                    Graphics.Blit(previous, rt);
                if (previous != null)
                    RenderTexture.ReleaseTemporary(previous);
                previous = rt;
            }

            var final = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGB32);
            final.filterMode = FilterMode.Bilinear;
            if (previous == null)
                Graphics.Blit(current, final);
            else
            {
                previous.filterMode = FilterMode.Bilinear;
                Graphics.Blit(previous, final);
                RenderTexture.ReleaseTemporary(previous);
            }

            RenderTexture.active = final;
            var result = new Texture2D(size, size, TextureFormat.RGB24, false);
            result.ReadPixels(new Rect(0, 0, size, size), 0, 0);
            result.Apply();
            RenderTexture.active = null;
            RenderTexture.ReleaseTemporary(final);
            return result;
        }

        private static Texture2D Grayscale(Texture2D source)
        {
            var pixels = source.GetPixels32();
            for (var i = 0; i < pixels.Length; i++)
            {
                var l = (byte)Mathf.RoundToInt(pixels[i].r * 0.299f + pixels[i].g * 0.587f + pixels[i].b * 0.114f);
                pixels[i] = new Color32(l, l, l, 255);
            }

            var result = new Texture2D(source.width, source.height, TextureFormat.RGB24, false);
            result.SetPixels32(pixels);
            result.Apply();
            return result;
        }

        private static void Blit(Texture2D target, Texture2D source, int x, int y)
        {
            target.SetPixels(x, y, source.width, source.height, source.GetPixels());
        }

        private static void DrawCircle(Texture2D target, int cx, int cy, float radius, Color color)
        {
            for (var i = 0; i < 720; i++)
            {
                var a = i * Mathf.PI / 360f;
                var x = cx + Mathf.RoundToInt(Mathf.Cos(a) * radius);
                var y = cy + Mathf.RoundToInt(Mathf.Sin(a) * radius);
                for (var t = -1; t <= 1; t++)
                    target.SetPixel(x + t, y, color);
            }
        }

        private static T LoadFirst<T>() where T : Object
        {
            var guids = AssetDatabase.FindAssets("t:" + typeof(T).Name);
            return guids.Length > 0 ? AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guids[0])) : null;
        }
    }
}
