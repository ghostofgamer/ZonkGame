using System.Collections.Generic;
using System.Threading;
using Base.Platform;
using Cysharp.Threading.Tasks;
using Zonk.Configs;
using Zonk.Presentation;
using Zonk.Progress;
using Zonk.UI;
using Zonk.UI.Windows;

namespace Zonk.Table
{
    /// <summary>Надевает экипировку игрока на стол: каждый слот косметики.</summary>
    public sealed class StageDresser
    {
        private readonly ContentDatabase _content;
        private readonly ILoadout _loadout;
        private readonly TableView _table;

        public StageDresser(ContentDatabase content, ILoadout loadout, TableView table)
        {
            _content = content;
            _loadout = loadout;
            _table = table;
        }

        public void ApplyEquipped()
        {
            foreach (var slot in _content.All<CosmeticSlotConfig>())
                _table.Stage.Apply(slot, _loadout.GetEquipped(slot));
        }

        /// <summary>Надеть экипировку и дождаться, пока модели загрузятся (префабы грузятся по требованию).</summary>
        public UniTask ApplyEquippedAsync(CancellationToken ct)
        {
            ApplyEquipped();
            return _table.Stage.WhenReadyAsync(ct);
        }

        /// <summary>Показать предмет поверх экипировки (локация главы на время партии).</summary>
        public void Override(CosmeticItemConfig item)
        {
            if (item != null)
                _table.Stage.Apply(item);
        }

        /// <summary>Показать предмет поверх экипировки и дождаться его модели.</summary>
        public UniTask OverrideAsync(CosmeticItemConfig item, CancellationToken ct)
        {
            Override(item);
            return _table.Stage.WhenReadyAsync(ct);
        }
    }

    /// <summary>Что показать в магазине сразу при открытии (особое предложение из меню). Одноразово: магазин забирает.</summary>
    public sealed class ShopFocus
    {
        public ContentConfig Item;
    }

    public sealed class MenuState : ITableState
    {
        private readonly IUiService _ui;
        private readonly TableView _table;
        private readonly StageDresser _dresser;
        private readonly IPlatformService _platform;
        private readonly LoadingScreenHolder _loading;
        private readonly ShopFocus _focus;
        private readonly ShopService _shop;
        private readonly TutorialDirector _tutorial;
        private readonly IPlayerLevel _level;
        private readonly UiKit _kit;
        private readonly MatchPresenter _presenter;
        private readonly MatchAftermath _aftermath;
        private readonly IQuestService _quests;
        private readonly CampaignRewardCatchUp _catchUp;
        private readonly FirstSteps _steps;
        private readonly IChestService _chest;
        private bool _first = true;

        public MenuState(IUiService ui, TableView table, StageDresser dresser, IPlatformService platform, LoadingScreenHolder loading,
            ShopFocus focus, ShopService shop, TutorialDirector tutorial, IPlayerLevel level, UiKit kit, MatchPresenter presenter,
            MatchAftermath aftermath, [Zenject.InjectOptional] IQuestService quests = null,
            [Zenject.InjectOptional] CampaignRewardCatchUp catchUp = null, [Zenject.InjectOptional] FirstSteps steps = null,
            [Zenject.InjectOptional] IChestService chest = null)
        {
            _chest = chest;
            _steps = steps;
            _quests = quests;
            _catchUp = catchUp;
            _aftermath = aftermath;
            _presenter = presenter;
            _level = level;
            _kit = kit;
            _tutorial = tutorial;
            _focus = focus;
            _shop = shop;
            _ui = ui;
            _table = table;
            _dresser = dresser;
            _platform = platform;
            _loading = loading;
        }

        /// <summary>
        /// Первые шаги в меню: значки на кнопках того, что ждёт игрока, и стрелка на текущий шаг
        /// (задания → «Мои кости» → кампания → магазин примерить награду). Стрелка шага повторяется, пока он не сделан
        /// (не больше GoalRepeats раз), значок горит, пока шаг не сделан.
        /// </summary>
        private void PointFirstSteps(MainMenuWindow menu)
        {
            if (_steps == null)
                return;

            var step = _steps.Current;
            menu.SetAttention(_steps.NeedsCampaign, _steps.FreshDie != null, _steps.FreshLook != null);
            switch (step)
            {
                case FirstStep.Quests:
                    _tutorial.ShowGoal(TutorialTrigger.MenuQuests, menu.QuestsButton);
                    break;
                case FirstStep.Dice:
                    // Нет кнопки «Мои кости» (старый префаб) — кость кладут из кампании («Изменить»).
                    if (!_tutorial.ShowGoal(TutorialTrigger.MenuDice, menu.DiceButton))
                        _tutorial.ShowGoal(TutorialTrigger.MenuCampaign, menu.CampaignButton);
                    break;
                case FirstStep.Campaign:
                    _tutorial.ShowGoal(TutorialTrigger.MenuCampaign, menu.CampaignButton);
                    break;
                case FirstStep.TryOn:
                    _tutorial.ShowGoal(TutorialTrigger.MenuLook, menu.ShopButton);
                    break;
                default:
                    // Первый сундук готов и ни разу не открывался: показать, где он (обучение по ходу главы 1, 07.12).
                    var chestButton = menu.ChestButton;
                    if (_chest != null && _chest.IsEnabled && _chest.Ready > 0 && _chest.Opened == 0 && chestButton != null)
                        _tutorial.ShowPointing(TutorialTrigger.ChestReady, chestButton);
                    break;
            }
        }

