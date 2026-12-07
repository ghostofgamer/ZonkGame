using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using Zonk.Configs;
using Zonk.Core.Ai;
using Zonk.Core.Dice;
using Zonk.Core.Match;
using Zonk.Core.Progress;
using Zonk.Presentation;
using Zonk.Progress;
using Zonk.UI;
using Zonk.UI.Rules;
using Zonk.UI.Windows;

namespace Zonk.MatchFlow
{
    /// <summary>Итог партии для режима: кто победил, сдался ли местный игрок.</summary>
    public sealed class MatchOutcome
    {
        public ZonkMatch Match;
        public int Winner = -1;
        public bool Surrendered;

        /// <summary>Местный игрок вышел в меню без поражения: RunAsync завершается MatchAbandonedException.</summary>
        public bool Abandoned;

        /// <summary>Режим партии для статистики (ID состояния стола: campaign, tower, endless_run); пусто — не задан.</summary>
        public string Mode;

        /// <summary>Сколько секунд шла партия (без загрузки).</summary>
        public float Seconds;
    }

    /// <summary>
    /// Игрок вышел из партии в меню из окна паузы. Партия не считается: ни итогов, ни статистики, ни опыта.
    /// Режим её не ловит: TableFlow возвращает в меню, меню убирает стол (как после ошибки, но без возврата ставки и энергии).
    /// </summary>
    public sealed class MatchAbandonedException : Exception
    {
    }

    /// <summary>
    /// Проводит партию: ядро правил (ZonkMatch) решает, контроллеры выбирают, MatchPresenter показывает,
    /// HUD даёт кнопки. Режимы (игра вдвоём, кампания, позже онлайн) только собирают участников и настройки.
    /// </summary>
    public sealed class MatchRunner
    {
        /// <summary>Тег события заданий: игрок бросил кости своей рукой (CustomEventGoal).</summary>
        public const string ManualRollTag = "manual_roll";

        private readonly TableView _table;
        private readonly MatchPresenter _presenter;
        private readonly ReactionDirector _reactions;
        private readonly IChatChannel _chat;
        private readonly UiKit _kit;
        private readonly GameConfig _config;
        private readonly IGameSettings _settings;
        private readonly ContentDatabase _content;
        private readonly IUiService _ui;
        private readonly IQuestService _quests;
        private readonly IDieMastery _mastery;
        private readonly IPlayerRecords _records;
        private readonly ITalents _talents;
        private readonly Zonk.Table.TutorialDirector _tutorial;
        private bool _paused;
        private Action<IReadOnlyList<int>> _chooseTips;
        private readonly List<Vector3> _tipDice = new List<Vector3>();

        public MatchRunner(TableView table, MatchPresenter presenter, ReactionDirector reactions, IChatChannel chat, UiKit kit,
            GameConfig config, IGameSettings settings, ContentDatabase content, IUiService ui, IQuestService quests,
            IDieMastery mastery, Zonk.Table.TutorialDirector tutorial, IPlayerRecords records,
            [Zenject.InjectOptional] ITalents talents)
        {
            _talents = talents;
            _records = records;
            _tutorial = tutorial;
            _quests = quests;
            _mastery = mastery;
            _table = table;
            _presenter = presenter;
            _reactions = reactions;
            _chat = chat;
            _kit = kit;
            _config = config;
            _settings = settings;
            _content = content;
            _ui = ui;
        }

        /// <summary>
        /// «Выйти в меню» в паузе — поражение (сдача), а не выход без результата. Ставит режим с сердцами (ModeMatch) на время
        /// своей партии: забег и башня, иначе выход спасал бы сердце. Кампания и игра вдвоём — false.
        /// </summary>
        public bool ExitCountsAsLoss { get; set; }

