using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using Zenject;
using Zonk.Configs;
using Zonk.Presentation;
using Zonk.Progress;
using Zonk.UI.Views;

namespace Zonk.UI.Windows
{
    /// <summary>
    /// Магазин прямо на столе. Вкладка = слот косметики: камера летит к его ракурсу (CameraShotId),
    /// выбранный предмет сразу примеряется в сцене, стиль броска показывается рукой со стаканом.
    /// При выходе всё возвращается к надетому. Вкладки, карточки и кнопки цены — копии шаблонов из префаба.
    /// </summary>
    public sealed class ShopWindow : UiWindow
    {
        [SerializeField] private TMP_Text _title;
        [SerializeField] private RectTransform _tabs;

        [Tooltip("Стрелки по краям ленты вкладок: листают её и гаснут, когда дальше некуда. Пусто — только пальцем")]
        [SerializeField] private UiButtonView _tabsLeft;
        [SerializeField] private UiButtonView _tabsRight;

        private UnityEngine.UI.ScrollRect _tabsScroll;
        [SerializeField] private UiButtonView _tabTemplate;
        [SerializeField] private UiButtonView _back;

        protected override UiButtonView BackButton => _back;

        [SerializeField] private RectTransform _items;
        [SerializeField] private UiButtonView _cardTemplate;

        [Tooltip("Префаб карточки товара (Prefabs/UI/Parts/ShopCard). Пусто — старый шаблон-кнопка _cardTemplate")]
        [SerializeField] private ShopCardView _cardPrefab;
        [SerializeField] private TMP_Text _itemName;
        [SerializeField] private RectTransform _details;
        [SerializeField] private UiButtonView _detailButtonTemplate;
        [SerializeField] private TMP_Text _detailTextTemplate;

        [Tooltip("Шаблон строки кнопок мест (безделушки): места в одну строку. Пусто — старый префаб: кнопка на место столбиком")]
        [SerializeField] private RectTransform _spotRowTemplate;

        [Header("Вкладки: лента с прокруткой, ширина по слову (шрифт не сжимается и не переносится)")]
        [SerializeField] private float _tabFontSize = 26f;
        [SerializeField] private float _tabPadding = 44f;
        [SerializeField] private float _tabMinWidth = 130f;

        private readonly Choice<bool> _close = new Choice<bool>();
        private ContentDatabase _content;
        private IInventory _inventory;
        private ILoadout _loadout;
        private ShopService _shop;
        private TableView _table;
        private MatchPresenter _presenter;
        private UiKit _kit;
        private List<CosmeticSlotConfig> _slots;
        private List<ThemeSetConfig> _themes;
        private List<DieConfig> _shopDice;
        private List<CoinPackConfig> _coinPacks;
        private bool _coinsTab;
        private ContentConfig _current;
        private readonly Dictionary<ContentConfig, ShopCardView> _cards = new Dictionary<ContentConfig, ShopCardView>();

        // Только что надетая вещь: её карточка показывает отметку с отскоком (один раз, при следующей сборке карточек).
        private ContentConfig _justEquipped;
        private bool _diceTab;
        private CosmeticSlotConfig _slot;
        private int _spot;

        // Вкладки и их ключи: слот либо метка особой вкладки. Выбранная красится как «включено».
        private static readonly object DiceTabKey = new object();
        private static readonly object ThemesTabKey = new object();
        private static readonly object CoinsTabKey = new object();
        private readonly List<UiButtonView> _tabButtons = new List<UiButtonView>();
        private readonly List<object> _tabKeys = new List<object>();

        /// <summary>Слот последней примерки: примерка вещи другого слота той же вкладки возвращает его экипировку.</summary>
        private CosmeticSlotConfig _previewSlot;

        private CancellationToken _ct;
        private CancellationTokenSource _previewCts;
        private UniTask _previewTask = UniTask.CompletedTask;
        private IDieMastery _mastery;
        private IPlayerLevel _level;

        [Inject]
        public void Construct(ContentDatabase content, IInventory inventory, ILoadout loadout, ShopService shop, TableView table,
            MatchPresenter presenter, UiKit kit, IDieMastery mastery, [InjectOptional] IPlayerLevel level)
        {
            _level = level;
            _mastery = mastery;
            _content = content;
            _inventory = inventory;
            _loadout = loadout;
            _shop = shop;
            _table = table;
            _presenter = presenter;
            _kit = kit;
        }

#if UNITY_EDITOR
        public void EditorSetup(TMP_Text title, RectTransform tabs, UiButtonView tabTemplate, UiButtonView back, RectTransform items,
            UiButtonView cardTemplate, TMP_Text itemName, RectTransform details, UiButtonView detailButtonTemplate,
            TMP_Text detailTextTemplate, ShopCardView cardPrefab)
        {
            _cardPrefab = cardPrefab;
            _title = title;
            _tabs = tabs;
            _tabTemplate = tabTemplate;
            _back = back;
            _items = items;
            _cardTemplate = cardTemplate;
            _itemName = itemName;
            _details = details;
            _detailButtonTemplate = detailButtonTemplate;
            _detailTextTemplate = detailTextTemplate;
        }