        /// <summary>Вещи пройденных уровней, добавленные обновлением: выдать и сказать, что пришло.</summary>
        private void ShowMissedLevelItems(CancellationToken ct)
        {
            var granted = _level.GrantMissedItems();
            // Вещи побеждённых до обновления соперников: отдельной надписью, у них другой повод.
            var campaign = _catchUp != null ? _catchUp.GrantMissedItems() : null;
            // Выданное обновлением за побеждённых раньше соперников тоже ведём примерить (первые шаги).
            _steps?.MarkFresh(campaign);
            var campaignText = campaign != null && campaign.Count > 0
                ? _kit.T("campaign.catchUp") + "\n" + RewardNames.Granted(campaign, _kit.T)
                : null;
            // Вещи за пропущенные уровни; монеты среди наград звучат ещё и у кошелька меню.
            var levelText = granted.Count > 0 ? _kit.T("level.catchUp") + "\n" + RewardNames.Granted(granted, _kit.T) : null;
            if (campaignText != null || levelText != null)
                ShowCatchUpToastsAsync(campaignText, levelText, ct).Forget();
        }

        /// <summary>Две надписи о выданных вещах по очереди, а не одна поверх другой.</summary>
        private async UniTask ShowCatchUpToastsAsync(string campaignText, string levelText, CancellationToken ct)
        {
            if (campaignText != null)
            {
                _table.Sound.Play(Sfx.ItemUnlocked, 1f, 0f);
                await Toast.ShowAsync(_kit, _table.UiRoot, campaignText, UiColors.Gold, 2.5f, ct);
            }

            if (levelText == null || ct.IsCancellationRequested)
                return;
            _table.Sound.Play(Sfx.ItemUnlocked, 1f, 0f);
            await Toast.ShowAsync(_kit, _table.UiRoot, levelText, UiColors.Gold, 2f, ct);
        }

        public string Id => TableStateIds.Menu;

