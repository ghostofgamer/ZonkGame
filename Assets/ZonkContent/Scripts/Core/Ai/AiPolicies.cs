using System;
using System.Collections.Generic;
using Zonk.Core.Dice;
using Zonk.Core.Match;

namespace Zonk.Core.Ai
{
    /// <summary>
    /// Какие кости отложить. Новая тактика = новый наследник, в ассете AiProfileConfig он появится в списке.
    /// </summary>
    [Serializable]
    public abstract class AiSelectionPolicy
    {
        public abstract KeepOption Choose(AiContext context, IReadOnlyList<KeepOption> options, IRandom random);
    }

    /// <summary>Когда остановиться и забрать очки.</summary>
    [Serializable]
    public abstract class AiRiskPolicy
    {
        /// <summary>turnScore: очки хода после отложенных костей; diceLeft: сколько костей бросать дальше.</summary>
        public abstract bool ShouldBank(AiContext context, int turnScore, int diceLeft, IRandom random);
    }

    /// <summary>Жадный выбор: максимум очков сейчас, при равенстве оставить больше костей.</summary>
    [Serializable]
    public sealed class GreedySelection : AiSelectionPolicy
    {
        public override KeepOption Choose(AiContext context, IReadOnlyList<KeepOption> options, IRandom random)
        {
            KeepOption best = null;
            for (var i = 0; i < options.Count; i++)
            {
                var option = options[i];
                if (best == null || option.Score > best.Score ||
                    (option.Score == best.Score && option.DiceLeft > best.DiceLeft))
                {
                    best = option;
                }
            }

            return best;
        }
    }

    /// <summary>
    /// Выбор новичка: откладывает как можно меньше костей (одну единицу вместо тройки), из равных — дороже.
    /// Ход тянется на всё меньшем числе костей: очков за бросок мало, Зонки часты. Для первых соперников кампании.
    /// </summary>
    [Serializable]
    public sealed class MinimalSelection : AiSelectionPolicy
    {
        /// <summary>Доля бросков, где откладывает по-новичковому; в остальных — жадно (максимум очков). 1 — всегда.</summary>
        public float Chance = 1f;

        private static readonly GreedySelection Greedy = new GreedySelection();

        public override KeepOption Choose(AiContext context, IReadOnlyList<KeepOption> options, IRandom random)
        {
            if (Chance < 1f && random.NextDouble() >= Chance)
                return Greedy.Choose(context, options, random);

            KeepOption best = null;
            for (var i = 0; i < options.Count; i++)
            {
                var option = options[i];
                if (best == null || option.DiceLeft > best.DiceLeft ||
                    (option.DiceLeft == best.DiceLeft && option.Score > best.Score))
                {
                    best = option;
                }
            }

            return best;
        }
    }

    /// <summary>
    /// Расчётливый выбор: очки плюс ценность каждой кости, оставленной для переброса.
    /// Часто откладывает одну единицу вместо «единица + пятёрка», чтобы бросать больше костей.
    /// </summary>
    [Serializable]
    public sealed class ValueSelection : AiSelectionPolicy
    {
        /// <summary>Сколько очков стоит одна кость, оставшаяся в руке.</summary>
        public int DieValue = 60;

        public override KeepOption Choose(AiContext context, IReadOnlyList<KeepOption> options, IRandom random)
        {
            KeepOption best = null;
            var bestValue = double.MinValue;
            for (var i = 0; i < options.Count; i++)
            {
                var option = options[i];
                var value = option.Score + DieValue * option.DiceLeft;
                if (value > bestValue)
                {
                    bestValue = value;
                    best = option;
                }
            }

            return best;
        }
    }

    /// <summary>
    /// Порог по числу оставшихся костей: забрать, если очков хода не меньше BankAt[костей - 1].
    /// При отставании порог растёт (рискует), при лидерстве падает (осторожничает).
    /// </summary>
    [Serializable]
    public sealed class ThresholdRisk : AiRiskPolicy
    {
        /// <summary>Порог для 1..6 оставшихся костей.</summary>
        public int[] BankAt = { 300, 300, 400, 700, 2000, 100000 };

        /// <summary>Насколько поднимать порог при отставании на всю цель.</summary>
        public float BehindAggression = 0.5f;

        /// <summary>Насколько снижать порог при отрыве на всю цель.</summary>
        public float AheadCaution = 0.3f;

        /// <summary>Случайный разброс порога, ±доля. Делает соперника живее, но не жульничает.</summary>
        public float Jitter = 0.1f;

        public override bool ShouldBank(AiContext context, int turnScore, int diceLeft, IRandom random)
        {
            var index = Math.Max(1, Math.Min(6, diceLeft)) - 1;
            double threshold = BankAt[index];

            var deficit = Math.Max(-1.0, Math.Min(1.0, context.Deficit));
            threshold *= deficit > 0 ? 1 + deficit * BehindAggression : 1 + deficit * AheadCaution;
            threshold *= 1 + (random.NextDouble() * 2 - 1) * Jitter;

            return turnScore >= threshold;
        }
    }

    /// <summary>
    /// Новичок начала кампании: забирает понемногу (от BankAt), больших ходов не копит (с MaxTurn забирает всегда),
    /// но с малым числом костей иногда «ещё разок» — и часто ловит Зонк. Не может обогнать игрока одним удачным ходом:
    /// за ход приносит 200–600. Честно: решает только когда забрать, броски не трогает.
    /// </summary>
    [Serializable]
    public sealed class RookieRisk : AiRiskPolicy
    {
        /// <summary>С этой суммы хода забирает (с разбросом Jitter).</summary>
        public int BankAt = 250;

        /// <summary>С этой суммы забирает всегда, даже в азарте.</summary>
        public int MaxTurn = 600;

        /// <summary>Сколько костей считать «малым числом»: с ними бывает азарт.</summary>
        public int RecklessDice = 2;

        /// <summary>Вероятность бросить дальше, уже набрав BankAt, когда костей не больше RecklessDice.</summary>
        public float RecklessChance = 0.4f;

        public float Jitter = 0.2f;

        public override bool ShouldBank(AiContext context, int turnScore, int diceLeft, IRandom random)
        {
            if (turnScore >= MaxTurn)
                return true;

            var threshold = BankAt * (1 + (random.NextDouble() * 2 - 1) * Jitter);
            if (turnScore < threshold)
                return false;

            return !(diceLeft <= RecklessDice && random.NextDouble() < RecklessChance);
        }
    }

    /// <summary>Хаотичный: порог каждый ход случайный в диапазоне.</summary>
    [Serializable]
    public sealed class RandomRisk : AiRiskPolicy
    {
        public int MinThreshold = 200;
        public int MaxThreshold = 1500;

        public override bool ShouldBank(AiContext context, int turnScore, int diceLeft, IRandom random)
        {
            var threshold = MinThreshold + random.NextDouble() * (MaxThreshold - MinThreshold);
            return turnScore >= threshold;
        }
    }
}
