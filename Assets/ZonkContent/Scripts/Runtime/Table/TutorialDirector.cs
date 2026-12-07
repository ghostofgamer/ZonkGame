using System;
using System.Collections.Generic;
using System.Threading;
using Base.Services.Analytics;
using Base.Services.Saves;
using Cysharp.Threading.Tasks;
using UnityEngine;
using Zonk.Configs;
using Zonk.Progress;
using Zonk.UI;
using Zonk.UI.Windows;

namespace Zonk.Table
{
    /// <summary>
    /// Обучение в сцене стола: когда впервые случается момент игры (TutorialTrigger), показывает его подсказку
    /// из GameConfig.Tutorial и запоминает её в сохранении. Одновременно видна одна подсказка: новая заменяет старую.
    /// Игра при этом не ждёт. В редакторе обучение можно проиграть заново: меню Zonk/Debug/Replay Tutorial.
    /// </summary>
    public sealed class TutorialDirector : IDisposable
    {
        private readonly IUiService _ui;
        private readonly GameConfig _config;
        private readonly ISaveStore _saves;
        private readonly UiKit _kit;
        private readonly IAnalytics _analytics;
        private readonly Zonk.Progress.ICampaignProgress _campaign;
        private readonly HashSet<string> _replayed = new HashSet<string>();
        private bool _replayCompleted;
        private TutorialTipWindow _tip;
        private bool _suspended;
        private CancellationTokenSource _tipCts;

        public TutorialDirector(IUiService ui, GameConfig config, ISaveStore saves, UiKit kit, IAnalytics analytics,
            [Zenject.InjectOptional] Zonk.Progress.ICampaignProgress campaign = null)
        {
            _campaign = campaign;
            _ui = ui;
            _config = config;
            _saves = saves;
            _kit = kit;
            _analytics = analytics;
        }

#if UNITY_EDITOR
        public const string ReplayEditorKey = "Zonk.ReplayTutorial";
#endif

        private TutorialSave Data => _saves.Get<TutorialSave>(SaveKeys.Tutorial);

        /// <summary>Подсказка видна или убрана: HUD прячет свою строку подсказки, чтобы они не спорили и не наезжали друг на друга.</summary>
        public event Action<bool> TipVisibleChanged;

        /// <summary>Спрятать подсказку на время окна поверх партии (пауза). Подсказка, открытая в это время, тоже ждёт.</summary>
        public void Suspend(bool suspended)
        {
            _suspended = suspended;
            if (_tip != null)
                _tip.gameObject.SetActive(!suspended);
        }

        /// <summary>Показать подсказку момента, если она есть и ещё не показывалась.</summary>
        public void Show(TutorialTrigger trigger)
        {
            if (TakeText(trigger, out var text))
                ShowTipAsync(text, KeepText(trigger) ? Caption(trigger, null) : null, null, null, false, default, 0f, null, null, KeepText(trigger)).Forget();
        }

        /// <summary>То же с кругом и стрелкой на элементе интерфейса.</summary>
        public void ShowPointing(TutorialTrigger trigger, RectTransform target, RectTransform second = null, object captionArg = null)
        {
            if (TakeText(trigger, out var text))
                ShowTipAsync(text, Caption(trigger, captionArg), target, second, false, default, 0f, null, null, KeepText(trigger)).Forget();
        }

        /// <summary>То же с кругом и стрелкой на точке стола, радиус в метрах; others — ещё круги без стрелки.</summary>
        public void ShowPointing(TutorialTrigger trigger, Vector3 point, float radius, Camera camera, IReadOnlyList<Vector3> others = null)
        {
            if (TakeText(trigger, out var text))
                ShowTipAsync(text, Caption(trigger, null), null, null, true, point, radius, camera, others).Forget();
        }

        /// <summary>
        /// Стрелка первого шага (FirstSteps): в отличие от ShowPointing появляется снова при каждом заходе, пока шаг не сделан,
        /// но не больше TutorialConfig.GoalRepeats раз — дальше горит только значок на кнопке. Вернёт, показана ли.
        /// </summary>
        public bool ShowGoal(TutorialTrigger trigger, RectTransform target)
        {
            if (target == null || !_saves.IsLoaded || _config.Tutorial == null)
                return false;

            var step = _config.Tutorial.Find(trigger);
            if (step == null || string.IsNullOrEmpty(step.TextKey))
                return false;

            var id = TriggerId(trigger);
            var data = Data;
            if (GoalShowCount(data, id) >= Mathf.Max(1, _config.Tutorial.GoalRepeats))
                return false;

            data.GoalShows.Add(id);
            if (!data.Seen.Contains(id))
            {
                data.Seen.Add(id);
                // Воронка первых шагов: первый показ каждого шага.
                _analytics?.Track("tutorial", "step", id);
            }

            _saves.RequestSave();
            ShowTipAsync(_kit.T(step.TextKey), Caption(trigger, null), target, null, false, default, 0f, null).Forget();
            return true;
        }

