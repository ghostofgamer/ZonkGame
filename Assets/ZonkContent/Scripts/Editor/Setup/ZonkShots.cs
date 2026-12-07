using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Cysharp.Threading.Tasks;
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
        private const string RollsKey = "ZonkShots.Rolls";
        private const string QuickWinKey = "ZonkShots.QuickWin";
        private const string OutKey = "ZonkShots.Out";
        private const string UnlockPrevKey = "ZonkShots.UnlockPrev";
        private const string SaveFileKey = "ZonkShots.SaveFile";
        private static bool _languageSet;

        /// <summary>Папка снимков прогона (-shotOut r1 → Test/shots/r1): прогоны не затирают друг друга.</summary>
        private static string OutFolder
        {
            get
            {
                var sub = SessionState.GetString(OutKey, string.Empty);
                return string.IsNullOrEmpty(sub) ? Folder : Folder + "/" + sub;
            }
        }

        /// <summary>Партия вдвоём вместо кампании (-shotPlan hotseat): плашка хода, стаканы и руки двух игроков.</summary>
        private static readonly string[] HotSeatTour = { "_hotSeat" };

        /// <summary>
        /// Режимы (-shotPlan modes): башня и забег по шагам. Партии кончаются сразу (DebugCheats.RequestMatchResult):
        /// снимок стола с табличкой правил, затем проигрыш в башне (эмблема сердца) и победа в забеге (выбор находки).
        /// Шаги — что нажать в окне этажа (ChallengeWindow), партии (match) и итогах (results) по порядку.
        /// Окна вне шагов: подтверждение — «Да», выбор находки — первая, подсказка обучения — «Понятно».
        /// </summary>
        private static readonly string[] ModesTour = { "_tower", "_endlessRun" };

        private static readonly string[][] ModeSteps =
        {
            // Башня: лобби → этаж → проигрыш → «Переиграть» → этаж → в меню → лобби → назад.
            new[] { "primary", "primary", "lose", "again", "back", "back" },
            // Забег: лобби → этаж → «Мои находки» → назад к этажу → бой → победа → «Дальше» → (находка, развилка) → этаж 2 → в меню → лобби → назад.
            new[] { "primary", "secondary", "primary", "primary", "win", "again", "back", "back" },
        };

        private static int _modeStep;
        private static float _emblemUntil;
        private static float _nextEmblemShot;
        private static int _emblemShots;
        private static int _modeShots;
        private const string BootstrapScene = "Assets/ZonkContent/Scenes/Bootstrap.unity";

        private const float MatchEvery = 1.0f;
        private const int MatchShotsMax = 120;
        private const float TimeLimit = 600f;
        private const float TimeScale = 3f;
        private const float ShotsVolume = 0.05f;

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
            SessionState.SetString(OutKey, string.Empty);
            SessionState.SetBool(NoPurchasesKey, false);
            Start(false, new Vector2Int(1920, 1080));
        }

        [MenuItem("Zonk/Debug/Capture Shots (Tower and Run)", priority = 62)]
        public static void CaptureModes()
        {
            SessionState.SetString(PlanKey, "modes");
            SessionState.SetString(LangKey, string.Empty);
            SessionState.SetString(OutKey, "modes");
            SessionState.SetBool(NoPurchasesKey, false);
            Start(false, new Vector2Int(1920, 1080));
        }

        private static bool ModesPlan => SessionState.GetString(PlanKey, "tour") == "modes";

        /// <summary>Точка входа для командной строки.</summary>
        public static void CaptureCli()
        {
            var size = new Vector2Int(1920, 1080);
            SessionState.SetString(PlanKey, "tour");
            SessionState.SetString(LangKey, string.Empty);
            SessionState.SetString(OutKey, string.Empty);
            SessionState.SetBool(NoPurchasesKey, false);
            SessionState.SetBool(RollsKey, false);
            SessionState.SetBool(QuickWinKey, false);
            SessionState.SetString(SaveFileKey, string.Empty);
            var args = Environment.GetCommandLineArgs();
            for (var i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-shotOut")
                    SessionState.SetString(OutKey, args[i + 1]);
                if (args[i] == "-shotNoPurchases")
                    SessionState.SetBool(NoPurchasesKey, true);
                // Партия кампании кончается победой после нескольких снимков: проверка окон после партии без 10 минут игры.
                if (args[i] == "-shotQuickWin")
                    SessionState.SetBool(QuickWinKey, true);
                if (args[i] == "-shotRolls")
                    SessionState.SetBool(RollsKey, true);
                if (args[i] == "-shotLang")
                    SessionState.SetString(LangKey, args[i + 1]);
                // Сохранение на время прогона: fresh — чистое (новичок), путь к файлу JSON — своё (например, «до обновления»).
                if (args[i] == "-shotSave")
                    SessionState.SetString(SaveFileKey, args[i + 1]);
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

            Directory.CreateDirectory(OutFolder);
            foreach (var file in Directory.GetFiles(OutFolder, "*.png"))
                File.Delete(file);

            // Копия сохранения: вернётся после снимков.
            if (!File.Exists(BackupFile))
                File.WriteAllText(BackupFile, PlayerPrefs.HasKey(SaveKey) ? PlayerPrefs.GetString(SaveKey) : "\u0000none");

            // Своё сохранение на время прогона (-shotSave): копия выше вернёт прежнее.
            var saveFile = SessionState.GetString(SaveFileKey, string.Empty);
            if (saveFile == "fresh")
                PlayerPrefs.DeleteKey(SaveKey);
            else if (!string.IsNullOrEmpty(saveFile))
                PlayerPrefs.SetString(SaveKey, File.ReadAllText(saveFile));
            if (!string.IsNullOrEmpty(saveFile))
            {
                PlayerPrefs.Save();
                Debug.Log("[Shots] save: " + saveFile);
                if (EditorPrefs.GetBool(Zonk.Table.TutorialDirector.ReplayEditorKey, false))
                    Debug.LogWarning("[Shots] Replay Tutorial включён: обучение пойдёт не по сохранению");
            }

            SessionState.SetBool(ActiveKey, true);
            SessionState.SetBool(ExitKey, exitAfter);
            SessionState.SetString(SizeKey, size.x + "x" + size.y);
            // Магазин «как на VK»: галочка читов на время снимков, потом прежнее значение.
            if (SessionState.GetBool(NoPurchasesKey, false))
            {
                SessionState.SetBool(NoPurchasesKey + ".Prev", EditorPrefs.GetBool(Zonk.Progress.DebugCheats.NoPurchasesKey, false));
                EditorPrefs.SetBool(Zonk.Progress.DebugCheats.NoPurchasesKey, true);
            }
            // Режимы открываются по уровню: на время прогона «Открыть всё» (сохранение не меняется), потом прежнее значение.
            if (ModesPlan)
            {
                SessionState.SetBool(UnlockPrevKey, EditorPrefs.GetBool(Zonk.Progress.DebugCheats.UnlockAllKey, false));
                EditorPrefs.SetBool(Zonk.Progress.DebugCheats.UnlockAllKey, true);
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
                // Звук прогона — 5%: автопилот играет, пока автор работает рядом (просьба автора 13.11).
                AudioListener.volume = ShotsVolume;
                _started = Time.realtimeSinceStartup;
                _stepSince = _started;
                _taken.Clear();
                _menuVisits = 0;
                _campaignVisits = 0;
                _modeStep = 0;
                _emblemUntil = 0f;
                _emblemShots = 0;
                _modeShots = 0;
                _newbieShots = 0;
                _newbieMenus = 0;
                _newbieCampaignPlayed = false;
                _chapterNextVisited = false;
                _lastArrow = null;
                _sameArrowClicks = 0;
                _quickWinRequested = false;
                EditorApplication.update += Tick;
                Debug.Log("[Shots] started");
            }
            else if (change == PlayModeStateChange.EnteredEditMode)
            {
                EditorApplication.update -= Tick;
                DebugAutopilot.Enabled = false;
                Time.timeScale = 1f;
                AudioListener.volume = 1f;
                SessionState.SetBool(ActiveKey, false);
                RestoreSave();
                if (SessionState.GetBool(NoPurchasesKey, false))
                    EditorPrefs.SetBool(Zonk.Progress.DebugCheats.NoPurchasesKey, SessionState.GetBool(NoPurchasesKey + ".Prev", false));
                if (ModesPlan)
                    EditorPrefs.SetBool(Zonk.Progress.DebugCheats.UnlockAllKey, SessionState.GetBool(UnlockPrevKey, false));
                Debug.Log("[Shots] done → " + Path.GetFullPath(OutFolder));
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

            // После входа в Play Mode статика сброшена: заданные броски выставляются заново (партия их возьмёт при старте).
            if (SessionState.GetBool(RollsKey, false) && Zonk.Progress.DebugCheats.ShotRolls == null)
                Zonk.Progress.DebugCheats.ShotRolls = JuicyRolls;

            var top = TopWindow();
            if (top != _window)
            {
                _window = top;
                _stepSince = now;
                _resultsStage = 0;
                _menuHandled = false;
                _backPresses = 0;
            }

            // Эмблема проигрыша идёт между партией и итогами, окон в это время нет: снимки по времени.
            if (_emblemUntil > now && (top == null || top is MatchHudWindow) && now >= _nextEmblemShot && _emblemShots < 8)
            {
                Shot("60_emblem_" + (++_emblemShots).ToString("00"));
                _nextEmblemShot = now + 0.3f;
            }

            if (top == null)
                return;

            // Язык — когда игра уже запущена: раньше его выставит запуск площадки.
            SetLanguageOnce();

            var age = now - _stepSince;
            if (NewbiePlan && NewbieTick(top, now, age))
                return;
            if (ModesPlan && ModeTick(top, now, age))
                return;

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

                        var plan = SessionState.GetString(PlanKey, "tour");
                        var tour = plan == "hotseat" ? HotSeatTour : plan == "modes" ? ModesTour : Tour;
                        _modeStep = 0;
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
                            // Второй заход — после партии: штамп побеждённого на карточке.
                            Shot("83_campaign_after");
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
                        // Подробности итогов (строки, значки, опыт) — отдельным снимком.
                        Click(top, "_detailsToggle");
                        _resultsStage = 2;
                    }
                    else if (_resultsStage == 2 && age > 6f)
                    {
                        Shot("82_results_details");
                        Click(top, "_menu");
                        _resultsStage = 3;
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

        /// <summary>Следующий шаг режима (ModeSteps) или null — шаги кончились.</summary>
        private static string NextModeStep()
        {
            var mode = _menuVisits - 1;
            if (mode < 0 || mode >= ModeSteps.Length || _modeStep >= ModeSteps[mode].Length)
                return null;
            return ModeSteps[mode][_modeStep++];
        }

        private static string PeekModeStep()
        {
            var mode = _menuVisits - 1;
            if (mode < 0 || mode >= ModeSteps.Length || _modeStep >= ModeSteps[mode].Length)
                return null;
            return ModeSteps[mode][_modeStep];
        }

        /// <summary>План «режимы»: окна этажей, партия с мгновенным итогом, итоги, выбор находки. true — окно обработано.</summary>
        private static bool ModeTick(UiWindow top, float now, float age)
        {
            var prefix = "3" + Mathf.Max(0, _menuVisits - 1) + "_";
            switch (top)
            {
                case ChallengeWindow _:
                    if (age > 2f && !_menuHandled)
                    {
                        _menuHandled = true;
                        Shot(prefix + (++_modeShots).ToString("00") + "_challenge");
                        var step = NextModeStep() ?? "back";
                        Click(top, step == "primary" ? "_primary" : step == "secondary" ? "_secondary" : "_back");
                    }
                    else if (_menuHandled && age > 6f)
                    {
                        // Окно не закрылось (кнопка заблокирована): назад, чтобы не встать.
                        _stepSince = now;
                        PressBack(top);
                    }
                    return true;
                case MatchHudWindow hud:
                    // Пара кадров стола (табличка правил, «×0,97»), затем мгновенный итог по шагу.
                    if (age > 1.5f && !_menuHandled)
                    {
                        _menuHandled = true;
                        Shot(prefix + (++_modeShots).ToString("00") + "_match");
                        var step = PeekModeStep();
                        if (step == "lose" || step == "win")
                        {
                            _menuHandled = true;
                            NextModeStep();
                            if (step == "lose")
                            {
                                _emblemUntil = now + 4f;
                                _nextEmblemShot = now + 0.2f;
                            }

                            Zonk.Progress.DebugCheats.RequestMatchResult(step == "win");
                        }
                    }
                    return true;
                case ResultsWindow _:
                    if (_resultsStage == 0 && age > 1.5f)
                    {
                        Shot(prefix + (++_modeShots).ToString("00") + "_results");
                        _resultsStage = 1;
                    }
                    else if (_resultsStage == 1 && age > 3f)
                    {
                        _resultsStage = 2;
                        Click(top, PeekModeStep() == "again" ? "_again" : "_menu");
                        if (PeekModeStep() == "again")
                            NextModeStep();
                    }
                    return true;
                case PerkChoiceWindow perks:
                    if (age > 2f && !_menuHandled)
                    {
                        _menuHandled = true;
                        Shot(prefix + (++_modeShots).ToString("00") + "_perks");
                        ClickFirstOption(perks);
                    }
                    return true;
                case ConfirmWindow _:
                    if (age > 1.5f && !_menuHandled)
                    {
                        _menuHandled = true;
                        Shot(prefix + (++_modeShots).ToString("00") + "_confirm");
                        Click(top, "_yes");
                    }
                    return true;
                case TutorialTipWindow _:
                    if (age > 1.5f && !_menuHandled)
                    {
                        _menuHandled = true;
                        Shot(prefix + (++_modeShots).ToString("00") + "_tip");
                        Click(top, "_ok");
                    }
                    return true;
                default:
                    return false;
            }
        }

        private static bool NewbiePlan => SessionState.GetString(PlanKey, "tour") == "newbie" || ChapterPlan;

        /// <summary>
        /// План «глава» (-shotPlan chapter): как «новичок», но после первых шагов играет кампанию дальше, пока не побеждён
        /// босс главы 1 (обучение по ходу главы, 07.12). Победа в кампании — по -shotQuickWin.
        /// </summary>
        private static bool ChapterPlan => SessionState.GetString(PlanKey, "tour") == "chapter";

        /// <summary>Побед в кампании, после которых план «глава» закончен: Витя (обучение), Клава, Петрович, Семёныч, Агафья.</summary>
        private const int ChapterPlanWins = 5;

        private static int _newbieShots;
        private static int _newbieMenus;
        private static bool _newbieCampaignPlayed;
        private static RectTransform _lastArrow;
        private static int _sameArrowClicks;

        /// <summary>
        /// План «новичок» (-shotPlan newbie, вместе с -shotSave fresh или файлом старого сохранения): игрок идёт по стрелкам.
        /// Стрелка на кнопке — нажать её, подсказка без стрелки — «Понятно». Без стрелки: в меню — кнопка шага FirstSteps
        /// (значок на кнопке), кампания — первый раз «Играть», окно «Новая вещь!» — «Посмотреть», прочее — «Назад».
        /// Шагов не осталось — конец. Кадры по порядку: n001_…; в журнале — [Newbie] с каждым решением.
        /// </summary>
        private static bool NewbieTick(UiWindow top, float now, float age)
        {
            if (top is MatchHudWindow)
            {
                if (age < 0.05f)
                {
                    _matchShots = 0;
                    _quickWinRequested = false;
                }

                return false;
            }

            if (top is ResultsWindow)
            {
                if (_resultsStage == 0 && age > 2f)
                {
                    NewbieShot("results");
                    _resultsStage = 1;
                }
                else if (_resultsStage == 1 && age > 3.5f)
                {
                    _resultsStage = 2;
                    Click(top, "_menu");
                }

                return true;
            }

            if (top is TutorialTipWindow tip)
            {
                if (!_menuHandled && age > 1.5f)
                {
                    _menuHandled = true;
                    var info = FindField(typeof(TutorialTipWindow), "_targetRect");
                    var target = info != null ? info.GetValue(tip) as RectTransform : null;
                    var under = UnderTop();
                    NewbieShot("tip_" + (under != null ? under.GetType().Name : "none"));
                    if (under is MatchHudWindow && ShowShakePreview())
                        return true;
                    if (target != null && target.gameObject.activeInHierarchy && FollowArrow(target))
                        return true;

                    Debug.Log("[Newbie] подсказка без стрелки → «Понятно»");
                    Click(tip, "_ok");
                }
                else if (_menuHandled && age > 6f)
                {
                    // Стрелка нажата, а подсказка висит: закрыть, чтобы не встать.
                    _stepSince = now;
                    _menuHandled = false;
                    Click(tip, "_ok");
                }

                return true;
            }

            // Окно только открылось: подождать, не появится ли над ним стрелка.
            if (age < 3f || _menuHandled)
            {
                if (_menuHandled && age > 8f)
                {
                    _menuHandled = false;
                    _stepSince = now;
                }

                return true;
            }

            _menuHandled = true;
            NewbieShot(top.GetType().Name);
            switch (top)
            {
                case MainMenuWindow _:
                    if (++_newbieMenus > (ChapterPlan ? 30 : 14))
                    {
                        Debug.LogWarning("[Newbie] слишком много заходов в меню — конец");
                        _finishAt = now + 0.5f;
                        return true;
                    }

                    var step = CurrentStep();
                    Debug.Log("[Newbie] меню без стрелки, шаг: " + step);
                    switch (step)
                    {
                        case Zonk.Table.FirstStep.Quests: Click(top, "_quests"); break;
                        case Zonk.Table.FirstStep.Dice: Click(top, "_dice"); break;
                        case Zonk.Table.FirstStep.Campaign: Click(top, "_campaign"); break;
                        case Zonk.Table.FirstStep.TryOn: Click(top, "_shop"); break;
                        case Zonk.Table.FirstStep.None when ChapterPlan && (CampaignWins() < ChapterPlanWins || !_chapterNextVisited):
                            Debug.Log("[Newbie] глава: побед " + CampaignWins() + " → «Кампания»");
                            Click(top, "_campaign");
                            break;
                        default:
                            // Все шаги сделаны (или обучение не пройдено и стрелки нет — это ошибка, видно в журнале).
                            _finishAt = now + 1f;
                            break;
                    }

                    return true;
                case CampaignWindow _ when ChapterPlan:
                    // Глава: играть, пока босс не побеждён; после него — один заход (подсказка новой главы) и назад.
                    if (CampaignWins() < ChapterPlanWins)
                    {
                        Debug.Log("[Newbie] глава: побед " + CampaignWins() + " → «Играть»");
                        Click(top, "_play");
                    }
                    else
                    {
                        _chapterNextVisited = true;
                        Click(top, "_back");
                    }

                    return true;
                case CampaignWindow _:
                    if (!_newbieCampaignPlayed)
                    {
                        Debug.LogWarning("[Newbie] кампания без стрелки → «Играть»");
                        _newbieCampaignPlayed = true;
                        Click(top, "_play");
                    }
                    else
                    {
                        Click(top, "_back");
                    }

                    return true;
                case ChallengeWindow _:
                    Debug.Log("[Newbie] окно выбора → основная кнопка");
                    Click(top, "_primary");
                    return true;
                default:
                    Debug.Log("[Newbie] " + top.GetType().Name + " без стрелки → «Назад»");
                    PressBack(top);
                    return true;
            }
        }

        /// <summary>Нажать кнопку под стрелкой. Та же стрелка в третий раз — не нажимать (кнопка не ведёт дальше).</summary>
        private static bool FollowArrow(RectTransform target)
        {
            if (target == _lastArrow && ++_sameArrowClicks > 2)
            {
                Debug.LogWarning("[Newbie] стрелка на " + target.name + " не ведёт дальше");
                return false;
            }

            if (target != _lastArrow)
            {
                _lastArrow = target;
                _sameArrowClicks = 1;
            }

            var button = target.GetComponentInChildren<Button>(true) ?? target.GetComponentInParent<Button>();
            if (button == null)
            {
                Debug.LogWarning("[Newbie] под стрелкой нет кнопки: " + target.name);
                return false;
            }

            if (!button.interactable)
                Debug.LogWarning("[Newbie] кнопка под стрелкой выключена: " + target.name);
            Debug.Log("[Newbie] стрелка → " + PathOf(target));
            button.onClick.Invoke();
            return true;
        }

        private static string PathOf(Transform t)
        {
            var path = t.name;
            for (var p = t.parent; p != null && path.Length < 120; p = p.parent)
                path = p.name + "/" + path;
            return path;
        }

        private static void NewbieShot(string name)
        {
            Shot("n" + (++_newbieShots).ToString("000") + "_" + name);
        }

        /// <summary>Окно под верхним (под подсказкой обучения).</summary>
        private static UiWindow UnderTop()
        {
            var context = UnityEngine.Object.FindAnyObjectByType<SceneContext>();
            var ui = context != null && context.Container != null ? context.Container.TryResolve<IUiService>() as UiService : null;
            if (ui == null)
                return null;

            var info = FindField(typeof(UiService), "_open");
            var open = info != null ? info.GetValue(ui) as System.Collections.IList : null;
            return open != null && open.Count > 1 ? open[open.Count - 2] as UiWindow : null;
        }

        private static Zonk.Table.FirstStep CurrentStep()
        {
            var context = UnityEngine.Object.FindAnyObjectByType<SceneContext>();
            var steps = context != null && context.Container != null ? context.Container.TryResolve<Zonk.Table.FirstSteps>() : null;
            return steps != null ? steps.Current : Zonk.Table.FirstStep.None;
        }

        private static bool _chapterNextVisited;
        private static bool _shakeShown;

        /// <summary>
        /// Автопилот стакан не берёт, шаг «трясите и бросайте» сам не появится: один раз за прогон показать его рамку
        /// по лотку поверх первой подсказки партии (снимок следующим кадром, «Понятно» — как обычно).
        /// </summary>
        private static async UniTaskVoid ShakePreviewAsync(IUiService ui, Action<TutorialTipWindow> setup)
        {
            var window = await ui.OpenAsync<TutorialTipWindow>(System.Threading.CancellationToken.None, setup);
            await window.WaitCloseRequestAsync(System.Threading.CancellationToken.None);
            await ui.CloseAsync(window, System.Threading.CancellationToken.None);
        }

        private static bool ShowShakePreview()
        {
            if (_shakeShown)
                return false;

            _shakeShown = true;
            var context = UnityEngine.Object.FindAnyObjectByType<SceneContext>();
            var ui = context != null && context.Container != null ? context.Container.TryResolve<IUiService>() : null;
            var table = context != null && context.Container != null ? context.Container.TryResolve<Zonk.Presentation.TableView>() : null;
            var texts = ProjectContext.Instance.Container.TryResolve<Base.Core.Localization.ILocalization>();
            var palette = AssetDatabase.LoadAssetAtPath<UiConfig>("Assets/ZonkContent/Configs/Ui/UiConfig.asset");
            if (ui == null || table == null || table.Tray == null || texts == null)
                return false;

            // Окно напрямую: шаг обучения в своём месте показывается по своим условиям, тут нужен только вид.
            var tray = table.Tray.transform;
            var size = table.Tray.Size * 0.5f;
            ShakePreviewAsync(ui, w =>
            {
                w.ApplyStyle(palette != null ? palette.Palette : null);
                w.Setup(texts.Get("tutorial.ManualRollShake"));
                w.SetCaption(texts.Get("tutorial.caption.ManualRollShake"));
                w.PointAtArea(table.Tray.Center, tray.right * size.x, tray.forward * size.y, table.Camera.Camera);
            }).Forget();
            Debug.Log("[Newbie] показ шага «трясите» рамкой по лотку");
            _menuHandled = false;
            return true;
        }

        private static int CampaignWins()
        {
            var context = UnityEngine.Object.FindAnyObjectByType<SceneContext>();
            var tutorial = context != null && context.Container != null ? context.Container.TryResolve<Zonk.Table.TutorialDirector>() : null;
            return tutorial != null ? tutorial.CampaignWins : 0;
        }

        private static bool Guided()
        {
            var context = UnityEngine.Object.FindAnyObjectByType<SceneContext>();
            var tutorial = context != null && context.Container != null ? context.Container.TryResolve<Zonk.Table.TutorialDirector>() : null;
            return tutorial != null && tutorial.Guided;
        }

        /// <summary>Первая доступная кнопка-вариант окна выбора (находка, путь, покупка).</summary>
        private static void ClickFirstOption(PerkChoiceWindow window)
        {
            var info = FindField(window.GetType(), "_options");
            var options = info != null ? info.GetValue(window) as RectTransform : null;
            if (options == null)
                return;

            foreach (var button in options.GetComponentsInChildren<Button>(false))
            {
                if (button.interactable)
                {
                    button.onClick.Invoke();
                    return;
                }
            }
        }

        private static bool _quickWinRequested;

        private static void MatchTick(MatchHudWindow hud, float now)
        {
            var burst = BurstActive(hud, out var burstReady);
            if (!burst)
                _burstShown = false;

            // Плашку снимаем один раз, когда она вылетела целиком и ещё не гаснет: по таймеру при медленных кадрах
            // снимок попадал на исчезновение (полупрозрачный «ЗОНК!»). Пока плашка на экране — обычных кадров нет.
            if (burst)
            {
                if (_burstShown || !burstReady || _matchShots >= MatchShotsMax)
                    return;

                _burstShown = true;
                _bursts++;
                _matchShots++;
                Shot("20_burst_" + _matchShots.ToString("00"));
                _nextMatchShot = now + MatchEvery;
                return;
            }

            // Новичок: партию обучения доигрывает сам автопилот (шаги с целью), кампанию — быстрая победа.
            var quickAfter = NewbiePlan && Guided() ? 90 : 6;
            if (SessionState.GetBool(QuickWinKey, false) && _matchShots >= quickAfter && !_quickWinRequested)
            {
                _quickWinRequested = true;
                Zonk.Progress.DebugCheats.RequestMatchResult(true);
            }

            if (now < _nextMatchShot || _matchShots >= MatchShotsMax)
                return;

            _matchShots++;
            Shot("10_match_" + _matchShots.ToString("00"));
            _nextMatchShot = now + MatchEvery;
        }

        /// <summary>Плашка события на экране; ready — вылетела целиком (масштаб 1) и не гаснет (прозрачность 1).</summary>
        private static bool BurstActive(MatchHudWindow hud, out bool ready)
        {
            ready = false;
            var field = typeof(MatchHudWindow).GetField("_burst", BindingFlags.Instance | BindingFlags.NonPublic);
            var view = field != null ? field.GetValue(hud) as Component : null;
            if (view == null || !view.gameObject.activeInHierarchy)
                return false;

            var groupField = FindField(view.GetType(), "_group");
            var group = groupField != null ? groupField.GetValue(view) as CanvasGroup : null;
            ready = view.transform.localScale.x >= 0.97f && (group == null || group.alpha >= 0.99f);
            return true;
        }

        /// <summary>
        /// Броски игрока для снимков магазина (-shotRolls): стрит — все шесть в очки (горячие кости), снова шесть — две тройки
        /// (опять горячие), затем бросок без очков — Зонк. Дальше бросает ГСЧ.
        /// </summary>
        private static readonly int[][] JuicyRolls =
        {
            new[] { 1, 2, 3, 4, 5, 6 },
            new[] { 5, 5, 5, 1, 1, 1 },
            new[] { 2, 3, 4, 6, 2, 3 },
        };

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
            Zonk.Progress.DebugCheats.ShotRolls = null;
            SessionState.SetBool(RollsKey, false);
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
            File.WriteAllBytes(Path.Combine(OutFolder, name + ".png"), texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);
        }
    }
}