        public async UniTask<MatchOutcome> RunAsync(MatchSettings settings, IReadOnlyList<MatchParticipant> participants,
            CancellationToken ct)
        {
            var match = new ZonkMatch(settings);
            var outcome = new MatchOutcome { Match = match };
            var startedAt = Time.realtimeSinceStartup;

            var phrases = _content.All<PhraseConfig>();
            phrases.Sort((a, b) => a.Order.CompareTo(b.Order));

            using (var surrenderCts = CancellationTokenSource.CreateLinkedTokenSource(ct))
            using (var surrenderAskCts = CancellationTokenSource.CreateLinkedTokenSource(ct))
            {
                var token = surrenderCts.Token;
                // Модели стаканов — заранее: в партии они ставятся сразу (префабы грузятся по требованию).
                await _presenter.PreloadCupsAsync(participants, ct);
                var hud = await _ui.OpenAsync<MatchHudWindow>(ct, w => w.Setup(phrases, participants));
                // Общие правила партии (башня, забег, боссы) — на столе всю партию, не только в окне перед ней.
                hud.SetRules(RuleTexts.HasAny(settings.Modifiers) ? RuleTexts.List(settings.Modifiers, _kit.T, _kit.Language) : null);
                hud.Refresh(match);

                _presenter.PrepareMatch(participants, settings.Seed);
                _reactions.Begin(participants, _table.UiRoot, token);

                var controllers = CreateControllers(participants, hud, settings.Seed);
                var progress = new ProgressTracking(participants);

                void OnPhraseChosen(PhraseConfig phrase)
                {
                    _chat.Send(LocalSpeaker(match, participants), phrase);
                }

                void OnPhraseReceived(int from, PhraseConfig phrase)
                {
                    _reactions.Say(from, _kit.T(phrase.NameKey));
                    _reactions.Fire(from, null, MatchEventType.PhraseReceived);
                }

                void OnPause()
                {
                    PauseAsync(surrenderCts, outcome, VsAi(participants), surrenderAskCts.Token).Forget();
                }

                // Памятка комбинаций прямо из партии: партия стоит, пока открыты правила.
                void OnRules()
                {
                    RulesPauseAsync(surrenderAskCts.Token).Forget();
                }

                // Свернули приложение или скрыли вкладку: партия ждёт. Во время рекламы время уже стоит, окно не нужно.
                void OnFocusChanged(bool hasFocus)
                {
                    if (!hasFocus && Time.timeScale > 0f)
                        OnPause();
                }

                hud.PhraseChosen += OnPhraseChosen;
                hud.PauseRequested += OnPause;
                hud.RulesRequested += OnRules;
                _tutorial.TipVisibleChanged += hud.SetHintHidden;
                Application.focusChanged += OnFocusChanged;
                _chat.Received += OnPhraseReceived;

#if UNITY_EDITOR || GAME_CHEATS
                // Меню Zonk/Tools/Cheats (в тестовой сборке — CheatInput): мгновенная победа или поражение, чтобы проверять итоги, не играя партию.
                var forced = false;
                void OnForceResult(bool localWins)
                {
                    if (forced || match.Phase == MatchPhase.Finished)
                        return;

                    forced = true;
                    var local = LocalSpeaker(match, participants);
                    match.DebugFinish(localWins ? local : (local == 0 ? 1 : 0), DebugCheats.ForcedMargin);
                    surrenderCts.Cancel();
                }

                DebugCheats.MatchResultRequested += OnForceResult;
#endif

                try
                {
                    _reactions.Fire(-1, MatchEventType.MatchStarted, MatchEventType.MatchStarted);
                    while (match.Phase != MatchPhase.Finished)
                        await PlayTurnAsync(match, controllers, hud, progress, token);

                    outcome.Winner = match.Winner != null ? match.Winner.Index : -1;
                    hud.Refresh(match);
                    _reactions.Fire(outcome.Winner, MatchEventType.Won, MatchEventType.Lost);
                }
                catch (OperationCanceledException) when (outcome.Surrendered && !ct.IsCancellationRequested)
                {
                    // Сдался местный игрок: победа остальным, партия закрывается без исключения.
                    outcome.Winner = LocalSpeaker(match, participants) == 0 ? 1 : 0;
                }
                catch (OperationCanceledException) when (outcome.Abandoned && !ct.IsCancellationRequested)
                {
                    // Исключение для режима — ниже, когда HUD уже закрыт.
                }
#if UNITY_EDITOR || GAME_CHEATS
                catch (OperationCanceledException) when (forced && !ct.IsCancellationRequested)
                {
                    outcome.Winner = match.Winner != null ? match.Winner.Index : -1;
                    hud.Refresh(match);
                }
#endif
                finally
                {
#if UNITY_EDITOR || GAME_CHEATS
                    DebugCheats.MatchResultRequested -= OnForceResult;
#endif
                    // Партия кончилась любым путём: окно паузы не должно остаться поверх итогов.
                    surrenderAskCts.Cancel();
                    _tutorial.Hide();
                    hud.PhraseChosen -= OnPhraseChosen;
                    hud.PauseRequested -= OnPause;
                    hud.RulesRequested -= OnRules;
                    _tutorial.TipVisibleChanged -= hud.SetHintHidden;
                    StopChooseTips();
                    Application.focusChanged -= OnFocusChanged;
                    _chat.Received -= OnPhraseReceived;
                    await _ui.CloseAsync(hud, CancellationToken.None);
                }
            }

            if (outcome.Abandoned)
                throw new MatchAbandonedException();

            outcome.Seconds = Time.realtimeSinceStartup - startedAt;
            return outcome;
        }

