using System;
using System.Collections.Generic;
using Base.Core.Localization;
using Cysharp.Threading.Tasks;
using UnityEngine;
using Zenject;
using Zonk.Configs;
using Zonk.UI.Windows;

namespace Zonk.UI.Views
{
    /// <summary>
    /// Шесть костей в префабе: нажатие открывает окно выбора (DiePickWindow) со всеми открытыми костями (решение автора
    /// 13.11: не перебирать по одной). Особых не больше лимита; особая кость, уже стоящая на другом месте, меняется с этим
    /// местом. Без IUiService — нажатие перебирает кости по одной, как раньше.
    /// Используется в игре вдвоём (у каждого свой ряд) и в кампании.
    /// </summary>
    public sealed class DiceLoadoutView : MonoBehaviour
    {
        [SerializeField] private UiButtonView[] _slots = new UiButtonView[6];

        [Tooltip("Картинка кости на каждой кнопке (DieConfig.Icon) вместо названия. Пусто (старый префаб) — названия словами")]
        [SerializeField] private UnityEngine.UI.Image[] _icons = new UnityEngine.UI.Image[0];

        [Tooltip("Кости картинками без подложки кнопки: цвет кнопки не ставится (подложка прозрачная). Выкл. — кнопки с цветом")]
        [SerializeField] private bool _plain;

        [Tooltip("Плитки мест (деталь Parts/DieSlot): рамка золотая у особой кости. Пусто (старый префаб) — кнопки без плиток")]
        [SerializeField] private DieSlotView[] _tiles = new DieSlotView[0];

        private readonly List<DieConfig> _dice = new List<DieConfig>();
        private readonly List<DiePickOption> _options = new List<DiePickOption>();
        private List<DieConfig> _available;
        private int _maxSpecial;
        private Action<int, DieConfig> _changed;
        private ILocalization _localization;
        private Func<DieConfig, int> _mastery;
        private IReadOnlyList<MasteryLevel> _levels;
        private IUiService _ui;
        private DieIcons _dieIcons;
        private CosmeticItemConfig _skin;
        private bool _picking;

        public IReadOnlyList<DieConfig> Dice => _dice;

#if UNITY_EDITOR
        public void EditorSetup(UiButtonView[] slots)
        {
            _slots = slots;
        }

        public UiButtonView[] EditorSlots => _slots;
        public bool HasIcons => _icons != null && _icons.Length == _slots.Length && _icons.Length > 0 && _icons[0] != null;
        public UnityEngine.UI.Image[] EditorIcons => _icons;
        public bool IsPlain => _plain;

        public void EditorSetupIcons(UnityEngine.UI.Image[] icons)
        {
            _icons = icons;
        }

        public void EditorSetupPlain(bool plain)
        {
            _plain = plain;
        }

        public bool HasTiles => _tiles != null && _tiles.Length == _slots.Length && _tiles.Length > 0 && _tiles[0] != null;

        public void EditorSetupTiles(DieSlotView[] tiles)
        {
            _tiles = tiles;
        }
#endif

        [Inject]
        public void Construct([InjectOptional] IUiService ui, [InjectOptional] DieIcons dieIcons)
        {
            _ui = ui;
            _dieIcons = dieIcons;
        }

        /// <summary>
        /// Вид костей этого набора (игра вдвоём: у каждого игрока свой). null — надетый у игрока аккаунта.
        /// Обычные кости в ряду и в окне выбора рисуются в этом виде — как будут в стакане.
        /// </summary>
        public CosmeticItemConfig Skin
        {
            get => _skin;
            set
            {
                _skin = value;
                if (_slots != null && _dice.Count > 0)
                    Refresh();
            }
        }

        /// <param name="mastery">Уровень мастерства кости (необязательно): рядом с названием римская цифра цветом уровня.</param>
        public void Setup(ILocalization localization, List<DieConfig> available, IReadOnlyList<DieConfig> current, int maxSpecial,
            Action<int, DieConfig> changed, Func<DieConfig, int> mastery = null, IReadOnlyList<MasteryLevel> levels = null)
        {
            _mastery = mastery;
            _levels = levels;
            _localization = localization;
            _available = available;
            _maxSpecial = maxSpecial;
            _changed = changed;
            _dice.Clear();
            _dice.AddRange(current);

            for (var i = 0; i < _slots.Length; i++)
            {
                var slot = i;
                _slots[i].OnClick(() => OnSlotClicked(slot));
            }

            Refresh();
        }

        private void OnSlotClicked(int slot)
        {
            if (_ui == null)
                Cycle(slot);
            else if (!_picking)
                PickAsync(slot).Forget();
        }

