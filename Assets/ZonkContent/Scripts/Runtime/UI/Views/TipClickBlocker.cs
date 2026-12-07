using UnityEngine;

namespace Zonk.UI.Views
{
    /// <summary>
    /// Затемнение подсказки обучения ловит нажатия (просьба автора 07.12: во время подсказки не нажимать лишнего), кроме «дырок»:
    /// круга или рамки вокруг цели. Нажатие в дырке проходит дальше — в кнопку, кость, стакан. Без дырок затемнение ловит всё
    /// (табличка-объяснение: сначала «Понятно»). Стоит на объекте затемнения рядом с его картинкой; дырки задаёт TutorialTipWindow
    /// в экранных пикселях каждый кадр, без выделения памяти.
    /// </summary>
    public sealed class TipClickBlocker : MonoBehaviour, ICanvasRaycastFilter
    {
        private const int MaxHoles = 6;

        private readonly Vector2[] _centers = new Vector2[MaxHoles];
        private readonly Vector2[] _halves = new Vector2[MaxHoles];
        private readonly bool[] _round = new bool[MaxHoles];
        private int _count;

        /// <summary>Убрать все дырки: ловится всё.</summary>
        public void ClearHoles()
        {
            _count = 0;
        }

        /// <summary>Дырка: центр и половина размера в пикселях экрана; round — круг (радиус half.x), иначе рамка.</summary>
        public void AddHole(Vector2 center, Vector2 half, bool round)
        {
            if (_count >= MaxHoles)
                return;

            _centers[_count] = center;
            _halves[_count] = half;
            _round[_count] = round;
            _count++;
        }

        public bool IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera)
        {
            for (var i = 0; i < _count; i++)
            {
                var offset = screenPoint - _centers[i];
                if (_round[i])
                {
                    if (offset.sqrMagnitude <= _halves[i].x * _halves[i].x)
                        return false;
                }
                else if (Mathf.Abs(offset.x) <= _halves[i].x && Mathf.Abs(offset.y) <= _halves[i].y)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