        /// <summary>Подсказка лучшего хода: взят талант, включена в настройках, партия против соперника (не вдвоём).</summary>
        private AiProfile HintProfile(IReadOnlyList<MatchParticipant> participants)
        {
            if (_talents == null || _talents.Value(TalentEffect.BestMoveHint) <= 0f || !_settings.BestMoveHint)
                return null;

            if (!VsAi(participants))
                return null;

            return _config.HintAi != null ? _config.HintAi.ToProfile() : AiProfile.CreateDefault();
        }

        private static bool VsAi(IReadOnlyList<MatchParticipant> participants)
        {
            for (var i = 0; i < participants.Count; i++)
            {
                if (participants[i].Controller == ControllerKind.Ai)
                    return true;
            }

            return false;
        }

        private List<IPlayerController> CreateControllers(IReadOnlyList<MatchParticipant> participants, MatchHudWindow hud, ulong seed)
        {
            var controllers = new List<IPlayerController>(participants.Count);
            for (var i = 0; i < participants.Count; i++)
            {
                var participant = participants[i];
                var index = i;
                switch (participant.Controller)
                {
                    case ControllerKind.Ai:
                        controllers.Add(new AiPlayerController(participant.AiProfile, participant.AiThinkDelay,
                            new SplitMixRandom(seed * 31 + (ulong)i + 7), _table.Dice, () => _settings.Speed,
                            () => _reactions.Fire(index, MatchEventType.Thinking, null)));
                        break;
                    default:
#if UNITY_EDITOR
                        // Снимки игры (Zonk/Debug/Capture Shots): за человека ходит ИИ, остальное как у человека.
                        if (Zonk.Utils.DebugAutopilot.Enabled)
                        {
                            controllers.Add(new AiPlayerController(AiProfile.CreateDefault(), _config.DefaultAiThinkDelay,
                                new SplitMixRandom(seed * 31 + (ulong)i + 7), _table.Dice, () => _settings.Speed, null));
                            break;
                        }
#endif
                        // Remote появится вместе с онлайном; до тех пор все люди играют с этого экрана.
                        controllers.Add(new LocalPlayerController(hud, _table.Dice, _presenter, _kit, HintProfile(participants)));
                        break;
                }
            }

            return controllers;
        }


