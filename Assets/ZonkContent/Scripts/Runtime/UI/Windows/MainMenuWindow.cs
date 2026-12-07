using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using Zenject;
using Zonk.Configs;
using Zonk.Progress;
using Zonk.UI.Views;

namespace Zonk.UI.Windows
{
    public enum MainMenuChoice
    {
        Campaign,
        HotSeat,
        Shop,
        Settings,
        Rules,
        Quests,

        /// <summary>Особое предложение (стартовый набор): магазин сразу на нём.</summary>
        Offer,
        Leaderboards,
        Tower,
        EndlessRun,

        /// <summary>Профиль: статистика (нажатие на уровень игрока).</summary>
        Profile,
        Chest,
        Season,

        /// <summary>«Мои кости»: наборы костей на столе.</summary>
        Dice,
    }

    /// <summary>
    /// Главное меню поверх стола: стол в текущей теме и есть витрина. Кошелёк — WalletView в префабе.
    /// Под кошельком: награды за рекламу (кнопка на каждую строку GameConfig.MenuAdOffers: монеты, энергия) и особое
    /// предложение (набор с Featured), пока оно не куплено.
    /// </summary>
    public sealed class MainMenuWindow : UiWindow
    {
        public override bool PlaysOpenSound => false;

        [SerializeField] private TMP_Text _title;
        [SerializeField] private UiButtonView _campaign;
        [SerializeField] private UiButtonView _hotSeat;
        [SerializeField] private UiButtonView _shop;
        [SerializeField] private UiButtonView _settings;
        [SerializeField] private UiButtonView _rules;
        private Sprite _rulesIcon;
        [SerializeField] private UiButtonView _quests;

        [Tooltip("Значок на кнопке заданий: есть награда, которую можно забрать")]
        [SerializeField] private GameObject _questsBadge;

        [SerializeField] private RectTransform _adOffers;
        [SerializeField] private UiButtonView _adOfferTemplate;
        [SerializeField] private UiButtonView _offer;
        [SerializeField] private UiButtonView _leaderboards;

        [Tooltip("Башня (пусто — кнопки нет: старый префаб)")]
        [SerializeField] private UiButtonView _tower;

        [Tooltip("«Бесконечный забег» (пусто — кнопки нет: старый префаб)")]
        [SerializeField] private UiButtonView _endlessRun;

        [Tooltip("Уровень игрока (вложенный префаб Parts/PlayerLevel). Пусто — не показывается")]
        [SerializeField] private PlayerLevelView _playerLevel;

        [Tooltip("Аватар игрока с рамкой (вложенный префаб Parts/PlayerAvatar). Нажатие — профиль. Пусто — не показывается")]
        [SerializeField] private PlayerAvatarView _avatar;

        [Tooltip("Сундук: сколько готово или побед до следующего (вложенная кнопка). Пусто — не показывается")]
        [SerializeField] private UiButtonView _chest;

        [Tooltip("Сезонный путь (вложенная кнопка). Пусто — не показывается")]
        [SerializeField] private UiButtonView _season;

        [Tooltip("«Мои кости»: наборы костей (кнопка в колонке меню). Пусто — нет: старый префаб")]
        [SerializeField] private UiButtonView _dice;

        [Header("Значки первых шагов (копии значка заданий, качаются). Пусто — нет: старый префаб")]
        [Tooltip("На «Кампании»: пора к следующему сопернику первой главы")]
        [SerializeField] private GameObject _campaignBadge;

        [Tooltip("На «Моих костях»: новая кость не в наборе")]
        [SerializeField] private GameObject _diceBadge;

        [Tooltip("На «Магазине»: новую вещь из награды пора примерить")]
        [SerializeField] private GameObject _shopBadge;

        private readonly Choice<MainMenuChoice> _choice = new Choice<MainMenuChoice>();
        private IQuestService _questService;
        private MenuAdRewards _adRewards;
        private readonly List<(MenuAdOffer offer, UiButtonView button)> _adButtons = new List<(MenuAdOffer, UiButtonView)>();

        // Что сейчас написано на кнопках рекламы: текст пересобирается, только если поменялось состояние.
        private readonly List<int> _adShownState = new List<int>();
        private ContentDatabase _content;
        private IInventory _inventory;
        private UiKit _kit;
        private ShopService _shopService;
        private PlayerStats _stats;
        private IPlayerLevel _level;
        private IChestService _chests;
        private ISeasonPass _seasonPass;
        private bool _busy;

        /// <summary>Набор, который предлагает кнопка особого предложения.</summary>
        public ThemeSetConfig Offer { get; private set; }

