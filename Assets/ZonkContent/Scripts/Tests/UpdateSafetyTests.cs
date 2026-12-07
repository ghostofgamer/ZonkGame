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
using Object = UnityEngine.Object;

namespace Zonk.Tests
{
    /// <summary>
    /// Обновление 03.12 у тех, кто уже играет: вещи побеждённых соперников выдаются задним числом (один раз, без монет,
    /// купленное не дублируется), стартовое задание — только новичку, не прошедшему обучение.
    /// </summary>
    public sealed class UpdateSafetyTests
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
            public DateTime LocalNow => new DateTime(2026, 12, 3, 12, 0, 0);
        }

        private readonly List<Object> _created = new List<Object>();
        private MemorySaves _saves;
        private GameConfig _config;
        private CurrencyConfig _coins;
        private Inventory _inventory;
        private Wallet _wallet;
        private RewardGranter _granter;
        private OpponentConfig _first;
        private OpponentConfig _second;
        private CosmeticItemConfig _skin;
        private CosmeticItemConfig _cup;
        private QuestConfig _starter;
        private ContentDatabase _database;
        private CampaignProgress _campaign;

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
            _coins = Create<CurrencyConfig>("coins");
            _config.Coins = _coins;

            _skin = Create<CosmeticItemConfig>("skin_test");
            _skin.Price.Options.Add(new ProgressPriceOption { HintKey = "hint.beat_first" });
            _cup = Create<CosmeticItemConfig>("cup_test");
            _cup.Price.Options.Add(new ProgressPriceOption { HintKey = "hint.beat_second" });

            _first = Create<OpponentConfig>("first");
            _first.FirstWinRewards.Add(new CurrencyReward { Currency = _coins, Amount = 50 });
            _first.FirstWinRewards.Add(new ContentReward { Item = _skin });
            _second = Create<OpponentConfig>("second");
            _second.FirstWinRewards.Add(new ContentReward { Item = _cup });

            var chapter = Create<ChapterConfig>("chapter");
            chapter.Opponents = new List<OpponentConfig> { _first, _second };

            _starter = Create<QuestConfig>("first_match");
            _starter.Period = QuestPeriod.Starter;
            _starter.Goal = new PlayMatchesGoal { Target = 1 };
            _starter.Rewards.Add(new CurrencyReward { Currency = _coins, Amount = 100 });

            _database = ScriptableObject.CreateInstance<ContentDatabase>();
            _created.Add(_database);
            _database.EditorSetItems(new List<ContentConfig> { _coins, _skin, _cup, _first, _second, chapter, _starter });

            _inventory = new Inventory(_saves, new NoEntitlements(), _database);
            _wallet = new Wallet(_saves);
            _granter = new RewardGranter(_wallet, _inventory);
            _campaign = new CampaignProgress(_saves, _database);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var asset in _created)
                Object.DestroyImmediate(asset);
            _created.Clear();
        }

        private QuestService Quests() =>
            new QuestService(_saves, _database, _config, _inventory, _granter, new FixedClock(), _campaign, new NoRewards());

        [Test]
        public void ItemsOfOpponentsBeatenBeforeUpdateAreGrantedOnceWithoutCoins()
        {
            // До обновления: первый соперник побеждён, его награда была другой (вещи нет); второй не побеждён.
            _campaign.MarkBeaten(_first);
            var catchUp = new CampaignRewardCatchUp(_campaign, _granter, _saves);

            var granted = catchUp.GrantMissedItems();

            Assert.AreEqual(1, granted.Count, "only the beaten opponent's item");
            Assert.AreEqual(_skin, granted[0].Item);
            Assert.IsTrue(_inventory.IsOwned(_skin));
            Assert.IsFalse(_inventory.IsOwned(_cup), "unbeaten opponent's item stays a reward");
            Assert.AreEqual(0, _wallet.Get(_coins), "first-win coins are not paid again");
            Assert.AreEqual(0, catchUp.GrantMissedItems().Count, "second visit grants nothing");
        }

        [Test]
        public void AlreadyBoughtItemIsNotGrantedOrShownAgain()
        {
            _inventory.Grant(_skin);
            _campaign.MarkBeaten(_first);

            Assert.AreEqual(0, new CampaignRewardCatchUp(_campaign, _granter, _saves).GrantMissedItems().Count);
            Assert.AreEqual(0, _granter.Grant(_first.FirstWinRewards).FindAll(g => g.Item != null).Count,
                "win reward of an owned item is not reported as new");
        }

        [Test]
        public void StarterQuestOnlyForPlayersBeforeTutorial()
        {
            // Новичок: обучение не пройдено — стартовое задание есть, партия обучения его выполняет.
            var quests = Quests();
            Assert.AreEqual(1, quests.Get(QuestPeriod.Starter).Count);
            quests.Report(new QuestEvent { Kind = QuestEventKind.MatchFinished, Won = true });
            Assert.IsTrue(quests.Get(QuestPeriod.Starter)[0].CanClaim);
        }

        [Test]
        public void StarterQuestNotGivenToPlayersWhoFinishedTutorialBeforeUpdate()
        {
            _saves.Get<TutorialSave>(SaveKeys.Tutorial).Completed = true;

            var quests = Quests();

            Assert.AreEqual(0, quests.Get(QuestPeriod.Starter).Count);
            Assert.IsTrue(_saves.Get<QuestSave>(SaveKeys.Quests).StarterGiven, "decided once, never offered later");
        }

        [Test]
        public void StarterQuestWaitsForLoadedSave()
        {
            // До загрузки раздел обучения пустой: решать рано, иначе старый игрок получил бы задание.
            _saves.IsLoaded = false;
            var quests = Quests();
            Assert.AreEqual(0, quests.Get(QuestPeriod.Starter).Count);
            Assert.IsFalse(_saves.Get<QuestSave>(SaveKeys.Quests).StarterGiven);
        }
    }
}
