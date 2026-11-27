using IronLiturgy.Core;
using NUnit.Framework;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// Review R6: every RNG label inside the range limits is built once, so the range box costs no
    /// garbage while the measured range moves.
    /// </summary>
    public class RangeLabelsTests
    {
        [Test]
        public void Labels_ReadExactlyAsHudTextRange()
        {
            var labels = new RangeLabels();
            for (int m = (int)RangeSetting.Min; m <= (int)RangeSetting.Max; m++)
            {
                Assert.AreEqual(HudText.Range(m, RangeMode.Auto, false), labels.Get(m, RangeMode.Auto, false));
                Assert.AreEqual(HudText.Range(m, RangeMode.Manual, false), labels.Get(m, RangeMode.Manual, false));
                Assert.AreEqual(HudText.Range(m, RangeMode.Manual, true), labels.Get(m, RangeMode.Manual, true));
            }

            Assert.AreEqual("RNG 074 AUTO", labels.Get(74.4f, RangeMode.Auto, true), "Auto ignores the lase flag");
            Assert.AreEqual("RNG 075 MAN", labels.Get(74.5f, RangeMode.Manual, false), "rounds halves up, as HudText does");
        }

        [Test]
        public void Labels_AreBuiltOnce_ForTheWholeRange()
        {
            var labels = new RangeLabels();
            Assert.AreSame(labels.Get(RangeSetting.Min, RangeMode.Auto, false), labels.Get(RangeSetting.Min, RangeMode.Auto, false));
            Assert.AreSame(labels.Get(RangeSetting.Max, RangeMode.Manual, true), labels.Get(RangeSetting.Max, RangeMode.Manual, true));
            Assert.AreSame(labels.Get(74.2f, RangeMode.Manual, false), labels.Get(73.8f, RangeMode.Manual, false));
        }

        [Test]
        public void Get_InsideTheLimits_AllocatesNothing()
        {
            // GC.GetAllocatedBytesForCurrentThread reads 0 under Unity's Mono; the managed heap size
            // does move (in 4 KB-ish steps), so 20000 calls show any per-call garbage.
            var labels = new RangeLabels();
            labels.Get(80f, RangeMode.Auto, false);
            long before = System.GC.GetTotalMemory(false);
            for (int i = 0; i < 20000; i++)
            {
                labels.Get(RangeSetting.Min + (i % 136) + 0.3f, (RangeMode)(i % 2), i % 3 == 0);
            }

            Assert.AreEqual(0, System.GC.GetTotalMemory(false) - before);
        }

        [Test]
        public void OutsideTheLimits_StillReadsRight()
        {
            var labels = new RangeLabels();
            Assert.AreEqual("RNG 005 AUTO", labels.Get(5f, RangeMode.Auto, false));
            Assert.AreEqual("RNG 400 MAN", labels.Get(400f, RangeMode.Manual, false));
        }
    }
}