        /// <summary>Обучение не пройдено: в меню только его кнопка (на месте кампании). Задаётся до показа окна.</summary>
        public bool TutorialOnly { get; set; }

        /// <summary>Кнопка кампании: на неё показывает обучение.</summary>
        public RectTransform CampaignButton => (RectTransform)_campaign.transform;

        /// <summary>Кнопка заданий (нет в старом префабе — null): на неё показывает знакомство после обучения.</summary>
        public RectTransform QuestsButton => _quests != null && _quests.gameObject.activeInHierarchy ? (RectTransform)_quests.transform : null;

        /// <summary>Кнопка «Мои кости» (нет в старом префабе — null): первые шаги ведут положить новую кость.</summary>
        public RectTransform DiceButton => _dice != null && _dice.gameObject.activeInHierarchy ? (RectTransform)_dice.transform : null;

        /// <summary>Кнопка магазина: первые шаги ведут примерить новую вещь.</summary>
        public RectTransform ShopButton => _shop != null && _shop.gameObject.activeInHierarchy ? (RectTransform)_shop.transform : null;

        /// <summary>Кнопка сундука (подсказка «первый сундук готов»); нет или скрыта — null.</summary>
        public RectTransform ChestButton => _chest != null && _chest.gameObject.activeInHierarchy ? (RectTransform)_chest.transform : null;

        /// <summary>Значки первых шагов: что сейчас ждёт игрока. Значок заданий горит сам (есть награда).</summary>
        public void SetAttention(bool campaign, bool dice, bool shop)
        {
            if (TutorialOnly)
                campaign = dice = shop = false;
            if (_campaignBadge != null)
                _campaignBadge.SetActive(campaign);
            if (_diceBadge != null)
                _diceBadge.SetActive(dice);
            if (_shopBadge != null)
                _shopBadge.SetActive(shop);
        }

#if UNITY_EDITOR
        public GameObject EditorQuestsBadge => _questsBadge;
#endif

#if UNITY_EDITOR
        public void EditorSetup(TMP_Text title, UiButtonView campaign, UiButtonView hotSeat, UiButtonView shop,
            UiButtonView settings, UiButtonView rules, UiButtonView quests, GameObject questsBadge, RectTransform adOffers,
            UiButtonView adOfferTemplate, UiButtonView offer, UiButtonView leaderboards, UiButtonView tower = null,
            UiButtonView endlessRun = null, PlayerLevelView playerLevel = null, PlayerAvatarView avatar = null)
        {
            _avatar = avatar;
            _playerLevel = playerLevel;
            _tower = tower;
            _endlessRun = endlessRun;
            _leaderboards = leaderboards;
            _quests = quests;
            _questsBadge = questsBadge;
            _title = title;
            _campaign = campaign;
            _hotSeat = hotSeat;
            _shop = shop;
            _settings = settings;
            _rules = rules;
            _adOffers = adOffers;
            _adOfferTemplate = adOfferTemplate;
            _offer = offer;
        }
#endif

        [Inject]
        public void InjectRulesIcon(GameConfig config)
        {
            _rulesIcon = config != null && config.Ui != null ? config.Ui.RulesIcon : null;
        }

        /// <summary>Значок книги из UiConfig: оформление кнопок не должно его подменять.</summary>
        private void ApplyRulesIcon()
        {
            if (_rulesIcon == null || _rules.Background == null)
                return;

            _rules.Background.sprite = _rulesIcon;
            _rules.Background.type = UnityEngine.UI.Image.Type.Simple;
            _rules.Background.preserveAspect = true;
            _rules.Background.color = Color.white;
            if (_rules.Label != null)
                _rules.Label.color = Color.white;
        }

        [Inject]
        public void Construct(IQuestService quests, MenuAdRewards adRewards, ContentDatabase content, IInventory inventory, UiKit kit,
            ShopService shop, PlayerStats stats, [InjectOptional] IPlayerLevel level,
            [InjectOptional] IChestService chests, [InjectOptional] ISeasonPass seasonPass)
        {
            _chests = chests;
            _seasonPass = seasonPass;
            _level = level;
            _stats = stats;
            _shopService = shop;
            _questService = quests;
            _adRewards = adRewards;
            _content = content;
            _inventory = inventory;
            _kit = kit;
        }

