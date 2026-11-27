using IronLiturgy.Core;
using NUnit.Framework;

namespace IronLiturgy.Tests
{
    /// <summary>The test range's loop: one target index per interval, round robin, no catching up after a hitch.</summary>
    public class LoopSequenceTests
    {
        [Test]
        public void Pops_RoundRobin_AtTheInterval()
        {
            var s = new LoopSequence(3, 2f);
            Assert.AreEqual(-1, s.Tick(1f));
            Assert.AreEqual(0, s.Tick(1f));
            Assert.AreEqual(1, s.Tick(2f));
            Assert.AreEqual(2, s.Tick(2f));
            Assert.AreEqual(0, s.Tick(2f));
        }

        [Test]
        public void LargeDt_PopsAtMostOne()
        {
            var s = new LoopSequence(3, 2f);
            Assert.AreEqual(0, s.Tick(50f));
            Assert.AreEqual(-1, s.Tick(0.1f));
        }
    }
}
