using IronLiturgy.Core;
using NUnit.Framework;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// Rules for turning the mech's torso with the thumbstick, in snap and smooth modes.
    /// </summary>
    public class PivotTurnTests
    {
        [Test]
        public void Snap_FiresOncePerFlick()
        {
            var p = new PivotTurn();
            Assert.AreEqual(45f, p.Update(1f, 0.016f));
            for (int i = 0; i < 60; i++) Assert.AreEqual(0f, p.Update(1f, 0.016f));
            p.Update(0f, 0.016f);
            Assert.AreEqual(-45f, p.Update(-0.9f, 0.016f));
        }

        [Test]
        public void Snap_IgnoresPartialPush_AndUsesSnapDegrees()
        {
            var p = new PivotTurn { SnapDegrees = 30f };
            Assert.AreEqual(0f, p.Update(0.7f, 0.016f));
            Assert.AreEqual(30f, p.Update(0.8f, 0.016f));
        }

        [Test]
        public void Smooth_RespectsDeadzone()
        {
            var p = new PivotTurn { Mode = TurnMode.Smooth };
            Assert.AreEqual(0f, p.Update(0.1f, 1f));
            Assert.AreEqual(45f, p.Update(0.5f, 1f), 1e-4);
        }

        [Test]
        public void Smooth_TurnsLeft_AndScalesWithTime()
        {
            var p = new PivotTurn { Mode = TurnMode.Smooth };
            Assert.AreEqual(0f, p.Update(-0.1f, 1f));
            Assert.AreEqual(-9f, p.Update(-1f, 0.1f), 1e-4);
        }
    }
}
