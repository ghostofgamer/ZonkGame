using System.Collections.Generic;
using UnityEngine;
using Zonk.Configs;
using Zonk.Core.Ai;

namespace Zonk.MatchFlow
{
    public enum ControllerKind
    {
        /// <summary>Человек за этим экраном.</summary>
        Local,
        /// <summary>ИИ по профилю.</summary>
        Ai,
        /// <summary>Игрок по сети (будущий онлайн).</summary>
        Remote,
    }

    /// <summary>Участник партии со стороны визуала и управления: кто он, чем играет, как выглядит.</summary>
    public sealed class MatchParticipant
    {
        public string Name;
        public Color Color = Color.white;
        public ControllerKind Controller;

        /// <summary>Кости по слотам 0..5.</summary>
        public IReadOnlyList<DieConfig> Dice;

        /// <summary>Уровни мастерства костей по слотам (только у людей): вид кости и свечение метки.</summary>
        public IReadOnlyList<int> MasteryLevels;

        public CosmeticItemConfig DiceSkin;
        public CosmeticItemConfig Cup;

        /// <summary>Кожа руки (слот hand_skin). null — базовая. Рука следует за игроком, а не за местом:
        /// в игре вдвоём у камеры рука того, кто ходит.</summary>
        public CosmeticItemConfig HandSkin;

        /// <summary>Кисть (слот hand_look: перчатка, особая рука). null — вещь слота по умолчанию (без перчатки).</summary>
        public CosmeticItemConfig HandLook;

        /// <summary>Рукав (слот hand_sleeve). null — рукав слота по умолчанию.</summary>
        public CosmeticItemConfig HandSleeve;

        /// <summary>Часы или браслет (слот hand_wrist). null — вещь слота по умолчанию (ничего).</summary>
        public CosmeticItemConfig HandWrist;

        /// <summary>Для ИИ: соперник кампании (аватар, реакции). null у людей.</summary>
        public OpponentConfig Opponent;

        /// <summary>
        /// Множитель очков участника для показа на табличке и в очках хода («×0,97»: сила соперника в забеге).
        /// Пусто — очки обычные. Только надпись: сами очки считают правила партии.
        /// </summary>
        public string ScoreNote;

        public AiProfile AiProfile;

        /// <summary>Как участник трясёт стакан: на каждый бросок случайный из списка. Пусто = стиль по умолчанию.</summary>
        public List<RollStyleConfig> RollStyles = new List<RollStyleConfig>();
        public Vector2 AiThinkDelay = new Vector2(0.6f, 1.4f);
    }
}