        private void Awake()
        {
            _campaign.OnClick(() => _choice.Set(MainMenuChoice.Campaign));
            _hotSeat.OnClick(() => _choice.Set(MainMenuChoice.HotSeat));
            _shop.OnClick(() => _choice.Set(MainMenuChoice.Shop));
            _settings.OnClick(() => _choice.Set(MainMenuChoice.Settings));
            _rules.OnClick(() => _choice.Set(MainMenuChoice.Rules));
            ApplyRulesIcon();
            if (_quests != null)
                _quests.OnClick(() => _choice.Set(MainMenuChoice.Quests));
            if (_offer != null)
                _offer.OnClick(() => _choice.Set(MainMenuChoice.Offer));
            if (_leaderboards != null)
                _leaderboards.OnClick(() => _choice.Set(MainMenuChoice.Leaderboards));
            if (_tower != null)
                _tower.OnClick(() => Pick(MainMenuChoice.Tower, GameFeature.Tower));
            if (_endlessRun != null)
                _endlessRun.OnClick(() => Pick(MainMenuChoice.EndlessRun, GameFeature.EndlessRun));
            if (_playerLevel != null)
                _playerLevel.Clicked += () => _choice.Set(MainMenuChoice.Profile);
            if (_avatar != null)
                _avatar.Clicked += () => _choice.Set(MainMenuChoice.Profile);
            if (_chest != null)
                _chest.OnClick(() => _choice.Set(MainMenuChoice.Chest));
            if (_season != null)
                _season.OnClick(() => _choice.Set(MainMenuChoice.Season));
            if (_dice != null)
                _dice.OnClick(() => _choice.Set(MainMenuChoice.Dice));
        }

        protected override void OnShowing()
        {
            _title.text = T("game.title");
            _campaign.SetText(T("menu.campaign"));
            _hotSeat.SetText(T("menu.hotseat"));
            _shop.SetText(T("menu.shop"));
            if (_dice != null)
                _dice.SetText(T("menu.dice"));
            _settings.SetText(T("menu.settings"));
            if (_quests != null)
                _quests.SetText(T("menu.quests"));
            SetModeText(_tower, "mode.tower", GameFeature.Tower);
            SetModeText(_endlessRun, "mode.endlessRun", GameFeature.EndlessRun);
            if (_playerLevel != null)
            {
                _playerLevel.gameObject.SetActive(_level != null);
                _playerLevel.Show(_level);
            }

            if (_chest != null)
            {
                var hasChests = _chests != null && _chests.IsEnabled;
                _chest.SetVisible(hasChests);
                if (hasChests)
                    _chest.SetText(_chests.Ready > 0 ? T("chest.menuReady", _chests.Ready) : T("chest.menuProgress", _chests.Wins, _chests.WinsPerChest));
            }

            if (_season != null)
            {
                var season = _seasonPass != null ? _seasonPass.Current : null;
                _season.SetVisible(season != null);
                if (season != null)
                    _season.SetText(T("season.menu", T(season.NameKey), _seasonPass.Step));
            }
            if (_questsBadge != null)
                _questsBadge.SetActive(_questService != null && _questService.HasClaimable);

            // Рекорды — только где у площадки есть таблицы (Яндекс; на VK и RuStore их нет).
            if (_leaderboards != null)
            {
                _leaderboards.SetVisible(_stats != null && _stats.IsLeaderboardAvailable);
                _leaderboards.SetText(T("menu.leaderboards"));
            }

            Offer = FindOffer();
            if (_offer != null)
            {
                _offer.SetVisible(Offer != null);
                if (Offer != null)
                    _offer.SetText(T("menu.offer", T(Offer.NameKey)));
            }

            BuildAdOffers();
            RefreshAdCoinsLoopAsync(this.GetCancellationTokenOnDestroy()).Forget();
            if (TutorialOnly)
                HideAllButTutorial();
        }

        private void HideAllButTutorial()
        {
            _campaign.SetText(T("menu.tutorial"));
            foreach (var button in new[] { _hotSeat, _shop, _settings, _rules, _quests, _offer, _leaderboards, _tower, _endlessRun, _chest, _season, _dice })
            {
                if (button != null)
                    button.SetVisible(false);
            }

            if (_questsBadge != null)
                _questsBadge.SetActive(false);
            if (_adOffers != null)
                _adOffers.gameObject.SetActive(false);
            if (_playerLevel != null)
                _playerLevel.gameObject.SetActive(false);
            if (_avatar != null)
                _avatar.gameObject.SetActive(false);
        }

        /// <summary>Готовность рекламы меняется со временем (на VK — предзагрузка): кнопка появляется, когда реклама готова.</summary>
        private async UniTaskVoid RefreshAdCoinsLoopAsync(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                if (await UniTask.Delay(TimeSpan.FromSeconds(2), cancellationToken: ct).SuppressCancellationThrow())
                    return;
                if (!_busy)
                    RefreshAdCoins();
            }
        }

