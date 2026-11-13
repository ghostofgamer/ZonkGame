using System.Collections.Generic;
using System.Text;
using System.Threading;
using Base.Core.Localization;
using Base.Services.Monetization;
using Cysharp.Threading.Tasks;
using Zonk.Configs;
using Zonk.Core.Modifiers;
using Zonk.Progress;
using Zonk.UI;
using Zonk.UI.Windows;

namespace Zonk.Table
{
    /// <summary>
    /// Башня: лобби (рубеж, рекорд, сколько этажей) → этаж (соперник, цель, правила, награда за первое прохождение,
    /// сердца) → партия → итоги → следующий этаж. Попытка начинается с рубежа и стоит энергию; проигрыш забирает
    /// сердце и переигрывает этаж; сердца кончились — один раз продолжить за рекламу, иначе попытка окончена.
    /// Выход в меню сохраняет попытку. Логика — TowerProgress, здесь только порядок окон.
    /// </summary>
    public sealed class TowerState : ITableState
    {
        private const string RevivePlacement = "tower_revive";
        private const string InterstitialTrigger = "match_end";

        private readonly TowerProgress _tower;
        private readonly ModeMatch _match;
        private readonly MatchAftermath _aftermath;
        private readonly EnergyGate _energy;
        private readonly IRewardService _rewards;
        private readonly IUiService _ui;
        private readonly UiKit _kit;
        private readonly ILocalization _localization;
        private readonly PlayerStats _stats;
        private readonly TutorialDirector _tutorial;
        private readonly Presentation.TableView _table;
        private readonly ITalents _talents;
        private readonly Zonk.Analytics.GameAnalytics _analytics;

        public TowerState(TowerProgress tower, ModeMatch match, MatchAftermath aftermath, EnergyGate energy, IRewardService rewards,
            IUiService ui, UiKit kit, ILocalization localization, PlayerStats stats, TutorialDirector tutorial,
            Presentation.TableView table, [Zenject.InjectOptional] ITalents talents,
            [Zenject.InjectOptional] Zonk.Analytics.GameAnalytics analytics = null)
        {
            _analytics = analytics;
            _talents = talents;
            _tower = tower;
            _match = match;
            _aftermath = aftermath;
            _energy = energy;
            _rewards = rewards;
            _ui = ui;
            _kit = kit;
            _localization = localization;
            _stats = stats;
            _tutorial = tutorial;
            _table = table;
        }

        public string Id => TableStateIds.Tower;

        private string T(string key) => _kit.T(key);
        private string T(string key, params object[] args) => _kit.T(key, args);
        private string Language => _localization != null ? _localization.Language : "ru";

        public async UniTask<string> RunAsync(CancellationToken ct)
        {
            if (!_tower.IsConfigured)
            {
                await Toast.ShowAsync(_kit, _table.UiRoot, T("mode.notReady"), UiColors.Bad, 1.2f, ct);
                return TableStateIds.Menu;
            }

            while (true)
            {
                // Защита от лазеек (тест автора 13.11): игру закрыли посреди партии — поражение; сердца кончились, а попытка
                // не закрыта — играть нельзя, только продолжить за рекламу или закончить попытку. «Назад» — тот же выбор потом.
                if (_tower.MatchInProgress)
                {
                    var left = _tower.OnLoss();
                    await Toast.ShowAsync(_kit, _table.UiRoot, T("run.matchInterrupted") + "\n" +
                        (left > 0 ? T("run.heartLost", left) : T("run.noHearts")), UiColors.Bad, 2f, ct);
                }

                if (_tower.IsActive && _tower.Hearts <= 0 && !await ResolveHeartsOutAsync(ct))
                    return TableStateIds.Menu;

                var choice = await ShowLobbyAsync(ct);
                if (choice == ChallengeChoice.Back)
                    return TableStateIds.Menu;

                // Повторный подъём, а выше рубежа новые этажи из обновления: сразу к ним, без новой платы.
                if (choice == ChallengeChoice.Secondary && _tower.CanJumpToNewFloors)
                    _tower.JumpToNewFloors();

                if (!_tower.IsActive)
                {
                    if (!await _energy.PayAsync(_tower.Config.EnergyCost, ct))
                        continue;
                    _tower.StartAttempt(Talent(TalentEffect.TowerStartHearts));
                }

                await PlayAttemptAsync(ct);
            }
        }

