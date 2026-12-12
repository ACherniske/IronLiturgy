using System.Globalization;
using IronLiturgy.Core;
using NUnit.Framework;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// Task 13 (owner ruling): the cockpit readout written into a reused buffer must read exactly as
    /// the string CockpitHud used to build with interpolation, for every line and sign.
    /// </summary>
    public class CockpitReadoutTests
    {
        // The readout as CockpitHud built it before (the reference).
        static string Old(int speedTenths, bool modern, ThrottleStep step, int heat, int purgeSeconds,
            bool prompt, bool showAim, int tx, int ty)
        {
            var c = CultureInfo.InvariantCulture;
            string purge = purgeSeconds > 0 ? string.Format(c, "{0}s", purgeSeconds) : "READY";
            return string.Format(c, "SPD   {0,5:0.0} m/s\n", speedTenths / 10f) +
                (modern ? "" : "THR   " + HudText.Notch(step) + "\n") +
                string.Format(c, "HEAT  {0,3}%\n", heat) +
                "PURGE " + purge +
                (prompt ? "\nSET GEAR - HOLD LEFT STICK" : "") +
                (showAim ? string.Format(c, "\nAIM  {0,5:+0.00;-0.00} {1,5:+0.00;-0.00}", tx / 100f, ty / 100f) : "");
        }

        [Test]
        public void ReadsExactlyAsTheOldText()
        {
            var r = new CockpitReadout();
            int[] speeds = { 0, 5, -5, 25, -15, 123, -123, 1234 };
            int[] heats = { 0, 7, 45, 100, 1000 };
            int[] purges = { 0, 1, 12 };
            int[] tilts = { 0, 7, -5, 25, -100, 100, 99, -1 };
            var steps = new[] { ThrottleStep.Reverse, ThrottleStep.Stop, ThrottleStep.Walk, ThrottleStep.FastWalk };
            int n = 0;
            foreach (int s in speeds)
                foreach (int h in heats)
                    foreach (int p in purges)
                        for (int m = 0; m < 4; m++)
                        {
                            bool modern = m % 2 == 0, prompt = m >= 2;
                            var step = steps[(s + h + p + m) & 3];
                            int tx = tilts[(s + m) & 7], ty = tilts[(h + p) & 7];
                            foreach (bool aim in new[] { false, true })
                            {
                                string want = Old(s, modern, step, h, p, prompt, aim, tx, ty);
                                int len = r.Write(s, modern, step, h, p, prompt, aim, tx, ty);
                                Assert.AreEqual(want, r.ToString(), $"speed {s} heat {h} purge {p} modern {modern} prompt {prompt} aim {aim} {tx}/{ty}");
                                Assert.AreEqual(want.Length, len);
                                n++;
                            }
                        }

            Assert.AreEqual(8 * 5 * 3 * 4 * 2, n);
        }

        [Test]
        public void ReusesOneBuffer()
        {
            var r = new CockpitReadout();
            char[] first = r.Buffer;
            r.Write(25, true, ThrottleStep.Walk, 40, 0, false, true, 10, -10);
            r.Write(-15, false, ThrottleStep.Reverse, 99, 7, true, false, 0, 0);
            Assert.AreSame(first, r.Buffer);
        }
    }
}
