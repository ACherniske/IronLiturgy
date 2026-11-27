using System;
using IronLiturgy.Core;
using NUnit.Framework;
using Unity.Profiling;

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
            // The profiler's running "GC Allocated In Frame" count, read before and after inside one
            // frame. (GC.GetAllocatedBytesForCurrentThread reads 0 under Unity's Mono, and
            // GC.GetTotalMemory misses small allocations and moved with other work on full runs.)
            // The smallest of three windows: per-call garbage over 20000 calls shows in every window,
            // a stray allocation elsewhere in the Editor in one at most.
            var labels = new RangeLabels();
            labels.Get(80f, RangeMode.Auto, false);
            using (var gc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame"))
            {
                long start = gc.CurrentValue;
                var control = new byte[1024];
                Assert.GreaterOrEqual(gc.CurrentValue - start, 1024, "the counter must see a known 1 KB allocation");
                GC.KeepAlive(control);

                long least = long.MaxValue;
                for (int window = 0; window < 3; window++)
                {
                    long before = gc.CurrentValue;
                    for (int i = 0; i < 20000; i++)
                    {
                        labels.Get(RangeSetting.Min + (i % 136) + 0.3f, (RangeMode)(i % 2), i % 3 == 0);
                    }

                    least = Math.Min(least, gc.CurrentValue - before);
                }

                Assert.AreEqual(0, least, "bytes allocated by 20000 calls (least of 3 windows)");
            }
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
