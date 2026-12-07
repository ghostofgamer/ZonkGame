using System.Collections.Generic;
using TMPro;
using UnityEngine;
using Zonk.UI.Transitions;

namespace Zonk.UI
{
    /// <summary>Палитра интерфейса. Меняется в UiConfig, а не в коде.</summary>
    [System.Serializable]
    public sealed class UiPalette
    {
        public Color Panel = new Color(0.08f, 0.07f, 0.06f, 0.88f);
        public Color PanelLight = new Color(0.16f, 0.13f, 0.1f, 0.92f);
        public Color Button = new Color(0.55f, 0.36f, 0.16f, 1f);
        public Color ButtonAccent = new Color(0.85f, 0.6f, 0.2f, 1f);
        public Color ButtonMuted = new Color(0.3f, 0.27f, 0.24f, 1f);
        public Color Text = new Color(0.97f, 0.93f, 0.85f, 1f);
        public Color TextMuted = new Color(0.75f, 0.7f, 0.62f, 1f);
        public Color Good = new Color(0.45f, 0.85f, 0.45f, 1f);
        public Color Bad = new Color(0.95f, 0.4f, 0.35f, 1f);
        public Color Gold = new Color(1f, 0.82f, 0.35f, 1f);
        public Color RarityCommon = new Color(0.62f, 0.6f, 0.56f, 1f);
        public Color RarityRare = new Color(0.35f, 0.62f, 1f, 1f);
        public Color RarityEpic = new Color(0.72f, 0.38f, 0.95f, 1f);
        public Color RarityLegendary = new Color(1f, 0.72f, 0.18f, 1f);

        /// <summary>Неоткрытый предмет: серым.</summary>
        public Color Locked = new Color(0.32f, 0.32f, 0.32f, 1f);

        public Color RarityColor(Zonk.Configs.Rarity rarity)
        {
            return rarity == Zonk.Configs.Rarity.Legendary ? RarityLegendary
                : rarity == Zonk.Configs.Rarity.Epic ? RarityEpic
                : rarity == Zonk.Configs.Rarity.Rare ? RarityRare
                : RarityCommon;
        }

        [Tooltip("Кнопка «Забрать очки»: должна явно отличаться от «Бросить»")]
        public Color Bank = new Color(0.2f, 0.62f, 0.34f, 1f);

        [Header("Значки режимов (сердца, щиты, спасения, жетоны)")]
        public Color Heart = new Color(0.93f, 0.25f, 0.27f, 1f);
        [Tooltip("Потраченное сердце")]
        public Color HeartLost = new Color(0.42f, 0.39f, 0.36f, 1f);
        public Color Shield = new Color(0.45f, 0.72f, 1f, 1f);
        public Color Save = new Color(1f, 0.55f, 0.25f, 1f);
        public Color Token = new Color(1f, 0.82f, 0.35f, 1f);

        [Header("Подсказки обучения: светлая «бумага» с тёмной рамкой и оранжевой линией — сразу видно, что говорит игра (07.12)")]
        public Color TipPaper = new Color(0.99f, 0.92f, 0.72f, 1f);
        [Tooltip("Рамка таблички и надписи над стрелкой")]
        public Color TipInk = new Color(0.1f, 0.07f, 0.05f, 1f);
        [Tooltip("Тонкая линия внутри рамки")]
        public Color TipAccent = new Color(0.93f, 0.48f, 0.13f, 1f);
        public Color TipText = new Color(0.11f, 0.08f, 0.05f, 1f);
        [Tooltip("Заголовок и выделенные слова подсказки")]
        public Color TipTitle = new Color(0.7f, 0.13f, 0.05f, 1f);

        [Header("Карточки соперников кампании: обычные — один цвет, босс — красный, побеждённый — зелёный штамп")]
        public Color CardOpponent = new Color(0.27f, 0.42f, 0.62f, 1f);
        public Color CardBoss = new Color(0.72f, 0.16f, 0.14f, 1f);
        public Color CardDread = new Color(0.36f, 0.07f, 0.1f, 1f);
        public Color CardLocked = new Color(0.24f, 0.23f, 0.22f, 1f);
        public Color CardRing = new Color(1f, 0.82f, 0.35f, 1f);
        public Color CardStamp = new Color(0.2f, 0.78f, 0.3f, 1f);

        [Header("Тактики находок забега: цвет слова на карточке (не совпадать с цветами редкости: серый, синий, фиолетовый, золотой)")]
        public Color TacticRisky = new Color(1f, 0.36f, 0.29f, 1f);
        public Color TacticCareful = new Color(0.22f, 0.92f, 0.8f, 1f);
        public Color TacticDice = new Color(1f, 0.93f, 0.78f, 1f);
        public Color TacticLucky = new Color(0.6f, 0.95f, 0.3f, 1f);

        public Color TacticColor(Zonk.Configs.RunTactic tactic)
        {
            switch (tactic)
            {
                case Zonk.Configs.RunTactic.Risky: return TacticRisky;
                case Zonk.Configs.RunTactic.Careful: return TacticCareful;
                case Zonk.Configs.RunTactic.Dice: return TacticDice;
                case Zonk.Configs.RunTactic.Lucky: return TacticLucky;
                default: return TextMuted;
            }
        }
    }

