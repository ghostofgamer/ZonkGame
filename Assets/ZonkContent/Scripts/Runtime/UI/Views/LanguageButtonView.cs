using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Zonk.UI.Views
{
    /// <summary>
    /// Кнопка языка (префаб Prefabs/UI/Parts/LanguageButton): флаг и название языка на нём самом («Русский»,
    /// «English»). Та же деталь — кнопка текущего языка в настройках и варианты в окне выбора языка.
    /// Флаги — UiConfig.LanguageFlags; пока флага нет, видно только название — по центру кнопки, во всю ширину.
    /// </summary>
    public sealed class LanguageButtonView : MonoBehaviour
    {
        [SerializeField] private Button _button;
        [SerializeField] private Image _flag;
        [SerializeField] private TMP_Text _name;

        [Tooltip("Отметка выбранного языка")]
        [SerializeField] private GameObject _selected;

        // Место надписи рядом с флагом (как в префабе): запоминается, чтобы вернуть, когда флаг появится.
        private bool _layoutSaved;
        private Vector2 _nameMin, _nameMax, _namePosition, _nameSize;
        private TextAlignmentOptions _nameAlignment;

#if UNITY_EDITOR
        public void EditorSetup(Button button, Image flag, TMP_Text name, GameObject selected)
        {
            _button = button;
            _flag = flag;
            _name = name;
            _selected = selected;
        }
#endif

        public void Setup(string name, Sprite flag, bool selected, UnityAction onClick)
        {
            if (_name != null)
                _name.text = name;

            if (_flag != null)
            {
                _flag.sprite = flag;
                _flag.gameObject.SetActive(flag != null);
            }

            PlaceName(flag != null);

            if (_selected != null)
                _selected.SetActive(selected);

            _button.onClick.RemoveAllListeners();
            if (onClick != null)
                _button.onClick.AddListener(onClick);
        }

        /// <summary>С флагом — надпись справа от него (как в префабе); без флага — по центру на всю кнопку.</summary>
        private void PlaceName(bool withFlag)
        {
            if (_name == null)
                return;

            var rect = _name.rectTransform;
            if (!_layoutSaved)
            {
                _layoutSaved = true;
                _nameMin = rect.anchorMin;
                _nameMax = rect.anchorMax;
                _namePosition = rect.anchoredPosition;
                _nameSize = rect.sizeDelta;
                _nameAlignment = _name.alignment;
            }

            if (withFlag)
            {
                rect.anchorMin = _nameMin;
                rect.anchorMax = _nameMax;
                rect.anchoredPosition = _namePosition;
                rect.sizeDelta = _nameSize;
                _name.alignment = _nameAlignment;
                return;
            }

            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.anchoredPosition = new Vector2(0f, _namePosition.y);
            rect.sizeDelta = new Vector2(-24f, _nameSize.y);
            _name.alignment = TextAlignmentOptions.Center;
        }
    }
}