        public async UniTask<string> RunAsync(CancellationToken ct)
        {
            // В меню попали с незакрытой партией — значит, в партии или итогах была ошибка: убрать кости, руки и стаканы.
            if (_presenter.MatchActive)
                _presenter.EndMatch();

            if (_first)
            {
                // Первый показ: экран загрузки ещё на месте — дождаться моделей стола, чтобы он ушёл уже с одетым столом.
                await _dresser.ApplyEquippedAsync(ct);
                _first = false;
                _table.Camera.SnapTo(CameraShots.Menu);
            }
            else
            {
                _dresser.ApplyEquipped();
                _table.Camera.MoveToAsync(CameraShots.Menu, 0.8f, ct).Forget();
            }

            _platform.NotifyGameplayStop();

            // Партия открыла режим: сразу предложить попробовать.
            if (_aftermath.TakePendingUnlock(out var unlocked))
            {
                var name = _kit.T(MatchAftermath.ModeKey(unlocked));
                var answer = await ModeWindows.AskAsync(_ui, _kit.T("level.unlockedTitle", name), null, _kit.T("level.unlockedBody"),
                    _kit.T("level.tryIt"), null, _kit.T("ui.later"), ct);
                if (answer == ChallengeChoice.Primary)
                    return unlocked == GameFeature.Tower ? TableStateIds.Tower : TableStateIds.EndlessRun;
            }

            // Оплаченное, но не выданное (пакеты монет, награды наборов) — до показа кошелька.
            _shop.SyncPurchases();

            // Первый показ меню: экран загрузки из Bootstrap уходит, когда стол уже одет и камера на месте.
            var loading = _loading.HideAsync(ct);
            var tutorialOnly = _tutorial.NeedsFirstMatch;
            var menu = await _ui.OpenAsync<MainMenuWindow>(ct, w => w.TutorialOnly = tutorialOnly);
            await loading;
            // Догоняющая выдача — до первых шагов: выданные вещи сразу попадают в «примерить».
            ShowMissedLevelItems(ct);
            if (tutorialOnly)
                _tutorial.ShowPointing(TutorialTrigger.MainMenu, menu.CampaignButton);
            else
                PointFirstSteps(menu);

            MainMenuChoice choice;
            try
            {
                choice = await menu.WaitChoiceAsync(ct);
                // Щелчок кнопки звучит сам (UiPress).
                _focus.Item = choice == MainMenuChoice.Offer ? menu.Offer
                    // Магазин, пока новая вещь из награды не примерена: открыть сразу на ней.
                    : choice == MainMenuChoice.Shop && _steps != null ? _steps.FreshLook
                    : null;
            }
            finally
            {
                _ui.CloseAsync(menu, CancellationToken.None).Forget();
                _tutorial.Hide();
            }

            if (tutorialOnly)
                return TableStateIds.Tutorial;

            switch (choice)
            {
                case MainMenuChoice.Campaign: return TableStateIds.Campaign;
                case MainMenuChoice.HotSeat: return TableStateIds.HotSeat;
                case MainMenuChoice.Shop: return TableStateIds.Shop;
                case MainMenuChoice.Rules: return TableStateIds.Rules;
                case MainMenuChoice.Quests: return TableStateIds.Quests;
                case MainMenuChoice.Offer: return TableStateIds.Shop;
                case MainMenuChoice.Leaderboards: return TableStateIds.Leaderboards;
                case MainMenuChoice.Tower: return TableStateIds.Tower;
                case MainMenuChoice.EndlessRun: return TableStateIds.EndlessRun;
                case MainMenuChoice.Profile: return TableStateIds.Profile;
                case MainMenuChoice.Chest: return TableStateIds.Chest;
                case MainMenuChoice.Season: return TableStateIds.Season;
                case MainMenuChoice.Dice: return TableStateIds.Dice;
                default: return TableStateIds.Settings;
            }
        }
    }

    public sealed class ShopState : ITableState
    {
        private readonly IUiService _ui;
        private readonly ShopFocus _focus;
        private readonly FirstSteps _steps;
        private readonly TutorialDirector _tutorial;

        public ShopState(IUiService ui, ShopFocus focus, [Zenject.InjectOptional] FirstSteps steps = null,
            [Zenject.InjectOptional] TutorialDirector tutorial = null)
        {
            _ui = ui;
            _focus = focus;
            _steps = steps;
            _tutorial = tutorial;
        }

        public string Id => TableStateIds.Shop;

        public async UniTask<string> RunAsync(CancellationToken ct)
        {
            var focus = _focus.Item;
            _focus.Item = null;
            var window = await _ui.OpenAsync<ShopWindow>(ct);
            try
            {
                // Вкладка и вещь выбираются сразу при запуске, стрелка — уже на готовую кнопку «Надеть».
                var run = window.RunAsync(ct, focus);
                PointTryOn(window, focus as CosmeticItemConfig);
                await run;
            }
            finally
            {
                _tutorial?.Hide();
                await _ui.CloseAsync(window, CancellationToken.None);
            }

            return TableStateIds.Menu;
        }

        /// <summary>
        /// Первые шаги: магазин открыт на новой вещи из награды (из меню или из окна «Новая вещь!») — стрелка на «Надеть».
        /// Вещь показана — шаг сделан: к ней больше не зовём, даже если игрок решил её не надевать.
        /// </summary>
        private void PointTryOn(ShopWindow window, CosmeticItemConfig item)
        {
            // Вещь без своей вкладки магазин не выбирает — стрелка ушла бы на чужую кнопку.
            if (_steps == null || _tutorial == null || item == null || window.Current != item || _steps.IsWorn(item))
                return;

            _steps.MarkTried(item);
            if (_tutorial.ShowGoal(TutorialTrigger.ShopEquip, window.EquipButton))
                window.Equipped += _ => _tutorial.Hide();
        }
    }

    /// <summary>«Мои кости»: наборы костей на столе (DiceWindow), затем обратно в меню.</summary>
    public sealed class DiceState : ITableState
    {
        private readonly IUiService _ui;

        public DiceState(IUiService ui)
        {
            _ui = ui;
        }

        public string Id => TableStateIds.Dice;

        public async UniTask<string> RunAsync(CancellationToken ct)
        {
            await DiceWindow.EditAsync(_ui, ct);
            return TableStateIds.Menu;
        }
    }

    public sealed class OwnedContent
    {
        private readonly ContentDatabase _content;
        private readonly IInventory _inventory;
        private readonly GameConfig _config;

