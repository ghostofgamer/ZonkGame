using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using Zonk.Configs;
using Zonk.UI.Views;

namespace Zonk.UI.Windows
{
    /// <summary>Кость в окне выбора: подпись под названием, цвет карточки, можно ли выбрать, стоит ли сейчас на этом месте.</summary>
    public readonly struct DiePickOption
    {
        public DiePickOption(DieConfig die, string state, Color color, bool selectable, bool current)
        {
            Die = die;
            State = state;
            Color = color;
            Selectable = selectable;
            Current = current;
        }

        public DieConfig Die { get; }
        public string State { get; }
        public Color Color { get; }
        public bool Selectable { get; }
        public bool Current { get; }
    }

    /// <summary>
    /// Выбор кости на одно место набора (ряд костей в кампании и в игре вдвоём, DiceLoadoutView): все открытые кости
    /// карточками сразу, нажатие — выбор, вместо перебора по одной. Возвращает кость или null (закрыли).
    /// Карточки — деталь Parts/ShopCard, правила (лимит особых, обмен местами) решает вызывающий.
    /// </summary>
    public sealed class DiePickWindow : UiWindow
    {
        [SerializeField] private TMP_Text _title;
        [SerializeField] private RectTransform _items;

        [Tooltip("Префаб карточки (Prefabs/UI/Parts/ShopCard)")]
        [SerializeField] private ShopCardView _cardPrefab;

        [SerializeField] private UiButtonView _close;

        protected override UiButtonView BackButton => _close;

        private readonly Choice<DieConfig> _choice = new Choice<DieConfig>();
        private DieIcons _dieIcons;

        [Zenject.Inject]
        public void InjectDieIcons([Zenject.InjectOptional] DieIcons dieIcons)
        {
            _dieIcons = dieIcons;
        }

#if UNITY_EDITOR
        public void EditorSetup(TMP_Text title, RectTransform items, ShopCardView cardPrefab, UiButtonView close)
        {
            _title = title;
            _items = items;
            _cardPrefab = cardPrefab;
            _close = close;
        }
#endif

        private void Awake()
        {
            _close.OnClick(() => _choice.Set(null));
        }

        /// <param name="skin">Вид обычных костей на картинках (игра вдвоём — свой у игрока); null — надетый.</param>
        public void Setup(string title, IReadOnlyList<DiePickOption> options, CosmeticItemConfig skin = null)
        {
            _title.text = title;
            _close.SetText(T("ui.back"));

            foreach (Transform child in _items)
                Destroy(child.gameObject);

            for (var i = 0; i < options.Count; i++)
            {
                var option = options[i];
                var card = Instantiate(_cardPrefab, _items);
                card.gameObject.SetActive(true);
                var die = option.Die;
                card.Setup(T(die.NameKey), DieIcons.Of(_dieIcons, die, skin), null, option.State, option.Color,
                    option.Selectable ? () => _choice.Set(die) : (UnityEngine.Events.UnityAction)null);
                card.SetSelected(option.Current);
            }
        }

        public UniTask<DieConfig> WaitChoiceAsync(CancellationToken ct)
        {
            return _choice.WaitAsync(ct);
        }

        /// <summary>Открыть, дождаться выбора и закрыть. null — закрыли без выбора.</summary>
        public static async UniTask<DieConfig> PickAsync(IUiService ui, string title, IReadOnlyList<DiePickOption> options,
            CancellationToken ct, CosmeticItemConfig skin = null)
        {
            var window = await ui.OpenAsync<DiePickWindow>(ct, w => w.Setup(title, options, skin));
            try
            {
                return await window.WaitChoiceAsync(ct);
            }
            finally
            {
                await ui.CloseAsync(window, CancellationToken.None);
            }
        }
    }
}
