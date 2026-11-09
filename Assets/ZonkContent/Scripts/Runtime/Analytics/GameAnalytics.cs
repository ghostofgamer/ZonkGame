using System;
using System.Threading;
using Base.Core.Localization;
using Base.Platform;
using Base.Services.Analytics;
using Base.Services.Monetization;
using Base.Services.Saves;
using Cysharp.Threading.Tasks;
using Zenject;
using Zonk.Configs;
using Zonk.Progress;

namespace Zonk.Analytics
{
    /// <summary>
    /// Все события игры для аналитики — здесь, по папкам. В AppMetrica: «События» → папка (имя события) →
    /// «Параметры событий» → дерево. Имена латиницей, snake_case; значения — ID и коды, не тексты на языке игрока.
    ///
    /// Папки (новые события добавлять по этой схеме):
    /// <code>
    /// test                          тестовые события (AnalyticsConfig.SendTestEvents), перед выпуском выключить
    ///   └ game_start                игра запустилась
    ///       ├ platform: rustore
    ///       └ language: ru
    /// session                       заходы игроков
    ///   └ start
    ///       └ first | return        первый запуск или повторный
    ///           ├ platform: rustore
    ///           └ language: ru
    /// progress                      прогресс игрока
    ///   └ player_level
    ///       └ level: 7                новый уровень игрока (сколько игроков дошло до каждого)
    /// match                         партии
    ///   ├ campaign | tower | endless_run
    ///   │   └ win | loss | surrender
    ///   │       └ opp_semenych      ID соперника
    ///   │           ├ score, opponent_score
    ///   │           ├ player_level
    ///   │           └ seconds
    ///   └ hotseat
    ///       └ finished | surrender
    ///           ├ target
    ///           └ seconds
    /// ads                           реклама
    ///   └ rewarded
    ///       └ rewarded | free | closed | unavailable   (RewardOutcome)
    ///           └ placement: double_reward | energy | shop | menu | quest
    ///   (межстраничная — позже: у IInterstitialService нет события показа)
    /// purchase                      покупки
    ///   └ delivered
    ///       └ no_ads | sleeve_biker | …   ID товара
    ///           └ platform
    /// tutorial                      обучение (TutorialDirector): шаги и завершение
    /// </code>
    /// Сколько игроков зашло: папка session → start, в отчёте у события есть число пользователей;
    /// first — новые игроки, return — вернувшиеся.
    /// </summary>
    public sealed class GameAnalytics : IInitializable, IDisposable
    {
        public const string TestFolder = "test";
        public const string SessionFolder = "session";
        public const string AdsFolder = "ads";
        public const string ProgressFolder = "progress";
        public const string MatchFolder = "match";
        public const string PurchaseFolder = "purchase";

        private readonly IAnalytics _analytics;
        private readonly ISaveStore _saves;
        private readonly IPlatformService _platform;
        private readonly ILocalization _localization;
        private readonly AnalyticsConfig _config;
        private readonly IPlayerLevel _level;
        private readonly IRewardService _rewards;
        private readonly IPurchaseFlow _purchases;
        private readonly CancellationTokenSource _cts = new CancellationTokenSource();

        public GameAnalytics(IAnalytics analytics, ISaveStore saves, IPlatformService platform, ILocalization localization,
            GameConfig config, [InjectOptional] IPlayerLevel level, [InjectOptional] IRewardService rewards,
            [InjectOptional] IPurchaseFlow purchases)
        {
            _level = level;
            _rewards = rewards;
            _purchases = purchases;
            _analytics = analytics;
            _saves = saves;
            _platform = platform;
            _localization = localization;
            _config = config != null && config.Analytics != null ? config.Analytics : AnalyticsConfig.Fallback;
        }

        public void Initialize()
        {
            if (_level != null)
                _level.LevelReached += OnLevelReached;
            if (_rewards != null)
                _rewards.Completed += OnRewardCompleted;
            if (_purchases != null)
                _purchases.Delivered += OnPurchaseDelivered;
            SendGameStartAsync(_cts.Token).Forget();
        }

        public void Dispose()
        {
            if (_level != null)
                _level.LevelReached -= OnLevelReached;
            if (_rewards != null)
                _rewards.Completed -= OnRewardCompleted;
            if (_purchases != null)
                _purchases.Delivered -= OnPurchaseDelivered;
            _cts.Cancel();
            _cts.Dispose();
        }

        /// <summary>
        /// Партия против соперника (кампания, башня, забег): match → режим → итог → соперник; счёт, уровень игрока,
        /// длительность. По этому подгоняется сложность кампании: где игроки чаще проигрывают и сдаются.
        /// </summary>
        public void MatchFinished(string mode, string opponentId, bool won, bool surrendered, int score, int opponentScore,
            float seconds)
        {
            var result = won ? "win" : surrendered ? "surrender" : "loss";
            _analytics.Event(MatchFolder)
                .Path(string.IsNullOrEmpty(mode) ? "unknown" : mode, result, string.IsNullOrEmpty(opponentId) ? "unknown" : opponentId)
                .Param("score", score)
                .Param("opponent_score", opponentScore)
                .Param("player_level", _level != null ? _level.Level : 0)
                .Param("seconds", (int)seconds)
                .Send();
        }

        /// <summary>Партия вдвоём за одним экраном: сколько играют и до какой цели.</summary>
        public void HotSeatFinished(int target, bool surrendered, float seconds)
        {
            _analytics.Event(MatchFolder)
                .Path("hotseat", surrendered ? "surrender" : "finished")
                .Param("target", target)
                .Param("seconds", (int)seconds)
                .Send();
        }

        /// <summary>Реклама за награду: ads → rewarded → итог; место — параметр.</summary>
        private void OnRewardCompleted(string placement, RewardOutcome outcome)
        {
            _analytics.Event(AdsFolder)
                .Path("rewarded", outcome.ToString().ToLowerInvariant())
                .Param("placement", string.IsNullOrEmpty(placement) ? "unknown" : placement)
                .Send();
        }

        /// <summary>Выданная покупка: purchase → delivered → товар.</summary>
        private void OnPurchaseDelivered(string productId)
        {
            _analytics.Event(PurchaseFolder)
                .Path("delivered", string.IsNullOrEmpty(productId) ? "unknown" : productId)
                .Param("platform", Platform)
                .Send();
        }

        private void OnLevelReached(int level)
        {
            _analytics.Event(ProgressFolder).Path("player_level").Param("level", level).Send();
        }

        private string Platform => _platform != null ? _platform.Platform.ToString().ToLowerInvariant() : "unknown";
        private string Language => _localization != null ? _localization.Language : "unknown";

        /// <summary>
        /// Старт игры — один раз за запуск, когда загрузилось сохранение (в нём счётчик запусков: первый вход или
        /// повторный). Тестовая метрика — в папку test, обычная — в session.
        /// </summary>
        private async UniTaskVoid SendGameStartAsync(CancellationToken ct)
        {
            if (await _saves.WaitLoadedAsync(ct).SuppressCancellationThrow())
                return;

            var data = _saves.Get<AnalyticsSave>(SaveKeys.Analytics);
            var first = data.Launches == 0;
            data.Launches++;
            _saves.RequestSave();

            if (_config.SendTestEvents)
            {
                _analytics.Event(TestFolder)
                    .Path("game_start")
                    .Param("platform", Platform)
                    .Param("language", Language)
                    .Send();
            }

            _analytics.Event(SessionFolder)
                .Path("start", first ? "first" : "return")
                .Param("platform", Platform)
                .Param("language", Language)
                .Send();
        }
    }
}
