using NUnit.Framework;
using UnityEngine;
using Zonk.Configs;
using Zonk.Progress;

namespace Zonk.Tests
{
    /// <summary>Где проходят партии кампании (решение автора 12.11): боссы у себя, обычные у нас; переключатель — всё у нас или всё у них.</summary>
    public sealed class CampaignVenueTests
    {
        [Test]
        public void ByDefaultBossAtHomeRegularAtOurs()
        {
            Assert.IsTrue(CampaignVenues.UsesChapterLocation(CampaignVenue.BossesAtHome, true));
            Assert.IsFalse(CampaignVenues.UsesChapterLocation(CampaignVenue.BossesAtHome, false));
        }

        [Test]
        public void AllOursNeverUsesChapterLocation()
        {
            Assert.IsFalse(CampaignVenues.UsesChapterLocation(CampaignVenue.AllOurs, true));
            Assert.IsFalse(CampaignVenues.UsesChapterLocation(CampaignVenue.AllOurs, false));
        }

        [Test]
        public void AllTheirsAlwaysUsesChapterLocation()
        {
            Assert.IsTrue(CampaignVenues.UsesChapterLocation(CampaignVenue.AllTheirs, true));
            Assert.IsTrue(CampaignVenues.UsesChapterLocation(CampaignVenue.AllTheirs, false));
        }

        [Test]
        public void DreadVersionCountsAsBoss()
        {
            var boss = ScriptableObject.CreateInstance<OpponentConfig>();
            boss.IsBoss = true;
            var dread = ScriptableObject.CreateInstance<OpponentConfig>();
            dread.DreadOf = boss;
            var regular = ScriptableObject.CreateInstance<OpponentConfig>();
            try
            {
                Assert.IsTrue(CampaignVenues.IsBoss(boss));
                Assert.IsTrue(CampaignVenues.IsBoss(dread));
                Assert.IsFalse(CampaignVenues.IsBoss(regular));
            }
            finally
            {
                Object.DestroyImmediate(boss);
                Object.DestroyImmediate(dread);
                Object.DestroyImmediate(regular);
            }
        }

        [Test]
        public void OldSaveReadsDefaultVenue()
        {
            var save = JsonUtility.FromJson<SettingsSave>("{\"Sound\":true,\"Music\":true}");
            Assert.AreEqual((int)CampaignVenue.BossesAtHome, save.CampaignVenue);
        }
    }
}
