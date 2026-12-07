using System;
using System.Collections.Generic;

namespace Zonk.Progress
{
    /// <summary>
    /// Разделы сохранения игры (ISaveStore). Везде только ID и числа: новый контент не требует миграций.
    /// Переименовать или перенести поле можно только вместе с новой ISaveMigration.
    /// </summary>
    public static class SaveKeys
    {
        public const string Wallet = "zonk_wallet";
        public const string Inventory = "zonk_inventory";
        public const string Loadout = "zonk_loadout";
        public const string Campaign = "zonk_campaign";
        public const string Settings = "zonk_settings";
        public const string HotSeat = "zonk_hotseat";
        public const string Quests = "zonk_quests";
        public const string Mastery = "zonk_mastery";
        public const string AdBonus = "zonk_ad_bonus";
        public const string Stats = "zonk_stats";
        public const string Tutorial = "zonk_tutorial";
        public const string Analytics = "zonk_analytics";
        public const string EndlessRun = "zonk_endless_run";
        public const string Tower = "zonk_tower";
        public const string PlayerLevel = "zonk_player_level";
        public const string Records = "zonk_records";
        public const string Chest = "zonk_chest";
        public const string Season = "zonk_season";
        public const string Achievements = "zonk_achievements";
        public const string Talents = "zonk_talents";
    }

    [Serializable]
    public sealed class CurrencyEntry
    {
        public string Id;
        public int Amount;

        /// <summary>Момент последнего начисления восстановления, секунды Unix (UTC).</summary>
        public long RegenUnix;
    }

    [Serializable]
    public sealed class WalletSave
    {
        public List<CurrencyEntry> Currencies = new List<CurrencyEntry>();
    }

    [Serializable]
    public sealed class AdProgressEntry
    {
        public string Id;
        public int Watched;
    }

    [Serializable]
    public sealed class InventorySave
    {
        public List<string> Owned = new List<string>();
        public List<AdProgressEntry> AdProgress = new List<AdProgressEntry>();

        /// <summary>Наборы, чьи разовые награды (монеты, энергия) уже выданы.</summary>
        public List<string> RewardedThemes = new List<string>();
    }

    [Serializable]
    public sealed class EquippedEntry
    {
        public string SlotId;
        public string ItemId;
    }

    /// <summary>Отмеченные предметы слота с мультивыбором (например, стили броска).</summary>
    [Serializable]
    public sealed class MultiEquippedEntry
    {
        public string SlotId;
        public List<string> Items = new List<string>();
    }

    [Serializable]
    public sealed class LoadoutSave
    {
        public List<EquippedEntry> Equipped = new List<EquippedEntry>();

        /// <summary>Слоты с мультивыбором: несколько отмеченных предметов.</summary>
        public List<MultiEquippedEntry> MultiEquipped = new List<MultiEquippedEntry>();

        /// <summary>ID костей по слотам 0..5. Пусто или неизвестный ID = обычная кость.</summary>
        public List<string> Dice = new List<string>();

        /// <summary>Сохранённые наборы костей (ID по слотам). Dice — копия активного набора.</summary>
        public List<DicePresetSave> Presets = new List<DicePresetSave>();

        public int ActivePreset;
    }

    [Serializable]
    public sealed class CampaignSave
    {
        public List<string> Beaten = new List<string>();
        public List<string> SeenIntros = new List<string>();
        public List<string> SeenOutros = new List<string>();

        /// <summary>Звёзды за соперников: маска, бит 0 — победа, бит N — условие N-1 (OpponentConfig.StarConditions).</summary>
        public List<StarEntry> Stars = new List<StarEntry>();
    }

    /// <summary>
    /// «Бесконечный забег». Этажи и правила выводятся из Seed и номера этажа, поэтому хранится только состояние игрока:
    /// этаж, сердца, кости забега и множители находок. Незаконченный забег продолжается после перезапуска игры.
    /// </summary>
    [Serializable]
    public sealed class EndlessRunSave
    {
        public bool Active;

        /// <summary>Этаж, который сейчас играется (с 1).</summary>
        public int Floor = 1;

        public int Hearts;
        public bool ReviveUsed;
        public long Seed;

        /// <summary>Кости забега по слотам: ID особой кости или пусто — обычная.</summary>
        public List<string> Dice = new List<string>();

        /// <summary>Находки «очки комбинации»: категория и множитель.</summary>
        public List<RunComboSave> Combos = new List<RunComboSave>();

        /// <summary>Находки на выбор после победы (не выбраны — предлагаются снова после перезапуска).</summary>
        public List<RunOfferSave> Offers = new List<RunOfferSave>();

        /// <summary>Лучший пройденный этаж за всё время (рекорд).</summary>
        public int Best;

        public int Runs;

        /// <summary>Рубежи, за которые награда уже выдана.</summary>
        public List<int> Claimed = new List<int>();

        // ---- Забег 2.0 (02.10.2026): новые поля, старые сохранения загружаются с нулями. ----

