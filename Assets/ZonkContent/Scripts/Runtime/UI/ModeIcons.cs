using System.Text;
using UnityEngine;

namespace Zonk.UI
{
    /// <summary>
    /// Сердца, щиты, спасения и жетоны режимов значками в тексте (набор UiConfig.Icons, см. StarsText.Prepare).
    /// Надпись, куда это пишется, должна быть подготовлена StarsText.Prepare. Для редкого (окно этажа, итоги).
    /// </summary>
    public static class ModeIcons
    {
        public const string Heart = "<sprite name=\"heart\" tint=1>";
        public const string HeartBroken = "<sprite name=\"heart_broken\" tint=1>";
        public const string Shield = "<sprite name=\"shield\" tint=1>";
        public const string Save = "<sprite name=\"save\" tint=1>";
        public const string Token = "<sprite name=\"token\" tint=1>";

        /// <summary>Больше стольких сердец рядом не рисуются: «❤ ×12».</summary>
        private const int MaxDrawn = 8;

        /// <summary>Сердца: целые красным, потраченные (до max) серым. max ≤ have — только целые.</summary>
        public static void AppendHearts(StringBuilder text, int have, int max)
        {
            have = Mathf.Max(0, have);
            // Ни одного сердца (последний шанс: следующий проигрыш — конец) — серое разбитое и «0», а не пустота.
            if (have == 0 && max <= 0)
            {
                AppendCount(text, HeartBroken, UiColors.HeartLost, 0);
                return;
            }

            if (have > MaxDrawn || max > MaxDrawn)
            {
                AppendCount(text, Heart, UiColors.Heart, have);
                return;
            }

            Colored(text, UiColors.Heart);
            for (var i = 0; i < have; i++)
                text.Append(Heart);
            text.Append("</color>");

            if (max > have)
            {
                Colored(text, UiColors.HeartLost);
                for (var i = have; i < max; i++)
                    text.Append(HeartBroken);
                text.Append("</color>");
            }
        }

        public static void AppendShields(StringBuilder text, int count) => AppendCount(text, Shield, UiColors.Shield, count);
        public static void AppendSaves(StringBuilder text, int count) => AppendCount(text, Save, UiColors.Save, count);
        public static void AppendTokens(StringBuilder text, int count) => AppendCount(text, Token, UiColors.Token, count);

        /// <summary>Значок цветом и число: «🛡 2».</summary>
        public static void AppendCount(StringBuilder text, string icon, Color color, int count)
        {
            Colored(text, color);
            text.Append(icon).Append("</color> ").Append(count);
        }

        /// <summary>Один значок цветом (для строк с текстом: «❤ Потеряно сердце»).</summary>
        public static string Tinted(string icon, Color color)
        {
            return "<color=#" + ColorUtility.ToHtmlStringRGB(color) + ">" + icon + "</color>";
        }

        private static void Colored(StringBuilder text, Color color)
        {
            text.Append("<color=#").Append(ColorUtility.ToHtmlStringRGB(color)).Append('>');
        }
    }
}