        /// <summary>
        /// Шаги выбора костей. Круги сразу на всех костях с очками, остальные в тени: так видно, какие дают очки. Выбранная
        /// кость из кругов уходит. Пока выбраны не все, шаг не кончается: иначе новичок заберёт 50 там, где лежат 500.
        /// Когда выбраны все, рамка на «Продолжить» и «Забрать»: объяснять их можно только сейчас, после решения этих кнопок
        /// на экране уже нет. Выбрать меньше не запрещено: кнопки работают и при круге на костях.
        /// </summary>
        private void StartChooseTips(ZonkMatch match, MatchHudWindow hud)
        {
            var explainDecision = _tutorial.ShouldShow(TutorialTrigger.AfterKeep);
            var guidingDice = false;
            if (_tutorial.ShouldShow(TutorialTrigger.ChooseDice) && _presenter.ScoringDiceFocus(match, null, _tipDice, out var die, out var radius))
            {
                guidingDice = true;
                _tutorial.ShowPointing(TutorialTrigger.ChooseDice, die, radius, _table.Camera.Camera, _tipDice);
            }
            else if (!explainDecision)
            {
                return;
            }

            _chooseTips = selection =>
            {
                if (!guidingDice && !explainDecision)
                    return;

                if (_presenter.ScoringDiceFocus(match, selection, _tipDice, out var next, out var nextRadius))
                {
                    if (guidingDice)
                        _tutorial.MoveTip(next, nextRadius, _table.Camera.Camera, _tipDice);
                    return;
                }

                if (guidingDice)
                {
                    guidingDice = false;
                    _tutorial.Hide();
                }

                if (explainDecision && match.EvaluateSelection(selection).IsValid)
                {
                    explainDecision = false;
                    _tutorial.ShowPointing(TutorialTrigger.AfterKeep, hud.RollButton, hud.BankButton);
                }
            };
            _table.Dice.SelectionChanged += _chooseTips;
        }

        /// <summary>Решение принято: шаги выбора костей кончились.</summary>
        private void StopChooseTips()
        {
            if (_chooseTips == null)
                return;

            _table.Dice.SelectionChanged -= _chooseTips;
            _chooseTips = null;
            _tutorial.Hide();
        }

