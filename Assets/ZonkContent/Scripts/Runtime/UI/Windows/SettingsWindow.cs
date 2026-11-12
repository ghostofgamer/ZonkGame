using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Base.Services.Haptics;
using Zenject;
using Zonk.Configs;
using Zonk.Progress;
using Zonk.UI.Views;

namespace Zonk.UI.Windows
{
    /// <summary>
    /// Настройки: громкость звуков и музыки (ползунки), скорость анимаций и язык. Кнопка языка — флаг и название текущего языка
    /// (деталь Parts/LanguageButton), открывает окно выбора языка. Закрытие — WaitCloseRequestAsync.
    /// </summary>
    public sealed class SettingsWindow : UiWindow
    {
        [SerializeField] private TMP_Text _title;

        [Tooltip("Ползунки громкости звуков и музыки (копии Parts/VolumeSlider)")]
        [SerializeField] private VolumeSliderView _soundVolume;
        [SerializeField] private VolumeSliderView _musicVolume;
        [SerializeField] private UiButtonView _speed;

        [Tooltip("Вибрация (показывается только там, где она есть). Пусто — кнопки нет")]
        [SerializeField] private UiButtonView _vibration;
        [Tooltip("Подсказка лучшего хода (видна, если взят талант). Пусто — кнопки нет")]
        [SerializeField] private UiButtonView _hint;

        [SerializeField] private UiButtonView _back;

        protected override UiButtonView BackButton => _back;


        [Tooltip("Кнопка текущего языка (копия Parts/LanguageButton). Пусто — выбора языка в окне нет")]
        [SerializeField] private LanguageButtonView _language;

        private IGameSettings _settings;
        private IHapticsService _haptics;
        private ITalents _talents;
        private IUiService _ui;
        private LanguagePreference _languages;
        private UiConfig _uiConfig;
        private bool _choosing;

        [Inject]
        public void Construct(IGameSettings settings, IUiService ui, LanguagePreference languages, GameConfig config,
            IHapticsService haptics, [InjectOptional] ITalents talents)
        {
            _talents = talents;
            _settings = settings;
            _haptics = haptics;
            _ui = ui;
            _languages = languages;
            _uiConfig = config != null ? config.Ui : null;
        }

#if UNITY_EDITOR
        public void EditorSetupHint(UiButtonView hint)
        {
            _hint = hint;
        }

        public void EditorSetupVolume(VolumeSliderView sound, VolumeSliderView music)
        {
            _soundVolume = sound;
            _musicVolume = music;
        }

        public void EditorSetup(TMP_Text title, UiButtonView speed, UiButtonView back,
            LanguageButtonView language, UiButtonView vibration = null)
        {
            _title = title;
            _speed = speed;
            _back = back;
            _language = language;
            _vibration = vibration;
        }
#endif

        private void Awake()
        {

            _speed.OnClick(() =>
            {
                _settings.Speed = _settings.Speed >= 2 ? 1 : 2;
                Refresh();
            });
            if (_vibration != null)
            {
                _vibration.OnClick(() =>
                {
                    _settings.Vibration = !_settings.Vibration;
                    if (_settings.Vibration)
                        _haptics?.Pulse(40);
                    Refresh();
                });
            }

            if (_hint != null)
            {
                _hint.OnClick(() =>
                {
                    _settings.BestMoveHint = !_settings.BestMoveHint;
                    Refresh();
                });
            }

            _back.OnClick(RequestClose);
        }

        protected override void OnShowing()
        {
            Refresh();
        }

        private void Refresh()
        {
            _title.text = T("menu.settings");
            _back.SetText(T("ui.back"));
            BindVolume(_settings, _soundVolume, _musicVolume);
            _speed.SetText(T("settings.speed", _settings.Speed));
            if (_vibration != null)
            {
                var supported = _haptics != null && _haptics.IsSupported;
                _vibration.gameObject.SetActive(supported);
                if (supported)
                    _vibration.SetText(T(_settings.Vibration ? "settings.vibrationOn" : "settings.vibrationOff"));
            }

            if (_hint != null)
            {
                var unlocked = _talents != null && _talents.Value(TalentEffect.BestMoveHint) > 0f;
                _hint.gameObject.SetActive(unlocked);
                if (unlocked)
                    _hint.SetText(T(_settings.BestMoveHint ? "settings.hintOn" : "settings.hintOff"));
            }

            if (_language != null)
            {
                var code = Localization.Language;
                _language.Setup(LanguageWindow.NativeName(code, Localization), _uiConfig != null ? _uiConfig.FlagOf(code) : null, false,
                    () => ChooseLanguageAsync().Forget());
            }

            FitPanel();
        }

        /// <summary>
        /// Панель по высоте видимых кнопок: вибрация и подсказка есть не везде, без них внизу оставалась пустая полоса.
        /// Раскладка — столбец с заголовком внутри панели; другой вёрстки (снимок, ручная правка) не трогаем.
        /// </summary>
        private void FitPanel()
        {
            var column = _title != null ? _title.transform.parent as RectTransform : null;
            var panel = column != null ? column.parent as RectTransform : null;
            if (panel == null || column.GetComponent<VerticalLayoutGroup>() == null || panel.anchorMin != panel.anchorMax)
                return;

            LayoutRebuilder.ForceRebuildLayoutImmediate(column);
            var height = LayoutUtility.GetPreferredHeight(column);
            if (height > 0f)
                panel.sizeDelta = new Vector2(panel.sizeDelta.x, height);
        }

        private async UniTaskVoid ChooseLanguageAsync()
        {
            if (_choosing || _ui == null)
                return;

            _choosing = true;
            try
            {
                var lifetime = this.GetCancellationTokenOnDestroy();
                var window = await _ui.OpenAsync<LanguageWindow>(lifetime);
                string code;
                try
                {
                    code = await window.WaitChoiceAsync(lifetime);
                }
                finally
                {
                    await _ui.CloseAsync(window, CancellationToken.None);
                }

                if (this == null || string.IsNullOrEmpty(code) || code == Localization.Language)
                    return;

                // Язык сразу во всём: окна за настройками откроются заново уже на нём.
                _languages.Choose(code);
                Refresh();
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                _choosing = false;
            }
        }
    }
}
