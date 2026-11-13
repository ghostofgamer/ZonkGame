using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using Zonk.Utils;

namespace Zonk.UI.Views
{
    /// <summary>Что случилось после проигрыша в режиме с сердцами.</summary>
    public enum LossEmblem
    {
        /// <summary>Сердце потеряно: трескается и раскалывается.</summary>
        HeartLost,

        /// <summary>Последнее сердце: раскалывается и сереет.</summary>
        HeartsOut,

        /// <summary>Щит принял удар: трескается, сердце цело.</summary>
        Shielded,

        /// <summary>Второе дыхание: расколотое сердце собирается.</summary>
        SecondWind,
    }

    /// <summary>
    /// Эмблема проигрыша посреди экрана перед итогами (забег, башня): сердце трескается и раскалывается, щит трескается,
    /// второе дыхание собирает сердце. Деталь Parts/LossEmblem, создаётся на один показ и удаляется (редкое событие).
    /// Картинки белые с тёмным контуром: цвет — из палитры (UiColors). Тайминги и тряска — в префабе.
    /// </summary>
    public sealed class LossEmblemView : MonoBehaviour
    {
        [SerializeField] private Image _image;
        [SerializeField] private Sprite _heart;
        [SerializeField] private Sprite _heartCracked;
        [SerializeField] private Sprite _heartBroken;
        [SerializeField] private Sprite _shield;
        [SerializeField] private Sprite _shieldCracked;

        [Tooltip("Появление с перелётом, секунды")]
        [SerializeField] private float _popTime = 0.25f;

        [Tooltip("Целое держится перед ударом, секунды")]
        [SerializeField] private float _holdTime = 0.3f;

        [Tooltip("Тряска и трещина, секунды")]
        [SerializeField] private float _crackTime = 0.35f;

        [Tooltip("Расколотое держится, секунды")]
        [SerializeField] private float _brokenTime = 0.45f;

        [Tooltip("Исчезновение, секунды")]
        [SerializeField] private float _fadeTime = 0.3f;

        [Tooltip("Размах тряски, единицы холста")]
        [SerializeField] private float _shake = 14f;

#if UNITY_EDITOR
        public void EditorSetup(Image image, Sprite heart, Sprite heartCracked, Sprite heartBroken, Sprite shield, Sprite shieldCracked)
        {
            _image = image;
            _heart = heart;
            _heartCracked = heartCracked;
            _heartBroken = heartBroken;
            _shield = shield;
            _shieldCracked = shieldCracked;
        }
#endif

        public async UniTask PlayAsync(LossEmblem kind, CancellationToken ct)
        {
            if (_image == null)
                return;

            var rect = (RectTransform)transform;
            var home = rect.anchoredPosition;
            var shield = kind == LossEmblem.Shielded;
            var revive = kind == LossEmblem.SecondWind;
            var color = shield ? UiColors.Shield : UiColors.Heart;

            // 1. Появление: целое (у второго дыхания — расколотое).
            _image.sprite = shield ? _shield : revive ? _heartBroken : _heart;
            _image.color = revive ? UiColors.HeartLost : color;
            await PhaseAsync(_popTime, t => rect.localScale = Vector3.one * AnimateEase.OutBack(t), ct);
            await PhaseAsync(_holdTime, null, ct);

            // 2. Удар: тряска и трещина (второе дыхание — сердце собирается и вспыхивает).
            _image.sprite = shield ? _shieldCracked : revive ? _heart : _heartCracked;
            if (revive)
                _image.color = color;
            await PhaseAsync(_crackTime, t =>
            {
                var amplitude = _shake * (1f - t);
                rect.anchoredPosition = home + new Vector2(Mathf.Sin(t * 70f) * amplitude, Mathf.Cos(t * 53f) * amplitude * 0.4f);
                rect.localScale = Vector3.one * (revive ? 1f + 0.15f * Mathf.Sin(t * Mathf.PI) : 1f);
            }, ct);
            rect.anchoredPosition = home;

            // 3. Раскол (сердце) или трещина остаётся (щит, второе дыхание — целое).
            if (!shield && !revive)
            {
                _image.sprite = _heartBroken;
                if (kind == LossEmblem.HeartsOut)
                    _image.color = UiColors.HeartLost;
            }

            await PhaseAsync(_brokenTime, null, ct);

            // 4. Исчезает, чуть увеличиваясь.
            var start = _image.color;
            await PhaseAsync(_fadeTime, t =>
            {
                var c = start;
                c.a = 1f - t;
                _image.color = c;
                rect.localScale = Vector3.one * (1f + 0.2f * t);
            }, ct);
        }

        /// <summary>Отрезок анимации: каждый кадр step(0…1). Без замыканий в цикле на кадр не обойтись — эмблема редкая.</summary>
        private static async UniTask PhaseAsync(float duration, System.Action<float> step, CancellationToken ct)
        {
            if (duration <= 0f)
            {
                step?.Invoke(1f);
                return;
            }

            var time = 0f;
            while (time < duration)
            {
                step?.Invoke(time / duration);
                await UniTask.Yield();
                if (ct.IsCancellationRequested)
                    throw new System.OperationCanceledException(ct);
                time += Time.unscaledDeltaTime;
            }

            step?.Invoke(1f);
        }
    }
}