        public void EditorSetupSpotRow(RectTransform spotRowTemplate)
        {
            _spotRowTemplate = spotRowTemplate;
        }

        public bool HasSpotRow => _spotRowTemplate != null;
#endif

        private void Awake()
        {
            _tabTemplate.gameObject.SetActive(false);
            UiPress.UseSound(_tabTemplate, Sfx.Tab);
            if (_cardTemplate != null)
                _cardTemplate.gameObject.SetActive(false);
            _detailButtonTemplate.gameObject.SetActive(false);
            _detailTextTemplate.gameObject.SetActive(false);
            if (_spotRowTemplate != null)
                _spotRowTemplate.gameObject.SetActive(false);
            _back.OnClick(() => _close.Set(true));
            _tabsScroll = _tabs != null ? _tabs.GetComponentInParent<UnityEngine.UI.ScrollRect>() : null;
            if (_tabsScroll != null && _tabsLeft != null && _tabsRight != null)
            {
                _tabsLeft.OnClick(() => ScrollTabs(-1f));
                _tabsRight.OnClick(() => ScrollTabs(1f));
                _tabsScroll.onValueChanged.AddListener(_ => RefreshTabArrows());
            }
        }

        /// <summary>Лента вкладок на «страницу» (0.8 видимой ширины) влево или вправо.</summary>
        private void ScrollTabs(float direction)
        {
            var viewport = _tabsScroll.viewport != null ? _tabsScroll.viewport : (RectTransform)_tabsScroll.transform;
            var hidden = _tabs.rect.width - viewport.rect.width;
            if (hidden <= 1f)
                return;

            var step = viewport.rect.width * 0.8f / hidden;
            _tabsScroll.horizontalNormalizedPosition = Mathf.Clamp01(_tabsScroll.horizontalNormalizedPosition + direction * step);
            RefreshTabArrows();
        }

        /// <summary>Стрелки ленты — после первой раскладки: до неё ширина вкладок ещё не посчитана.</summary>
        private async UniTaskVoid RefreshTabArrowsLaterAsync(CancellationToken ct)
        {
            if (await UniTask.Yield(PlayerLoopTiming.PostLateUpdate, ct).SuppressCancellationThrow())
                return;
            RefreshTabArrows();
        }

        /// <summary>Стрелка гаснет, когда в её сторону листать некуда; все вкладки влезли — гаснут обе.</summary>
        private void RefreshTabArrows()
        {
            if (_tabsScroll == null || _tabsLeft == null || _tabsRight == null)
                return;

            var viewport = _tabsScroll.viewport != null ? _tabsScroll.viewport : (RectTransform)_tabsScroll.transform;
            var overflow = _tabs.rect.width > viewport.rect.width + 1f;
            var position = _tabsScroll.horizontalNormalizedPosition;
            _tabsLeft.Interactable = overflow && position > 0.01f;
            _tabsRight.Interactable = overflow && position < 0.99f;
        }

#if UNITY_EDITOR
        public bool HasTabArrows => _tabsLeft != null && _tabsRight != null;

        public void EditorSetupTabArrows(UiButtonView left, UiButtonView right)
        {
            _tabsLeft = left;
            _tabsRight = right;
        }
#endif

        private void OnDestroy()
        {
            _previewCts?.Cancel();
            _previewCts?.Dispose();
        }

        protected override void OnShowing()
        {
            _back.SetText(T("ui.back"));
            _slots = _content.All<CosmeticSlotConfig>().FindAll(s => s.ShowInShop);
            _slots.Sort((a, b) => a.Order.CompareTo(b.Order));
            // Только за деньги на площадке без покупок — не показываем (полученное — всегда).
            _themes = _content.All<ThemeSetConfig>().FindAll(t => _inventory.IsOwned(t) || _shop.IsObtainable(t.Price));
            _themes.Sort((a, b) => a.Order.CompareTo(b.Order));
            _coinPacks = _content.All<CoinPackConfig>();
            _coinPacks.Sort((a, b) => a.Order.CompareTo(b.Order));

            foreach (var slot in _slots)
            {
                var captured = slot;
                var tab = _tabTemplate.Spawn(_tabs);
                tab.SetText(T(slot.NameKey));
                FitTab(tab);
                tab.OnClick(() => SelectSlot(captured));
                AddTab(tab, captured);
            }

            // Вкладка особых костей: за монеты, рекламу, покупку или победу над соперником.
            _shopDice = _content.All<DieConfig>().FindAll(d => d.IsSpecial && !d.RunOnly && (_inventory.IsOwned(d) || _shop.IsObtainable(d.Price)));
            _shopDice.Sort((a, b) => a.Order != b.Order ? a.Order.CompareTo(b.Order) : string.CompareOrdinal(a.Id, b.Id));
            if (_shopDice.Count > 0)
            {
                var diceTab = _tabTemplate.Spawn(_tabs);
                diceTab.SetText(T("shop.dice"));
                FitTab(diceTab);
                diceTab.OnClick(SelectDice);
                AddTab(diceTab, DiceTabKey);
            }

            if (_themes.Count > 0)
            {
                var themes = _tabTemplate.Spawn(_tabs);
                themes.SetText(T("shop.themes"));
                FitTab(themes);
                themes.OnClick(() => SelectSlot(null));
                AddTab(themes, ThemesTabKey);
            }

            // Пакеты монет за деньги: только там, где на площадке есть покупки.
            if (_coinPacks.Count > 0 && _shop.IsPurchaseAvailable)
            {
                var coinsTab = _tabTemplate.Spawn(_tabs);
                coinsTab.SetText(T("shop.coins"));
                FitTab(coinsTab);
                coinsTab.OnClick(SelectCoins);
                AddTab(coinsTab, CoinsTabKey);
            }

            _back.transform.SetAsLastSibling();
        }