        private async UniTask<ChallengeChoice> ShowLobbyAsync(CancellationToken ct)
        {
            var config = _tower.Config;
            var every = System.Math.Max(1, config.CheckpointEvery);
            var hearts = config.HeartsPerAttempt + Talent(TalentEffect.TowerStartHearts);
            var body = new StringBuilder();
            body.Append(T("tower.about", _tower.FloorCount, every, hearts)).Append("\n\n");

            // Как устроено — по строке со значком: сердца на отрезок, рубеж, продолжение за рекламу.
            var heartsLine = new StringBuilder();
            ModeIcons.AppendHearts(heartsLine, hearts, 0);
            body.Append(heartsLine).Append(' ').Append(T("tower.rule.hearts", hearts, every)).Append('\n');
            body.Append(ModeIcons.Tinted(StarsText.Star, UiColors.Gold)).Append(' ').Append(T("tower.rule.checkpoint", every)).Append('\n');
            if (config.ReviveForAd)
                body.Append(ModeIcons.Tinted(ModeIcons.Heart, UiColors.Good)).Append(' ').Append(T("tower.rule.revive")).Append('\n');

            body.Append('\n').Append(T("tower.checkpoint", _tower.Checkpoint, _tower.FloorCount)).Append('\n');
            body.Append(T("tower.best", _tower.Best, _tower.FloorCount));
            if (_tower.IsComplete)
                body.Append("\n\n").Append(T("tower.complete")).Append('\n').Append(T("tower.moreFloors"));

            string primary;
            string secondary = null;
            if (_tower.IsActive)
            {
                body.Append("\n\n").Append(T("tower.currentFloor", _tower.FloorIndex + 1)).Append("  ");
                ModeIcons.AppendHearts(body, _tower.Hearts, _tower.MaxHearts);
                primary = T("tower.continue", _tower.FloorIndex + 1);
                if (_tower.CanJumpToNewFloors)
                {
                    body.Append("\n\n").Append(T("tower.newFloors", _tower.Checkpoint + 1));
                    secondary = T("tower.toNewFloors", _tower.Checkpoint + 1);
                }
            }
            else
            {
                var cost = config.EnergyCost;
                var from = _tower.FloorIndex + 1;
                primary = cost > 0 ? T("tower.startCost", from, cost) : T("tower.start", from);
            }

            return await ModeWindows.AskAsync(_ui, T("mode.tower"), null, body.ToString(), primary, secondary, T("ui.back"), ct,
                _tutorial, TutorialTrigger.Tower);
        }

