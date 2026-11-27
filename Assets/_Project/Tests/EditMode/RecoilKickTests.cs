using IronLiturgy.Core;
using NUnit.Framework;

namespace IronLiturgy.Tests
{
    /// <summary>Task 11: the barrel kicks straight back on a shot and eases home over the recovery time.</summary>
    public class RecoilKickTests
    {
        [Test]
        public void AtRest_UntilKicked()
        {
            var k = new RecoilKick(0.12f, 0.3f);
            k.Tick(0.1f);
            Assert.AreEqual(0f, k.Offset);
        }

        [Test]
        public void Kick_IsFullAtOnce_ThenRecoversInTheRecoveryTime()
        {
            var k = new RecoilKick(0.12f, 0.3f);
            k.Kick();
            Assert.AreEqual(0.12f, k.Offset, 1e-6f);

            float last = k.Offset;
            for (int i = 0; i < 29; i++)
            {
                k.Tick(0.01f);
                Assert.Less(k.Offset, last, "moves home every tick");
                Assert.Greater(k.Offset, 0f, "not home before 0.3 s");
                last = k.Offset;
            }

            k.Tick(0.011f);
            Assert.AreEqual(0f, k.Offset, "home at 0.3 s");
        }

        [Test]
        public void Recovery_IsFastestAtFirst()
        {
            var k = new RecoilKick(0.12f, 0.3f);
            k.Kick();
            k.Tick(0.15f);
            Assert.Less(k.Offset, 0.06f, "past halfway home at half time");
        }

        [Test]
        public void SecondKick_MidRecovery_StartsAgainFromFull()
        {
            var k = new RecoilKick(0.12f, 0.3f);
            k.Kick();
            k.Tick(0.2f);
            k.Kick();
            Assert.AreEqual(0.12f, k.Offset, 1e-6f);
            k.Tick(0.2f);
            Assert.Greater(k.Offset, 0f, "the new recovery takes its full time");
        }

        [Test]
        public void BadTicks_AreIgnored()
        {
            var k = new RecoilKick(0.12f, 0.3f);
            k.Kick();
            k.Tick(-1f);
            k.Tick(float.NaN);
            k.Tick(0f);
            Assert.AreEqual(0.12f, k.Offset, 1e-6f);
        }
    }
}