        public OwnedContent(ContentDatabase content, IInventory inventory, GameConfig config)
        {
            _content = content;
            _inventory = inventory;
            _config = config;
        }

        /// <summary>Обычная кость первой, дальше особые по имени ассета.</summary>
        public List<DieConfig> Dice(bool allowSpecial = true)
        {
            var result = _content.All<DieConfig>().FindAll(d => !d.RunOnly && _inventory.IsOwned(d) && (allowSpecial || !d.IsSpecial));
            result.Sort((a, b) =>
            {
                if (a == _config.StandardDie) return -1;
                if (b == _config.StandardDie) return 1;
                return string.CompareOrdinal(a.name, b.name);
            });
            return result;
        }

        public List<CosmeticItemConfig> Items(string slotId)
        {
            var result = _content.All<CosmeticItemConfig>().FindAll(i => i.Slot != null && i.Slot.Id == slotId && _inventory.IsOwned(i));
            result.Sort((a, b) => a.Order.CompareTo(b.Order));
            return result;
        }
    }

    /// <summary>
    /// Окно поверх стола, которое закрывается кнопкой окна (WaitCloseRequestAsync), затем обратно в меню.
    /// Новое такое окно — наследник с ID состояния и строка в TableInstaller.
    /// </summary>
    public abstract class ModalWindowState<TWindow> : ITableState where TWindow : UiWindow
    {
        private readonly IUiService _ui;

        protected ModalWindowState(IUiService ui)
        {
            _ui = ui;
        }

        public abstract string Id { get; }

        public async UniTask<string> RunAsync(CancellationToken ct)
        {
            var window = await _ui.OpenAsync<TWindow>(ct);
            try
            {
                await window.WaitCloseRequestAsync(ct);
            }
            finally
            {
                await _ui.CloseAsync(window, CancellationToken.None);
            }

            return TableStateIds.Menu;
        }
    }

    public sealed class SettingsState : ModalWindowState<SettingsWindow>
    {
        public SettingsState(IUiService ui) : base(ui)
        {
        }

        public override string Id => TableStateIds.Settings;
    }

    /// <summary>Книга правил поверх стола.</summary>
    public sealed class RulesState : ModalWindowState<Zonk.UI.Rules.RulesWindow>
    {
        public RulesState(IUiService ui) : base(ui)
        {
        }

        public override string Id => TableStateIds.Rules;
    }

    /// <summary>Задания дня и недели поверх стола.</summary>
    /// <summary>Задания поверх стола. Знакомство после обучения: стрелка на «Забрать» у стартового задания.</summary>
    public sealed class QuestsState : ITableState
    {
        private readonly IUiService _ui;
        private readonly TutorialDirector _tutorial;

        public QuestsState(IUiService ui, TutorialDirector tutorial)
        {
            _ui = ui;
            _tutorial = tutorial;
        }

        public string Id => TableStateIds.Quests;

        public async UniTask<string> RunAsync(CancellationToken ct)
        {
            var window = await _ui.OpenAsync<QuestsWindow>(ct);
            try
            {
                // Первые шаги: стартовое задание выполнено — стрелка на его «Забрать», пока награда не забрана.
                if (window.StarterClaim != null && _tutorial.ShowGoal(TutorialTrigger.QuestClaim, window.StarterClaim))
                    window.Claimed += _tutorial.Hide;
                await window.WaitCloseRequestAsync(ct);
            }
            finally
            {
                _tutorial.Hide();
                await _ui.CloseAsync(window, CancellationToken.None);
            }

            return TableStateIds.Menu;
        }
    }

    /// <summary>Рекорды (таблицы лидеров) поверх стола.</summary>
    public sealed class LeaderboardsState : ModalWindowState<LeaderboardWindow>
    {
        public LeaderboardsState(IUiService ui) : base(ui)
        {
        }

        public override string Id => TableStateIds.Leaderboards;
    }

    /// <summary>Открытие сундуков поверх стола.</summary>
    public sealed class ChestState : ModalWindowState<ChestWindow>
    {
        public ChestState(IUiService ui) : base(ui)
        {
        }

        public override string Id => TableStateIds.Chest;
    }

    /// <summary>Сезонный путь поверх стола.</summary>
    public sealed class SeasonState : ModalWindowState<SeasonWindow>
    {
        public SeasonState(IUiService ui) : base(ui)
        {
        }

        public override string Id => TableStateIds.Season;
    }

    /// <summary>Профиль игрока (статистика) поверх стола.</summary>
    public sealed class ProfileState : ModalWindowState<ProfileWindow>
    {
        public ProfileState(IUiService ui) : base(ui)
        {
        }

        public override string Id => TableStateIds.Profile;
    }
}
