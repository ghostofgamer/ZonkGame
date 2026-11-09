using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Zenject;
using Zonk.Presentation;
using Zonk.UI;
using Zonk.UI.Views;
using Zonk.UI.Windows;
using Zonk.Utils;

namespace Zonk.Editor.Setup
{
    /// <summary>
    /// Снимки настоящей игры без человека: игра запускается с Bootstrap, за игрока ходит ИИ (<see cref="DebugAutopilot"/>),
    /// драйвер проходит меню → кампания → партия → итоги и сохраняет кадры в <c>Test/shots/</c>: меню, окно кампании,
    /// партия каждые <see cref="MatchEvery"/> с, плашки событий, итоги. Окно, которого драйвер не знает, снимается и
    /// закрывается своей кнопкой «Назад».
    ///
    /// Сохранение игрока (PlayerPrefs заглушки) копируется до запуска и возвращается после: партия прогресс не портит.
    /// Если редактор упал посреди снимков, копия вернётся при следующей загрузке редактора.
    ///
    /// Из консоли (Unity закрыт): <c>Unity -batchmode -projectPath . -executeMethod Zonk.Editor.Setup.ZonkShots.CaptureCli
    /// [-shotSize 1920x1080]</c> — без <c>-quit</c>, редактор закроется сам.
    /// </summary>
    [InitializeOnLoad]
    public static class ZonkShots
    {
        private const string Folder = "Test/shots";
        private const string BackupFile = Folder + "/_save_backup.json";
        private const string SaveKey = "base.stub.save";
        private const string ActiveKey = "ZonkShots.Active";
        private const string ExitKey = "ZonkShots.Exit";
        private const string SizeKey = "ZonkShots.Size";
        private const string PlanKey = "ZonkShots.Plan";
        private const string LangKey = "ZonkShots.Lang";
        private const string NoPurchasesKey = "ZonkShots.NoPurchases";
        private static bool _languageSet;

        /// <summary>Партия вдвоём вместо кампании (-shotPlan hotseat): плашка хода, стаканы и руки двух игроков.</summary>
        private static readonly string[] HotSeatTour = { "_hotSeat" };
        private const string BootstrapScene = "Assets/ZonkContent/Scenes/Bootstrap.unity";

        private const float MatchEvery = 1.0f;
        private const int MatchShotsMax = 120;
        private const float TimeLimit = 600f;
        private const float TimeScale = 3f;

        /// <summary>Обход меню: первый заход — кампания, дальше каждое окно по очереди (снимок, «Назад»), в конце — выход.</summary>
        private static readonly string[] Tour =
        {
            "_campaign", "_shop", "_quests", "_tower", "_endlessRun", "_dice", "_hotSeat", "_leaderboards", "_settings",
            "_rules", "_chest", "_season", "_avatar",
        };

        private static float _started;
        private static float _stepSince;
        private static UiWindow _window;
        private static float _nextMatchShot;
        private static int _matchShots;
        private static int _bursts;
        private static bool _burstShown;
        private static int _resultsStage;
        private static int _menuVisits;
        private static int _campaignVisits;
        private static int _backPresses;
        private static bool _menuHandled;
        private static float _finishAt = -1f;
        private static readonly HashSet<string> _taken = new HashSet<string>();
        private static RenderTexture _target;
        private static Camera _camera;

        static ZonkShots()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (!SessionState.GetBool(ActiveKey, false))
                EditorApplication.delayCall += RestoreSave;
        }

        [MenuItem("Zonk/Debug/Capture Shots", priority = 61)]
        public static void Capture()
        {
            SessionState.SetString(PlanKey, "tour");
            SessionState.SetString(LangKey, string.Empty);
            SessionState.SetBool(NoPurchasesKey, false);
            Start(false, new Vector2Int(1920, 1080));
        }

