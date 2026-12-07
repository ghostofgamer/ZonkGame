using System.Threading;
using Cysharp.Threading.Tasks;
using Zonk.Configs;
using Zonk.Progress;
using Zonk.UI;

namespace Zonk.Table
{
    /// <summary>
    /// Партия обучения: обычные кости, короткая цель, заданные броски (TutorialConfig), игрок ходит первым.
    /// Без энергии и ставки: цель — научиться. Сыграна до конца — меню открывается целиком.
    /// Соперник обучения — первый соперник кампании: победа засчитывается ему (награда за первую победу, звезда),
    /// кампания продолжается со следующего; проиграл — встретишь его в кампании (решение 03.12, отказ VK п. 4.1.6.4).
    /// Сдался или вышел — снова меню с одной кнопкой: шаги, что уже были, не повторяются.
    /// </summary>
    public sealed class TutorialState : ITableState
    {
        private readonly ModeMatch _match;
        private readonly TutorialDirector _tutorial;
        private readonly GameConfig _config;
        private readonly IUiService _ui;
        private readonly UiKit _kit;
        private readonly Base.Services.Monetization.IInterstitialService _interstitials;
        private readonly ICampaignProgress _campaign;
        private readonly RewardGranter _granter;
        private readonly NewItemNotice _notice;
        private readonly ShopFocus _focus;
        private readonly CampaignStamp _stamp;

        public TutorialState(ModeMatch match, TutorialDirector tutorial, GameConfig config, IUiService ui, UiKit kit,
            [Zenject.InjectOptional] Base.Services.Monetization.IInterstitialService interstitials = null,
            [Zenject.InjectOptional] ICampaignProgress campaign = null, [Zenject.InjectOptional] RewardGranter granter = null,
            [Zenject.InjectOptional] NewItemNotice notice = null, [Zenject.InjectOptional] ShopFocus focus = null,
            [Zenject.InjectOptional] CampaignStamp stamp = null)
        {
            _interstitials = interstitials;
            _match = match;
            _tutorial = tutorial;
            _config = config;
            _ui = ui;
            _kit = kit;
            _campaign = campaign;
            _granter = granter;
            _notice = notice;
            _focus = focus;
            _stamp = stamp;
        }

        public string Id => TableStateIds.Tutorial;

        public async UniTask<string> RunAsync(CancellationToken ct)
        {
            var tutorial = _config.Tutorial;
            ModeMatchResult result;
            _tutorial.Guided = true;
            try
            {
                result = await _match.PlayAsync(new ModeMatchSetup
                {
                    Mode = TableStateIds.Tutorial,
                    Opponent = tutorial.Opponent,
                    Target = tutorial.TargetScore,
                    PlayerDice = new DieConfig[Core.Match.ZonkMatch.DiceCount],
                    PlayerFirst = true,
                    PlayerRolls = TutorialConfig.Faces(tutorial.PlayerRolls),
                    OpponentRolls = TutorialConfig.Faces(tutorial.OpponentRolls),
                }, ct);
            }
            finally
            {
                _tutorial.Guided = false;
            }

            if (result.Outcome.Surrendered)
                return TableStateIds.Menu;

            _tutorial.CompleteFirstMatch();

            // Победа в обучении — победа над первым соперником кампании: его награда и первая звезда.
            var opponent = tutorial.Opponent;
            var beaten = result.Won && opponent != null && _campaign != null && _campaign.MarkBeaten(opponent);
            var granted = beaten && _granter != null ? _granter.Grant(opponent.FirstWinRewards) : null;
            if (beaten && _stamp != null)
                _stamp.Pending = opponent;
            if (beaten)
                _campaign.AddStars(opponent, 1);

            var body = _kit.T("tutorial.doneBody");
            if (beaten)
                body = _kit.T("tutorial.beatOpponent", _kit.T(opponent.NameKey)) + "\n\n" + body;
            await ModeWindows.AskAsync(_ui, _kit.T("tutorial.doneTitle"), null, body, _kit.T("tutorial.doneButton"), null, null, ct);

            // Новая кость за победу — окном со значком; «Посмотреть» у вещи не-кости ведёт в магазин.
            ContentConfig look = null;
            if (_notice != null && granted != null)
                look = await _notice.ShowAsync(granted, ct);

            // Пауза после обучения, перед меню: реклама, если общий слой разрешит (не раньше FirstShowDelay от запуска).
            if (_interstitials != null && !string.IsNullOrEmpty(tutorial.InterstitialTrigger))
                await _interstitials.TryShowAsync(tutorial.InterstitialTrigger, ct);

            if (look != null && _focus != null)
            {
                _focus.Item = look;
                return TableStateIds.Shop;
            }

            return TableStateIds.Menu;
        }
    }
}