        private void AddTab(UiButtonView tab, object key)
        {
            _tabButtons.Add(tab);
            _tabKeys.Add(key);
        }

        /// <summary>Выбранная вкладка — цвет «включено», остальные приглушены.</summary>
        private void HighlightTab(object key)
        {
            for (var i = 0; i < _tabButtons.Count; i++)
                _tabButtons[i].SetColor(_tabKeys[i] == key ? UiColors.ButtonAccent : UiColors.ButtonMuted);
        }

        /// <summary>
        /// Вкладка шириной по своему слову: шрифт одного размера, без сжатия и переноса. Вкладки — лента с прокруткой
        /// (в старом префабе без прокрутки ряд просто растягивает их, как раньше). Окно открывается редко: можно выделять память.
        /// </summary>
        private void FitTab(UiButtonView tab)
        {
            var label = tab.Label;
            if (label == null)
                return;

            label.enableAutoSizing = false;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.fontSize = _tabFontSize;
            var width = Mathf.Max(_tabMinWidth, label.GetPreferredValues(label.text).x + _tabPadding);
            var layout = tab.GetComponent<UnityEngine.UI.LayoutElement>();
            if (layout == null)
                layout = tab.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
            layout.minWidth = width;
            layout.preferredWidth = width;
            layout.flexibleWidth = 0f;
        }

        /// <param name="focus">Что показать сразу: набор (особое предложение из меню), кость или предмет.</param>
        public async UniTask RunAsync(CancellationToken ct, ContentConfig focus = null)
        {
            _ct = ct;
            RefreshTabArrowsLaterAsync(ct).Forget();
            switch (focus)
            {
                case ThemeSetConfig theme:
                    SelectSlot(null);
                    SelectItem(theme);
                    break;
                case DieConfig _:
                    SelectDice();
                    SelectItem(focus);
                    break;
                case CosmeticItemConfig item when item.TabSlot != null:
                    SelectSlot(item.TabSlot);
                    SelectItem(item);
                    break;
                default:
                    if (_slots.Count > 0)
                        SelectSlot(_slots[0]);
                    break;
            }

            // Цены площадки («99 RUB») приходят позже: кнопки покупки перерисовываются.
            LoadPricesAsync().Forget();

            try
            {
                await _close.WaitAsync(ct);
            }
            finally
            {
                // Отмена приходит только при выгрузке стола: сцена уничтожается, возвращать предметы некуда.
                if (!ct.IsCancellationRequested)
                    RestoreEquipped();
            }
        }

        private void SelectSlot(CosmeticSlotConfig slot)
        {
            // Другая вкладка — снова основное место; та же (смена места, покупка) — место сохраняется.
            if (slot != _slot)
                _spot = 0;
            OpenTab(slot, false, false, slot != null ? T(slot.NameKey) : T("shop.themes"), slot != null ? SpotShot(slot, _spot) : CameraShots.Menu);
            ShowDiceShowcase(slot != null && slot.Applier is DiceSkinApplier);

            IReadOnlyList<ContentConfig> entries = _themes;
            if (slot != null)
            {
                // Скрытый предмет без цены (ночные варианты локаций — только фон глав) «есть» у всех, но в магазине ему не место;
                // скрытое, полученное за игру (аватары боссов), видно, когда получено.
                var items = _content.All<CosmeticItemConfig>().FindAll(i => i.TabSlot == slot &&
                    (_inventory.IsOwned(i) && !(i.HiddenInShop && i.Price.IsFree) || !i.HiddenInShop && _shop.IsObtainable(i.Price)));
                items.Sort((a, b) => a.Order.CompareTo(b.Order));
                entries = items;
            }

            foreach (var entry in entries)
            {
                var captured = entry;
                var owned = _inventory.IsOwned(entry);
                var spots = HasSpots(slot);
                var placedAt = spots && entry is CosmeticItemConfig placed ? _loadout.SpotOf(placed) : -1;
                var equipped = spots ? placedAt >= 0 : entry is CosmeticItemConfig cosmetic && _loadout.IsEquipped(cosmetic);
                var equippedKey = slot != null && slot.MultiSelect ? "shop.selected" : "shop.equipped";
                var state = spots && equipped ? T("shop.onSpot", placedAt + 1)
                    : T(equipped ? equippedKey : owned ? "shop.owned" : "shop.forSale");
                AddCard(entry, T(entry.NameKey), IconOf(entry), owned ? null : PriceSummary(entry), state,
                    equipped ? UiColors.ButtonAccent : owned ? UiColors.PanelLight : UiColors.ButtonMuted, () => SelectItem(captured), equipped);
            }

            _justEquipped = null;

            var onSpot = slot != null ? (ContentConfig)_loadout.GetEquippedAt(slot, _spot) : null;
            SelectItem(onSpot != null ? onSpot : entries.Count > 0 ? entries[0] : null);
        }

