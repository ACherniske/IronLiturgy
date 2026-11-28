using IronLiturgy.Core;
using NUnit.Framework;

namespace IronLiturgy.Tests
{
    /// <summary>Stopped on a pad with boxes missing, one box arrives every 1.5 s; moving or off the pad, the timer starts again.</summary>
    public class ResupplyTests
    {
        [Test]
        public void DeliversOneBoxPerInterval_WhileStoppedOnPad()
        {
            var r = new Resupply();
            Assert.IsFalse(r.Tick(true, true, 2, 1.4f));
            Assert.IsTrue(r.Tick(true, true, 2, 0.2f));
            Assert.IsFalse(r.Tick(true, true, 1, 1.4f));
            Assert.IsTrue(r.Tick(true, true, 1, 0.2f));
        }

        [Test]
        public void Nothing_WhileMovingOrOffPad_AndTheTimerResets()
        {
            var r = new Resupply();
            Assert.IsFalse(r.Tick(true, false, 2, 10f));
            Assert.IsFalse(r.Tick(false, true, 2, 10f));
            r.Tick(true, true, 2, 1.4f);
            r.Tick(true, false, 2, 0.1f); // rolled forward: start again
            Assert.IsFalse(r.Tick(true, true, 2, 1.4f));
        }

        [Test]
        public void Stops_WhenNothingIsMissing()
        {
            Assert.IsFalse(new Resupply().Tick(true, true, 0, 100f));
        }

        [Test]
        public void LargeDt_DeliversOneBoxPerTick()
        {
            var r = new Resupply();
            Assert.IsTrue(r.Tick(true, true, 3, 100f));
            Assert.IsFalse(r.Tick(true, true, 2, 0.1f));
        }
    }
}
