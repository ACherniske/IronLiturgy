using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEngine;

namespace IronLiturgy.Tests.EditMode
{
    /// <summary>The synthesised cockpit sounds.</summary>
    public class MechSoundsTests
    {
        [Test]
        public void FanWhirr_LoopsWithoutAClick([Values(31, 1, 2, 3, 4, 5, 6, 7)] int seed)
        {
            // Review 2026-12-11: the tail faded toward the wrong sample, so the loop jumped at its seam every 2 s.
            AudioClip clip = MechSounds.FanWhirr(seed);   // the seam can't hang on a lucky draw
            var s = new float[clip.samples * clip.channels];
            Assert.IsTrue(clip.GetData(s, 0), "its samples");
            float mean = 0f;
            for (int k = 1; k < s.Length; k++) mean += Mathf.Abs(s[k] - s[k - 1]) / (s.Length - 1);
            float seam = Mathf.Abs(s[0] - s[s.Length - 1]);
            Assert.LessOrEqual(seam, mean * 3f, $"the seam's step ({seam:F4}) like any other in the clip (mean {mean:F4})");
            Object.DestroyImmediate(clip);
        }
    }
}