        private async UniTask PlayTurnAsync(ZonkMatch match, IReadOnlyList<IPlayerController> controllers, MatchHudWindow hud,
            ProgressTracking progress, CancellationToken ct)
        {
            var player = match.CurrentPlayerIndex;
            var controller = controllers[player];
            progress.Turn[player].Reset();
            hud.SetHot(false);
            var local = progress.IsLocal(player);
            var guidingGrab = false;

            // Игра вдвоём за одним экраном: чей ход — крупно, имя цветом игрока. Можно передать телефон.
            var turnFeel = _config.Feel;
            if (progress.HotSeat && turnFeel != null && turnFeel.HotSeatTurnBurstHold > 0f)
            {
                var participant = progress.Participants[player];
                await hud.BurstAsync(participant.Name, _kit.T("hotseat.yourTurn"), participant.Color, false, turnFeel.HotSeatTurnBurstHold, ct);
            }
            if (!local)
            {
                _tutorial.Show(TutorialTrigger.OpponentTurn);
            }
            else if (_tutorial.ShouldShow(TutorialTrigger.BeforeFirstRoll))
            {
                // Шаг 1: кнопка. Шаг 2, перед следующим броском: стакан своей рукой. Кнопка работает и там: застрять негде.
                _tutorial.ShowPointing(TutorialTrigger.BeforeFirstRoll, hud.RollButton, null, match.Rules.TargetScore);
                match.ProtectNextRollFromZonk();
            }
            else
            {
                guidingGrab = ShowGrabTip(player);
                // Обучение по ходу главы 1 (07.12): только против соперника (не вдвоём) и не поверх подсказки стакана.
                if (!guidingGrab && !progress.HotSeat)
                    ShowOpponentHints(progress, hud);
            }

            hud.Refresh(match);
            await _presenter.BeginTurnAsync(player, ct);
            await controller.WaitRollAsync(match, ct);

            // Игрок сделал то, о чём просила подсказка: она и стрелка больше не нужны.
            if (local)
                FinishGrabTip(guidingGrab);

            while (true)
            {
                var roll = match.Roll();
                RecordRoll(progress, player, roll);
                await _presenter.PlayRollAsync(roll, ct);

                // Кости брошены: круг над лотком с призывом трясти больше не нужен.
                if (guidingGrab)
                {
                    guidingGrab = false;
                    _tutorial.Hide();
                }

                hud.SetHint(string.Empty);
                if (_presenter.LastRollManual && local && !progress.HotSeat)
                    _quests.Report(QuestEvent.CustomEvent(ManualRollTag));

                // Зонк, но сгорел заряд спасения (находка забега): ход продолжается, те же кости — в стакан и снова бросок.
                if (roll.ZonkSaved)
                {
                    hud.Refresh(match);
                    await hud.ToastAsync(_kit.T("match.zonkSaved", match.Players[player].ZonkSavesLeft), UiColors.Gold, 0.8f, ct);
                    await _presenter.PrepareNextRollAsync(match, ct);
                    await controller.WaitRollAsync(match, ct);
                    continue;
                }

                if (roll.IsZonk)
                {
                    if (local)
                        _tutorial.Show(TutorialTrigger.Zonk);
                    hud.Refresh(match);
                    _reactions.Fire(player, MatchEventType.SelfZonk, MatchEventType.OtherZonk);
                    hud.SetHot(false);
                    // Под «ЗОНК!» — что ещё случилось со счётом: страховка (находка забега) оставила часть хода, штраф снял.
                    // Без подписи страховки очки появлялись молча («откуда 37?» — тест автора 13.11).
                    string caption = null;
                    if (roll.TurnEnd.Saved > 0)
                        caption = _kit.T("match.insured", roll.TurnEnd.Saved);
                    if (roll.TurnEnd.Penalty > 0)
                    {
                        var penalty = _kit.T("match.penalty", roll.TurnEnd.Penalty);
                        caption = caption == null ? penalty : caption + " · " + penalty;
                    }
                    var burst = hud.BurstAsync(_kit.T("match.zonk"), caption, UiColors.Bad, false, 0.7f, ct);
                    await _presenter.PlayZonkAsync(player, ct);
                    await burst;
                    return;
                }

                if (local)
                    StartChooseTips(match, hud);

                TurnDecision decision;
                try
                {
                    decision = await controller.DecideAsync(match, ct);
                }
                finally
                {
                    StopChooseTips();
                }

                var keep = match.Keep(decision.Keep);
                OnKeep(progress, player, keep);

                // Очки всплывают над костями, пока они ещё лежат в лотке.
                if (keep.Score != null)
                    hud.ShowKeepScore(_presenter.PopupPoint(keep.KeptDice), _presenter.TableCamera, keep.Score.Score,
                        ComboNames.KeyFor(keep.Score), keep.HotDice || keep.Score.Score >= _config.BigKeepScore);
                if (local && keep.HotDice)
                    _tutorial.Show(TutorialTrigger.HotDice);
                hud.Refresh(match);
                await _presenter.PlayKeepAsync(keep, ct);

                // Крупная комбинация: соперник может в сердцах ударить по столу.
                if (!keep.HotDice && keep.Score.Score >= _config.BigKeepScore)
                {
                    _reactions.Fire(player, MatchEventType.SelfBigKeep, MatchEventType.OtherBigKeep);

                    // Плашка-взрыв: название комбинации крупно и очки под ним. Событие редкое — строка собирается здесь.
                    var feel = _config.Feel;
                    var comboKey = ComboNames.KeyFor(keep.Score);
                    if (feel != null && feel.BigKeepBurstHold > 0f && !string.IsNullOrEmpty(comboKey))
                        await hud.BurstAsync(_kit.T(comboKey), "+" + keep.Score.Score, UiColors.Gold, false, feel.BigKeepBurstHold, ct);
                }

                if (keep.HotDice)
                {
                    _reactions.Fire(player, MatchEventType.SelfHotDice, MatchEventType.OtherHotDice);
                    hud.SetHot(true);
                    await hud.BurstAsync(_kit.T("match.hotDice"), null, UiColors.ButtonAccent, true, 0.6f, ct);
                }

                if ((decision.Bank && match.CanBank) || !match.CanRollAgain)
                {
                    var end = match.Bank();
                    OnBank(progress, player, end.Banked);
                    hud.SetHot(false);
                    if (local)
                        _tutorial.Show(TutorialTrigger.Bank);
                    if (end.StartedFinalRound)
                        _tutorial.Show(TutorialTrigger.FinalRound);
                    hud.Refresh(match);
                    if (end.Banked >= _config.BigBankScore)
                        _reactions.Fire(player, MatchEventType.SelfBigBank, MatchEventType.OtherBigBank);

                    var toast = hud.ToastAsync("+" + end.Banked, UiColors.Gold, 0.5f, ct);
                    await _presenter.PlayBankAsync(player, ct);
                    await toast;

                    if (end.StartedFinalRound && !end.MatchFinished)
                        await hud.ToastAsync(_kit.T("match.finalRoundStarted", match.Players[player].Name), UiColors.Gold, 0.9f, ct);
                    return;
                }

                if (match.DiceInHandCount <= 2 && match.TurnScore >= _config.RiskyRollScore)
                    _reactions.Fire(player, MatchEventType.SelfRiskyRoll, null);

                // «Продолжить»: оставшиеся кости — в стакан, камера — в ракурс броска, затем бросок как в начале хода:
                // кнопкой или своей рукой.
                await _presenter.PrepareNextRollAsync(match, ct);
                if (local)
                    guidingGrab = ShowGrabTip(player);
                await controller.WaitRollAsync(match, ct);
                if (local)
                    FinishGrabTip(guidingGrab);
            }
        }

