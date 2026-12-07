using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using Zonk.Configs;
using Zonk.Progress;
using Zonk.UI;
using Zonk.UI.Windows;

namespace Zonk.Table
{
    /// <summary>
    /// «Новая вещь!» после награды (кампания, обучение): окно на каждый новый предмет — значок, название, что делает,
    /// кнопки «Посмотреть» и «Позже». Кость открывает «Мои кости» сразу (поставить в набор), прочее — магазин на этой вещи:
    /// режим получает её из ShowAsync и сам переходит в магазин (ShopFocus). Окно — ChallengeWindow (значок вместо портрета).
    /// Редко (после партии): память выделять можно.
    /// </summary>
    public sealed class NewItemNotice
    {
        private readonly IUiService _ui;
        private readonly UiKit _kit;

        private readonly FirstSteps _steps;

        public NewItemNotice(IUiService ui, UiKit kit, [Zenject.InjectOptional] FirstSteps steps = null)
        {
            _ui = ui;
            _kit = kit;
            _steps = steps;
        }

        /// <summary>Показывает новые предметы из granted по очереди. Вернёт предмет, который игрок хочет посмотреть в магазине.</summary>
        public async UniTask<ContentConfig> ShowAsync(IReadOnlyList<GrantedReward> granted, CancellationToken ct)
        {
            if (granted == null)
                return null;

            // «Позже» — не навсегда: первые шаги позовут примерить из меню (значок и стрелка).
            _steps?.MarkFresh(granted);

            for (var i = 0; i < granted.Count; i++)
            {
                var item = granted[i].Item;
                if (item == null)
                    continue;

                var die = item as DieConfig;
                var title = _kit.T(die != null ? "newItem.die" : "newItem.item");
                var body = "<b>" + RewardNames.Describe(item, _kit.T) + "</b>";
                var description = Description(item);
                if (!string.IsNullOrEmpty(description))
                    body += "\n" + description;
                if (die != null)
                    body += "\n\n" + _kit.T("newItem.dieHint");
                else if (item is CosmeticItemConfig cosmetic)
                {
                    // Что это за вещь: вид слота, если название его ещё не назвало («вид костей «Рубин»» уже назвало).
                    var named = RewardNames.Describe(item, _kit.T) != _kit.T(item.NameKey);
                    if (!named && cosmetic.Slot != null && !string.IsNullOrEmpty(cosmetic.Slot.NameKey))
                        body += "\n" + _kit.T(cosmetic.Slot.NameKey);
                    body += "\n\n" + _kit.T("newItem.itemHint");
                }

                var choice = await ModeWindows.AskAsync(_ui, title, Icon(item), body, _kit.T("newItem.look"), null,
                    _kit.T("ui.later"), ct);
                if (choice != ChallengeChoice.Primary)
                    continue;

                if (die != null)
                {
                    // Стрелку на новую кость в «Моих костях» ставит само окно (первые шаги).
                    await DiceWindow.EditAsync(_ui, ct);
                    continue;
                }

                return item;
            }

            return null;
        }

        private string Description(ContentConfig item)
        {
            if (item is DieConfig die && !string.IsNullOrEmpty(die.DescriptionKey))
                return _kit.T(die.DescriptionKey);
            // Описание вещи — как в магазине: ключ «название.desc», нет строки — без описания.
            if (item is CosmeticItemConfig)
            {
                var key = item.NameKey + ".desc";
                var text = _kit.T(key);
                if (text != key)
                    return text;
            }

            return null;
        }

        private static Sprite Icon(ContentConfig item)
        {
            switch (item)
            {
                case DieConfig die:
                    return die.Icon;
                case CosmeticItemConfig cosmetic:
                    return cosmetic.Icon;
                default:
                    return null;
            }
        }
    }
}