        /// <summary>Вкладка особых костей: камера на лоток, в нём шесть костей в виде выбранной.</summary>
        private void SelectDice()
        {
            OpenTab(null, true, false, T("shop.dice"), "shop_dice");
            foreach (var die in _shopDice)
            {
                var captured = die;
                var owned = _inventory.IsOwned(die);
                AddCard(die, T(die.NameKey), die.Icon, owned ? null : PriceSummary(die), T(owned ? "shop.owned" : "shop.forSale"),
                    owned ? UiColors.PanelLight : UiColors.ButtonMuted, () => SelectItem(captured));
            }

            SelectItem(_shopDice.Count > 0 ? _shopDice[0] : null);
        }

        /// <summary>Общее начало вкладки: вернуть надетое, заголовок, полёт камеры к ракурсу, убрать прежние карточки.</summary>
        private void OpenTab(CosmeticSlotConfig slot, bool diceTab, bool coinsTab, string title, string cameraShot)
        {
            RestoreEquipped();
            _slot = slot;
            _diceTab = diceTab;
            _coinsTab = coinsTab;
            HighlightTab(coinsTab ? CoinsTabKey : diceTab ? DiceTabKey : slot != null ? (object)slot : ThemesTabKey);
            _title.text = title;
            _table.Camera.MoveToAsync(cameraShot, 0.6f, _ct).Forget();
            ClearCards();
        }

        /// <summary>Перерисовать текущую вкладку (после покупки или смены отметки).</summary>
        private void Reselect()
        {
            if (_coinsTab)
                SelectCoins();
            else if (_diceTab)
                SelectDice();
            else
                SelectSlot(_slot);
        }

        /// <summary>Вкладка пакетов монет за деньги: камера на меню, карточки пакетов.</summary>
        private void SelectCoins()
        {
            OpenTab(null, false, true, T("shop.coins"), CameraShots.Menu);
            foreach (var pack in _coinPacks)
            {
                var captured = pack;
                AddCard(pack, pack.Amount + " " + (pack.Currency != null ? T(pack.Currency.NameKey) : string.Empty), pack.Icon,
                    RealPriceText(pack.ProductId), pack.BonusPercent > 0 ? T("shop.bonus", pack.BonusPercent) : T(pack.NameKey),
                    pack.BonusPercent > 0 ? UiColors.ButtonAccent : UiColors.Button, () => SelectItem(captured));
            }

            SelectItem(_coinPacks.Count > 0 ? _coinPacks[0] : null);
        }

        /// <summary>Карточка товара: из префаба Parts/ShopCard, в старом префабе окна — кнопка-шаблон с текстом.</summary>
        private void AddCard(ContentConfig item, string name, Sprite icon, string price, string state, Color color,
            UnityEngine.Events.UnityAction onClick, bool equipped = false)
        {
            if (_cardPrefab != null)
            {
                var card = Instantiate(_cardPrefab, _items);
                card.gameObject.SetActive(true);
                card.Setup(name, icon, price, state, color, onClick, equipped);
                card.SetStateColor(equipped ? Color.white : string.IsNullOrEmpty(price) ? UiColors.Good : UiColors.Text);
                if (equipped && item == _justEquipped)
                    card.Celebrate();
                _cards[item] = card;
                return;
            }

            var button = _cardTemplate.Spawn(_items);
            button.SetText(name + "\n" + (string.IsNullOrEmpty(price) ? state : price));
            button.SetColor(color);
            button.OnClick(onClick);
        }

        private void ClearCards()
        {
            _cards.Clear();
            foreach (Transform child in _items)
            {
                if (_cardTemplate == null || child != _cardTemplate.transform)
                    Destroy(child.gameObject);
            }
        }

        private static Sprite IconOf(ContentConfig item)
        {
            switch (item)
            {
                case CosmeticItemConfig cosmetic: return cosmetic.Icon;
                case ThemeSetConfig theme: return theme.Icon;
                case DieConfig die: return die.Icon;
                case CoinPackConfig pack: return pack.Icon;
                default: return null;
            }
        }

