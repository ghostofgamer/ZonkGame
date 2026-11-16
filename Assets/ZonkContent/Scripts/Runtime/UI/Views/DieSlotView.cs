using UnityEngine;
using UnityEngine.UI;

namespace Zonk.UI.Views
{
    /// <summary>
    /// Место кости в ряду «Мои кости» (деталь Parts/DieSlot, решение автора 16.11): светлая плитка с рамкой, кость на ней.
    /// У особой кости рамка золотая — сразу видно, сколько особых в наборе. Цвета — в префабе детали.
    /// Нажатие и знак мастерства — через UiButtonView на корне (им пользуется DiceLoadoutView).
    /// </summary>
    public sealed class DieSlotView : MonoBehaviour
    {
        [SerializeField] private UiButtonView _button;
        [SerializeField] private Image _frame;
        [SerializeField] private Image _fill;
        [SerializeField] private Image _icon;

        [Header("Обычная кость")]
        [SerializeField] private Color _frameColor = new Color(0.36f, 0.30f, 0.25f, 1f);
        [SerializeField] private Color _fillColor = new Color(0.82f, 0.76f, 0.66f, 1f);

        [Header("Особая кость")]
        [SerializeField] private Color _specialFrameColor = new Color(1f, 0.72f, 0.18f, 1f);
        [SerializeField] private Color _specialFillColor = new Color(0.99f, 0.93f, 0.72f, 1f);

        private int _shown = -1;

        public UiButtonView Button => _button;
        public Image Icon => _icon;

#if UNITY_EDITOR
        public void EditorSetup(UiButtonView button, Image frame, Image fill, Image icon)
        {
            _button = button;
            _frame = frame;
            _fill = fill;
            _icon = icon;
        }
#endif

        /// <summary>Рамка и середина по виду кости; цвет меняется, только если вид сменился.</summary>
        public void SetSpecial(bool special)
        {
            var state = special ? 1 : 0;
            if (state == _shown)
                return;

            _shown = state;
            if (_frame != null)
                _frame.color = special ? _specialFrameColor : _frameColor;
            if (_fill != null)
                _fill.color = special ? _specialFillColor : _fillColor;
        }
    }
}
