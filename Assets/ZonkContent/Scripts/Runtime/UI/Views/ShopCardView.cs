using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using Zonk.Utils;

namespace Zonk.UI.Views
{
    /// <summary>
    /// Карточка товара в магазине (префаб Prefabs/UI/Parts/ShopCard): иконка из конфига предмета, название, цена
    /// (монеты / реклама / покупка), состояние («надето», «есть») и значок-галочка у надетого. Всё, что видно,
    /// настраивается в префабе, данные —
    /// в конфиге предмета (Icon, Price). Любое поле, кроме кнопки, можно убрать из префаба.
    /// </summary>
    public sealed class ShopCardView : MonoBehaviour
    {
        [SerializeField] private Button _button;
        [SerializeField] private Image _background;
        [SerializeField] private Image _icon;
        [SerializeField] private TMP_Text _name;
        [SerializeField] private TMP_Text _price;
        [SerializeField] private TMP_Text _state;

        [Tooltip("Рамка выбранной карточки")]
        [SerializeField] private GameObject _selection;

        [Tooltip("Отметка надетого: значок-галочка и искра (движение — UiSway в префабе)")]
        [SerializeField] private GameObject _equipped;

        [Tooltip("Только что надетый: отметка появляется из такого масштаба")]
        [SerializeField] private float _popScale = 1.5f;

        [SerializeField] private float _popDuration = 0.35f;

#if UNITY_EDITOR
        public void EditorSetup(Button button, Image background, Image icon, TMP_Text name, TMP_Text price, TMP_Text state,
            GameObject selection)
        {
            _button = button;
            _background = background;
            _icon = icon;
            _name = name;
            _price = price;
            _state = state;
            _selection = selection;
        }

        public void EditorSetupEquipped(GameObject equipped)
        {
            _equipped = equipped;
        }
#endif

        public void Setup(string name, Sprite icon, string price, string state, Color color, UnityAction onClick, bool equipped = false)
        {
            if (_name != null)
                _name.text = name;

            if (_icon != null)
            {
                _icon.sprite = icon;
                _icon.gameObject.SetActive(icon != null);
            }

            SetText(_price, price);
            SetText(_state, state);

            if (_background != null)
                _background.color = color;

            _button.onClick.RemoveAllListeners();
            if (onClick != null)
                _button.onClick.AddListener(onClick);
            if (_equipped != null)
                _equipped.SetActive(equipped);
            SetSelected(false);
        }

        /// <summary>Цвет статуса: надето — белый на оранжевой карточке, есть — зелёный, продаётся — обычный. Видно с первого взгляда.</summary>
        public void SetStateColor(Color color)
        {
            if (_state != null)
                _state.color = color;
        }

        /// <summary>Только что надето: отметка «влетает» с отскоком.</summary>
        public void Celebrate()
        {
            if (_equipped == null || !_equipped.activeInHierarchy)
                return;

            var target = _equipped.transform;
            target.localScale = Vector3.one * _popScale;
            Animate.ScaleAsync(target, Vector3.one, _popDuration, this.GetCancellationTokenOnDestroy(), AnimateEase.OutBack)
                .SuppressCancellationThrow().Forget();
        }

        public void SetSelected(bool selected)
        {
            if (_selection != null)
                _selection.SetActive(selected);
        }

        private static void SetText(TMP_Text label, string text)
        {
            if (label == null)
                return;

            label.text = text;
            label.gameObject.SetActive(!string.IsNullOrEmpty(text));
        }
    }
}
