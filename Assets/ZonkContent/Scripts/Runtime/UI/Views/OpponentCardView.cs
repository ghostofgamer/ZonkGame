using System.Threading;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using Zonk.Utils;

namespace Zonk.UI.Views
{
    /// <summary>
    /// Карточка соперника в окне кампании (префаб Prefabs/UI/Parts/OpponentCard): табличка цветом соперника (обычные —
    /// один цвет, босс — красный, грозный — тёмно-красный), круглый портрет в кольце, имя, звёзды, ярлык «Босс»,
    /// зелёный штамп с галочкой у побеждённого, замок у закрытого. Вид целиком в префабе; любое поле, кроме кнопки,
    /// можно удалить — карточка просто не покажет эту часть.
    /// </summary>
    public sealed class OpponentCardView : MonoBehaviour
    {
        [SerializeField] private Button _button;
        [SerializeField] private Image _background;
        [SerializeField] private Image _portrait;

        [Tooltip("Кольцо вокруг портрета: цвет рамки соперника")]
        [SerializeField] private Image _ring;

        [SerializeField] private TMP_Text _name;

        [Tooltip("Ярлык над портретом: «Босс», «Грозный». Пусто — ярлык скрыт")]
        [SerializeField] private TMP_Text _tag;

        [SerializeField] private GameObject _tagPlate;
        [SerializeField] private StarsView _stars;

        [Tooltip("Штамп «пройден» с галочкой")]
        [SerializeField] private GameObject _stamp;

        [Tooltip("Замок закрытого соперника")]
        [SerializeField] private GameObject _lock;

        [Tooltip("Рамка выбранного соперника")]
        [SerializeField] private GameObject _selection;

#if UNITY_EDITOR
        public void EditorSetup(Button button, Image background, Image portrait, Image ring, TMP_Text name, TMP_Text tag,
            GameObject tagPlate, StarsView stars, GameObject stamp, GameObject lockIcon, GameObject selection)
        {
            _button = button;
            _background = background;
            _portrait = portrait;
            _ring = ring;
            _name = name;
            _tag = tag;
            _tagPlate = tagPlate;
            _stars = stars;
            _stamp = stamp;
            _lock = lockIcon;
            _selection = selection;
        }
#endif

        public void Setup(string name, string tag, Sprite portrait, int starMask, int starCount, UiConfig ui, Color color,
            Color ring, bool beaten, bool locked, bool interactable, UnityAction onClick)
        {
            if (_name != null)
                _name.text = name;

            var hasTag = !string.IsNullOrEmpty(tag);
            if (_tag != null)
                _tag.text = tag ?? string.Empty;
            if (_tagPlate != null)
                _tagPlate.SetActive(hasTag);
            else if (_tag != null)
                _tag.gameObject.SetActive(hasTag);

            if (_portrait != null)
            {
                _portrait.sprite = portrait;
                _portrait.enabled = portrait != null;
                // Закрытый — силуэтом: кто там, видно, но он ещё не доступен.
                _portrait.color = locked ? new Color(0.25f, 0.25f, 0.25f, 1f) : Color.white;
            }

            if (_ring != null)
                _ring.color = ring;
            if (_background != null)
                _background.color = color;
            if (_stars != null)
                _stars.Show(starMask, starCount, ui);
            if (_stamp != null)
                _stamp.SetActive(beaten);
            if (_lock != null)
                _lock.SetActive(locked);

            _button.interactable = interactable;
            _button.onClick.RemoveAllListeners();
            if (onClick != null)
                _button.onClick.AddListener(onClick);
            SetSelected(false);
        }

        /// <summary>Штамп «пройден» шлёпается на карточку: первая победа над этим соперником, возврат в кампанию.</summary>
        public async UniTask PlayStampAsync(float delay, CancellationToken ct)
        {
            if (_stamp == null)
                return;

            var target = _stamp.transform;
            var rest = target.localScale;
            _stamp.SetActive(false);
            await UniTask.Delay(System.TimeSpan.FromSeconds(delay), cancellationToken: ct);
            target.localScale = rest * 2.6f;
            _stamp.SetActive(true);
            await Animate.ScaleAsync(target, rest, 0.2f, ct, AnimateEase.InCubic);
        }

        public void SetSelected(bool selected)
        {
            if (_selection != null)
                _selection.SetActive(selected);
        }
    }
}