        private async UniTask PlayAttemptAsync(CancellationToken ct)
        {
            while (_tower.IsActive)
            {
                var index = _tower.FloorIndex;
                var floor = _tower.CurrentFloor;
                if (floor == null || floor.Opponent == null)
                {
                    _tower.EndAttempt();
                    return;
                }

                var rules = new List<MatchModifier>();
                foreach (var rule in floor.Opponent.Modifiers)
                {
                    if (rule != null)
                        rules.Add(rule);
                }

                foreach (var rule in floor.Rules)
                {
                    if (rule != null)
                        rules.Add(rule);
                }

                if (await ShowFloorAsync(index, floor, rules, ct) != ChallengeChoice.Primary)
                    return;

                // Метка «идёт партия» (закрыли игру посреди — поражение при входе), выход в меню — поражение, сбой игры — без.
                _tower.BeginMatch();
                ModeMatchResult result;
                try
                {
                    result = await _match.PlayAsync(new ModeMatchSetup
                    {
                        Mode = TableStateIds.Tower,
                        Opponent = floor.Opponent,
                        Target = floor.Target,
                        SharedRules = rules,
                        ExitCountsAsLoss = true,
                    }, ct);
                }
                catch (System.Exception e) when (!(e is System.OperationCanceledException))
                {
                    _tower.CancelMatch();
                    throw;
                }

                _analytics?.TowerFloor(index + 1, result.Won);
                if (result.Won)
                {
                    var win = _tower.OnWin();
                    if (win.TowerCompleted)
                        _analytics?.TowerCompleted();
                    _stats.SubmitAsync(CancellationToken.None).Forget();
                    var notes = new List<string>();
                    if (win.CheckpointReached)
                        notes.Add(ModeIcons.Tinted(StarsText.Star, UiColors.Gold) + " " + T("tower.checkpointReached", win.Floor));
                    if (win.HeartsRefilled)
                        notes.Add(ModeIcons.Tinted(ModeIcons.Heart, UiColors.Heart) + " " + T("tower.heartsRefilled", _tower.MaxHearts));
                    if (win.TowerCompleted)
                        notes.Add(T("tower.completed"));

                    var choice = await _aftermath.ShowAsync(result.Outcome, result.Players, win.Rewards, InterstitialTrigger,
                        !win.TowerCompleted, ct, notes: notes, againText: T("tower.next"));
                    if (win.TowerCompleted || choice == ResultsChoice.Menu)
                        return;
                }
                else
                {
                    var hearts = _tower.OnLoss();
                    await _kit.PlayLossEmblemAsync(_table.UiRoot, hearts > 0 ? UI.Views.LossEmblem.HeartLost : UI.Views.LossEmblem.HeartsOut, ct);
                    var notes = new List<string>
                    {
                        hearts > 0
                            ? ModeIcons.Tinted(ModeIcons.HeartBroken, UiColors.Heart) + " " + T("run.heartLost", hearts)
                            : ModeIcons.Tinted(ModeIcons.HeartBroken, UiColors.HeartLost) + " " + T("run.noHearts"),
                    };
                    var choice = await _aftermath.ShowAsync(result.Outcome, result.Players, null, InterstitialTrigger, hearts > 0, ct,
                        notes: notes, againText: T("run.retry"));

                    if (hearts <= 0)
                    {
                        if (!await TryReviveAsync(ct))
                        {
                            _analytics?.TowerAttemptOver(index + 1);
                            _tower.EndAttempt();
                            await Toast.ShowAsync(_kit, _table.UiRoot, T("tower.attemptOver", _tower.Checkpoint + 1), UiColors.Gold,
                                1.6f, ct);
                            return;
                        }

                        continue;
                    }

                    if (choice == ResultsChoice.Menu)
                        return;
                }
            }
        }

        private async UniTask<ChallengeChoice> ShowFloorAsync(int index, TowerFloor floor, List<MatchModifier> rules,
            CancellationToken ct)
        {
            var opponent = floor.Opponent;
            var body = new StringBuilder();
            ModeWindows.AppendOpponent(body, opponent, _kit);
            body.Append("\n\n").Append(T("run.target", floor.Target)).Append('\n');
            ModeIcons.AppendHearts(body, _tower.Hearts, _tower.MaxHearts);
            // Сколько до рубежа: там сердца восполнятся.
            var every = System.Math.Max(1, _tower.Config.CheckpointEvery);
            var toCheckpoint = every - index % every;
            if (index + toCheckpoint <= _tower.FloorCount)
                body.Append("  <size=80%>").Append(T("tower.toCheckpoint", index + toCheckpoint)).Append("</size>");

            if (RuleTexts.HasAny(rules))
                body.Append("\n\n").Append(T("campaign.rules")).Append('\n').Append(RuleTexts.List(rules, T, Language));

            // Награда за первое прохождение — чтобы было ради чего; повторное — монеты.
            var rewards = _tower.IsFirstClear(index) ? RewardsText(floor.FirstClearRewards) : string.Empty;
            if (rewards.Length > 0)
                body.Append("\n\n").Append(T("tower.reward", rewards));

            var guardian = opponent.IsBoss;
            var title = T(guardian ? "tower.floorGuardian" : "tower.floor", index + 1, _tower.FloorCount);
            return await ModeWindows.AskAsync(_ui, title, opponent.Portrait, body.ToString(), T("run.fight"), null, T("tower.toMenu"), ct);
        }

