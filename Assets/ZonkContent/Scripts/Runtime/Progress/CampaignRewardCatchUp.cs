using System.Collections.Generic;
using Base.Services.Saves;
using Zonk.Configs;

namespace Zonk.Progress
{
    /// <summary>
    /// Вещи за первую победу, добавленные обновлением (глава 1 v6: скин Клавы, стакан Петровича, безделушка Семёныча):
    /// кто победил соперника до обновления, получает их при входе в меню. Купить такие вещи нельзя (цена «за победу»),
    /// без этого они остались бы недоступны навсегда. Только вещи: монеты за первую победу второй раз не платятся.
    /// Уже есть — пропускается (RewardGranter не выдаёт вещь дважды).
    /// </summary>
    public sealed class CampaignRewardCatchUp
    {
        private readonly ICampaignProgress _progress;
        private readonly RewardGranter _granter;
        private readonly ISaveStore _saves;

        public CampaignRewardCatchUp(ICampaignProgress progress, RewardGranter granter, ISaveStore saves)
        {
            _progress = progress;
            _granter = granter;
            _saves = saves;
        }

        /// <summary>Выдаёт недостающие вещи побеждённых соперников. Пусто — ничего не пропущено (обычный случай).</summary>
        public List<GrantedReward> GrantMissedItems()
        {
            var granted = new List<GrantedReward>();
            if (!_saves.IsLoaded)
                return granted;

            var chapters = _progress.Chapters;
            for (var c = 0; c < chapters.Count; c++)
            {
                var chapter = chapters[c];
                if (chapter == null)
                    continue;

                Collect(chapter.Opponents, granted);
                Collect(chapter.DreadBosses, granted);
            }

            if (granted.Count > 0)
                _saves.RequestSave();
            return granted;
        }

        private void Collect(List<OpponentConfig> opponents, List<GrantedReward> granted)
        {
            for (var i = 0; i < opponents.Count; i++)
            {
                var opponent = opponents[i];
                if (opponent == null || !_progress.IsBeaten(opponent))
                    continue;

                for (var r = 0; r < opponent.FirstWinRewards.Count; r++)
                {
                    if (opponent.FirstWinRewards[r] is ContentReward content && content.Item != null)
                        granted.AddRange(_granter.Grant(new Reward[] { content }));
                }
            }
        }
    }
}
