using IronLiturgy.Core;
using NUnit.Framework;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// K4's press (plan 2026-11-29 control kit, Task 5): a push button clicks once at 3 mm, re-arms only
    /// when the finger comes back above 1.5 mm, and a latching one toggles on each click and rests its
    /// cap part-way down while latched.
    /// </summary>
    public class KitPressTests
    {
        [Test]
        public void Press_ClicksAtThreeMillimetres_Once()
        {
            var p = new PressRule(latching: false);
            Assert.AreEqual(PressEvent.None, p.Step(0.002f));
            Assert.IsFalse(p.IsDown);
            Assert.AreEqual(PressEvent.Clicked, p.Step(0.003f), "clicks at 3 mm");
            Assert.IsTrue(p.IsDown, "a momentary button is down while held");
            Assert.AreEqual(PressEvent.None, p.Step(0.0035f));
            Assert.AreEqual(PressEvent.None, p.Step(0.004f), "bottomed out: still one click");
            Assert.AreEqual(0.004f, p.CapDepth, 1e-6f, "the cap follows the finger");
            p.Step(0.01f);
            Assert.AreEqual(0.004f, p.CapDepth, 1e-6f, "to the end of its travel, no further");
        }

        [Test]
        public void Press_RearmsOnlyBelowRearmDepth()
        {
            var p = new PressRule(latching: false);
            p.Step(0.0031f);
            Assert.AreEqual(PressEvent.None, p.Step(0.0025f), "up a little: not re-armed");
            Assert.AreEqual(PressEvent.None, p.Step(0.0031f), "so no chatter at the click point");
            Assert.AreEqual(PressEvent.None, p.Step(0.0016f));
            Assert.IsTrue(p.IsDown);
            Assert.AreEqual(PressEvent.Released, p.Step(0.0014f), "above 1.5 mm: released");
            Assert.IsFalse(p.IsDown);
            Assert.AreEqual(PressEvent.Clicked, p.Step(0.003f), "and clicks again");
        }

        [Test]
        public void Press_FastJab_ClicksOnce()
        {
            var p = new PressRule(latching: false);
            Assert.AreEqual(PressEvent.None, p.Step(0f));
            Assert.AreEqual(PressEvent.Clicked, p.Step(0.02f), "2 cm in one frame: one click");
            Assert.AreEqual(PressEvent.Released, p.Step(0f), "and straight out: released");
            Assert.AreEqual(PressEvent.None, p.Step(0f));
        }

        [Test]
        public void Latching_SecondPress_Unlatches()
        {
            var p = new PressRule(latching: true);
            Assert.AreEqual(PressEvent.Clicked, p.Step(0.0035f));
            Assert.IsTrue(p.IsDown, "latched");
            p.Step(0f);
            Assert.IsTrue(p.IsDown, "stays latched when the finger lifts");
            Assert.AreEqual(PressEvent.Clicked, p.Step(0.0035f));
            Assert.IsFalse(p.IsDown, "the second press unlatches");
            p.Step(0f);
            Assert.IsFalse(p.IsDown);
        }

        [Test]
        public void Latching_CapRestsAtLatchedDepth()
        {
            var p = new PressRule(latching: true);
            p.Step(0f);
            Assert.AreEqual(0f, p.CapDepth, 1e-6f, "up at rest");
            p.Step(0.0035f);
            p.Step(0f);
            Assert.AreEqual(0.0015f, p.CapDepth, 1e-6f, "latched: rests 1.5 mm down");
            p.Step(0.001f);
            Assert.AreEqual(0.0015f, p.CapDepth, 1e-6f, "a light touch doesn't lift it");
            p.Step(0.0035f);
            p.Step(0f);
            Assert.AreEqual(0f, p.CapDepth, 1e-6f, "unlatched: back up");
        }
    }
}
