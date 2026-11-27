using IronLiturgy.Core;
using NUnit.Framework;

namespace IronLiturgy.Tests
{
    /// <summary>Task 11: a HUD box blinks for half a second (a dry trigger pull), then shows steadily.</summary>
    public class HudFlashTests
    {
        [Test]
        public void Idle_IsShownSteadily()
        {
            var f = new HudFlash(0.5f, 0.1f);
            Assert.IsFalse(f.Active);
            Assert.IsTrue(f.Visible);
        }

        [Test]
        public void Trigger_BlinksOffAndOnEveryPeriod()
        {
            var f = new HudFlash(0.5f, 0.1f);
            f.Trigger();
            Assert.IsTrue(f.Active);
            Assert.IsFalse(f.Visible, "goes dark first, so the change is seen");
            f.Tick(0.15f);
            Assert.IsTrue(f.Visible);
            f.Tick(0.1f);
            Assert.IsFalse(f.Visible);
        }

        [Test]
        public void EndsShown_AfterItsTime()
        {
            var f = new HudFlash(0.5f, 0.1f);
            f.Trigger();
            f.Tick(0.49f);
            Assert.IsTrue(f.Active);
            f.Tick(0.02f);
            Assert.IsFalse(f.Active);
            Assert.IsTrue(f.Visible);
        }

        [Test]
        public void Retrigger_StartsAgain()
        {
            var f = new HudFlash(0.5f, 0.1f);
            f.Trigger();
            f.Tick(0.45f);
            f.Trigger();
            f.Tick(0.25f);   // the third phase (dark) of the new blink
            Assert.IsTrue(f.Active);
            Assert.IsFalse(f.Visible);
        }

        [Test]
        public void BadTicks_AreIgnored()
        {
            var f = new HudFlash(0.5f, 0.1f);
            f.Trigger();
            f.Tick(float.NaN);
            f.Tick(-1f);
            Assert.IsTrue(f.Active);
            Assert.IsFalse(f.Visible);
        }
    }
}