        private static int GoalShowCount(TutorialSave data, string id)
        {
            var count = 0;
            for (var i = 0; i < data.GoalShows.Count; i++)
            {
                if (data.GoalShows[i] == id)
                    count++;
            }

            return count;
        }

        /// <summary>Перевести стрелку открытой подсказки на другой элемент (окно пересобрало кнопки).</summary>
        public void MoveTip(RectTransform target)
        {
            if (_tip != null && target != null)
                _tip.PointAt(target);
        }

        /// <summary>Поменять круги открытой подсказки: тот же шаг, другие цели.</summary>
        public void MoveTip(Vector3 point, float radius, Camera camera, IReadOnlyList<Vector3> others = null)
        {
            if (_tip != null)
                _tip.PointAt(point, radius, camera, others);
        }

        private string Caption(TutorialTrigger trigger, object arg)
        {
            var key = _config.Tutorial.Find(trigger).CaptionKey;
            if (string.IsNullOrEmpty(key))
                return string.Empty;

            return arg != null ? _kit.T(key, arg) : _kit.T(key);
        }

        /// <summary>Подсказка момента будет показана: есть в конфиге и ещё не показывалась. Чтобы не считать цель стрелки зря.</summary>
        public bool ShouldShow(TutorialTrigger trigger)
        {
            var step = _config.Tutorial != null ? _config.Tutorial.Find(trigger) : null;
            if ((IsGuidedStep(trigger) && !Guided) || (IsOnboardingStep(trigger) && !Onboarding))
                return false;

            return step != null && !string.IsNullOrEmpty(step.TextKey) && _saves.IsLoaded && !IsSeen(TriggerId(trigger))
                   && WithinWins(step);
        }

        /// <summary>Пороги шага (TutorialStep.MinWins, MaxWins): сколько соперников кампании побеждено. Без кампании — да.</summary>
        private bool WithinWins(TutorialStep step)
        {
            if (_campaign == null || (step.MaxWins <= 0 && step.MinWins <= 0))
                return true;

            var wins = CampaignWins;
            return (step.MaxWins <= 0 || wins <= step.MaxWins) && wins >= step.MinWins;
        }

        /// <summary>Сколько соперников кампании побеждено (все главы, с грозными). Зовётся до показа шага: циклы без выделения памяти.</summary>
        public int CampaignWins
        {
            get
            {
                if (_campaign == null)
                    return 0;

                var count = 0;
                var chapters = _campaign.Chapters;
                for (var c = 0; c < chapters.Count; c++)
                {
                    var chapter = chapters[c];
                    if (chapter == null)
                        continue;
                    for (var i = 0; i < chapter.Opponents.Count; i++)
                    {
                        if (chapter.Opponents[i] != null && _campaign.IsBeaten(chapter.Opponents[i]))
                            count++;
                    }

                    for (var i = 0; i < chapter.DreadBosses.Count; i++)
                    {
                        if (chapter.DreadBosses[i] != null && _campaign.IsBeaten(chapter.DreadBosses[i]))
                            count++;
                    }
                }

                return count;
            }
        }

        /// <summary>Идёт партия обучения: шаги с целью работают только в ней и не мешают обычным партиям и игре вдвоём.</summary>
        public bool Guided { get; set; }

        private static bool IsGuidedStep(TutorialTrigger trigger)
        {
            return trigger == TutorialTrigger.BeforeFirstRoll || trigger == TutorialTrigger.ChooseDice || trigger == TutorialTrigger.AfterKeep ||
                   trigger == TutorialTrigger.ManualRoll || trigger == TutorialTrigger.ManualRollShake;
        }

        private static bool IsOnboardingStep(TutorialTrigger trigger)
        {
            return trigger >= TutorialTrigger.MenuQuests && trigger <= TutorialTrigger.CampaignPlay;
        }

        /// <summary>
        /// Обучение пройдено в версии со знакомством (до 04.12 по нему шли стрелки). Стрелки первых шагов теперь ведёт
        /// FirstSteps по состоянию сохранения, флаг остался для аналитики (onboarding_done) и старых сохранений.
        /// </summary>
        public bool Onboarding => _saves.IsLoaded && (ReplayInEditor() ? _replayCompleted : Data.Onboarding);

        public void EndOnboarding()
        {
            var data = Data;
            if (!data.Onboarding)
                return;

            data.Onboarding = false;
            _saves.RequestSave();
            _analytics?.Track("tutorial", "step", "onboarding_done");
        }

        /// <summary>
        /// Обучение ещё не пройдено: в меню только его кнопка. Сохранения, где выбор костей и решение уже показывались
        /// (игрок дошёл до них, в том числе из прежней версии обучения), считаются прошедшими: второй раз не запираем.
        /// </summary>
        public bool NeedsFirstMatch
        {
            get
            {
                if (!_saves.IsLoaded)
                    return false;
                if (ReplayInEditor())
                    return !_replayCompleted;

                var data = Data;
                return !data.Completed && !data.Seen.Contains(TriggerId(TutorialTrigger.AfterKeep));
            }
        }

