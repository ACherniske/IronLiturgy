using IronLiturgy.Core;
using NUnit.Framework;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// Rules for the throttle lever's notches (detents), the one-shot threshold trigger
    /// used by snap turns and pull handles, and the speed ramp.
    /// </summary>
    public class ThrottleTests
    {
        [Test]
        public void Detents_MapBands()
        {
            var d = new ThrottleDetents(0f);
            d.Update(0.05f); Assert.AreEqual(ThrottleStep.Reverse, d.Current);
            d.Update(0.30f); Assert.AreEqual(ThrottleStep.Stop, d.Current);
            d.Update(0.60f); Assert.AreEqual(ThrottleStep.Walk, d.Current);
            d.Update(0.90f); Assert.AreEqual(ThrottleStep.FastWalk, d.Current);
        }

        [Test]
        public void Detents_StartAtStop()
        {
            Assert.AreEqual(ThrottleStep.Stop, new ThrottleDetents().Current);
        }

        [Test]
        public void Detents_DoNotFlicker_AtBoundary()
        {
            var d = new ThrottleDetents(0.03f);
            d.Update(0.60f);                                   // Walk
            Assert.IsFalse(d.Update(0.76f));                   // within hysteresis of 0.75
            Assert.IsFalse(d.Update(0.74f));
            Assert.AreEqual(ThrottleStep.Walk, d.Current);
            Assert.IsTrue(d.Update(0.79f));
            Assert.AreEqual(ThrottleStep.FastWalk, d.Current);
        }

        [Test]
        public void Detents_DoNotFlicker_AtBoundary_WhenPullingBack()
        {
            var d = new ThrottleDetents(0.03f);
            d.Update(0.90f);                                   // FastWalk
            Assert.IsFalse(d.Update(0.74f));                   // within hysteresis below 0.75
            Assert.IsFalse(d.Update(0.76f));
            Assert.AreEqual(ThrottleStep.FastWalk, d.Current);
            Assert.IsTrue(d.Update(0.71f));
            Assert.AreEqual(ThrottleStep.Walk, d.Current);
        }

        [Test]
        public void Detents_JumpSeveralBandsInOneUpdate()
        {
            var d = new ThrottleDetents(0.03f);                // starts at Stop
            Assert.IsTrue(d.Update(0.95f));
            Assert.AreEqual(ThrottleStep.FastWalk, d.Current);
            Assert.IsTrue(d.Update(0.02f));
            Assert.AreEqual(ThrottleStep.Reverse, d.Current);
        }

        [Test]
        public void TargetSpeeds()
        {
            Assert.AreEqual(-1.5f, ThrottleDetents.TargetSpeed(ThrottleStep.Reverse));
            Assert.AreEqual(0f, ThrottleDetents.TargetSpeed(ThrottleStep.Stop));
            Assert.AreEqual(2.5f, ThrottleDetents.TargetSpeed(ThrottleStep.Walk));
            Assert.AreEqual(4.0f, ThrottleDetents.TargetSpeed(ThrottleStep.FastWalk));
        }

        [Test]
        public void Ramp_DoesNotOvershoot_OnLargeDt()
        {
            Assert.AreEqual(4f, SpeedRamp.Step(0f, 4f, 3f * 10f));
            Assert.AreEqual(-1.5f, SpeedRamp.Step(4f, -1.5f, 100f));
        }

        [Test]
        public void Ramp_MovesByMaxDelta()
        {
            Assert.AreEqual(1.5f, SpeedRamp.Step(0f, 4f, 1.5f), 1e-5);
            Assert.AreEqual(2.5f, SpeedRamp.Step(4f, 0f, 1.5f), 1e-5);
        }

        [Test]
        public void Trigger_FiresOnceUntilRearmed()
        {
            var t = new ThresholdTrigger(0.75f, 0.25f);
            Assert.IsTrue(t.Update(0.8f)); Assert.IsFalse(t.Update(0.9f));
            Assert.IsFalse(t.Update(0.5f)); Assert.IsFalse(t.Update(0.8f));
            t.Update(0.1f); Assert.IsTrue(t.Update(0.8f));
        }
    }
}