        /// <summary>Цена на карточке: монеты, иначе реклама, иначе покупка (цена площадки), иначе «за прохождение».</summary>
        private string PriceSummary(ContentConfig item)
        {
            var price = Pricing.PriceOf(item);
            if (price == null)
                return null;

            string ads = null, purchase = null, progress = null;
            foreach (var option in price.Options)
            {
                switch (option)
                {
                    case CurrencyPriceOption currency when currency.Currency != null:
                        return _shop.CoinPrice(currency) + " " + T(currency.Currency.NameKey);
                    case RewardedAdPriceOption rewarded when _shop.IsOptionAvailable(option):
                        ads = ads ?? T("shop.cardAds", _inventory.GetAdProgress(item), rewarded.AdsRequired);
                        break;
                    case PurchasePriceOption paid when _shop.IsOptionAvailable(option):
                        purchase = purchase ?? (_shop.PriceText(paid.ProductId) ?? T("shop.cardReal"));
                        break;
                    case ProgressPriceOption _:
                        progress = progress ?? T("shop.cardProgress");
                        break;
                }
            }

            return ads ?? purchase ?? progress;
        }

        private async UniTaskVoid LoadPricesAsync()
        {
            try
            {
                await _shop.LoadPricesAsync(this.GetCancellationTokenOnDestroy());
            }
            catch (System.OperationCanceledException)
            {
                return;
            }

            if (this != null && _current != null)
                SelectItem(_current);
        }

        /// <summary>Кнопка «Надеть» (или «Поставить на место», «Отметить») выбранной вещи, если её можно надеть; иначе null.</summary>
        public RectTransform EquipButton { get; private set; }

        /// <summary>Выбранная вещь.</summary>
        public ContentConfig Current => _current;

        /// <summary>Игрок надел вещь (первые шаги убирают стрелку).</summary>
        public event System.Action<CosmeticItemConfig> Equipped;

        private void SelectItem(ContentConfig item)
        {
            foreach (var pair in _cards)
                pair.Value.SetSelected(pair.Key == item);

            EquipButton = null;
            ClearDetails();
            _itemName.text = item != null ? T(item.NameKey) : string.Empty;
            if (item == null)
                return;
            _current = item;

            if (item is CosmeticItemConfig spotted && HasSpots(spotted.Slot))
                AddSpotButtons(spotted);

            if (item is CoinPackConfig pack)
            {
                DetailText(T("shop.coinPack", pack.Amount, pack.Currency != null ? T(pack.Currency.NameKey) : string.Empty), UiColors.Text);
                DetailButton(RealPriceText(pack.ProductId), UiColors.ButtonAccent, () => BuyCoinPackAsync(pack).Forget());
                return;
            }

            if (item is ThemeSetConfig set)
            {
                if (!string.IsNullOrEmpty(set.DescriptionKey))
                    DetailText(T(set.DescriptionKey), UiColors.Text);
                var contents = SetContents(set);
                if (contents.Length > 0)
                    DetailText(T("shop.setContents", contents), UiColors.TextMuted);
            }

            Preview(item);

            // Описание вещи — ключ «название.desc» в Texts.csv: новая вещь получает описание строкой текстов, без правки ассета.
            if (item is CosmeticItemConfig && !string.IsNullOrEmpty(item.NameKey))
            {
                var descriptionKey = item.NameKey + ".desc";
                var description = T(descriptionKey);
                if (description != descriptionKey)
                    DetailText(description, UiColors.Text);
            }

            if (item is DieConfig described && !string.IsNullOrEmpty(described.DescriptionKey))
                DetailText(T(described.DescriptionKey), UiColors.Text);

            // Две «костяные» вкладки легко спутать: вид костей меняет только внешний вид, особая кость — шансы граней.
            if (item is DieConfig)
                DetailText(T("shop.dieHint"), UiColors.TextMuted);
            else if (item is CosmeticItemConfig skin && skin.Slot != null && skin.Slot.Applier is DiceSkinApplier)
                DetailText(T("shop.skinHint"), UiColors.TextMuted);

            if (_inventory.IsOwned(item))
            {
                if (item is CosmeticItemConfig multi && multi.Slot != null && multi.Slot.MultiSelect)
                {
                    // Мультивыбор: отметить или снять. Последний отмеченный снять нельзя.
                    var selected = _loadout.IsEquipped(multi);
                    var toggle = DetailButton(T(selected ? "shop.deselect" : "shop.select"),
                        selected ? UiColors.ButtonMuted : UiColors.ButtonAccent, () =>
                        {
                            _loadout.Toggle(multi);
                            var on = _loadout.IsEquipped(multi);
                            SelectSlot(_slot);
                            SelectItem(multi);
                            if (on)
                                Equipped?.Invoke(multi);
                        });
                    if (!selected)
                        EquipButton = (RectTransform)toggle.transform;
                    toggle.Interactable = !(selected && _loadout.GetEquippedSet(multi.Slot).Count <= 1);
                    DetailText(T("shop.multiHint"), UiColors.TextMuted);
                }
                else if (item is CosmeticItemConfig onSpots && HasSpots(onSpots.Slot))
                {
                    // Места: поставить на выбранное место или убрать с него; стоит на другом — подсказка.
                    var placedAt = _loadout.SpotOf(onSpots);
                    if (_spot >= _loadout.SpotCount(onSpots.Slot))
                    {
                        // Закрытое место: только посмотреть (подсказка с талантом — в строке мест).
                        if (placedAt >= 0)
                            DetailText(T("shop.onSpotNow", placedAt + 1), UiColors.TextMuted);
                    }
                    else if (placedAt == _spot)
                    {
                        DetailButton(T("shop.removeFromSpot"), UiColors.ButtonMuted, () =>
                        {
                            _loadout.ClearAt(onSpots.Slot, _spot);
                            SelectSlot(_slot);
                            SelectItem(onSpots);
                        });
                    }
                    else
                    {
                        var put = DetailButton(T("shop.putOnSpot", _spot + 1), UiColors.ButtonAccent, () =>
                        {
                            _loadout.EquipAt(onSpots, _spot);
                            _justEquipped = onSpots;
                            SelectSlot(_slot);
                            Equipped?.Invoke(onSpots);
                        });
                        if (placedAt < 0)
                            EquipButton = (RectTransform)put.transform;
                        if (placedAt >= 0)
                            DetailText(T("shop.onSpotNow", placedAt + 1), UiColors.TextMuted);
                    }
                }
                else if (item is CosmeticItemConfig cosmetic)
                {
                    var equipped = _loadout.GetEquipped(cosmetic.Slot) == cosmetic;
                    var button = DetailButton(T(equipped ? "shop.equipped" : "shop.equip"), UiColors.ButtonAccent, () =>
                    {
                        _loadout.Equip(cosmetic);
                        _justEquipped = cosmetic;
                        SelectSlot(_slot);
                        Equipped?.Invoke(cosmetic);
                    });
                    button.Interactable = !equipped;
                    if (!equipped)
                        EquipButton = (RectTransform)button.transform;
                }
                else
                {
                    DetailText(T(item is DieConfig ? "shop.dieOwned" : "shop.owned"), UiColors.Good);
                    if (item is DieConfig mastered)
                        DetailText(MasteryText(mastered), UiColors.TextMuted);
                }

                return;
            }

            var price = Pricing.PriceOf(item);
            if (price == null)
                return;

            foreach (var option in price.Options)
            {
                if (option is ProgressPriceOption progress)
                {
                    DetailText(RewardNames.ProgressHint(item, progress, _level, T) ?? T("shop.fromProgress"), UiColors.TextMuted);
                    continue;
                }

                if (!_shop.IsOptionAvailable(option))
                    continue;

                var captured = option;
                DetailButton(OptionText(item, option), UiColors.Button, () => BuyAsync(item, captured).Forget());
            }
        }

