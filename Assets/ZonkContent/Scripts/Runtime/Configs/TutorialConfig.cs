using System;
using System.Collections.Generic;
using UnityEngine;

namespace Zonk.Configs
{
    /// <summary>Момент игры, когда может появиться подсказка обучения. Новый момент — значение и вызов в коде.</summary>
    public enum TutorialTrigger
    {
        /// <summary>Первое главное меню.</summary>
        MainMenu,
        /// <summary>Ход игрока, кости ещё не брошены.</summary>
        BeforeFirstRoll,
        /// <summary>Кости брошены, нужно выбрать приносящие очки.</summary>
        ChooseDice,
        /// <summary>Кости отложены: бросить остальные или забрать очки.</summary>
        AfterKeep,
        /// <summary>Зонк у игрока.</summary>
        Zonk,
        /// <summary>Игрок забрал очки.</summary>
        Bank,
        /// <summary>Горячие кости у игрока.</summary>
        HotDice,
        /// <summary>Первый ход соперника.</summary>
        OpponentTurn,
        /// <summary>Кто-то набрал цель: начался последний круг.</summary>
        FinalRound,
        /// <summary>Ход игрока после первого: кости можно бросить своей рукой, потряся стакан.</summary>
        ManualRoll,
        /// <summary>Первый вход в «Бесконечный забег».</summary>
        EndlessRun,
        /// <summary>Первый вход в башню.</summary>
        Tower,
        /// <summary>Игрок взял стакан в первый раз: потрясти и толкнуть.</summary>
        ManualRollShake,

        // Знакомство после обучения (TutorialDirector.Onboarding), по порядку. Новые значения — только в конец.
        /// <summary>Меню после обучения: стартовое задание выполнено — зайти в «Задания».</summary>
        MenuQuests,
        /// <summary>Окно заданий: забрать награду стартового задания.</summary>
        QuestClaim,
        /// <summary>Меню: зайти в кампанию.</summary>
        MenuCampaign,
        /// <summary>Кампания: новая кость — «Мои кости».</summary>
        CampaignDice,
        /// <summary>Кампания: следующий соперник — «Играть».</summary>
        CampaignPlay,

        // Первые шаги (FirstSteps): стрелка повторяется, пока шаг не сделан (TutorialConfig.GoalRepeats).
        /// <summary>Меню: новая кость не в наборе — «Мои кости».</summary>
        MenuDice,
        /// <summary>«Мои кости»: нажать на новую кость, чтобы положить её в набор.</summary>
        DiceAdd,
        /// <summary>Меню: новая вещь из награды ещё не надета — в магазин примерить.</summary>
        MenuLook,
        /// <summary>Магазин на новой вещи: «Надеть».</summary>
        ShopEquip,

        // Обучение по ходу главы 1 (07.12): один раз, когда игрок впервые встречает вещь. Порог — TutorialStep.MaxWins.
        /// <summary>Партия против соперника: стрелка на книгу правил «?» — все комбинации там.</summary>
        RulesBook,
        /// <summary>Кампания после первых побед: условия звёзд соперника.</summary>
        CampaignStars,
        /// <summary>Кампания: партия стоит энергию, она копится сама.</summary>
        CampaignEnergy,
        /// <summary>Кампания: ставка монетами.</summary>
        CampaignStake,
        /// <summary>Кампания: выбран непобеждённый босс — у него свои правила для обоих.</summary>
        BossSelect,
        /// <summary>Первый ход в партии с боссом: правила босса действуют.</summary>
        BossMatch,
        /// <summary>Кампания: босс главы побеждён — следующая глава и грозная версия босса.</summary>
        ChapterNext,
        /// <summary>Меню: первый сундук готов — открыть.</summary>
        ChestReady,
    }

    [Serializable]
    public sealed class TutorialStep
    {
        public TutorialTrigger Trigger;

        [Tooltip("Ключ текста подсказки в Texts.csv")]
        public string TextKey;

        [Tooltip("Короткая надпись над стрелкой (подсказка с целью). Пусто — без надписи")]
        public string CaptionKey;

        [Tooltip("Показывать, только если в кампании побеждено не больше стольких соперников (обучение засчитывает Витю). " +
                 "0 — без порога. Опытным игрокам после обновления не объясняем то, что они уже знают")]
        public int MaxWins;

        [Tooltip("Показывать не раньше, чем побеждено столько соперников кампании (звёзды — после первых побед). 0 — сразу")]
        public int MinWins;

        [Tooltip("Со стрелкой и надписью оставить и текст подсказки (объяснение, а не «нажми сюда»): панель текста уходит " +
                 "на другую половину экрана от цели")]
        public bool KeepText;
    }

    /// <summary>Заданный бросок партии обучения: грань на каждую кость в руке, по порядку.</summary>
    [Serializable]
    public sealed class ScriptedRoll
    {
        public int[] Faces;

        public ScriptedRoll(params int[] faces)
        {
            Faces = faces;
        }
    }

    /// <summary>
    /// Обучение: при первом запуске в меню только кнопка обучения, партия с заданными бросками (TutorialState).
    /// Шаги с целью идут только в ней, остальные подсказки — один раз, когда впервые случается их момент.
    /// Новая подсказка — строка в списке (и ключ текста), без кода.
    /// </summary>
    [CreateAssetMenu(menuName = "Zonk/Tutorial", fileName = "Tutorial")]
    public sealed class TutorialConfig : ScriptableObject
    {
        public List<TutorialStep> Steps = new List<TutorialStep>();

        [Tooltip("Радиус круга в середине лотка на шаге «потрясите и толкните», метры")]
        public float ShakeFocusRadius = 0.45f;

        [Tooltip("Первые шаги (задания, кости, кампания, примерка): сколько раз стрелка шага появляется, пока шаг не сделан. " +
                 "Дальше горит только значок на кнопке")]
        public int GoalRepeats = 5;

        [Header("Партия обучения")]
        [Tooltip("Соперник партии обучения")]
        public OpponentConfig Opponent;

        [Tooltip("Цель партии: короткая, чтобы закончить за 2–3 хода")]
        public int TargetScore = 1500;

        [Tooltip("Повод для межстраничной рекламы после обучения (IInterstitialService, частоту держит общий слой). Пусто = без рекламы")]
        public string InterstitialTrigger = "tutorial_end";

        [Tooltip("Броски игрока по порядку. Когда кончатся — обычный ГСЧ")]
        public List<ScriptedRoll> PlayerRolls = new List<ScriptedRoll>
        {
            new ScriptedRoll(5, 5, 5, 2, 3, 4),
            new ScriptedRoll(1, 2, 6, 3, 4, 4),
            new ScriptedRoll(1, 1, 1, 5, 5, 2),
        };

        [Tooltip("Броски соперника по порядку: два Зонка, чтобы новичок увидел Зонк и выиграл")]
        public List<ScriptedRoll> OpponentRolls = new List<ScriptedRoll>
        {
            new ScriptedRoll(2, 3, 4, 6, 2, 3),
            new ScriptedRoll(3, 4, 6, 2, 6, 4),
        };

        public static IReadOnlyList<IReadOnlyList<int>> Faces(List<ScriptedRoll> rolls)
        {
            var result = new List<IReadOnlyList<int>>(rolls.Count);
            foreach (var roll in rolls)
                result.Add(roll.Faces);
            return result;
        }

        public TutorialStep Find(TutorialTrigger trigger)
        {
            foreach (var step in Steps)
            {
                if (step != null && step.Trigger == trigger)
                    return step;
            }

            return null;
        }
    }
}
