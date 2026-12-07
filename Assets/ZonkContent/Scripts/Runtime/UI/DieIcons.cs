using UnityEngine;
using Zonk.Configs;
using Zonk.Progress;

namespace Zonk.UI
{
    /// <summary>
    /// Картинка кости в интерфейсе такой, какой она будет в стакане: обычная кость — в надетом виде костей (скин слота
    /// «Вид костей»), особая — своя. Без этого ряд набора показывал белые кости, а в партии были красные (07.12, автор).
    /// Редко (открытие окна, смена кости): поиск слота по ID допустим.
    /// </summary>
    public sealed class DieIcons
    {
        private readonly ILoadout _loadout;
        private readonly ContentDatabase _content;

        public DieIcons(ILoadout loadout, ContentDatabase content)
        {
            _loadout = loadout;
            _content = content;
        }

        /// <summary>Вид костей игрока аккаунта (надетый, иначе вид по умолчанию). Нет слота — null.</summary>
        public CosmeticItemConfig EquippedSkin
        {
            get
            {
                var slot = _content != null ? _content.Get<CosmeticSlotConfig>(Zonk.Table.SlotIds.DiceSkin) : null;
                if (slot == null)
                    return null;
                return _loadout.GetEquipped(slot) ?? slot.DefaultItem;
            }
        }

        /// <summary>Картинка кости: особая — своя; обычная — картинка вида skin (null — надетого), без картинки — своя.</summary>
        public Sprite For(DieConfig die, CosmeticItemConfig skin = null)
        {
            if (die == null)
                return null;
            if (die.IsSpecial)
                return die.Icon;

            var look = skin ?? EquippedSkin;
            return look != null && look.Icon != null ? look.Icon : die.Icon;
        }

        /// <summary>То же без сервиса (старые окна, тесты): своя картинка кости.</summary>
        public static Sprite Of(DieIcons icons, DieConfig die, CosmeticItemConfig skin = null)
        {
            return icons != null ? icons.For(die, skin) : die != null ? die.Icon : null;
        }
    }
}