        /// <summary>Партия обучения сыграна до конца.</summary>
        public void CompleteFirstMatch()
        {
            _replayCompleted = true;
            var data = Data;
            if (data.Completed)
                return;

            data.Completed = true;
            data.Onboarding = true;
            _saves.RequestSave();
            _analytics?.Track("tutorial", "step", "completed");
        }

        /// <summary>Каждый шаг показывается один раз. Replay Tutorial не считает сохранение: шаги идут заново, но тоже по разу за запуск.</summary>
        private bool IsSeen(string id)
        {
            return ReplayInEditor() ? _replayed.Contains(id) : Data.Seen.Contains(id);
        }

        private bool TakeText(TutorialTrigger trigger, out string text)
        {
            text = null;
            if (!ShouldShow(trigger))
                return false;

            var id = TriggerId(trigger);
            _replayed.Add(id);
            var data = Data;
            if (!data.Seen.Contains(id))
            {
                data.Seen.Add(id);
                _saves.RequestSave();

                // Воронка обучения: tutorial → step → момент. По числу игроков на каждом шаге видно, где уходят новички.
                _analytics?.Track("tutorial", "step", id);
            }

            text = _kit.T(_config.Tutorial.Find(trigger).TextKey);
            return true;
        }

        /// <summary>Подсказка момента уже показывалась игроку.</summary>
        public bool WasSeen(TutorialTrigger trigger)
        {
            return _saves.IsLoaded && IsSeen(TriggerId(trigger));
        }

        /// <summary>Убрать подсказку (конец партии, уход из меню).</summary>
        public void Hide()
        {
            _tipCts?.Cancel();
        }

        public void Dispose()
        {
            Hide();
        }

        private bool KeepText(TutorialTrigger trigger)
        {
            var step = _config.Tutorial != null ? _config.Tutorial.Find(trigger) : null;
            return step != null && step.KeepText;
        }

        /// <summary>То же с рамкой по прямоугольнику стола (весь лоток): центр и половины сторон в мире.</summary>
        public void ShowPointingArea(TutorialTrigger trigger, Vector3 center, Vector3 halfX, Vector3 halfZ, Camera camera)
        {
            if (TakeText(trigger, out var text))
                ShowTipAsync(text, Caption(trigger, null), null, null, true, center, 0f, camera, null, false, true, halfX, halfZ).Forget();
        }

        private async UniTaskVoid ShowTipAsync(string text, string caption, RectTransform target, RectTransform second, bool hasPoint, Vector3 point, float radius, Camera camera, IReadOnlyList<Vector3> others = null, bool keepText = false,
            bool area = false, Vector3 halfX = default, Vector3 halfZ = default)
        {
            // Прежняя подсказка закрывается: видна только последняя.
            Hide();
            var cts = new CancellationTokenSource();
            _tipCts = cts;
            TipVisibleChanged?.Invoke(true);
            TutorialTipWindow tip = null;
            try
            {
                tip = await _ui.OpenAsync<TutorialTipWindow>(cts.Token, w =>
                {
                    w.ApplyStyle(_config.Ui != null ? _config.Ui.Palette : null);
                    w.Setup(text);
                    w.SetCaption(caption);
                    w.KeepText(keepText);
                    if (target != null)
                        w.PointAt(target, second);
                    else if (area)
                        w.PointAtArea(point, halfX, halfZ, camera);
                    else if (hasPoint)
                        w.PointAt(point, radius, camera, others);
                });
                _tip = tip;
                if (_suspended)
                    tip.gameObject.SetActive(false);
                await tip.WaitCloseRequestAsync(cts.Token);
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                if (tip != null)
                    _ui.CloseAsync(tip, CancellationToken.None).Forget();
                if (_tip == tip)
                    _tip = null;
                if (_tipCts == cts)
                {
                    _tipCts = null;
                    TipVisibleChanged?.Invoke(false);
                }
                cts.Dispose();
            }
        }

        // Имена моментов (ID в сохранении): Show зовут на каждом ходу партии, строка создаётся один раз на момент.
        private static readonly string[] TriggerIds = new string[Enum.GetValues(typeof(TutorialTrigger)).Length];

        private static string TriggerId(TutorialTrigger trigger)
        {
            var index = (int)trigger;
            if (index < 0 || index >= TriggerIds.Length)
                return trigger.ToString();
            return TriggerIds[index] ?? (TriggerIds[index] = trigger.ToString());
        }

        private static bool ReplayInEditor()
        {
#if UNITY_EDITOR
            return UnityEditor.EditorPrefs.GetBool(ReplayEditorKey, false);
#else
            return false;
#endif
        }
    }
}