        /// <summary>Мастерство кости: уровень и очки до следующего уровня.</summary>
        private string MasteryText(DieConfig die)
        {
            var level = _mastery.GetLevel(die);
            var points = _mastery.GetPoints(die);
            var current = _mastery.GetLevelInfo(level);
            var next = _mastery.GetLevelInfo(level + 1);
            var name = current != null ? T(current.NameKey) : T("mastery.none");
            return next != null
                ? T("mastery.info", name, points, next.Points)
                : T("mastery.max", name, points);
        }

        private UiButtonView DetailButton(string text, Color color, UnityEngine.Events.UnityAction onClick)
        {
            var button = _detailButtonTemplate.Spawn(_details);
            button.SetText(text);
            button.SetColor(color);
            button.OnClick(onClick);
            return button;
        }

        private void DetailText(string text, Color color)
        {
            var label = Instantiate(_detailTextTemplate, _details);
            label.gameObject.SetActive(true);
            label.text = text;
            label.color = color;
        }

        private string OptionText(ContentConfig item, PriceOption option)
        {
            switch (option)
            {
                case CurrencyPriceOption currency:
                    return T("shop.buyFor", _shop.CoinPrice(currency), currency.Currency != null ? T(currency.Currency.NameKey) : string.Empty);
                case RewardedAdPriceOption ads:
                    return T("shop.watchAds", _inventory.GetAdProgress(item), ads.AdsRequired);
                case PurchasePriceOption purchase:
                    return RealPriceText(purchase.ProductId);
                default:
                    return option.GetType().Name;
            }
        }

        /// <summary>«Купить за 99 RUB», пока цена из каталога площадки не пришла — «Купить».</summary>
        private string RealPriceText(string productId)
        {
            var price = _shop.PriceText(productId);
            return string.IsNullOrEmpty(price) ? T("shop.buyReal") : T("shop.buyForReal", price);
        }