        /// <summary>
        /// Шаг «потрясите стакан сами»: круг на стакане перед ближайшим броском игрока после того, как он научился выбирать
        /// кости. Кнопка «Бросить» работает и здесь: застрять негде. Возвращает true, если шаг показан.
        /// </summary>
        /// <summary>
        /// Подсказки партии против соперника, по одной за ход: босс — его правила действуют на обоих; иначе — книга «?» с комбинациями.
        /// Каждая один раз (порог побед — в Tutorial.asset). Не в партии обучения: там свои шаги.
        /// </summary>
        private void ShowOpponentHints(ProgressTracking progress, MatchHudWindow hud)
        {
            if (_tutorial.Guided)
                return;

            OpponentConfig opponent = null;
            for (var i = 0; i < progress.Participants.Count; i++)
            {
                if (progress.Participants[i].Opponent != null)
                    opponent = progress.Participants[i].Opponent;
            }

            if (opponent == null)
                return;

            if (opponent.IsBoss && _tutorial.ShouldShow(TutorialTrigger.BossMatch))
            {
                _tutorial.Show(TutorialTrigger.BossMatch);
                return;
            }

            if (hud.RulesButton != null && _tutorial.ShouldShow(TutorialTrigger.RulesBook))
                _tutorial.ShowPointing(TutorialTrigger.RulesBook, hud.RulesButton);
        }

        private bool ShowGrabTip(int player)
        {
            if (!_presenter.ManualRollEnabled || !_tutorial.WasSeen(TutorialTrigger.ChooseDice) ||
                !_tutorial.ShouldShow(TutorialTrigger.ManualRoll))
                return false;

            var cup = _presenter.CupFocus(player, out var radius);
            _tutorial.ShowPointing(TutorialTrigger.ManualRoll, cup, radius, _table.Camera.Camera);
            return true;
        }

