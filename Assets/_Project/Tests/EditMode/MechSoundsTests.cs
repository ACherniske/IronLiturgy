using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEngine;

namespace IronLiturgy.Tests.EditMode
{
    /// <summary>The synthesised cockpit sounds.</summary>
    public class MechSoundsTests
    {
        static float[] Samples(AudioClip clip)
        {
            var s = new float[clip.samples * clip.channels];
            Assert.IsTrue(clip.GetData(s, 0), "its samples");
            return s;
        }

        [Test]
        public void LaseChirp_OpensWithARelayClick()
        {
            // Owner 2026-12-11 (weapon arm Task 3): the lase beep grittier, analog: a relay clacks in before the tone.
            AudioClip clip = MechSounds.LaseChirp();
            float[] s = Samples(clip);
            int head = clip.frequency * 6 / 1000, from = clip.frequency * 20 / 1000, to = s.Length - from;
            float click = 0f, rms = 0f;
            for (int k = 0; k < head; k++) click = Mathf.Max(click, Mathf.Abs(s[k]));
            for (int k = from; k < to; k++) rms += s[k] * s[k];
            rms = Mathf.Sqrt(rms / (to - from));
            Assert.Greater(click, rms * 2.5f, $"a click in the first 6 ms ({click:F2}) well over the tone (rms {rms:F2})");
            Assert.LessOrEqual(clip.length, 0.25f, "still a quick cue");
            Object.DestroyImmediate(clip);
        }

        [Test]
        public void LaseChirp_IsRough()
        {
            // Owner 2026-12-11: not a clean sine. A smooth 2.6 kHz tone at this level never moves 0.15 in one sample;
            // a driven, crackling one does, again and again.
            AudioClip clip = MechSounds.LaseChirp();
            float[] s = Samples(clip);
            int from = clip.frequency * 20 / 1000, jumps = 0;
            for (int k = from; k < s.Length - from; k++) if (Mathf.Abs(s[k] - s[k - 1]) > 0.15f) jumps++;
            Assert.GreaterOrEqual(jumps, 20, "jumps in the tone");
            Object.DestroyImmediate(clip);
        }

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