        /// <summary>Точка входа для командной строки.</summary>
        public static void CaptureCli()
        {
            var size = new Vector2Int(1920, 1080);
            SessionState.SetString(PlanKey, "tour");
            SessionState.SetString(LangKey, string.Empty);
            SessionState.SetBool(NoPurchasesKey, false);
            var args = Environment.GetCommandLineArgs();
            for (var i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-shotNoPurchases")
                    SessionState.SetBool(NoPurchasesKey, true);
                if (args[i] == "-shotLang")
                    SessionState.SetString(LangKey, args[i + 1]);
                if (args[i] == "-shotPlan")
                    SessionState.SetString(PlanKey, args[i + 1]);
                if (args[i] != "-shotSize")
                    continue;
                var parts = args[i + 1].Split('x');
                if (parts.Length == 2 && int.TryParse(parts[0], out var w) && int.TryParse(parts[1], out var h))
                    size = new Vector2Int(w, h);
            }

            Start(true, size);
        }

        private static void Start(bool exitAfter, Vector2Int size)
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("[Shots] Выйдите из Play Mode");
                return;
            }

            Directory.CreateDirectory(Folder);
            foreach (var file in Directory.GetFiles(Folder, "*.png"))
                File.Delete(file);

            // Копия сохранения: вернётся после снимков.
            if (!File.Exists(BackupFile))
                File.WriteAllText(BackupFile, PlayerPrefs.HasKey(SaveKey) ? PlayerPrefs.GetString(SaveKey) : "\u0000none");

            SessionState.SetBool(ActiveKey, true);
            SessionState.SetBool(ExitKey, exitAfter);
            SessionState.SetString(SizeKey, size.x + "x" + size.y);
            // Магазин «как на VK»: галочка читов на время снимков, потом прежнее значение.
            if (SessionState.GetBool(NoPurchasesKey, false))
            {
                SessionState.SetBool(NoPurchasesKey + ".Prev", EditorPrefs.GetBool(Zonk.Progress.DebugCheats.NoPurchasesKey, false));
                EditorPrefs.SetBool(Zonk.Progress.DebugCheats.NoPurchasesKey, true);
            }
            EditorSceneManager.OpenScene(BootstrapScene);
            EditorApplication.isPlaying = true;
        }

        private static void OnPlayMode(PlayModeStateChange change)
        {
            if (!SessionState.GetBool(ActiveKey, false))
                return;

            if (change == PlayModeStateChange.EnteredPlayMode)
            {
                DebugAutopilot.Enabled = true;
                // Партия втрое быстрее: снимки за пару минут, а не за шесть. Кадры те же, только реже между ними.
                Time.timeScale = TimeScale;
                _started = Time.realtimeSinceStartup;
                _stepSince = _started;
                _taken.Clear();
                _menuVisits = 0;
                _campaignVisits = 0;
                EditorApplication.update += Tick;
                Debug.Log("[Shots] started");
            }
            else if (change == PlayModeStateChange.EnteredEditMode)
            {
                EditorApplication.update -= Tick;
                DebugAutopilot.Enabled = false;
                Time.timeScale = 1f;
                SessionState.SetBool(ActiveKey, false);
                RestoreSave();
                if (SessionState.GetBool(NoPurchasesKey, false))
                    EditorPrefs.SetBool(Zonk.Progress.DebugCheats.NoPurchasesKey, SessionState.GetBool(NoPurchasesKey + ".Prev", false));
                Debug.Log("[Shots] done → " + Path.GetFullPath(Folder));
                if (SessionState.GetBool(ExitKey, false))
                    EditorApplication.Exit(0);
            }
        }

        private static void RestoreSave()
        {
            if (!File.Exists(BackupFile))
                return;

            var json = File.ReadAllText(BackupFile);
            if (json == "\u0000none")
                PlayerPrefs.DeleteKey(SaveKey);
            else
                PlayerPrefs.SetString(SaveKey, json);
            PlayerPrefs.Save();
            File.Delete(BackupFile);
            Debug.Log("[Shots] save restored");
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying)
                return;

            var now = Time.realtimeSinceStartup;
            if (now - _started > TimeLimit)
            {
                Debug.LogWarning("[Shots] time limit");
                Stop();
                return;
            }

            if (_finishAt > 0f)
            {
                if (now >= _finishAt)
                {

                    Stop();
                }
                return;
            }

            if (!PrepareCamera())
                return;

            var top = TopWindow();
            if (top != _window)
            {
                _window = top;
                _stepSince = now;
                _resultsStage = 0;
                _menuHandled = false;
                _backPresses = 0;
            }

            if (top == null)
                return;

            // Язык — когда игра уже запущена: раньше его выставит запуск площадки.
            SetLanguageOnce();

            var age = now - _stepSince;
            switch (top)
            {
                case MainMenuWindow _:
                    // Обход: первый заход — кампания, потом каждое окно меню (Tour), в конце — выход.
                    // Кнопка не сработала (режим закрыт, кнопки нет) — меню осталось: через 5 с к следующей.
                    if (_menuHandled && age > 5f)
                    {
                        _menuHandled = false;
                        _stepSince = now;
                        break;
                    }

                    if (age > 2.5f && !_menuHandled)
                    {
                        _menuHandled = true;
                        if (_menuVisits == 0)
                            Shot("01_menu");
                        else if (_menuVisits == 1)
                            Shot("85_menu_after");

                        var tour = SessionState.GetString(PlanKey, "tour") == "hotseat" ? HotSeatTour : Tour;
                        if (_menuVisits < tour.Length)
                            Click(top, tour[_menuVisits]);
                        else
                            _finishAt = now + 0.5f;

                        _menuVisits++;
                    }
                    break;
                case HotSeatSetupWindow _ when SessionState.GetString(PlanKey, "tour") == "hotseat":
                    // План «вдвоём»: первый раз — снимок и «Играть», после итогов — назад в меню.
                    if (age > 2f && !_menuHandled)
                    {
                        _menuHandled = true;
                        if (_campaignVisits++ == 0)
                        {
                            Shot("02_hotseat");
                            Click(top, "_start");
                        }
                        else
                        {
                            Click(top, "_back");
                        }
                    }
                    break;
                case CampaignWindow _:
                    // Первый раз — партия, после итогов («В меню» ведёт в кампанию) — назад в главное меню.
                    if (age > 2f && !_menuHandled)
                    {
                        _menuHandled = true;
                        if (_campaignVisits++ == 0)
                        {
                            Shot("02_campaign");
                            Click(top, "_play");
                        }
                        else
                        {
                            Click(top, "_back");
                        }
                    }
                    break;
                case StoryWindow _:
                    if (age > 1.5f && ShotOnce("03_story"))
                        Click(top, "_skip");
                    break;
                case MatchHudWindow hud:
                    MatchTick(hud, now);
                    break;
                case ResultsWindow _:
                    if (_resultsStage == 0 && age > 1.2f)
                    {
                        Shot("80_results_a");
                        _resultsStage = 1;
                    }
                    else if (_resultsStage == 1 && age > 4.5f)
                    {
                        Shot("81_results_b");
                        Click(top, "_menu");
                        _resultsStage = 2;

                    }
                    break;
                default:
                    if (age > 2.5f)
                    {
                        // Снимок один раз на окно; «Назад» не закрывает трижды подряд — окно без выхода, конец обхода.
                        if (_backPresses == 0)
                            Shot("50_" + top.GetType().Name);
                        if (++_backPresses > 3)
                        {
                            Debug.LogWarning("[Shots] window does not close: " + top.GetType().Name);
                            _finishAt = now + 0.2f;
                            break;
                        }

                        PressBack(top);
                        _stepSince = now;
                    }
                    break;
            }
        }

        private static void MatchTick(MatchHudWindow hud, float now)
        {
            var burst = BurstActive(hud);
            if (burst && !_burstShown)
            {
                _burstShown = true;
                _nextMatchShot = now + 0.35f;
                _bursts++;
            }
            else if (!burst)
            {
                _burstShown = false;
            }

            if (now < _nextMatchShot || _matchShots >= MatchShotsMax)
                return;

            _matchShots++;
            Shot((burst ? "20_burst_" : "10_match_") + _matchShots.ToString("00"));
            _nextMatchShot = now + MatchEvery;
        }

        private static bool BurstActive(MatchHudWindow hud)
        {
            var field = typeof(MatchHudWindow).GetField("_burst", BindingFlags.Instance | BindingFlags.NonPublic);
            var view = field != null ? field.GetValue(hud) as Component : null;
            return view != null && view.gameObject.activeInHierarchy;
        }

        /// <summary>Язык снимков (-shotLang de): самый длинный язык проверяет, что надписи не вылезают.</summary>
        private static void SetLanguageOnce()
        {
            var language = SessionState.GetString(LangKey, string.Empty);
            if (_languageSet || string.IsNullOrEmpty(language) || ProjectContext.Instance == null)
                return;

            var localization = ProjectContext.Instance.Container.TryResolve<Base.Core.Localization.ILocalization>();
            if (localization == null)
                return;

            localization.SetLanguage(language);
            _languageSet = true;
        }

        private static void Stop()
        {
            EditorApplication.update -= Tick;
            EditorApplication.isPlaying = false;
        }

        private static UiWindow TopWindow()
        {
            var context = UnityEngine.Object.FindAnyObjectByType<SceneContext>();
            if (context == null || context.Container == null)
                return null;

            var ui = context.Container.TryResolve<IUiService>();
            return ui != null ? ui.Top : null;
        }

        private static void Click(UiWindow window, string field)
        {
            var info = FindField(window.GetType(), field);
            var view = info != null ? info.GetValue(window) as Component : null;
            var button = view != null ? view.GetComponentInChildren<Button>(true) : null;
            if (button == null)
            {
                Debug.LogWarning("[Shots] no button " + field + " in " + window.GetType().Name);
                return;
            }

            button.onClick.Invoke();
        }

        private static void PressBack(UiWindow window)
        {
            var property = typeof(UiWindow).GetProperty("BackButton", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            var view = property != null ? property.GetValue(window) as UiButtonView : null;
            var button = view != null ? view.GetComponentInChildren<Button>(true) : null;
            if (button != null)
                button.onClick.Invoke();
            else
                window.OnBackPressed();
        }

        private static FieldInfo FindField(Type type, string name)
        {
            for (var t = type; t != null; t = t.BaseType)
            {
                var field = t.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (field != null)
                    return field;
            }

            return null;
        }

        /// <summary>
        /// Камера стола рисует в текстуру нужного размера, корневые канвасы переводятся на неё (Screen Space Camera у
        /// ближней плоскости): так UI попадает в снимок без окна Game. Новые канвасы подхватываются каждый кадр.
        /// </summary>
        private static bool PrepareCamera()
        {
            if (_camera == null)
            {
                var rig = UnityEngine.Object.FindAnyObjectByType<CameraRig>();
                if (rig == null || rig.Camera == null)
                    return false;

                var size = SessionState.GetString(SizeKey, "1920x1080").Split('x');
                _target = new RenderTexture(int.Parse(size[0]), int.Parse(size[1]), 24, RenderTextureFormat.ARGB32);
                _camera = rig.Camera;
                _camera.targetTexture = _target;
            }

            var canvases = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (var i = 0; i < canvases.Length; i++)
            {
                var canvas = canvases[i];
                if (!canvas.isRootCanvas || canvas.renderMode != RenderMode.ScreenSpaceOverlay)
                    continue;

                // Порядок наложения канвасов сохраняется сортировкой; ближе к камере — поверх стола.
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = _camera;
                canvas.planeDistance = _camera.nearClipPlane + 0.02f;
            }

            return true;
        }

        private static bool ShotOnce(string name)
        {
            if (_taken.Contains(name))
                return true;

            Shot(name);
            return true;
        }

        private static void Shot(string name)
        {
            if (_camera == null || _target == null)
                return;

            _taken.Add(name);
            Canvas.ForceUpdateCanvases();
            _camera.Render();
            var previous = RenderTexture.active;
            RenderTexture.active = _target;
            var texture = new Texture2D(_target.width, _target.height, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, _target.width, _target.height), 0, 0);
            texture.Apply();
            RenderTexture.active = previous;
            File.WriteAllBytes(Path.Combine(Folder, name + ".png"), texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);
        }
    }
}
