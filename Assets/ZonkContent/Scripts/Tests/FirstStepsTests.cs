using System;
using System.Collections.Generic;
using System.Threading;
using Base.Platform;
using Base.Services.Monetization;
using Base.Services.Saves;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using Zonk.Configs;
using Zonk.Progress;
using Zonk.Table;
using Object = UnityEngine.Object;

namespace Zonk.Tests
{
    /// <summary>
    /// Первые шаги (04.12): после обучения ведём задания → «Мои кости» → кампания → примерить награду, по состоянию
    /// сохранения. Старое сохранение без свежих наград не зовут примерять вещи, которые игрок сознательно не носит.
    /// </summary>
    public sealed class FirstStepsTests
    {
        private sealed class MemorySaves : ISaveStore
        {
            private readonly Dictionary<string, object> _sections = new Dictionary<string, object>();

            public bool IsLoaded { get; set; } = true;
            public bool IsCloudWriteBlocked => false;
            public UniTask LoadAsync(CancellationToken cancellationToken = default) => UniTask.CompletedTask;
            public UniTask WaitLoadedAsync(CancellationToken cancellationToken = default) => UniTask.CompletedTask;

            public T Get<T>(string key) where T : class, new()
            {
                if (!_sections.TryGetValue(key, out var section))
                    _sections[key] = section = new T();
                return (T)section;
            }

            public int GetVersion(string key) => 1;
            public void RequestSave() { }
            public UniTask SaveNowAsync(CancellationToken cancellationToken = default) => UniTask.CompletedTask;
        }

        private sealed class NoEntitlements : IEntitlements
        {
            public bool Has(string entitlement) => false;
            public IReadOnlyList<string> All => Array.Empty<string>();
            public event Action Changed { add { } remove { } }
            public void Grant(string entitlement) { }
            public void Revoke(string entitlement) { }
        }

        private sealed class NoRewards : IRewardService
        {
            public bool CanOffer => false;
            public UniTask<RewardOutcome> RequestAsync(string placement, CancellationToken cancellationToken = default) => UniTask.FromResult(default(RewardOutcome));
            public event Action<string, RewardOutcome> Completed { add { } remove { } }
            public event Action<string> AdStarted { add { } remove { } }
            public event Action<string, RewardedAdResult> AdFinished { add { } remove { } }
        }

        private sealed class FixedClock : IGameClock
        {
            public DateTime LocalNow => new DateTime(2026, 12, 4, 12, 0, 0);
        }

        private readonly List<Object> _created = new List<Object>();
        private MemorySaves _saves;
        private GameConfig _config;
        private ContentDatabase _database;
        private Inventory _inventory;
        private Loadout _loadout;
        private CampaignProgress _campaign;
        private QuestService _quests;
        private OpponentConfig _vitya;
        private OpponentConfig _klava;
        private DieConfig _special;
        private CosmeticItemConfig _skin;
        private FirstSteps _steps;

        private T Create<T>(string id) where T : ContentConfig
        {
            var asset = ScriptableObject.CreateInstance<T>();
            asset.Id = id;
            asset.name = id;
            _created.Add(asset);
            return asset;
        }

        [SetUp]
        public void SetUp()
        {
            _saves = new MemorySaves();
            _config = ScriptableObject.CreateInstance<GameConfig>();
            _created.Add(_config);
            var coins = Create<CurrencyConfig>("coins");
            _config.Coins = coins;

            var standard = Create<DieConfig>("die_standard");
            _config.StandardDie = standard;
            _special = Create<DieConfig>("die_lucky");
            _special.MarkerColor = Color.green;
            _special.Price.Options.Add(new ProgressPriceOption { HintKey = "hint.tutorial" });

            var slot = Create<CosmeticSlotConfig>("dice_skin");
            _skin = Create<CosmeticItemConfig>("skin_ruby");
            _skin.Slot = slot;
            _skin.Payload = null;
            _skin.Price.Options.Add(new ProgressPriceOption { HintKey = "hint.beat_klava" });

            _vitya = Create<OpponentConfig>("vitya");
            _klava = Create<OpponentConfig>("klava");
            var chapter = Create<ChapterConfig>("chapter_1");
            chapter.Opponents = new List<OpponentConfig> { _vitya, _klava, Create<OpponentConfig>("petrovich") };

            var starter = Create<QuestConfig>("first_match");
            starter.Period = QuestPeriod.Starter;
            starter.Goal = new PlayMatchesGoal { Target = 1 };
            starter.Rewards.Add(new CurrencyReward { Currency = coins, Amount = 100 });

            _database = ScriptableObject.CreateInstance<ContentDatabase>();
            _created.Add(_database);
            _database.EditorSetItems(new List<ContentConfig>
                { coins, standard, _special, slot, _skin, _vitya, _klava, chapter.Opponents[2], chapter, starter });

            _inventory = new Inventory(_saves, new NoEntitlements(), _database);
            var granter = new RewardGranter(new Wallet(_saves), _inventory);
            _campaign = new CampaignProgress(_saves, _database);
            _loadout = new Loadout(_saves, _database, _config, _inventory);
            _quests = new QuestService(_saves, _database, _config, _inventory, granter, new FixedClock(), _campaign, new NoRewards());
            var tutorial = new TutorialDirector(null, _config, _saves, null, null);
            _steps = new FirstSteps(tutorial, _saves, _loadout, _campaign, _inventory, _database, _quests);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var asset in _created)
                Object.DestroyImmediate(asset);
            _created.Clear();
        }

