namespace Zonk.Progress
{
    /// <summary>
    /// Где проходят партии кампании (решение автора 12.11): у главы своя локация, у игрока — купленная.
    /// Хранится числом в SettingsSave: новые значения — только в конец.
    /// </summary>
    public enum CampaignVenue
    {
        /// <summary>Босс и его грозная версия — на своей территории (локация главы), обычные соперники — на нашей.</summary>
        BossesAtHome = 0,

        /// <summary>Все партии — в локации игрока, даже с боссами.</summary>
        AllOurs = 1,

        /// <summary>Все партии — в локации главы (кампания целиком по сюжету).</summary>
        AllTheirs = 2,
    }

    public static class CampaignVenues
    {
        public const int Count = 3;

        /// <summary>Играть ли эту партию в локации главы (иначе — в локации игрока).</summary>
        public static bool UsesChapterLocation(CampaignVenue venue, bool boss)
        {
            switch (venue)
            {
                case CampaignVenue.AllOurs:
                    return false;
                case CampaignVenue.AllTheirs:
                    return true;
                default:
                    return boss;
            }
        }

        /// <summary>Босс главы или его грозная версия: «на своей территории» при BossesAtHome.</summary>
        public static bool IsBoss(Zonk.Configs.OpponentConfig opponent)
        {
            return opponent != null && (opponent.IsBoss || opponent.IsDread);
        }

        /// <summary>Ключ подписи режима (кнопка в окне кампании).</summary>
        public static string Key(CampaignVenue venue)
        {
            switch (venue)
            {
                case CampaignVenue.AllOurs:
                    return "campaign.venue.allOurs";
                case CampaignVenue.AllTheirs:
                    return "campaign.venue.allTheirs";
                default:
                    return "campaign.venue.bossesAtHome";
            }
        }
    }
}
