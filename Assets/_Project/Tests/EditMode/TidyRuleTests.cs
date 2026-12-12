using IronLiturgy.Core;
using NUnit.Framework;

namespace IronLiturgy.Tests
{
    /// <summary>A loose box or cell goes home after 8 s, or at once if it leaves the cockpit; held or seated, never.</summary>
    public class TidyRuleTests
    {
        [Test]
        public void HeldOrSeated_NeverTidied()
        {
            Assert.IsFalse(new TidyRule().Tick(false, false, 100f));
        }

        [Test]
        public void LooseBox_ReturnsAfter8s_Once()
        {
            var t = new TidyRule();
            Assert.IsFalse(t.Tick(true, true, 7.9f));
            Assert.IsTrue(t.Tick(true, true, 0.2f));
            Assert.IsFalse(t.Tick(true, true, 0.1f));
        }

        [Test]
        public void OutsideCockpit_ReturnsAtOnce()
        {
            Assert.IsTrue(new TidyRule().Tick(true, false, 0.01f));
        }

        [Test]
        public void PickingItUp_ResetsTheTimer()
        {
            var t = new TidyRule();
            t.Tick(true, true, 7f);
            t.Tick(false, true, 0.1f);
            Assert.IsFalse(t.Tick(true, true, 7f));
        }

        [Test]
        public void LargeDt_ActsOnce()
        {
            var t = new TidyRule();
            Assert.IsTrue(t.Tick(true, true, 100f));
            Assert.IsFalse(t.Tick(true, true, 0.1f));
        }
    }
}
