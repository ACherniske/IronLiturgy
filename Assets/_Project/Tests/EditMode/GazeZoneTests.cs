using IronLiturgy.Core;
using NUnit.Framework;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// Gaze take-over box (owner, headset 2026-11-27: "the horizontal aiming could have some more
    /// leniency"; ruled a box +-10 deg yaw by +-5 deg pitch round the stick's aim, outlined on the
    /// HUD). With <see cref="GazeLock.ZoneHalfYaw"/>/<see cref="GazeLock.ZoneHalfPitch"/> set, the
    /// gaze nudges the aim, or locks a target it rests on, anywhere inside the box, and leaves only
    /// <see cref="GazeLock.ZoneMargin"/> past its edge. Zero keeps the round cones.
    /// </summary>
    public class GazeZoneTests
    {
        static readonly Vector2 Z = Vector2.zero;

        static GazeLock Boxed() => new GazeLock { ZoneHalfYaw = 10f, ZoneHalfPitch = 5f, ZoneMargin = 2f };

        static AimState Look(GazeLock g, Vector2 gaze, Vector2 baseAim = default)
            => g.Update(baseAim, gaze, false, Z, false, 0f, 0.1f);

        [Test]
        public void TheGaze_TakesOver_AnywhereInsideTheBox()
        {
            Assert.AreEqual(AimState.Nudge, Look(Boxed(), new Vector2(9.5f, 0f)), "near the side edge");
            Assert.AreEqual(AimState.Nudge, Look(Boxed(), new Vector2(-9.5f, 0f)), "other side");
            Assert.AreEqual(AimState.Nudge, Look(Boxed(), new Vector2(0f, 4.5f)), "near the top edge");
            Assert.AreEqual(AimState.Nudge, Look(Boxed(), new Vector2(9.5f, -4.5f)), "a corner");
        }

        [Test]
        public void OutsideTheBox_TheAimStaysFree()
        {
            Assert.AreEqual(AimState.Free, Look(Boxed(), new Vector2(10.5f, 0f)), "past the side");
            Assert.AreEqual(AimState.Free, Look(Boxed(), new Vector2(0f, 5.5f)), "past the top: the box is wider than tall");
            Assert.AreEqual(AimState.Free, Look(Boxed(), new Vector2(0f, -5.5f)), "past the bottom");
        }

        [Test]
        public void TheBox_IsCentredOnTheSticksAim()
        {
            var aim = new Vector2(20f, 3f);
            Assert.AreEqual(AimState.Nudge, Look(Boxed(), new Vector2(29f, 7f), aim));
            Assert.AreEqual(AimState.Free, Look(Boxed(), new Vector2(9f, 3f), aim));
        }

        [Test]
        public void LeavingTheBox_TakesTheMarginPastItsEdge()
        {
            var g = Boxed();
            Look(g, new Vector2(9f, 0f));
            Assert.AreEqual(AimState.Nudge, Look(g, new Vector2(11.5f, 0f)), "just past the side: still nudging");
            Assert.AreEqual(AimState.Nudge, Look(g, new Vector2(11.5f, 6.5f)), "just past the corner: still nudging");
            Assert.AreEqual(AimState.Free, Look(g, new Vector2(12.5f, 0f)), "past the margin");
            Assert.AreEqual(AimState.Free, Look(g, new Vector2(11.5f, 0f)), "coming back needs the box itself");
        }

        [Test]
        public void ATarget_AnywhereInsideTheBox_Locks()
        {
            var g = Boxed();
            var t = new Vector2(8f, 3f);    // well outside the old 4 deg cone
            Assert.AreEqual(AimState.Locked, g.Update(Z, t, true, t, true, 0f, 0.1f));
        }

        [Test]
        public void ATarget_OutsideTheBox_DoesNotLock()
        {
            var g = Boxed();
            var t = new Vector2(12f, 0f);
            Assert.AreEqual(AimState.Free, g.Update(Z, t, true, t, true, 0f, 0.1f));
        }

        [Test]
        public void TheBox_WrapsRoundBehind()
        {
            Assert.AreEqual(AimState.Nudge, Look(Boxed(), new Vector2(-178f, 0f), new Vector2(178f, 0f)));
        }

        [Test]
        public void NoBox_KeepsTheRoundCones()
        {
            var g = new GazeLock();
            Assert.AreEqual(AimState.Free, Look(g, new Vector2(5f, 0f)), "outside the 4 deg cone");
            Assert.AreEqual(AimState.Nudge, Look(g, new Vector2(3f, 0f)), "inside it");
        }
    }
}