        /// <summary>Что внутри набора: предметы, кости, разовые награды.</summary>
        private string SetContents(ThemeSetConfig set)
        {
            var parts = new List<string>();
            foreach (var item in set.Items)
            {
                if (item != null)
                    parts.Add(T(item.NameKey));
            }

            foreach (var die in set.Dice)
            {
                if (die != null)
                    parts.Add(T(die.NameKey));
            }

            foreach (var reward in set.Rewards)
            {
                if (reward is CurrencyReward currency && currency.Currency != null)
                    parts.Add(currency.Amount + " " + T(currency.Currency.NameKey));
            }

            return string.Join(", ", parts);
        }

        private async UniTaskVoid BuyCoinPackAsync(CoinPackConfig pack)
        {
            var result = await _shop.BuyCoinPackAsync(pack, _ct);
            if (this == null)
                return;

            // Звук монет — у кошелька магазина (WalletView).
            if (result == AcquireResult.Acquired)
                ShowToast(T("shop.coinsAdded", pack.Amount), UiColors.Good, 0.9f);
            else if (result == AcquireResult.Unavailable)
            {
                ShowToast(T("shop.unavailable"), UiColors.Bad, 0.8f);
            }
        }

        private async UniTaskVoid BuyAsync(ContentConfig item, PriceOption option)
        {
            var result = await _shop.AcquireAsync(item, option, _ct);
            if (this == null)
                return;

            switch (result)
            {
                case AcquireResult.Acquired:
                    // За монеты звук даёт кошелёк (трата); за рекламу или деньги — «вещь получена».
                    if (!(option is CurrencyPriceOption))
                        _table.Sound.Play(Sfx.ItemUnlocked, 1f, 0f);
                    if (item is CosmeticItemConfig cosmetic)
                    {
                        if (HasSpots(cosmetic.Slot))
                            _loadout.EquipAt(cosmetic, _spot);
                        else
                            _loadout.Equip(cosmetic);
                    }
                    ShowToast(T("shop.acquired"), UiColors.Good, 0.8f);
                    break;
                case AcquireResult.NotEnoughCurrency:
                    ShowToast(T("shop.notEnough"), UiColors.Bad, 0.8f);
                    break;
                case AcquireResult.Unavailable:
                    ShowToast(T("shop.unavailable"), UiColors.Bad, 0.8f);
                    break;
            }

            Reselect();
            if (result != AcquireResult.Acquired)
                SelectItem(item);
        }

        /// <summary>У слота несколько мест на столе (безделушки): выбор места, вещь ставится на выбранное.</summary>
        private bool HasSpots(CosmeticSlotConfig slot)
        {
            return slot != null && !slot.MultiSelect && _loadout.MaxSpots(slot) > 1;
        }

        /// <summary>Ракурс места: основное — ракурс слота, дополнительные — «shop_decor_2», «shop_decor_3»…</summary>
        private static string SpotShot(CosmeticSlotConfig slot, int spot)
        {
            return spot <= 0 ? slot.CameraShotId : slot.CameraShotId + "_" + (spot + 1);
        }

        /// <summary>
        /// Кнопки мест одной строкой: выбранное ярче, закрытые приглушены, но их можно выбрать — камера покажет место,
        /// вещь примерится на нём; поставить нельзя, подсказка называет талант. Старый префаб без строки — столбиком.
        /// </summary>
        private void AddSpotButtons(CosmeticItemConfig item)
        {
            if (_spotRowTemplate == null)
            {
                AddSpotButtonsColumn(item);
                return;
            }

            var slot = item.Slot;
            var open = _loadout.SpotCount(slot);
            var max = _loadout.MaxSpots(slot);
            var row = Instantiate(_spotRowTemplate, _details);
            row.gameObject.SetActive(true);
            for (var spot = 0; spot < max; spot++)
            {
                var index = spot;
                var color = spot == _spot ? UiColors.ButtonAccent : spot < open ? UiColors.Button : UiColors.ButtonMuted;
                var button = _detailButtonTemplate.Spawn(row);
                button.SetText(T("shop.spot", spot + 1));
                button.SetColor(color);
                button.OnClick(() =>
                {
                    _spot = index;
                    SelectSlot(_slot);
                    SelectItem(item);
                });
                button.Interactable = spot != _spot;
            }

            if (open < max)
                DetailText(T(_spot >= open ? "shop.spotLockedNow" : "shop.spotsLocked", SpotTalentName()), UiColors.TextMuted);
        }

        /// <summary>Старый префаб: кнопка на каждое место столбиком, закрытые — с названием таланта.</summary>
        private void AddSpotButtonsColumn(CosmeticItemConfig item)
        {
            var slot = item.Slot;
            var open = _loadout.SpotCount(slot);
            var max = _loadout.MaxSpots(slot);
            string talent = null;
            for (var spot = 0; spot < max; spot++)
            {
                var index = spot;
                var unlocked = spot < open;
                if (!unlocked && talent == null)
                    talent = SpotTalentName();

                var text = unlocked ? T("shop.spot", spot + 1) : T("shop.spotLocked", spot + 1, talent);
                var button = DetailButton(text, spot == _spot ? UiColors.ButtonAccent : UiColors.ButtonMuted, () =>
                {
                    _spot = index;
                    SelectSlot(_slot);
                    SelectItem(item);
                });
                button.Interactable = unlocked && spot != _spot;
            }
        }

