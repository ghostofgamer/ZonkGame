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
    /// campaign                      воронка кампании: где игроки застревают
    ///   ├ reached                   первая партия с соперником
    ///   │   └ ch01                  глава по порядку
    ///   │       └ 03_opp_semenych   номер соперника в главе и ID (в отчёте идут по порядку)
    ///   │           └ player_level
    ///   └ beaten                    первая победа над соперником
    ///       └ ch01
    ///           └ 03_opp_semenych
    ///               ├ attempts      сколько партий понадобилось
    ///               └ player_level
    /// tower                         башня
    ///   ├ floor
    ///   │   └ win | loss
    ///   │       └ floor_07          номер этажа
    ///   ├ attempt_over              сердца кончились, без продолжения
    ///   │   └ floor_07              этаж, на котором кончилась попытка
    ///   └ completed                 вся башня пройдена
    /// endless_run                   бесконечный забег
    ///   ├ start                     новый забег
    ///   ├ floor
    ///   │   └ win | loss
    ///   │       └ floor_07
    ///   └ end
    ///       └ out | abandoned       сердца кончились или начал новый поверх незаконченного
    ///           ├ floor             сколько этажей пройдено
    ///           └ best              рекорд игрока
    /// ads                           реклама: запуск → итог (сколько запусков доходит до показа)
    ///   ├ rewarded                  за награду
    ///   │   └ start | success | closed | failed
    ///   │       ├ placement: double_reward | energy | run_revive | unlock_… | menu_…
    ///   │       └ reason: not_available | error        (только у failed)
    ///   └ interstitial              межстраничная (пропуски по частоте не считаются)
    ///       └ start | success | failed
    ///           └ trigger: match_end | run_floor | tower_floor …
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
        public const string CampaignFolder = "campaign";
        public const string TowerFolder = "tower";
        public const string RunFolder = "endless_run";

        private readonly IAnalytics _analytics;
        private readonly IInterstitialService _interstitials;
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
            [InjectOptional] IPurchaseFlow purchases, [InjectOptional] IInterstitialService interstitials)
        {
            _interstitials = interstitials;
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
            {
                _rewards.AdStarted += OnRewardedStarted;
                _rewards.AdFinished += OnRewardedFinished;
            }

            if (_interstitials != null)
            {
                _interstitials.AdStarted += OnInterstitialStarted;
                _interstitials.AdFinished += OnInterstitialFinished;
            }

            if (_purchases != null)
                _purchases.Delivered += OnPurchaseDelivered;
            SendGameStartAsync(_cts.Token).Forget();
        }

        public void Dispose()
        {
            if (_level != null)
                _level.LevelReached -= OnLevelReached;
            if (_rewards != null)
            {
                _rewards.AdStarted -= OnRewardedStarted;
                _rewards.AdFinished -= OnRewardedFinished;
            }

            if (_interstitials != null)
            {
                _interstitials.AdStarted -= OnInterstitialStarted;
                _interstitials.AdFinished -= OnInterstitialFinished;
            }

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

        /// <summary>
        /// Партия кампании: воронка по соперникам. Первая партия с соперником — campaign → reached, первая победа —
        /// campaign → beaten с числом партий. Номера главы и соперника — с 1, по порядку кампании.
        /// </summary>
        public void CampaignMatch(int chapterNumber, int opponentNumber, string opponentId, bool won, bool firstWin)
        {
            if (string.IsNullOrEmpty(opponentId) || !_saves.IsLoaded)
                return;

            var data = _saves.Get<AnalyticsSave>(SaveKeys.Analytics);
            var entry = data.CampaignAttempts.Find(e => e.Id == opponentId);
            var chapter = chapterNumber > 0 ? "ch" + chapterNumber.ToString("00") : "extra";
            var opponent = (opponentNumber > 0 ? opponentNumber.ToString("00") : "00") + "_" + opponentId;
            var level = _level != null ? _level.Level : 0;
            if (entry == null)
            {
                entry = new AnalyticsCount { Id = opponentId };
                data.CampaignAttempts.Add(entry);
                _analytics.Event(CampaignFolder).Path("reached", chapter, opponent).Param("player_level", level).Send();
            }

            entry.Count++;
            _saves.RequestSave();

            if (won && firstWin)
            {
                _analytics.Event(CampaignFolder)
                    .Path("beaten", chapter, opponent)
                    .Param("attempts", entry.Count)
                    .Param("player_level", level)
                    .Send();
            }
        }

        /// <summary>Этаж башни сыгран: tower → floor → win | loss → этаж (номер с 1).</summary>
        public void TowerFloor(int floorNumber, bool won)
        {
            _analytics.Event(TowerFolder).Path("floor", won ? "win" : "loss", FloorName(floorNumber)).Send();
        }

        /// <summary>Попытка в башне кончилась (сердца, без продолжения) на этаже floorNumber.</summary>
        public void TowerAttemptOver(int floorNumber)
        {
            _analytics.Track(TowerFolder, "attempt_over", FloorName(floorNumber));
        }

        public void TowerCompleted()
        {
            _analytics.Event(TowerFolder).Path("completed").Param("player_level", _level != null ? _level.Level : 0).Send();
        }

        public void RunStarted()
        {
            _analytics.Event(RunFolder).Path("start").Param("player_level", _level != null ? _level.Level : 0).Send();
        }

        /// <summary>Этаж забега сыгран: endless_run → floor → win | loss → этаж (номер с 1).</summary>
        public void RunFloor(int floorNumber, bool won)
        {
            _analytics.Event(RunFolder).Path("floor", won ? "win" : "loss", FloorName(floorNumber)).Send();
        }

        /// <summary>Забег кончился: abandoned — игрок начал новый поверх незаконченного, иначе сердца кончились.</summary>
        public void RunEnded(bool abandoned, int floorsPassed, int best)
        {
            _analytics.Event(RunFolder)
                .Path("end", abandoned ? "abandoned" : "out")
                .Param("floor", floorsPassed)
                .Param("best", best)
                .Send();
        }

        private static string FloorName(int floorNumber)
        {
            return "floor_" + Math.Max(0, floorNumber).ToString("00");
        }

        /// <summary>Реклама за награду пошла на показ: ads → rewarded → start.</summary>
        private void OnRewardedStarted(string placement)
        {
            _analytics.Event(AdsFolder).Path("rewarded", "start").Param("placement", Placement(placement)).Send();
        }

        /// <summary>Итог рекламы за награду: success — досмотрел, closed — закрыл раньше, failed — площадка не показала.</summary>
        private void OnRewardedFinished(string placement, RewardedAdResult result)
        {
            var e = _analytics.Event(AdsFolder);
            switch (result)
            {
                case RewardedAdResult.Rewarded:
                    e.Path("rewarded", "success");
                    break;
                case RewardedAdResult.Closed:
                    e.Path("rewarded", "closed");
                    break;
                default:
                    e.Path("rewarded", "failed").Param("reason", result == RewardedAdResult.NotAvailable ? "not_available" : "error");
                    break;
            }

            e.Param("placement", Placement(placement)).Send();
        }

        /// <summary>Межстраничная пошла на показ: ads → interstitial → start (пропуски по частоте не считаются).</summary>
        private void OnInterstitialStarted(string trigger)
        {
            _analytics.Event(AdsFolder).Path("interstitial", "start").Param("trigger", Placement(trigger)).Send();
        }

        private void OnInterstitialFinished(string trigger, bool shown)
        {
            _analytics.Event(AdsFolder).Path("interstitial", shown ? "success" : "failed").Param("trigger", Placement(trigger)).Send();
        }

        private static string Placement(string placement) => string.IsNullOrEmpty(placement) ? "unknown" : placement;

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