        /// <summary>Обучение сыграно: задание выполнено, Витя побеждён, его кость выдана окном «Новая вещь!».</summary>
        private void FinishTutorial()
        {
            _quests.Get(QuestPeriod.Starter);
            _quests.Report(new QuestEvent { Kind = QuestEventKind.MatchFinished, Won = true });
            _saves.Get<TutorialSave>(SaveKeys.Tutorial).Completed = true;
            _campaign.MarkBeaten(_vitya);
            _inventory.Grant(_special);
            _steps.MarkFresh(new List<GrantedReward> { new GrantedReward(_special, null, 0) });
        }

        [Test]
        public void NothingBeforeTutorial()
        {
            Assert.AreEqual(FirstStep.None, _steps.Current);
            Assert.IsFalse(_steps.NeedsCampaign);
        }

        [Test]
        public void NewPlayerIsLedQuestsThenDiceThenCampaignThenTryOn()
        {
            FinishTutorial();
            Assert.AreEqual(FirstStep.Quests, _steps.Current, "starter quest is done: claim it first");

            _quests.Claim(_quests.Get(QuestPeriod.Starter)[0]);
            Assert.AreEqual(FirstStep.Dice, _steps.Current, "new die is not in the set yet");

            _loadout.SetDie(0, _special);
            Assert.AreEqual(FirstStep.Campaign, _steps.Current, "only the tutorial opponent is beaten");

            // Победа над Клавой: скин окном «Новая вещь!» — «Позже».
            _campaign.MarkBeaten(_klava);
            _inventory.Grant(_skin);
            _steps.MarkFresh(new List<GrantedReward> { new GrantedReward(_skin, null, 0) });
            Assert.AreEqual(FirstStep.TryOn, _steps.Current);
            Assert.AreEqual(_skin, _steps.FreshLook);

            _loadout.Equip(_skin);
            Assert.AreEqual(FirstStep.None, _steps.Current, "worn — done");
        }

        [Test]
        public void SeenItemIsNotOfferedAgain()
        {
            FinishTutorial();
            _steps.MarkTried(_special);
            Assert.IsNull(_steps.FreshDie, "die shown in My Dice: not called again even if left out of the set");
        }

        [Test]
        public void OldSaveIsNotAskedToWearOldItems()
        {
            // Старое сохранение: обучение и две победы до обновления, скин получен тогда и не надет.
            _saves.Get<TutorialSave>(SaveKeys.Tutorial).Completed = true;
            _campaign.MarkBeaten(_vitya);
            _campaign.MarkBeaten(_klava);
            _inventory.Grant(_skin);
            _inventory.Grant(_special);

            Assert.AreEqual(FirstStep.None, _steps.Current);
            Assert.IsNull(_steps.FreshLook);
            Assert.IsNull(_steps.FreshDie);
        }

        [Test]
        public void OldSaveWithoutCampaignWinsIsLedToCampaign()
        {
            // Прошёл обучение до обновления, в кампанию не заходил.
            _saves.Get<TutorialSave>(SaveKeys.Tutorial).Completed = true;
            Assert.AreEqual(FirstStep.Campaign, _steps.Current);
        }
    }
}