        private string SpotTalentName()
        {
            foreach (var talent in _content.All<TalentConfig>())
            {
                if (talent.Effect == TalentEffect.DecorSpotsExtra)
                    return T(talent.NameKey);
            }

            return string.Empty;
        }

        private void ShowToast(string text, Color color, float duration)
        {
            Toast.ShowAsync(_kit, (RectTransform)transform, text, color, duration, this.GetCancellationTokenOnDestroy()).Forget();
        }

        private void Preview(ContentConfig item)
        {
            switch (item)
            {
                case CosmeticItemConfig style when style.Payload is RollStylePayload rollStyle:
                    PreviewRollStyle(rollStyle.Style);
                    break;
                case CosmeticItemConfig cosmetic:
                    // Во вкладке вещи разных слотов (рукав и кожа): примерка другого слота возвращает прошлый.
                    if (_previewSlot != null && _previewSlot != cosmetic.Slot)
                        _table.Stage.Apply(_previewSlot, _loadout.GetEquipped(_previewSlot));
                    _previewSlot = cosmetic.Slot;
                    if (HasSpots(cosmetic.Slot))
                        _table.Stage.ShowAtSpot(cosmetic.Slot, _spot, cosmetic);
                    else
                        _table.Stage.Apply(cosmetic);
                    break;
                case DieConfig die:
                    ShowDiceShowcase(true, die);
                    break;
                case ThemeSetConfig theme:
                    foreach (var themeItem in theme.Items)
                        _table.Stage.Apply(themeItem);
                    break;
            }
        }

        /// <summary>
        /// Рука берёт стакан и трясёт его выбранным стилем. Новый выбор прерывает прошлый показ, но начинается только
        /// после того, как прошлый вернул стакан на место: два показа одновременно уводили стакан вместе с рукой под стол.
        /// </summary>
        private void PreviewRollStyle(RollStyleConfig style)
        {
            _previewCts?.Cancel();
            _previewCts?.Dispose();
            _previewCts = CancellationTokenSource.CreateLinkedTokenSource(_ct, this.GetCancellationTokenOnDestroy());
            // Конец показа — через источник: Preserve нельзя ждать, пока на нём висит Forget (две подписки — исключение).
            var previous = _previewTask;
            var done = new UniTaskCompletionSource();
            _previewTask = done.Task;
            RunPreviewAsync(previous, style, _previewCts.Token, done).Forget();
        }

        private async UniTaskVoid RunPreviewAsync(UniTask previous, RollStyleConfig style, CancellationToken ct,
            UniTaskCompletionSource done)
        {
            try
            {
                await previous.SuppressCancellationThrow();
                if (ct.IsCancellationRequested)
                    return;

                await _presenter.PreviewShakeAsync(style, ct).SuppressCancellationThrow();
            }
            finally
            {
                done.TrySetResult();
            }
        }

        private void RestoreEquipped()
        {
            // Сцена стола выгружается (выход из игры, смена сцены), пока магазин открыт: возвращать предметы некуда.
            if (_table == null || _table.Stage == null)
                return;

            foreach (var slot in _content.All<CosmeticSlotConfig>())
                _table.Stage.Apply(slot, _loadout.GetEquipped(slot));
            _table.Stage.ApplySpots();
            ShowDiceShowcase(false);
        }

        /// <summary>На вкладке скинов кости лежат рядом в лотке, гранями 1..6.</summary>
        private void ShowDiceShowcase(bool show, DieConfig look = null)
        {
            var dice = _table.Dice;
            if (!show)
            {
                dice.SetVisible(false);
                return;
            }

            dice.SetLoadout(null);
            var yaw = _table.Tray.transform.eulerAngles.y;
            for (var i = 0; i < dice.Dice.Count; i++)
            {
                var die = dice[i];
                die.SetFace(i + 1, Quaternion.identity);
                die.transform.SetPositionAndRotation(_table.Tray.RowPosition(i, dice.Dice.Count), die.RootRotationForFaceUp(yaw));
                if (look != null)
                {
                    var level = _inventory.IsOwned(look) ? _mastery.GetLevel(look) : 0;
                    var info = _mastery.GetLevelInfo(level);
                    die.SetLook(look.LookMesh, DiceSetView.LookFor(look, level), look.LookAccent);
                    die.SetMarker(look.MarkerColor);
                    die.SetGlow(info != null ? info.Glow : 1f);
                }

                die.SetVisible(true);
            }
        }

        private void ClearDetails()
        {
            foreach (Transform child in _details)
            {
                if (child != _detailButtonTemplate.transform && child != _detailTextTemplate.transform &&
                    (_spotRowTemplate == null || child != _spotRowTemplate.transform))
                {
                    Destroy(child.gameObject);
                }
            }
        }
    }
}
