using IronLiturgy.Core;
using NUnit.Framework;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// Rules for nudging the aim with the head and locking onto a target by looking at it,
    /// with separate lock and release cones so a gaze on the edge never flickers.
    /// </summary>
    public class GazeLockTests
    {
        private static readonly Vector2 Z = Vector2.zero;

        [Test]
        public void Free_AimFollowsBase()
        {
            var g = new GazeLock();
            Assert.AreEqual(AimState.Free, g.Update(new Vector2(5, 0), new Vector2(30, 0), false, Z, false, 0f, 1f));
            Assert.AreEqual(new Vector2(5, 0), g.Aim);
        }

        [Test]
        public void Nudge_HeadMovesAim_InsideCone_WithHysteresis()
        {
            var g = new GazeLock();
            Assert.AreEqual(AimState.Nudge, g.Update(Z, new Vector2(3, 0), false, Z, false, 0f, 1f));
            Assert.AreEqual(new Vector2(3, 0), g.Aim);
            Assert.AreEqual(AimState.Nudge, g.Update(Z, new Vector2(5, 0), false, Z, false, 0f, 1f)); // between cones
            Assert.AreEqual(AimState.Free, g.Update(Z, new Vector2(7, 0), false, Z, false, 0f, 1f));
            Assert.AreEqual(Z, g.Aim);
        }

        [Test]
        public void Lock_NeedsTargetUnderGaze_InsideCone()
        {
            var g = new GazeLock();
            var t = new Vector2(3.5f, 0);
            Assert.AreEqual(AimState.Locked, g.Update(Z, new Vector2(3, 0), true, t, true, 0f, 1f));
            Assert.AreEqual(t, g.Aim);
            var far = new GazeLock();
            Assert.AreNotEqual(AimState.Locked, far.Update(Z, new Vector2(10, 0), true, new Vector2(10, 0), true, 0f, 1f));
        }

        [Test]
        public void Lock_DoesNotFlicker_BetweenCones()
        {
            var g = new GazeLock();
            g.Update(Z, Z, true, Z, true, 0f, 1f); // locked on (0,0)
            Assert.AreEqual(AimState.Locked, g.Update(Z, new Vector2(5, 0), true, Z, true, 0f, 1f));
            Assert.AreEqual(AimState.Locked, g.Update(Z, new Vector2(3.9f, 0), true, Z, true, 0f, 1f));
            Assert.AreNotEqual(AimState.Locked, g.Update(Z, new Vector2(6.5f, 0), true, Z, true, 0f, 1f));
        }

        [Test]
        public void Lock_BreaksOnHardStick_AndNeedsRearm()
        {
            var g = new GazeLock();
            g.Update(Z, Z, true, Z, true, 0f, 1f);
            Assert.AreNotEqual(AimState.Locked, g.Update(Z, Z, true, Z, true, 0.8f, 1f));
            Assert.AreNotEqual(AimState.Locked, g.Update(Z, Z, true, Z, true, 0.6f, 1f)); // not rearmed yet
            Assert.AreEqual(AimState.Locked, g.Update(Z, Z, true, Z, true, 0.4f, 1f));
        }

        // Added beyond the plan: a hard swing past a target must not grab it on the way out,
        // so a hard stick disarms locking even when nothing is locked yet.
        [Test]
        public void HardStick_WhileUnlocked_AlsoDisarms()
        {
            var g = new GazeLock();
            Assert.AreNotEqual(AimState.Locked, g.Update(Z, new Vector2(30, 0), false, Z, false, 0.9f, 1f));
            Assert.AreNotEqual(AimState.Locked, g.Update(Z, Z, true, Z, true, 0.6f, 1f)); // not rearmed yet
            Assert.AreEqual(AimState.Locked, g.Update(Z, Z, true, Z, true, 0.4f, 1f));
        }

        [Test]
        public void Lock_Refused_WhenTargetOutsideArmWindow()
        {
            var g = new GazeLock();
            Assert.AreNotEqual(AimState.Locked, g.Update(Z, Z, true, Z, false, 0f, 1f));
        }

        [Test]
        public void Lock_Drops_WhenTargetGone()
        {
            var g = new GazeLock();
            g.Update(Z, Z, true, Z, true, 0f, 1f);
            Assert.AreNotEqual(AimState.Locked, g.Update(Z, Z, false, Z, false, 0f, 1f));
        }

        [Test]
        public void Aim_PullsAtCappedSpeed()
        {
            var g = new GazeLock();
            var t = new Vector2(3, 0);
            g.Update(Z, t, true, t, true, 0f, 0.01f);
            Assert.AreEqual(0.9f, g.Aim.x, 1e-4);
        }

        [Test]
        public void Lock_NeedsGazeNearTarget_SoItDoesNotFlicker()
        {
            // Gaze near the stick's aim but 7 deg from the target's centre: entering would
            // drop straight back out next frame.
            var g = new GazeLock();
            var gaze = new Vector2(3, 0);
            var target = new Vector2(10, 0);
            for (int i = 0; i < 10; i++)
                Assert.AreEqual(AimState.Nudge, g.Update(Z, gaze, true, target, true, 0f, 1f / 90f), "frame " + i);
        }
    }
}
