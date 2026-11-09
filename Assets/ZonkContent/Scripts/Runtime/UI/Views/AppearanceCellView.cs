using System;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using Zonk.Utils;

namespace Zonk.UI.Views
{
    /// <summary>
    /// Ячейка «Облика» в профиле (деталь Parts/AppearanceCell): аватар или рамка, подложка цветом редкости.
    /// Не открытый предмет — серый с замком, надетый — золотой обод, значок-галочка и искра (всё внутри объекта
    /// Equipped, движение — UiSway в префабе). Нажатие — Clicked (надеть или подсказка, где взять).
    /// </summary>
    public sealed class AppearanceCellView : MonoBehaviour
    {
        [SerializeField] private Image _background;
        [SerializeField] private Image _picture;

        [Tooltip("Затемнение и замок поверх не открытого предмета")]
        [SerializeField] private GameObject _locked;

        [Tooltip("Отметка надетого предмета: обод, галочка, искра")]
        [SerializeField] private GameObject _equipped;

        [SerializeField] private Button _button;

        [Tooltip("Только что надетый: отметка появляется из такого масштаба")]
        [SerializeField] private float _popScale = 1.35f;

        [SerializeField] private float _popDuration = 0.35f;

        public event Action Clicked;

#if UNITY_EDITOR
        public void EditorSetup(Image background, Image picture, GameObject locked, GameObject equipped, Button button)
        {
            _background = background;
            _picture = picture;
            _locked = locked;
            _equipped = equipped;
            _button = button;
        }
#endif

        private void Awake()
        {
            if (_button != null)
                _button.onClick.AddListener(() => Clicked?.Invoke());
        }

        public void Show(Sprite picture, Color rarity, bool owned, bool equipped, Color lockedColor)
        {
            if (_picture != null)
            {
                _picture.sprite = picture;
                _picture.enabled = picture != null;
                _picture.color = owned ? Color.white : lockedColor;
            }

            if (_background != null)
                _background.color = owned ? rarity : Color.Lerp(lockedColor, rarity, 0.25f);
            if (_locked != null)
                _locked.SetActive(!owned);
            if (_equipped != null)
                _equipped.SetActive(owned && equipped);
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
    }
}