        /// <summary>Взятые находки (кроме старых видов: множители — Combos, кости — Dice, сердца — Hearts) и их стаки.</summary>
        public List<RunPerkStack> Perks = new List<RunPerkStack>();

        /// <summary>Щиты: следующий проигрыш не отнимает сердце.</summary>
        public int Shields;

        /// <summary>Заряды спасения от Зонка, общий запас забега (тратятся в партиях).</summary>
        public int ZonkSaves;

        /// <summary>Жетоны забега: копятся за этажи, тратятся в лавке.</summary>
        public int Tokens;

        /// <summary>Сколько раз продолжали за рекламу в этом забеге (старое ReviveUsed — как 1).</summary>
        public int RevivesUsed;

        /// <summary>Идёт партия этажа: стоит с начала партии до победы или поражения. Игру закрыли посреди — поражение при входе.</summary>
        public bool MatchInProgress;

        /// <summary>Бесплатные перебросы находок (таланты) на забег.</summary>
        public int FreeRerolls;

        /// <summary>«Второе дыхание» уже сработало.</summary>
        public bool SecondWindUsed;

        /// <summary>Для какого этажа выбран путь и какой (RunPath).</summary>
        public int PathFloor;
        public int Path;

        /// <summary>Находки текущего выбора: поменяны за рекламу, вторая уже взята за рекламу, ещё одну можно взять.</summary>
        public bool OffersRerolled;
        public bool OffersExtraUsed;
        public bool OffersExtraPending;

        /// <summary>Сколько раз меняли находки на этом этаже (для нового случайного набора).</summary>
        public int OfferSalt;
    }

    [Serializable]
    public sealed class RunPerkStack
    {
        public string Id;
        public int Stacks;
    }

    [Serializable]
    public sealed class RunComboSave
    {
        public string Category;
        public float Multiplier = 1f;
    }

    public enum RunOfferKind
    {
        Combo = 0,
        Die = 1,
        Heart = 2,
    }

    [Serializable]
    public sealed class RunOfferSave
    {
        public RunOfferKind Kind;

        /// <summary>Категория комбинации или ID особой кости.</summary>
        public string Value;

        /// <summary>ID находки (EndlessRunConfig.Perks). Пусто — старое сохранение: по Kind (combo, die, heart).</summary>
        public string PerkId;

        /// <summary>Цена в жетонах (лавка); 0 — находка после победы.</summary>
        public int Price;
    }

    /// <summary>Башня: навсегда пройденный рубеж, текущая попытка, рекорд, этажи с выданной наградой.</summary>
    [Serializable]
    public sealed class TowerSave
    {
        /// <summary>Сколько этажей пройдено навсегда (рубеж): попытки начинаются с этажа Checkpoint + 1.</summary>
        public int Checkpoint;

        public bool Active;

        /// <summary>Индекс этажа (с 0), который сейчас играется в попытке.</summary>
        public int Floor;

        public int Hearts;

        /// <summary>Сердец на отрезок до рубежа (с талантами), до них восполняется на рубеже. 0 — старое сохранение: из конфига.</summary>
        public int MaxHearts;

        /// <summary>Продолжение за рекламу на этом отрезке уже взято (на рубеже снова доступно).</summary>
        public bool ReviveUsed;

        /// <summary>Лучший результат: сколько этажей пройдено за всё время.</summary>
        public int Best;

        /// <summary>Индексы этажей, за первое прохождение которых награда уже выдана.</summary>
        public List<int> Cleared = new List<int>();

        /// <summary>Сколько бесплатных продолжений (таланты) использовано в попытке.</summary>
        public int FreeRevivesUsed;

        /// <summary>Идёт партия этажа: стоит с начала партии до победы или поражения. Игру закрыли посреди — поражение при входе.</summary>
        public bool MatchInProgress;
    }

    /// <summary>Для аналитики: сколько раз запускали игру (первый запуск — новый игрок), попытки кампании.</summary>
    [Serializable]
    public sealed class AnalyticsSave
    {
        public int Launches;

        /// <summary>Партии с соперником кампании до первой победы (ID соперника → число партий). Для воронки кампании.</summary>
        public List<AnalyticsCount> CampaignAttempts = new List<AnalyticsCount>();
    }

    [Serializable]
    public sealed class AnalyticsCount
    {
        public string Id;
        public int Count;
    }

    [Serializable]
    public sealed class SettingsSave
    {
        public bool Sound = true;
        public bool Music = true;

        /// <summary>
        /// Громкость звуков и музыки (ползунки), 0…1. Новые поля, без миграции: старое сохранение читает 1, а прежний
        /// выключатель (Sound/Music = false) по-прежнему значит «тишина» — громкость 0, пока игрок не сдвинет ползунок.
        /// </summary>
        public float SoundVolume = 1f;
        public float MusicVolume = 1f;

        /// <summary>Где проходят партии кампании (CampaignVenue числом). Новое поле: старое сохранение читает 0 — по умолчанию.</summary>
        public int CampaignVenue;

        /// <summary>Скорость анимаций: 1 = обычная, 2 = быстрая.</summary>
        public int Speed = 1;

