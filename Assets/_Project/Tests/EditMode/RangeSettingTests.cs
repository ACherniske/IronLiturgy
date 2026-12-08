using IronLiturgy.Core;
using NUnit.Framework;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The range the guns converge at: Auto follows the rangefinder, Manual steps or lases,
    /// and the guns slew to a new range at a steady rate in 1/range.
    /// </summary>
    public class RangeSettingTests
    {
        [Test]
        public void Starts_Auto_At50()
        {
            var r = new RangeSetting();
            Assert.AreEqual(RangeMode.Auto, r.Mode);
            Assert.AreEqual(50f, r.Target);
            Assert.AreEqual(50f, r.Current);
        }

        [Test]
        public void Auto_TracksMeasured_Clamped()
        {
            var r = new RangeSetting();
            r.Tick(74f, 0.1f); Assert.AreEqual(74f, r.Target);
            r.Tick(5f, 0.1f); Assert.AreEqual(15f, r.Target);
            r.Tick(400f, 0.1f); Assert.AreEqual(150f, r.Target);
        }

        [Test]
        public void Auto_KeepsLastRange_WhenNoReturn()
        {
            var r = new RangeSetting();
            r.Tick(74f, 0.1f);
            r.Tick(-1f, 0.1f);
            Assert.AreEqual(74f, r.Target);
            Assert.IsFalse(float.IsNaN(r.Current));
        }

        [Test]
        public void Manual_StepsThroughFiveRanges()
        {
            var r = new RangeSetting();
            r.Tick(74f, 0.1f);
            r.ToggleMode();
            Assert.AreEqual(RangeMode.Manual, r.Mode);
            Assert.AreEqual(75f, r.Target);
            Assert.IsTrue(r.Step(+1)); Assert.AreEqual(100f, r.Target);
            Assert.IsTrue(r.Step(+1)); Assert.AreEqual(150f, r.Target);
            Assert.IsFalse(r.Step(+1)); Assert.AreEqual(150f, r.Target);
            for (int i = 0; i < 4; i++) Assert.IsTrue(r.Step(-1));
            Assert.AreEqual(25f, r.Target);
            Assert.IsFalse(r.Step(-1));
        }

        [Test]
        public void Manual_IgnoresMeasured()
        {
            var r = new RangeSetting();
            r.ToggleMode();
            r.Tick(120f, 0.1f);
            Assert.AreEqual(50f, r.Target);
        }

        [Test]
        public void Lase_SetsManualRangeOnce_ThenStepsFromIt()
        {
            var r = new RangeSetting();
            r.ToggleMode();
            Assert.IsTrue(r.Lase(74f)); Assert.AreEqual(74f, r.Target); Assert.IsTrue(r.Lased);
            r.Tick(30f, 0.1f); Assert.AreEqual(74f, r.Target);
            Assert.IsTrue(r.Step(-1)); Assert.AreEqual(50f, r.Target); Assert.IsFalse(r.Lased);
        }

        [Test]
        public void Lase_Refused_InAuto_OrWithNoReturn()
        {
            var r = new RangeSetting();
            Assert.IsFalse(r.Lase(74f));
            Assert.IsFalse(r.Step(+1));
            r.ToggleMode();
            Assert.IsFalse(r.Lase(-1f));
            Assert.AreEqual(50f, r.Target);
            Assert.IsFalse(r.Lased);
        }

        [Test]
        public void Current_SlewsInInverseRange()
        {
            var r = new RangeSetting();
            r.Tick(25f, 0.2f);                                   // 1/50 -> 1/25 at 0.05 per s
            Assert.AreEqual(33.333f, r.Current, 0.01f);
            r.Tick(25f, 0.2f); Assert.AreEqual(25f, r.Current, 1e-3);
            r.Tick(25f, 5f); Assert.AreEqual(25f, r.Current, 1e-3);   // no overshoot
        }

        [Test]
        public void BackToAuto_ForgetsLase_AndFollowsRangefinder()
        {
            var r = new RangeSetting();
            r.ToggleMode();
            r.Lase(74f);
            r.ToggleMode();
            Assert.AreEqual(RangeMode.Auto, r.Mode);
            Assert.IsFalse(r.Lased);
            r.Tick(120f, 0.1f); Assert.AreEqual(120f, r.Target);
        }

        [Test]
        public void Manual_GunsStillSlew()
        {
            var r = new RangeSetting();
            r.ToggleMode();
            r.Step(-1);                                          // 50 -> 25
            r.Tick(-1f, 0.2f);
            Assert.AreEqual(33.333f, r.Current, 0.01f);
        }

        [Test]
        public void Step_FromLaseJustShortOfAStep_GoesToTheNextOne()
        {
            var r = new RangeSetting();
            r.ToggleMode();
            r.Lase(49.8f);
            Assert.IsTrue(r.Step(+1)); Assert.AreEqual(75f, r.Target);
            r.Lase(75.3f);
            Assert.IsTrue(r.Step(-1)); Assert.AreEqual(50f, r.Target);
        }
            [Test]
        public void ToggleMode_RaisesModeChanged_WithTheNewMode()
        {
            var r = new RangeSetting();
            var seen = new System.Collections.Generic.List<RangeMode>();
            r.ModeChanged += m => seen.Add(m);
            r.ToggleMode();
            r.ToggleMode();
            CollectionAssert.AreEqual(new[] { RangeMode.Manual, RangeMode.Auto }, seen);
        }
    }
}
