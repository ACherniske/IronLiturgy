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
            var p = new PivotTurn { Mode = TurnMode.Snap };
            Assert.AreEqual(45f, p.Update(1f, 0.016f));
            for (int i = 0; i < 60; i++) Assert.AreEqual(0f, p.Update(1f, 0.016f));
            p.Update(0f, 0.016f);
            Assert.AreEqual(-45f, p.Update(-0.9f, 0.016f));
        }

        [Test]
        public void SwitchingMode_DropsLeftoverSmoothTurn()
        {
            var p = new PivotTurn();                           // Smooth by default
            for (int i = 0; i < 60; i++) p.Update(1f, 0.016f); // up to full rate
            p.Mode = TurnMode.Snap;
            p.Mode = TurnMode.Smooth;
            Assert.AreEqual(0f, p.Update(0f, 0.016f), "stick centred: no coasting turn");
        }

        [Test]
        public void Snap_IgnoresPartialPush_AndUsesSnapDegrees()
        {
            var p = new PivotTurn { Mode = TurnMode.Snap, SnapDegrees = 30f };
            Assert.AreEqual(0f, p.Update(0.7f, 0.016f));
            Assert.AreEqual(30f, p.Update(0.8f, 0.016f));
        }

        [Test]
        public void Smooth_RespectsDeadzone()
        {
            var p = new PivotTurn { Mode = TurnMode.Smooth, SmoothDegreesPerSecond = 90f, SmoothEaseSeconds = 0f };
            Assert.AreEqual(0f, p.Update(0.1f, 1f));
            Assert.AreEqual(45f, p.Update(0.5f, 1f), 1e-4);
        }

        [Test]
        public void Smooth_TurnsLeft_AndScalesWithTime()
        {
            var p = new PivotTurn { Mode = TurnMode.Smooth, SmoothDegreesPerSecond = 90f, SmoothEaseSeconds = 0f };
            Assert.AreEqual(0f, p.Update(-0.1f, 1f));
            Assert.AreEqual(-9f, p.Update(-1f, 0.1f), 1e-4);
        }

        [Test]
        public void Defaults_AreSlowSmoothWithEase()
        {
            var p = new PivotTurn();
            Assert.AreEqual(TurnMode.Smooth, p.Mode);
            Assert.AreEqual(35f, p.SmoothDegreesPerSecond);
            Assert.AreEqual(0.25f, p.SmoothEaseSeconds);
        }

        [Test]
        public void Smooth_EasesUpToFullRate()
        {
            var p = new PivotTurn { Mode = TurnMode.Smooth, SmoothDegreesPerSecond = 40f, SmoothEaseSeconds = 0.5f };
            Assert.AreEqual(20f * 0.25f, p.Update(1f, 0.25f), 1e-4);   // half the ease: 20 deg/s
            Assert.AreEqual(40f * 0.25f, p.Update(1f, 0.25f), 1e-4);   // full rate reached
            Assert.AreEqual(40f * 0.25f, p.Update(1f, 0.25f), 1e-4);   // and held, no overshoot
        }

        [Test]
        public void Smooth_EasesDownAfterStickReleased()
        {
            var p = new PivotTurn { Mode = TurnMode.Smooth, SmoothDegreesPerSecond = 40f, SmoothEaseSeconds = 0.5f };
            p.Update(-1f, 1f);                                           // turning left at full rate
            Assert.AreEqual(-20f * 0.25f, p.Update(0f, 0.25f), 1e-4);   // coasting at half rate
            Assert.AreEqual(0f, p.Update(0f, 0.25f), 1e-4);
        }
    }
}