        /// <summary>Режим открыт — выбор; закрыт — подсказка, с какого уровня.</summary>
        private void Pick(MainMenuChoice choice, GameFeature feature)
        {
            if (_level == null || _level.IsUnlocked(feature))
            {
                _choice.Set(choice);
                return;
            }

            Toast.ShowAsync(_kit, transform, T("level.locked", _level.UnlockLevel(feature)), UiColors.Bad, 0.9f,
                this.GetCancellationTokenOnDestroy()).Forget();
        }

        /// <summary>Подпись кнопки режима; закрытый — с уровнем, с которого откроется.</summary>
        private void SetModeText(UiButtonView button, string key, GameFeature feature)
        {
            if (button == null)
                return;

            var locked = _level != null && !_level.IsUnlocked(feature);
            button.SetText(locked ? T("level.lockedButton", T(key), _level.UnlockLevel(feature)) : T(key));
            // Закрытый режим видно сразу: серая кнопка с уровнем.
            if (locked)
                button.SetColor(UiColors.ButtonMuted);
        }

        public UniTask<MainMenuChoice> WaitChoiceAsync(CancellationToken ct)
        {
            return _choice.WaitAsync(ct);
        }

        private ThemeSetConfig FindOffer()
        {
            // Особое предложение продаётся за деньги: без покупок на площадке (VK) кнопки нет.
            if (_content == null || _shopService == null || !_shopService.IsPurchaseAvailable)
                return null;

            var themes = _content.All<ThemeSetConfig>().FindAll(t => t.Featured && !_inventory.IsOwned(t));
            themes.Sort((a, b) => a.Order.CompareTo(b.Order));
            return themes.Count > 0 ? themes[0] : null;
        }

        private void BuildAdOffers()
        {
            if (_adOffers == null || _adOfferTemplate == null || _adRewards == null)
                return;

            _adOfferTemplate.gameObject.SetActive(false);
            foreach (var pair in _adButtons)
                Destroy(pair.button.gameObject);
            _adButtons.Clear();
            _adShownState.Clear();

            foreach (var offer in _adRewards.Offers)
            {
                if (offer == null)
                    continue;

                var captured = offer;
                var button = _adOfferTemplate.Spawn(_adOffers);
                button.OnClick(() => ClaimAdOfferAsync(captured).Forget());
                _adButtons.Add((offer, button));
            }

            RefreshAdCoins();
        }

        private void RefreshAdCoins()
        {
            for (var index = 0; index < _adButtons.Count; index++)
            {
                var (offer, button) = _adButtons[index];
                // Кнопка всегда на месте; если нажать нельзя — на ней написано почему.
                button.SetVisible(_adRewards.IsShown(offer));
                var left = _adRewards.Left(offer);
                var kind = left <= 0 ? 0 : !_adRewards.IsAdReady ? 1 : offer.PerDay <= 0 ? 2 : 3;
                var key = kind == 0 ? "menu.adOfferTomorrow"
                    : kind == 1 ? "menu.adOfferLoading"
                    : kind == 2 ? "menu.adOfferUnlimited"
                    : "menu.adOffer";

                // Состояние кнопки одним числом: вид текста и остаток просмотров.
                var state = kind * 100000 + Mathf.Min(left, 99999);
                while (_adShownState.Count <= index)
                    _adShownState.Add(int.MinValue);
                if (_adShownState[index] != state)
                {
                    _adShownState[index] = state;
                    var currency = offer.Currency != null ? T(offer.Currency.NameKey) : string.Empty;
                    button.SetText(T(key, offer.Amount, currency, left));
                }
                button.Interactable = _adRewards.CanOffer(offer) && !_busy;
            }
        }

        private async UniTaskVoid ClaimAdOfferAsync(MenuAdOffer offer)
        {
            if (_busy)
                return;

            _busy = true;
            try
            {
                var lifetime = this.GetCancellationTokenOnDestroy();
                var coins = await _adRewards.ClaimAsync(offer, lifetime);
                if (this == null)
                    return;

                // Звук монет — у кошелька меню (WalletView), когда число растёт.
                if (coins > 0)
                    Toast.ShowAsync(_kit, transform, "+" + coins + " " + T(offer.Currency.NameKey), UiColors.Gold, 0.8f, lifetime).Forget();
                RefreshAdCoins();
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                _busy = false;
            }
        }
    }
}
