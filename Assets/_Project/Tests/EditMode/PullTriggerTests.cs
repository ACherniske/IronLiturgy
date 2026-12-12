using IronLiturgy.Core;
using NUnit.Framework;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The whole purge pull: the ring's slide plus its one-shot trigger. It fires once when
    /// pulled most of the way, never again while held down, and only re-arms once the ring
    /// has sprung most of the way back up. Hand heights are local Y in the mount.
    /// </summary>
    public class PullTriggerTests
    {
        const float Dt = 1f / 72f;

        static PullTrigger Make() => new PullTrigger(0.15f, 0.6f, 0.85f, 0.2f);

        [Test]
        public void ShortPull_BelowFireLevel_DoesNotFire()
        {
            var p = Make();
            p.BeginGrab(0f);
            Assert.IsFalse(p.Update(true, -0.12f, Dt));        // 0.80 of travel
        }

        [Test]
        public void FullPull_FiresOnce_HoldingDoesNotRefire()
        {
            var p = Make();
            p.BeginGrab(0f);
            Assert.IsTrue(p.Update(true, -0.15f, Dt));
            for (int i = 0; i < 72; i++)
            {
                Assert.IsFalse(p.Update(true, -0.15f - 0.001f * i, Dt), "held at the bottom");
            }
        }

        [Test]
        public void ReleasedAndSprungBack_CanFireAgain()
        {
            var p = Make();
            p.BeginGrab(0f);
            p.Update(true, -0.15f, Dt);
            for (int i = 0; i < 30; i++) Assert.IsFalse(p.Update(false, 0f, Dt), "springing back up");
            Assert.AreEqual(0f, p.Pull01, 1e-4);
            p.BeginGrab(0f);
            Assert.IsTrue(p.Update(true, -0.15f, Dt));
        }

        [Test]
        public void RegrabbedBeforeRearm_DoesNotFireAgain()
        {
            var p = Make();
            p.BeginGrab(0f);
            p.Update(true, -0.15f, Dt);
            p.Update(false, 0f, 0.1f);                         // springs back to 0.09 m = 0.6 of travel
            Assert.Greater(p.Pull01, 0.2f);
            p.BeginGrab(0f);
            Assert.IsFalse(p.Update(true, -0.06f, Dt), "pulled back to the bottom without re-arming");
            Assert.AreEqual(1f, p.Pull01, 1e-4);
        }
    }
}
