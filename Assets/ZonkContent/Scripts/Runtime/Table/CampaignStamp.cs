using Zonk.Configs;

namespace Zonk.Table
{
    /// <summary>
    /// Соперник, впервые побеждённый с прошлого показа кампании (партия кампании или обучение): окно кампании
    /// «шлёпает» ему штамп «пройден». Живёт в сцене стола (TableInstaller), как ShopFocus.
    /// </summary>
    public sealed class CampaignStamp
    {
        public OpponentConfig Pending;

        /// <summary>Забрать соперника для штампа (один раз).</summary>
        public OpponentConfig Take()
        {
            var opponent = Pending;
            Pending = null;
            return opponent;
        }
    }
}
