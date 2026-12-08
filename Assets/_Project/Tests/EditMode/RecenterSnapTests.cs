using IronLiturgy.Core;
using NUnit.Framework;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// Spotting Meta's recenter (a hold of the Meta button) in head-relative tracking: Unity raises no
    /// event for it over Link, but the tracked head jumps in one frame to the tracking origin, facing
    /// ahead, its tilt kept. The poses are the headset check's (2026-12-07, ledger Task 4e).
    /// </summary>
    public class RecenterSnapTests
    {
        static RecenterSnap Make() => new RecenterSnap();

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        [Test]
        public void SnapToZero_Fires()
        {
            var s = Make();
            Assert.IsFalse(s.Update(true, V(0.055f, 0.059f, 0.163f), -13.8f));
            Assert.IsTrue(s.Update(true, V(0.004f, 0.010f, -0.002f), 2.0f));
        }

        [Test]
        public void SnapToZero_FromAFarPose_Fires()
        {
            var s = Make();
            Assert.IsFalse(s.Update(true, V(-0.028f, 1.394f, 0.129f), 340.5f));
            Assert.IsTrue(s.Update(true, V(0.007f, 0.038f, -0.030f), 6.5f), "yaw given 0..360 as Unity reports it");
        }

        [Test]
        public void MenuGlitchJump_LandingElsewhere_DoesNotFire()
        {
            var s = Make();
            Assert.IsFalse(s.Update(true, V(0.02f, 0.05f, -0.04f), 5f));
            Assert.IsFalse(s.Update(true, V(0.008f, 0.495f, 0.104f), 0.3f), "jumped up 0.45 m");
            Assert.IsFalse(s.Update(true, V(-0.180f, 0.473f, -0.859f), 12.3f), "jumped behind");
        }

        [Test]
        public void NormalHeadMotion_NearZero_DoesNotFire()
        {
            var s = Make();
            for (int i = 0; i <= 20; i++)
            {
                float x = -0.2f + 0.02f * i;
                float yaw = -40f + 4f * i;
                Assert.IsFalse(s.Update(true, V(x, 0.01f, 0.005f), yaw), "fired at step " + i);
            }
        }

        [Test]
        public void TwoHolds_FireTwice()
        {
            var s = Make();
            int fires = 0;
            if (s.Update(true, V(0.06f, 0.05f, 0.15f), -20f)) fires++;
            if (s.Update(true, V(0.004f, 0.010f, -0.002f), 1f)) fires++;
            for (int i = 1; i <= 30; i++)
            {
                if (s.Update(true, V(0.01f * i, 0.02f, 0.005f * i), 1.5f * i)) fires++;
            }
            if (s.Update(true, V(-0.003f, 0.02f, 0.01f), -1f)) fires++;
            Assert.AreEqual(2, fires);
        }

        [Test]
        public void SnapOnTheFirstFrameBackFromUntracked_Fires()
        {
            var s = Make();
            Assert.IsFalse(s.Update(true, V(0.1f, 0.3f, 0.2f), 30f));
            for (int i = 0; i < 20; i++)
            {
                Assert.IsFalse(s.Update(false, Vector3.zero, 0f), "untracked frames never fire");
            }
            Assert.IsTrue(s.Update(true, V(0.004f, 0.010f, -0.002f), 1f));
        }

        [Test]
        public void FirstTrackedFrame_NearZero_DoesNotFire()
        {
            var s = Make();
            Assert.IsFalse(s.Update(false, V(1f, 1f, 1f), 90f));
            Assert.IsFalse(s.Update(true, Vector3.zero, 0f), "nothing to jump from");
        }
    }
}