        /// <summary>Игрок решил бросать: подсказка уходит; если он взял стакан по шагу — показать, куда толкать.</summary>
        private void FinishGrabTip(bool guidingGrab)
        {
            _tutorial.Hide();
            if (guidingGrab && _presenter.IsHoldingCup)
            {
                // Рамка по всему лотку (07.12, предложение автора): бросать можно куда угодно в лоток, не в точку.
                var tray = _table.Tray.transform;
                var size = _table.Tray.Size * 0.5f;
                _tutorial.ShowPointingArea(TutorialTrigger.ManualRollShake, _table.Tray.Center, tray.right * size.x, tray.forward * size.y,
                    _table.Camera.Camera);
            }
        }

        /// <summary>
        /// Прогресс игрока за партию: задания получают ходы людей, мастерство костей — только партии против соперников
        /// (в игре вдвоём с самим собой очки копить нельзя).
        /// </summary>
        private sealed class ProgressTracking
        {
            public ProgressTracking(IReadOnlyList<MatchParticipant> participants)
            {
                Participants = participants;
                Turn = new TurnDiceScore[participants.Count];
                for (var i = 0; i < Turn.Length; i++)
                    Turn[i] = new TurnDiceScore();

                HotSeat = true;
                foreach (var participant in participants)
                    HotSeat &= participant.Controller != ControllerKind.Ai;
            }

            public IReadOnlyList<MatchParticipant> Participants { get; }
            public TurnDiceScore[] Turn { get; }
            public bool HotSeat { get; }

            public bool IsLocal(int player) => Participants[player].Controller == ControllerKind.Local;
        }

        private void OnKeep(ProgressTracking progress, int player, KeepOutcome keep)
        {
            progress.Turn[player].AddKeep(keep);
            if (!progress.IsLocal(player))
                return;

            _quests.Report(new QuestEvent { Kind = QuestEventKind.Keep, Score = keep.Score, HotSeat = progress.HotSeat });
            if (!progress.HotSeat)
                _records.RecordKeep(keep.Score, keep.HotDice);
            if (keep.HotDice)
                _quests.Report(new QuestEvent { Kind = QuestEventKind.HotDice, HotSeat = progress.HotSeat });
        }

        private void OnBank(ProgressTracking progress, int player, int banked)
        {
            var points = progress.Turn[player].Commit();
            if (!progress.IsLocal(player))
                return;

            _quests.Report(new QuestEvent { Kind = QuestEventKind.Bank, Amount = banked, HotSeat = progress.HotSeat });
            if (progress.HotSeat)
                return;

            _records.RecordBank(banked);

            var dice = progress.Participants[player].Dice;
            for (var slot = 0; slot < points.Length && dice != null && slot < dice.Count; slot++)
            {
                // Гружёные кости забега мастерства не копят: их нет в коллекции игрока.
                if (dice[slot] != null && dice[slot].RunOnly)
                    continue;
                _mastery.AddPoints(dice[slot], points[slot]);
            }
        }

