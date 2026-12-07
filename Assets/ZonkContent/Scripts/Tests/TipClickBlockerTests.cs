using NUnit.Framework;
using UnityEngine;
using Zonk.UI.Views;

namespace Zonk.Tests
{
    /// <summary>
    /// Затемнение подсказки (07.12): ловит нажатия мимо цели, в дырке (рамка кнопки, круг кости) пропускает.
    /// Без дырок ловит всё — у таблички-объяснения работает только «Понятно».
    /// </summary>
    public sealed class TipClickBlockerTests
    {
        private GameObject _go;
        private TipClickBlocker _blocker;

        [SetUp]
        public void SetUp()
        {
            _go = new GameObject("Blocker");
            _blocker = _go.AddComponent<TipClickBlocker>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_go);
        }

        [Test]
        public void WithoutHolesEverythingIsBlocked()
        {
            Assert.IsTrue(_blocker.IsRaycastLocationValid(new Vector2(10f, 10f), null));
            Assert.IsTrue(_blocker.IsRaycastLocationValid(new Vector2(900f, 500f), null));
        }

        [Test]
        public void RectHolePassesInsideOnly()
        {
            _blocker.AddHole(new Vector2(500f, 300f), new Vector2(100f, 40f), false);
            Assert.IsFalse(_blocker.IsRaycastLocationValid(new Vector2(590f, 330f), null), "inside the button");
            Assert.IsTrue(_blocker.IsRaycastLocationValid(new Vector2(500f, 350f), null), "above the button");
            Assert.IsTrue(_blocker.IsRaycastLocationValid(new Vector2(610f, 300f), null), "right of the button");
        }

        [Test]
        public void RoundHolesPassEveryCircle()
        {
            _blocker.AddHole(new Vector2(100f, 100f), new Vector2(30f, 30f), true);
            _blocker.AddHole(new Vector2(300f, 100f), new Vector2(30f, 30f), true);
            Assert.IsFalse(_blocker.IsRaycastLocationValid(new Vector2(120f, 115f), null));
            Assert.IsFalse(_blocker.IsRaycastLocationValid(new Vector2(300f, 125f), null));
            Assert.IsTrue(_blocker.IsRaycastLocationValid(new Vector2(200f, 100f), null), "between the dice");
            Assert.IsTrue(_blocker.IsRaycastLocationValid(new Vector2(125f, 125f), null), "corner outside the circle");
        }

        [Test]
        public void ClearHolesBlocksAgain()
        {
            _blocker.AddHole(new Vector2(100f, 100f), new Vector2(50f, 50f), false);
            _blocker.ClearHoles();
            Assert.IsTrue(_blocker.IsRaycastLocationValid(new Vector2(100f, 100f), null));
        }
    }
}