    /// <summary>
    /// Настройки интерфейса: шрифты, палитра, стили появления окон по умолчанию, окна-префабы, подсказки загрузки.
    /// Окно со своими переходами в префабе использует их, без своих — берёт отсюда.
    /// </summary>
    [CreateAssetMenu(menuName = "Zonk/UI/Ui Config", fileName = "UiConfig")]
    public sealed class UiConfig : ScriptableObject
    {
        [Header("Шрифты (TextMeshPro, Noto Sans: латиница, кириллица, турецкий)")]
        public TMP_FontAsset Font;
        public TMP_FontAsset BoldFont;

        [Tooltip("Шрифт заголовков и кнопок (комикс): Fira Sans Extra Condensed Black Italic")]
        public TMP_FontAsset DisplayFont;

        [Tooltip("Материал шрифта заголовков: чернильный контур и жёсткая тень")]
        public Material DisplayMaterial;

        [Tooltip("Материал для мелких надписей заголовочным шрифтом: тонкий контур без тени, буквы не забиваются")]
        public Material DisplaySmallMaterial;

        [Header("Мимолётные надписи (детали Parts)")]
        [Tooltip("Крупная надпись по центру. Пусто — надпись собирается кодом")]
        public TMP_Text ToastPrefab;

        [Tooltip("Крупная надпись на подложке (Parts/LabelPlate): читается на любом фоне. Пусто — надпись без подложки")]
        public Views.UiLabelPlate ToastPlatePrefab;

        [Tooltip("Эмблема проигрыша в режимах с сердцами (Parts/LossEmblem): сердце раскалывается, щит трескается. Пусто — без неё")]
        public Views.LossEmblemView LossEmblemPrefab;

        [Tooltip("Очки над отложенными костями. Пусто — надпись собирается кодом")]
        public TMP_Text PopupPrefab;

        public UiPalette Palette = new UiPalette();

        [Header("Переходы по умолчанию")]
        public UiTransitionConfig ScreenShow;
        public UiTransitionConfig ScreenHide;
        public UiTransitionConfig PopupShow;
        public UiTransitionConfig PopupHide;

        [Tooltip("Акцент на ошибке: «не хватает монет»")]
        public UiTransitionConfig ErrorShake;

        [Header("Картинки")]
        [Tooltip("Грани костей для интерфейса: 1..6 по порядку")]
        public Sprite[] DieFaces = new Sprite[6];

        [Tooltip("Иконка кнопки правил в меню: книжка с вопросом")]
        public Sprite RulesIcon;

        [Tooltip("Монетка, которая летит в кошелёк при получении монет")]
        public Sprite CoinSprite;

        [Tooltip("Значки заработанного в итогах (Parts/ResultBadge): достижение, сундук, задание, мастерство кости")]
        public Sprite BadgeAchievement;
        public Sprite BadgeChest;
        public Sprite BadgeQuest;
        public Sprite BadgeMastery;

        [Header("Языки")]
        [Tooltip("Флаг каждого языка для кнопки языка в настройках и окна выбора. Нет флага — только название")]
        public System.Collections.Generic.List<LanguageFlag> LanguageFlags = new System.Collections.Generic.List<LanguageFlag>();

        [Header("Звёзды")]
        [Tooltip("Полученная звезда (картинки звёзд в префабах Parts/Stars, OpponentRow, StarConditionRow)")]
        public Sprite StarGold;

        [Tooltip("Ещё не полученная звезда")]
        public Sprite StarGray;

        public Sprite FlagOf(string language)
        {
            foreach (var flag in LanguageFlags)
            {
                if (flag != null && flag.Code == language)
                    return flag.Flag;
            }

            return null;
        }

        [Tooltip("Значки внутри текста (★ звезда и др.): белые, красятся цветом текста. Нужны, потому что в шрифте таких символов нет")]
        public TMPro.TMP_SpriteAsset Icons;

        [Header("Книга правил")]
        public Rules.RulesBookConfig RulesBook;

        [Header("Окна-префабы: IUiService находит окно по типу компонента")]
        public List<UiWindow> Windows = new List<UiWindow>();

        [Header("Касания")]
        [Tooltip("Сколько миллиметров палец должен сдвинуться, чтобы нажатие стало прокруткой списка. " +
                 "Меньше — на телефоне нажатия кнопок в списках теряются от лёгкого дрожания пальца")]
        public float DragThresholdMm = 2.5f;

        [Header("Экран загрузки")]
        [Tooltip("Ключи подсказок в таблице локализации")]
        public List<string> TipKeys = new List<string>();

        [Tooltip("Как часто меняется подсказка, секунды")]
        public float TipInterval = 4f;

        public T FindWindow<T>() where T : UiWindow
        {
            foreach (var window in Windows)
            {
                if (window is T typed)
                    return typed;
            }

            return null;
        }
    }
}