        /// <summary>
        /// Пауза. Пока окно открыто, партия стоит (Time.timeScale = 0: ИИ и анимации ждут, окна идут в реальном времени).
        /// Второе нажатие второго окна не открывает. ct отменяется концом партии: тогда окно закрывается без последствий.
        /// </summary>
        private async UniTaskVoid PauseAsync(CancellationTokenSource match, MatchOutcome outcome, bool vsAi, CancellationToken ct)
        {
            if (_paused)
                return;

            _paused = true;
            _tutorial.Suspend(true);
            var timeScale = Time.timeScale;
            Time.timeScale = 0f;
            var choice = PauseChoice.Resume;
            try
            {
                choice = await AskPauseChoiceAsync(vsAi, ct);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            finally
            {
                Time.timeScale = timeScale;
                _paused = false;
                _tutorial.Suspend(false);
            }

            // Пока окно закрывалось, партия могла кончиться: источник отмены уже уничтожен.
            if (choice == PauseChoice.Resume || ct.IsCancellationRequested)
                return;

            // В режимах с сердцами (забег, башня) выход в меню — поражение: иначе проигрывающий выходил и переигрывал этаж
            // без потери сердца (тест автора 13.11). В кампании выход по-прежнему без поражения.
            outcome.Surrendered = choice == PauseChoice.Surrender || (choice == PauseChoice.ExitToMenu && ExitCountsAsLoss);
            outcome.Abandoned = choice == PauseChoice.ExitToMenu && !ExitCountsAsLoss;
            match.Cancel();
        }

        /// <summary>Правила (комбинации) поверх партии: время стоит, как в паузе. Вторая пауза поверх не открывается.</summary>
        private async UniTaskVoid RulesPauseAsync(CancellationToken ct)
        {
            if (_paused)
                return;

            _paused = true;
            _tutorial.Suspend(true);
            var timeScale = Time.timeScale;
            Time.timeScale = 0f;
            try
            {
                await ShowRulesAsync(ct);
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                Time.timeScale = timeScale;
                _paused = false;
                _tutorial.Suspend(false);
            }
        }

        private async UniTask<PauseChoice> AskPauseChoiceAsync(bool vsAi, CancellationToken ct)
        {
            var window = await _ui.OpenAsync<PauseWindow>(ct);
            try
            {
                while (true)
                {
                    var choice = await window.WaitChoiceAsync(ct);
                    switch (choice)
                    {
                        case PauseChoice.Rules:
                            await ShowRulesAsync(ct);
                            break;
                        case PauseChoice.ExitToMenu:
                            if (await ConfirmWindow.AskAsync(_ui, _kit.T(ExitCountsAsLoss ? "match.exitConfirmLoss" : vsAi ? "match.exitConfirm" : "match.exitConfirmHotSeat"), ct))
                                return choice;
                            break;
                        case PauseChoice.Surrender:
                            if (await ConfirmWindow.AskAsync(_ui, _kit.T("match.surrenderConfirm"), ct))
                                return choice;
                            break;
                        default:
                            return choice;
                    }
                }
            }
            finally
            {
                await _ui.CloseAsync(window, CancellationToken.None);
            }
        }

        private async UniTask ShowRulesAsync(CancellationToken ct)
        {
            var rules = await _ui.OpenAsync<RulesWindow>(ct);
            try
            {
                await rules.WaitCloseRequestAsync(ct);
            }
            finally
            {
                await _ui.CloseAsync(rules, CancellationToken.None);
            }
        }

        /// <summary>Бросок местного игрока в статистику: сколько костей брошено, сколько из них обычных, единицы и пятёрки на обычных.</summary>
        private void RecordRoll(ProgressTracking progress, int player, RollOutcome roll)
        {
            if (!progress.IsLocal(player) || progress.HotSeat)
                return;

            var dice = progress.Participants[player].Dice;
            var rolled = roll.RolledDice;
            var standard = 0;
            var onesFives = 0;
            for (var i = 0; i < rolled.Count; i++)
            {
                var slot = rolled[i];
                var die = dice != null && slot < dice.Count ? dice[slot] : null;
                if (die != null && die.IsSpecial)
                    continue;

                standard++;
                var face = roll.Faces[slot];
                if (face == 1 || face == 5)
                    onesFives++;
            }

            _records.RecordRoll(roll.IsZonk, rolled.Count, standard, onesFives);
        }

        /// <summary>Кто говорит фразу с этого экрана: текущий игрок, если он местный, иначе первый местный.</summary>
        private static int LocalSpeaker(ZonkMatch match, IReadOnlyList<MatchParticipant> participants)
        {
            if (match.Phase != MatchPhase.Finished && participants[match.CurrentPlayerIndex].Controller == ControllerKind.Local)
                return match.CurrentPlayerIndex;

            for (var i = 0; i < participants.Count; i++)
            {
                if (participants[i].Controller == ControllerKind.Local)
                    return i;
            }

            return 0;
        }
    }
}
