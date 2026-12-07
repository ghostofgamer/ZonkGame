using System.Collections.Generic;
using NUnit.Framework;
using Zonk.Core.Ai;
using Zonk.Core.Dice;
using Zonk.Core.Match;
using Zonk.Core.Modifiers;
using Zonk.Core.Rules;
using Zonk.Core.Simulation;

namespace Zonk.Tests
{
    /// <summary>
    /// Начало кампании (глава 1, v5 от 03.12 после отказа VK по п. 4.1.6.4 «кривая сложности»): первые соперники —
    /// новички (MinimalSelection + RookieRisk: забирают понемногу, часто Зонк), цели короткие и растут.
    /// Числа те же, что в ZonkSetup.OpponentsV5 и Ai_rookie; сменил там — поправь здесь.
    /// </summary>
    public sealed class CampaignStartTests
    {
        private static readonly DieSpec Lucky = new DieSpec("lucky", new[] { 1.3, 1, 1, 1, 0.6, 1 });
        private static readonly DieSpec Sharper = new DieSpec("sharper", new[] { 1.35, 1, 1, 1, 0.55, 1 });
        private static readonly DieSpec Worn = new DieSpec("worn", new[] { 1.05, 1, 0.95, 0.95, 1, 1.05 });

        private static AiProfile Rookie() => new AiProfile
        {
            Selection = new MinimalSelection(),
            Risk = new RookieRisk { BankAt = 100, MaxTurn = 300, RecklessDice = 3, RecklessChance = 0.5f },
            MistakeChance = 0.1,
        };

        // Ученик: то же, но в 40% бросков откладывает жадно — набирает быстрее.
        private static AiProfile Learner() => new AiProfile
        {
            Selection = new MinimalSelection { Chance = 0.6f },
            Risk = new RookieRisk { BankAt = 100, MaxTurn = 300, RecklessDice = 3, RecklessChance = 0.5f },
            MistakeChance = 0.1,
        };

        private static AiProfile Novice() => new AiProfile
        {
            Risk = new ThresholdRisk { BankAt = new[] { 200, 250, 300, 350, 600, 100000 }, BehindAggression = 0f, AheadCaution = 0f, Jitter = 0.3f },
            MistakeChance = 0.3,
        };

        private static AiProfile Balanced() =>
            new AiProfile { Selection = new ValueSelection { DieValue = 60 }, Risk = new ThresholdRisk(), MistakeChance = 0.06 };

        // «Средний игрок» симулятора (как в замере кривой 02.10) и игрок слабее: рискует сверх меры.
        private static AiProfile Average() => Balanced();

        private static AiProfile Weak() => new AiProfile
        {
            Risk = new ThresholdRisk { BankAt = new[] { 500, 550, 700, 1100, 2500, 100000 }, BehindAggression = 0.8f, Jitter = 0.15f },
            MistakeChance = 0.08,
        };

        private static IReadOnlyList<DieSpec> Dice(params DieSpec[] special)
        {
            var dice = new DieSpec[ZonkMatch.DiceCount];
            for (var i = 0; i < dice.Length; i++)
                dice[i] = i < special.Length ? special[i] : DieSpec.Standard;
            return dice;
        }

        /// <summary>Доля побед игрока (первый в списке); правила общие, первый ход — по правилам или по очереди.</summary>
        private static double WinRate(AiProfile player, AiProfile opponent, int target, IReadOnlyList<DieSpec> opponentDice,
            params MatchModifier[] rules)
        {
            var settings = new MatchSettings
            {
                Rules = RuleSet.CreateClassic(),
                Players = new List<PlayerSetup>
                {
                    new PlayerSetup("player", PlayerSetup.StandardDice()),
                    new PlayerSetup("opponent", opponentDice),
                },
                Modifiers = new List<MatchModifier>(rules),
            };
            settings.Rules.TargetScore = target;
            return MatchSimulator.Run(settings, new[] { player, opponent }, 4000, 31).WinRate(0);
        }

        private readonly struct Opp
        {
            public readonly string Name;
            public readonly AiProfile Ai;
            public readonly int Target;
            public readonly IReadOnlyList<DieSpec> Dice;
            public readonly MatchModifier[] Rules;

            public Opp(string name, AiProfile ai, int target, IReadOnlyList<DieSpec> dice, params MatchModifier[] rules)
            {
                Name = name;
                Ai = ai;
                Target = target;
                Dice = dice;
                Rules = rules;
            }
        }

        private static Opp[] Chapter1() => new[]
        {
            new Opp("vitya", Rookie(), 1500, Dice(), new PlayerStartsModifier()),
            new Opp("klava", Rookie(), 2000, Dice()),
            new Opp("petrovich", Learner(), 2500, Dice(Lucky)),
            new Opp("semenych", Novice(), 3000, Dice(Worn)),
            new Opp("agafya", Balanced(), 4500, Dice(Lucky, Sharper, Worn), new ThreeZonkPenaltyModifier { Penalty = 500 }),
        };

        [Test]
        public void Chapter1StartsEasyAndGetsHarder()
        {
            var previous = 1.0;
            var chapter = Chapter1();
            for (var i = 0; i < chapter.Length; i++)
            {
                var opp = chapter[i];
                var weak = WinRate(Weak(), opp.Ai, opp.Target, opp.Dice, opp.Rules);
                var average = WinRate(Average(), opp.Ai, opp.Target, opp.Dice, opp.Rules);
                TestContext.WriteLine($"{opp.Name} {opp.Target}: weak {weak:P0}, average {average:P0}");

                if (i == 0)
                    Assert.That(average, Is.GreaterThan(0.75), opp.Name);
                // Каждый следующий не легче прежнего (запас 2 пункта на шум симулятора).
                Assert.That(average, Is.LessThan(previous + 0.02), opp.Name);
                previous = average;
            }

            Assert.That(previous, Is.InRange(0.4, 0.6), "босс главы — около половины побед");
        }

        [Test]
        public void RookieBanksSmallTurns()
        {
            var risk = new RookieRisk();
            var random = new SplitMixRandom(5);
            Assert.That(risk.ShouldBank(default, risk.MaxTurn, 3, random), Is.True);
            Assert.That(risk.ShouldBank(default, 50, 3, random), Is.False);
        }

        [Test]
        public void MinimalSelectionKeepsFewestDice()
        {
            var options = new List<KeepOption>
            {
                new KeepOption(new[] { 0, 1, 2 }, 1000, 3),
                new KeepOption(new[] { 0 }, 100, 5),
                new KeepOption(new[] { 3 }, 50, 5),
            };
            var chosen = new MinimalSelection().Choose(default, options, new SplitMixRandom(1));
            Assert.That(chosen.Score, Is.EqualTo(100));
        }

        [Test]
        public void PlayerStartsRuleGivesFirstTurnToFirstPlayer()
        {
            Assert.That(new PlayerStartsModifier().ChooseFirstPlayer(1, 2), Is.EqualTo(0));
            Assert.That(new PlayerStartsModifier().DescriptionKey, Is.EqualTo("rule.playerStarts"));
        }
    }
}
