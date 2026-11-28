using IronLiturgy.Core;
using NUnit.Framework;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// Eased aim pull (owner, headset 2026-11-27: "the slow aim could apply to everything"): with
    /// <see cref="GazeLock.PullSeconds"/> set, the effective aim eases onto the gaze (nudge) and onto
    /// a locked target instead of snapping at the pull rate, lands exactly, and once it has caught
    /// up with the stick's aim it follows it with no lag.
    /// </summary>
    public class AimEaseTests
    {
        static readonly Vector2 Z = Vector2.zero;
        static float Ease(float dt) => 1f - Mathf.Exp(-dt / 0.6f);

        static GazeLock Eased() => new GazeLock { PullSeconds = 0.6f };

        [Test]
        public void Nudge_EasesOntoTheGaze()
        {
            var g = Eased();
            g.Update(Z, new Vector2(3f, 0f), false, Z, false, 0f, 0.1f);
            Assert.AreEqual(AimState.Nudge, g.State);
            Assert.AreEqual(3f * Ease(0.1f), g.Aim.x, 1e-3);   // ~0.46 deg, not a 3 deg snap
        }

        [Test]
        public void Lock_EasesOntoTheTarget_AndLandsExactly()
        {
            var g = Eased();
            var t = new Vector2(2f, 1f);
            g.Update(Z, t, true, t, true, 0f, 0.1f);
            Assert.AreEqual(AimState.Locked, g.State);
            Assert.AreEqual(2f * Ease(0.1f), g.Aim.x, 1e-3);
            for (int i = 0; i < 60; i++) g.Update(Z, t, true, t, true, 0f, 0.1f);
            Assert.AreEqual(t, g.Aim);
        }

        [Test]
        public void ThePull_IsStillCappedAtThePullRate()
        {
            var g = Eased();
            g.PullDegreesPerSecond = 2f;
            g.Update(Z, new Vector2(3f, 0f), false, Z, false, 0f, 0.1f);
            Assert.AreEqual(0.2f, g.Aim.x, 1e-4);
        }

        [Test]
        public void LeavingTheNudge_EasesBackToTheStickAim()
        {
            var g = Eased();
            for (int i = 0; i < 60; i++) g.Update(Z, new Vector2(3f, 0f), false, Z, false, 0f, 0.1f);
            Assert.AreEqual(3f, g.Aim.x, 1e-4);
            g.Update(Z, new Vector2(20f, 0f), false, Z, false, 0f, 0.1f);    // looked away: free
            Assert.AreEqual(AimState.Free, g.State);
            Assert.AreEqual(3f - 3f * Ease(0.1f), g.Aim.x, 1e-3);
        }

        [Test]
        public void Free_FollowsTheStickAim_WithNoLag_OnceCaughtUp()
        {
            var g = Eased();
            var away = new Vector2(30f, 0f);
            g.Update(Z, away, false, Z, false, 0f, 0.1f);
            for (int i = 1; i <= 5; i++)
            {
                var stick = new Vector2(0f, 0.5f * i);                       // head-led pitch moving the stick's aim
                g.Update(stick, away, false, Z, false, 0f, 0.1f);
                Assert.AreEqual(stick, g.Aim);
            }
        }
    }
}
