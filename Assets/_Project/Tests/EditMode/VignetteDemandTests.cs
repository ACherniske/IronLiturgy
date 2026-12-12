using IronLiturgy.Core;
using NUnit.Framework;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// When the comfort vignette should close in: a light "moving" level while the mech
    /// walks or smooth-turns (and briefly after a snap turn), and a tighter "dash" level
    /// during a roller dash.
    /// </summary>
    public class VignetteDemandTests
    {
        const float Dt = 1f / 72f;

        [Test]
        public void Stopped_NoTurn_NoVignette()
        {
            var d = new VignetteDemand();
            d.Update(0f, false, 0f, false, Dt);
            Assert.IsFalse(d.Moving);
            Assert.IsFalse(d.Dashing);
        }

        [Test]
        public void Walking_EitherDirection_AboveThreshold_IsMoving()
        {
            var d = new VignetteDemand(speedThreshold: 0.2f);
            d.Update(0.3f, false, 0f, false, Dt);
            Assert.IsTrue(d.Moving);
            d.Update(-0.3f, false, 0f, false, Dt);
            Assert.IsTrue(d.Moving, "reverse counts too");
            d.Update(0.15f, false, 0f, false, Dt);
            Assert.IsFalse(d.Moving, "creeping to a stop is below the threshold");
        }

        [Test]
        public void Dash_IsDashing()
        {
            var d = new VignetteDemand();
            d.Update(10f, true, 0f, false, Dt);
            Assert.IsTrue(d.Dashing);
            d.Update(3f, false, 0f, false, Dt);
            Assert.IsFalse(d.Dashing);
        }

        [Test]
        public void SmoothTurn_InPlace_IsMoving()
        {
            var d = new VignetteDemand();
            d.Update(0f, false, 0.5f, false, Dt);
            Assert.IsTrue(d.Moving);
            d.Update(0f, false, -0.5f, false, Dt);
            Assert.IsTrue(d.Moving, "left turn counts too");
        }

        [Test]
        public void Defaults_SnapHoldOutlastsTheVignetteEaseIn()
        {
            var d = new VignetteDemand();                      // ease-in is 0.3 s; hold must be longer
            d.Update(0f, false, 45f, true, Dt);
            d.Update(0f, false, 0f, false, 0.35f);
            Assert.IsTrue(d.Moving);
            d.Update(0f, false, 0f, false, 0.1f);
            Assert.IsFalse(d.Moving, "default hold is 0.4 s");
        }

        [Test]
        public void Snap_HoldsMovingForHoldTime_ThenReleases()
        {
            var d = new VignetteDemand(snapHold: 0.25f);
            d.Update(0f, false, 45f, true, Dt);
            Assert.IsTrue(d.Moving);
            d.Update(0f, false, 0f, false, 0.2f);
            Assert.IsTrue(d.Moving, "still inside the 0.25 s hold");
            d.Update(0f, false, 0f, false, 0.1f);
            Assert.IsFalse(d.Moving, "hold has run out");
        }
    }
}
