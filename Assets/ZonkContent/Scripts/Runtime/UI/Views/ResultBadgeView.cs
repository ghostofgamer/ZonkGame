using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Zonk.UI.Views
{
    /// <summary>Что заработано за партию: вид значка в итогах.</summary>
    public enum ResultBadgeKind
    {
        Achievement,
        Chest,
        Quest,
        Mastery,
    }

    /// <summary>
    /// Значок в итогах партии (деталь Parts/ResultBadge): картинка вида (кубок, сундук, галочка, грань кости), название
    /// и награда мелко под ним. Картинки — UiConfig (ResultBadgeSprites), цвет картинки — палитра.
    /// </summary>
    public sealed class ResultBadgeView : MonoBehaviour
    {
        [SerializeField] private Image _icon;
        [SerializeField] private TMP_Text _title;
        [SerializeField] private TMP_Text _detail;

#if UNITY_EDITOR
        public void EditorSetup(Image icon, TMP_Text title, TMP_Text detail)
        {
            _icon = icon;
            _title = title;
            _detail = detail;
        }
#endif

        public void Set(Sprite icon, Color iconColor, string title, string detail)
        {
            if (_icon != null)
            {
                _icon.sprite = icon;
                _icon.color = iconColor;
                _icon.enabled = icon != null;
            }

            _title.text = title;
            if (_detail != null)
            {
                _detail.text = detail;
                _detail.gameObject.SetActive(!string.IsNullOrEmpty(detail));
            }
        }
    }
}