        private string RewardsText(IReadOnlyList<Reward> rewards)
        {
            var parts = new List<string>();
            foreach (var reward in rewards)
            {
                switch (reward)
                {
                    case CurrencyReward currency when currency.Currency != null && currency.Amount > 0:
                        parts.Add(currency.Amount + " " + T(currency.Currency.NameKey));
                        break;
                    case ContentReward content when content.Item != null:
                        parts.Add(RewardNames.Describe(content.Item, T));
                        break;
                }
            }

            return string.Join(", ", parts);
        }

        private int Talent(TalentEffect effect) => _talents != null ? (int)System.Math.Round(_talents.Value(effect)) : 0;

        /// <summary>
        /// Попытка с 0 сердец (не закрыта: игру закрыли на итогах или на вопросе о рекламе). Играть нельзя: бесплатное
        /// продолжение (талант), продолжить за рекламу (если на этом отрезке ещё не брали и реклама готова) или закончить
        /// попытку. Продолжений нет — попытка окончена сразу. false — «Назад»: в следующий раз тот же выбор.
        /// </summary>
        private async UniTask<bool> ResolveHeartsOutAsync(CancellationToken ct)
        {
            while (_tower.IsActive && _tower.Hearts <= 0)
            {
                if (_tower.CanReviveFree(Talent(TalentEffect.TowerFreeRevives)))
                {
                    _tower.ReviveFree();
                    await Toast.ShowAsync(_kit, _table.UiRoot, T("tower.freeRevive"), UiColors.Gold, 1.1f, ct);
                    return true;
                }

                if (!_tower.CanRevive)
                {
                    await EndAttemptAsync(ct);
                    return true;
                }

                var adReady = _rewards.CanOffer;
                var body = T("tower.outBody", _tower.FloorIndex + 1, _tower.Checkpoint + 1) +
                           (adReady ? string.Empty : "\n\n" + T("mode.adNotReady"));
                var choice = await ModeWindows.AskAsync(_ui, T("run.noHearts"), null, body,
                    adReady ? T("mode.reviveForAd") : T("tower.endAttempt"), adReady ? T("tower.endAttempt") : null, T("ui.back"), ct);
                if (choice == ChallengeChoice.Back)
                    return false;

                var end = adReady ? choice == ChallengeChoice.Secondary : choice == ChallengeChoice.Primary;
                if (end)
                {
                    await EndAttemptAsync(ct);
                    return true;
                }

                var outcome = await _rewards.RequestAsync(RevivePlacement, ct);
                if (outcome.IsGranted())
                    _tower.Revive();
            }

            return true;
        }

        private async UniTask EndAttemptAsync(CancellationToken ct)
        {
            _analytics?.TowerAttemptOver(_tower.FloorIndex + 1);
            _tower.EndAttempt();
            await Toast.ShowAsync(_kit, _table.UiRoot, T("tower.attemptOver", _tower.Checkpoint + 1), UiColors.Gold, 1.6f, ct);
        }

        private async UniTask<bool> TryReviveAsync(CancellationToken ct)
        {
            // Талант: бесплатные продолжения без рекламы.
            if (_tower.CanReviveFree(Talent(TalentEffect.TowerFreeRevives)))
            {
                _tower.ReviveFree();
                await Toast.ShowAsync(_kit, _table.UiRoot, T("tower.freeRevive"), UiColors.Gold, 1.1f, ct);
                return true;
            }

            if (!await ModeWindows.TryReviveAsync(_tower.CanRevive, RevivePlacement, _ui, _rewards, _kit, ct, "tower.reviveAsk"))
                return false;

            _tower.Revive();
            return true;
        }
    }
}
