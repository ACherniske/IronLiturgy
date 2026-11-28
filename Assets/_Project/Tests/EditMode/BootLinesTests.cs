using IronLiturgy.Core;
using NUnit.Framework;

namespace IronLiturgy.Tests
{
    /// <summary>The HUD boot text reveals one line per interval; a large step reveals all it covers.</summary>
    public class BootLinesTests
    {
        [Test]
        public void RevealsOneLinePerInterval()
        {
            var b = new BootLines(4, 0.35f);
            Assert.AreEqual(0, b.Visible);
            b.Start();
            Assert.AreEqual(1, b.Visible);
            Assert.IsFalse(b.Tick(0.3f));
            Assert.IsTrue(b.Tick(0.1f));
            Assert.AreEqual(2, b.Visible);
            Assert.IsFalse(b.Done);
        }

        [Test]
        public void LargeDt_ShowsAll_ThenStops()
        {
            var b = new BootLines(4, 0.35f);
            b.Start();
            Assert.IsTrue(b.Tick(100f));
            Assert.AreEqual(4, b.Visible);
            Assert.IsTrue(b.Done);
            Assert.IsFalse(b.Tick(1f));
        }
    }
}
