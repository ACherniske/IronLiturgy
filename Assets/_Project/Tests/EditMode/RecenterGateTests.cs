using IronLiturgy.Core;
using NUnit.Framework;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// When the seat recenters by itself: once the headset has reported a steady tracked pose
    /// for the settle time, and again each time tracking comes back after being lost. Over
    /// Link the first tracked pose arrives about a second after Play, so a fixed delay fires
    /// on an untracked (zero) head and does nothing.
    /// </summary>
    public class RecenterGateTests
    {
        const float Dt = 1f / 90f;

        static RecenterGate Make() => new RecenterGate(0.2f);

        static int Run(RecenterGate g, bool ready, float seconds)
        {
            int fires = 0;
            for (float t = 0f; t < seconds; t += Dt)
            {
                if (g.Update(ready, Dt)) fires++;
            }
            return fires;
        }

        [Test]
        public void NotTracked_NeverFires()
        {
            Assert.AreEqual(0, Run(Make(), false, 5f));
        }

        [Test]
        public void Tracked_FiresOnce_AfterSettle()
        {
            var g = Make();
            Assert.AreEqual(0, Run(g, true, 0.15f), "before the settle time");
            Assert.AreEqual(1, Run(g, true, 0.1f), "settle time reached");
            Assert.AreEqual(0, Run(g, true, 5f), "staying tracked never refires");
        }

        [Test]
        public void LateTracking_FiresAfterItArrives()
        {
            var g = Make();
            Assert.AreEqual(0, Run(g, false, 1f), "Link not tracking yet");
            Assert.AreEqual(1, Run(g, true, 0.5f));
        }

        [Test]
        public void TrackingRegained_FiresAgain()
        {
            var g = Make();
            Assert.AreEqual(1, Run(g, true, 0.5f));
            Assert.AreEqual(0, Run(g, false, 2f), "headset off");
            Assert.AreEqual(1, Run(g, true, 0.5f), "headset back on");
        }

        [Test]
        public void ShortFlicker_RestartsTheSettle_AndDoesNotFireEarly()
        {
            var g = Make();
            Assert.AreEqual(0, Run(g, true, 0.15f));
            Assert.AreEqual(0, Run(g, false, Dt * 1.5f), "one-frame dropout");
            Assert.AreEqual(0, Run(g, true, 0.15f), "settle restarted after the dropout");
            Assert.AreEqual(1, Run(g, true, 0.1f));
        }

        [Test]
        public void LargeDt_FiresOnce()
        {
            var g = Make();
            Assert.IsTrue(g.Update(true, 2f), "one long frame covers the settle time");
            Assert.IsFalse(g.Update(true, 2f));
        }
    }
}
