using System.Collections.Generic;
using Base.Services.Saves;
using Zonk.Configs;
using Zonk.Progress;

namespace Zonk.Table
{
    /// <summary>Шаг, к которому сейчас ведут игрока в меню.</summary>
    public enum FirstStep
    {
        None,
        /// <summary>Стартовое задание выполнено — забрать награду в «Заданиях».</summary>
        Quests,
        /// <summary>Новая кость из награды не в наборе — «Мои кости», положить.</summary>
        Dice,
        /// <summary>В первой главе побеждён только соперник обучения — «Кампания», следующий соперник.</summary>
        Campaign,
        /// <summary>Новая вещь из награды не надета — магазин на ней, «Надеть».</summary>
        TryOn,
    }

    /// <summary>
    /// Первые шаги после обучения: «ведём за ручку» — задания → кости → кампания → примерить награду.
    /// Шаг считается по состоянию сохранения, а не по флагу: так же ведёт и старое сохранение (например, награда за
    /// побеждённого раньше соперника, выданная обновлением). Стрелку шага показывает TutorialDirector.ShowGoal
    /// (не больше GoalRepeats раз), значок на кнопке меню горит, пока шаг не сделан.
    /// Свежие вещи — только полученные после обновления (окно «Новая вещь!», догоняющая выдача): старых вещей,
    /// которые игрок сознательно не носит, не трогаем.
    /// </summary>
    public sealed class FirstSteps
    {
        private readonly TutorialDirector _tutorial;
        private readonly ISaveStore _saves;
        private readonly ILoadout _loadout;
        private readonly ICampaignProgress _campaign;
        private readonly IInventory _inventory;
        private readonly ContentDatabase _content;
        private readonly IQuestService _quests;

        public FirstSteps(TutorialDirector tutorial, ISaveStore saves, ILoadout loadout, ICampaignProgress campaign,
            IInventory inventory, ContentDatabase content, [Zenject.InjectOptional] IQuestService quests = null)
        {
            _tutorial = tutorial;
            _saves = saves;
            _loadout = loadout;
            _campaign = campaign;
            _inventory = inventory;
            _content = content;
            _quests = quests;
        }

        private TutorialSave Data => _saves.Get<TutorialSave>(SaveKeys.Tutorial);

        /// <summary>Шаг, к которому ведём сейчас: первый несделанный по порядку. До конца обучения — никакой.</summary>
        public FirstStep Current
        {
            get
            {
                if (!_saves.IsLoaded || _tutorial.NeedsFirstMatch)
                    return FirstStep.None;
                if (HasStarterReward)
                    return FirstStep.Quests;
                if (FreshDie != null)
                    return FirstStep.Dice;
                if (NeedsCampaign)
                    return FirstStep.Campaign;
                if (FreshLook != null)
                    return FirstStep.TryOn;
                return FirstStep.None;
            }
        }

        /// <summary>Стартовое задание выполнено, награда не забрана.</summary>
        public bool HasStarterReward
        {
            get
            {
                if (_quests == null)
                    return false;
                var starter = _quests.Get(QuestPeriod.Starter);
                for (var i = 0; i < starter.Count; i++)
                {
                    if (starter[i].CanClaim)
                        return true;
                }

                return false;
            }
        }

        /// <summary>В первой главе побеждён только соперник обучения (или никто): пора в кампанию.</summary>
        public bool NeedsCampaign
        {
            get
            {
                if (!_saves.IsLoaded || _tutorial.NeedsFirstMatch || _campaign.Chapters.Count == 0)
                    return false;

                var first = _campaign.Chapters[0];
                var beaten = 0;
                for (var i = 0; i < first.Opponents.Count; i++)
                {
                    if (first.Opponents[i] != null && _campaign.IsBeaten(first.Opponents[i]))
                        beaten++;
                }

                return beaten <= 1;
            }
        }

        /// <summary>Свежая особая кость, которой нет в активном наборе и которую ещё не клали. Нет — null.</summary>
        public DieConfig FreshDie
        {
            get
            {
                if (!_saves.IsLoaded)
                    return null;

                var data = Data;
                var dice = _loadout.GetDice();
                for (var i = 0; i < data.FreshItems.Count; i++)
                {
                    var die = _content.Get<DieConfig>(data.FreshItems[i]);
                    if (die == null || !die.IsSpecial || data.TriedItems.Contains(die.Id) || !_inventory.IsOwned(die))
                        continue;
                    if (!Contains(dice, die))
                        return die;
                }

                return null;
            }
        }

        /// <summary>Свежая вещь (не кость), которую ещё не надевали. Нет — null.</summary>
        public CosmeticItemConfig FreshLook
        {
            get
            {
                if (!_saves.IsLoaded)
                    return null;

                var data = Data;
                for (var i = 0; i < data.FreshItems.Count; i++)
                {
                    var item = _content.Get<CosmeticItemConfig>(data.FreshItems[i]);
                    // Без вкладки магазина (TabSlot) вещь не открыть на ней — такую не зовём примерять.
                    if (item == null || item.Slot == null || item.TabSlot == null || data.TriedItems.Contains(item.Id) || !_inventory.IsOwned(item))
                        continue;
                    if (!IsWorn(item))
                        return item;
                }

                return null;
            }
        }

        /// <summary>Вещь надета: в слоте, отмечена в мультивыборе или стоит на любом месте.</summary>
        public bool IsWorn(CosmeticItemConfig item)
        {
            return item != null && (_loadout.IsEquipped(item) || _loadout.SpotOf(item) >= 0);
        }

        /// <summary>Вещи из наград (окно «Новая вещь!», догоняющая выдача): их поведём примерить.</summary>
        public void MarkFresh(IReadOnlyList<GrantedReward> granted)
        {
            if (granted == null || !_saves.IsLoaded)
                return;

            var data = Data;
            var changed = false;
            for (var i = 0; i < granted.Count; i++)
            {
                var item = granted[i].Item;
                if ((item is DieConfig || item is CosmeticItemConfig) && !data.FreshItems.Contains(item.Id))
                {
                    data.FreshItems.Add(item.Id);
                    changed = true;
                }
            }

            if (changed)
                _saves.RequestSave();
        }

        /// <summary>Игрок примерил вещь (надел, положил кость в набор): больше к ней не ведём.</summary>
        public void MarkTried(ContentConfig item)
        {
            if (item == null || !_saves.IsLoaded)
                return;

            var data = Data;
            if (data.TriedItems.Contains(item.Id))
                return;

            data.TriedItems.Add(item.Id);
            _saves.RequestSave();
        }

        private static bool Contains(IReadOnlyList<DieConfig> dice, DieConfig die)
        {
            for (var i = 0; i < dice.Count; i++)
            {
                if (dice[i] == die)
                    return true;
            }

            return false;
        }
    }
}