        /// <summary>Вибрация телефона (там, где она есть: Android).</summary>
        public bool Vibration = true;

        /// <summary>Подсказка лучшего хода (талант «Мастера»): включена, пока игрок не выключит.</summary>
        public bool BestMoveHint = true;

        /// <summary>Язык, выбранный игроком в настройках (код ISO 639-1). Пусто — язык площадки.</summary>
        public string Language;
    }

    [Serializable]
    public sealed class HotSeatPlayerSave
    {
        /// <summary>Свои кости (Dice), а не набор аккаунта.</summary>
        public const int OwnDice = -1;

        /// <summary>Активный набор аккаунта: меняется вместе с ним.</summary>
        public const int ActivePreset = -2;

        public string Name;
        public List<string> Dice = new List<string>();
        public string SkinId;

        /// <summary>Стакан игрока в игре вдвоём (ID). Пусто — по умолчанию: у первого надетый, у второго другой из своих.</summary>
        public string CupId;

        /// <summary>
        /// Откуда кости: OwnDice — свои, ActivePreset — активный набор аккаунта, 0.. — набор с этим номером.
        /// Только у игрока 1 (хозяина аккаунта), у второго всегда свои. Старые сохранения без поля — активный набор.
        /// </summary>
        public int Preset = ActivePreset;
    }

    public enum FirstPlayerMode
    {
        Random = 0,
        PlayerOne = 1,
        Alternate = 2,
    }

    [Serializable]
    public sealed class HotSeatSave
    {
        public int Target;
        public FirstPlayerMode FirstPlayer = FirstPlayerMode.Random;
        public bool SpecialDice = true;

        /// <summary>Кто ходил первым в прошлой партии, для режима «по очереди».</summary>
        public int LastFirstPlayer = 1;

        public List<HotSeatPlayerSave> Players = new List<HotSeatPlayerSave>();
    }

    [Serializable]
    public sealed class DicePresetSave
    {
        public List<string> Dice = new List<string>();
    }

    [Serializable]
    public sealed class QuestEntry
    {
        public string Id;
        public int Progress;
        public bool Claimed;
    }

    [Serializable]
    public sealed class QuestSave
    {
        /// <summary>Номер дня и недели выданных заданий (QuestCalendar). -1: ещё не выдавались.</summary>
        public int Day = -1;
        public int Week = -1;

        public List<QuestEntry> Daily = new List<QuestEntry>();
        public List<QuestEntry> Weekly = new List<QuestEntry>();

        /// <summary>Сколько дневных заданий заменено сегодня.</summary>
        public int Rerolls;

        /// <summary>Последний день, когда игрок заходил (для недельного «заходи в разные дни»).</summary>
        public int LastVisitDay = -1;

        /// <summary>Стартовые задания (QuestPeriod.Starter): выдаются один раз на всю игру.</summary>
        public List<QuestEntry> Starter = new List<QuestEntry>();

        /// <summary>Стартовые задания уже выданы (второй раз не выдаются, даже когда список опустел).</summary>
        public bool StarterGiven;
    }

    [Serializable]
    public sealed class MasteryEntry
    {
        public string Id;
        public int Points;

        /// <summary>До какого уровня награды уже выданы.</summary>
        public int RewardedLevel;
    }

    [Serializable]
    public sealed class MasterySave
    {
        public List<MasteryEntry> Dice = new List<MasteryEntry>();
    }

    /// <summary>Награды за рекламу в главном меню: сколько раз взята каждая сегодня.</summary>
    [Serializable]
    public sealed class AdBonusSave
    {
        public int Day = -1;

        /// <summary>Прежнее поле (одна кнопка монет), не используется.</summary>
        public int Count;

        public List<AdBonusEntry> Offers = new List<AdBonusEntry>();
    }

    [Serializable]
    public sealed class AdBonusEntry
    {
        public string Id;
        public int Count;
    }

    [Serializable]
    public sealed class StarEntry
    {
        public string Id;
        public int Mask;
    }

    /// <summary>Какие подсказки обучения уже показаны.</summary>
    [Serializable]
    public sealed class TutorialSave
    {
        public List<string> Seen = new List<string>();

        /// <summary>Партия обучения пройдена: меню открыто целиком.</summary>
        public bool Completed;

        /// <summary>
        /// Идёт знакомство после обучения (задания → кампания → «Мои кости» → «Играть»): ставится, когда обучение
        /// пройдено в этой версии; старые сохранения его не получают.
        /// </summary>
        public bool Onboarding;

        /// <summary>Первые шаги: ID шага на каждый показ его стрелки (число показов ограничено TutorialConfig.GoalRepeats).</summary>
        public List<string> GoalShows = new List<string>();

        /// <summary>Вещи и кости из наград, полученные после этого обновления (окно «Новая вещь!», догоняющая выдача): их ведём примерить.</summary>
        public List<string> FreshItems = new List<string>();

        /// <summary>Свежие вещи, которые игрок уже примерил (надел, положил в набор): больше не зовём.</summary>
        public List<string> TriedItems = new List<string>();
    }
}
