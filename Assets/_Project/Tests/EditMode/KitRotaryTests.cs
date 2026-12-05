using IronLiturgy.Core;
using NUnit.Framework;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// K5/K6 rotary detents (plan 2026-11-29 control kit, Task 6): the hand's twist turns the knob
    /// between end stops; it steps a detent past half a step plus hysteresis; let go between detents it
    /// settles to the nearest; a spring rotary let go at START returns to ON; a paused frame changes
    /// nothing.
    /// </summary>
    public class KitRotaryTests
    {
        [Test]
        public void Rotary_TwistPastHalfAStep_PlusHysteresis_Steps()
        {
            var r = new RotaryDetents(5);
            Assert.IsFalse(r.Drag(19f), "15 + 5 not passed");
            Assert.AreEqual(0, r.Index);
            Assert.AreEqual(19f, r.Angle, 1e-4f, "the knob follows the hand between detents");
            Assert.IsTrue(r.Drag(21f), "past 20: steps");
            Assert.AreEqual(1, r.Index);
            Assert.IsFalse(r.Drag(11f), "back to 11: still 1 (needs below 10)");
            Assert.AreEqual(1, r.Index);
            Assert.IsTrue(r.Drag(9f));
            Assert.AreEqual(0, r.Index);
            Assert.IsTrue(r.Drag(100f), "a big twist in one frame");
            Assert.AreEqual(3, r.Index, "steps as far as the angle says (100 > 75 + 5)");
        }

        [Test]
        public void Rotary_EndStops_Clamp()
        {
            var r = new RotaryDetents(5);
            r.Drag(-40f);
            Assert.AreEqual(0f, r.Angle, 1e-4f, "stops at the first position");
            Assert.AreEqual(0, r.Index);
            r.Drag(400f);
            Assert.AreEqual(120f, r.Angle, 1e-4f, "and at the last");
            Assert.AreEqual(4, r.Index, "never past the last detent");
        }

        [Test]
        public void Rotary_ReleaseBetween_SettlesNearest()
        {
            var r = new RotaryDetents(5);
            r.Drag(21f);
            r.Drag(46f);
            Assert.AreEqual(1, r.Index, "held at 46: still 1 (needs 50)");
            r.Release();
            Assert.AreEqual(2, r.Index, "let go: the nearest detent (60) is the one it reports");
            for (int i = 0; i < 60; i++) r.Tick(1f / 72f);
            Assert.AreEqual(60f, r.Angle, 1e-3f, "and it settles there");
            Assert.AreEqual(2, r.Index);

            r.Drag(70f);
            r.Release();
            for (int i = 0; i < 60; i++) r.Tick(1f / 72f);
            Assert.AreEqual(2, r.Index, "70 is nearer 60");
            Assert.AreEqual(60f, r.Angle, 1e-3f);
        }

        [Test]
        public void Spring_ReleaseAtStart_ReturnsToOn()
        {
            // OFF, ON, START; springs back from START.
            var r = new RotaryDetents(3, springFrom: 2);
            r.Drag(60f);
            Assert.AreEqual(2, r.Index, "held at START");
            r.Tick(0.5f);
            Assert.AreEqual(2, r.Index, "stays while held");
            r.Release();
            r.Tick(1f / 72f);
            Assert.AreEqual(1, r.Index, "let go: back to ON, not OFF");
            for (int i = 0; i < 60; i++) r.Tick(1f / 72f);
            Assert.AreEqual(30f, r.Angle, 1e-3f, "the knob turns back to ON");
            Assert.AreEqual(1, r.Index);

            var plain = new RotaryDetents(3);
            plain.Drag(60f);
            plain.Release();
            for (int i = 0; i < 60; i++) plain.Tick(1f / 72f);
            Assert.AreEqual(2, plain.Index, "no spring: stays at the last position");
        }

        [Test]
        public void Spring_LetGoShortOfStart_ReportsOn()
        {
            // Held at 48: never reached START (needs 50). Nearest is START (45+), but a let-go never reports it.
            var r = new RotaryDetents(3, springFrom: 2);
            r.Drag(30f);
            r.Drag(48f);
            Assert.AreEqual(1, r.Index);
            r.Release();
            Assert.AreEqual(1, r.Index, "let go short of START: still ON, no one-frame START");
            r.Release();
            Assert.AreEqual(1, r.Index, "a second let-go mid-spring doesn't either");
        }

        [Test]
        public void Rotary_BadSettings_Throw()
        {
            Assert.Throws<System.ArgumentOutOfRangeException>(() => new RotaryDetents(3, stepDegrees: 0f), "no step");
            Assert.Throws<System.ArgumentOutOfRangeException>(() => new RotaryDetents(3, 30f, 15f), "hysteresis of half a step: the last detent can't be reached");
            Assert.Throws<System.ArgumentOutOfRangeException>(() => new RotaryDetents(3, springFrom: 0), "nothing to spring back to");
            Assert.Throws<System.ArgumentOutOfRangeException>(() => new RotaryDetents(3, springFrom: 3), "past the last position");
            Assert.DoesNotThrow(() => new RotaryDetents(3, 30f, 14.9f, springFrom: 2));
        }

        [Test]
        public void Spring_HeldSeconds_CountsOnlyAtStart()
        {
            var r = new RotaryDetents(3, springFrom: 2);
            r.Drag(30f);
            r.Tick(1f);
            Assert.AreEqual(0f, r.HeldSeconds, "at ON: nothing");
            r.Drag(60f);
            r.Tick(0.5f);
            r.Tick(0.5f);
            Assert.AreEqual(1f, r.HeldSeconds, 1e-5f, "a second held at START");
            r.Drag(30f);
            r.Tick(0.5f);
            Assert.AreEqual(0f, r.HeldSeconds, "leaving START clears it");
            r.Drag(60f);
            r.Tick(0.25f);
            Assert.AreEqual(0.25f, r.HeldSeconds, 1e-5f, "a new hold counts afresh");
        }

        [Test]
        public void Rotary_ZeroDt_ChangesNothing()
        {
            var r = new RotaryDetents(3, springFrom: 2);
            r.Drag(60f);
            r.Release();
            float angle = r.Angle;
            int index = r.Index;
            r.Tick(0f);
            Assert.AreEqual(angle, r.Angle, "paused: the knob doesn't move");
            Assert.AreEqual(index, r.Index, "paused: no spring yet");
            Assert.IsFalse(float.IsNaN(r.Angle));
            Assert.AreEqual(0f, r.HeldSeconds);
        }
    }
}