        /// <summary>Окно со всеми открытыми костями; выбранная встаёт на место slot.</summary>
        private async UniTaskVoid PickAsync(int slot)
        {
            if (_available == null || _available.Count == 0 || slot >= _dice.Count)
                return;

            _picking = true;
            try
            {
                var specialsElsewhere = 0;
                for (var i = 0; i < _dice.Count; i++)
                {
                    if (i != slot && _dice[i] != null && _dice[i].IsSpecial)
                        specialsElsewhere++;
                }

                _options.Clear();
                for (var i = 0; i < _available.Count; i++)
                {
                    var die = _available[i];
                    var current = die == _dice[slot];
                    var elsewhere = !current && UsedElsewhere(die, slot);
                    // Особая кость с другого места меняется местами — число особых то же; новая особая сверх лимита — нельзя.
                    var blocked = die.IsSpecial && !current && !elsewhere && specialsElsewhere >= _maxSpecial;
                    var state = blocked ? T("dice.limitShort")
                        : current || elsewhere ? T("dice.inSet")
                        : MasteryMark(die).Trim();
                    var color = blocked ? UiColors.ButtonMuted
                        : die.IsSpecial ? Color.Lerp(UiColors.Button, die.MarkerColor, 0.5f)
                        : UiColors.Button;
                    _options.Add(new DiePickOption(die, state, color, !blocked, current));
                }

                var name = _dice[slot] != null ? T(_dice[slot].NameKey) : "-";
                var title = string.Format(T("dice.slot"), slot + 1, name);
                var picked = await DiePickWindow.PickAsync(_ui, title, _options, this.GetCancellationTokenOnDestroy(), _skin);
                if (picked != null && picked != _dice[slot])
                    Put(slot, picked);
            }
            catch (OperationCanceledException)
            {
                // Окно с рядом костей закрылось раньше выбора.
            }
            finally
            {
                _picking = false;
            }
        }

        /// <summary>Кость на место slot; особая с другого места меняется с ним местами.</summary>
        private void Put(int slot, DieConfig die)
        {
            var other = -1;
            if (die.IsSpecial)
            {
                for (var i = 0; i < _dice.Count; i++)
                {
                    if (i != slot && _dice[i] == die)
                        other = i;
                }
            }

            var previous = _dice[slot];
            _dice[slot] = die;
            if (other >= 0)
                _dice[other] = previous;

            _changed?.Invoke(slot, die);
            if (other >= 0)
                _changed?.Invoke(other, previous);

            Refresh();
        }

        private void Cycle(int slot)
        {
            if (_available == null || _available.Count == 0 || slot >= _dice.Count)
                return;

            var specialsElsewhere = 0;
            for (var i = 0; i < _dice.Count; i++)
            {
                if (i != slot && _dice[i] != null && _dice[i].IsSpecial)
                    specialsElsewhere++;
            }

            var index = _available.IndexOf(_dice[slot]);
            for (var step = 1; step <= _available.Count; step++)
            {
                var candidate = _available[(index + step + _available.Count) % _available.Count];
                // Особая кость — только в одном слоте; лимит особых — из GameConfig.
                if (candidate.IsSpecial && (specialsElsewhere >= _maxSpecial || UsedElsewhere(candidate, slot)))
                    continue;

                _dice[slot] = candidate;
                _changed?.Invoke(slot, candidate);
                break;
            }

            Refresh();
        }

        private bool UsedElsewhere(DieConfig die, int slot)
        {
            for (var i = 0; i < _dice.Count; i++)
            {
                if (i != slot && _dice[i] == die)
                    return true;
            }

            return false;
        }

        private string T(string key)
        {
            return _localization != null ? _localization.Get(key) : key;
        }

        private static readonly string[] Roman = { "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "X" };

        private string MasteryMark(DieConfig die)
        {
            var level = _mastery != null ? _mastery(die) : 0;
            if (level <= 0)
                return string.Empty;

            var color = _levels != null && level <= _levels.Count && _levels[level - 1] != null ? _levels[level - 1].Color : UiColors.Gold;
            var mark = level <= Roman.Length ? Roman[level - 1] : level.ToString();
            return " <color=#" + ColorUtility.ToHtmlStringRGB(color) + ">" + mark + "</color>";
        }

        private void Refresh()
        {
            for (var i = 0; i < _slots.Length; i++)
            {
                var die = i < _dice.Count ? _dice[i] : null;
                // Картинка кости вместо слова «Обычная» ×6 (решение автора 13.11); на кнопке остаётся только знак мастерства.
                var icon = _icons != null && i < _icons.Length ? _icons[i] : null;
                // Обычная кость — в виде костей набора (как в стакане), особая — своя картинка.
                var sprite = DieIcons.Of(_dieIcons, die, _skin);
                var showsIcon = icon != null && die != null && sprite != null;
                if (showsIcon)
                {
                    icon.sprite = sprite;
                    icon.gameObject.SetActive(true);
                    _slots[i].SetText(MasteryMark(die).Trim());
                }
                else
                {
                    if (icon != null)
                        icon.gameObject.SetActive(false);
                    _slots[i].SetText(die != null && _localization != null ? _localization.Get(die.NameKey) + MasteryMark(die) : "?");
                }

                // Плитка: рамка по виду кости, цвет кнопки не трогаем (это сама рамка).
                var tile = _tiles != null && i < _tiles.Length ? _tiles[i] : null;
                if (tile != null)
                    tile.SetSpecial(die != null && die.IsSpecial);
                // Кости картинками — без подложки (она прозрачная). Кость без картинки — словами на цветной кнопке.
                else if (_plain && showsIcon)
                    _slots[i].SetColor(Color.clear);
                else
                    _slots[i].SetColor(die != null && die.IsSpecial
                        ? Color.Lerp(UiColors.ButtonMuted, die.MarkerColor, 0.6f)
                        : UiColors.ButtonMuted);
            }
        }
    }
}
