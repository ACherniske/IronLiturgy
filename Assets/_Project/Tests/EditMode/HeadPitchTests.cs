using IronLiturgy.Core;
using NUnit.Framework;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// Head-led pitch (owner ruling 2026-11-27, headset): the aim stick swings yaw only, the gun's
    /// pitch follows the head inside its window and holds while the pilot looks down into the
    /// cockpit, and a flick of the stick forward or back steps the range.
    /// </summary>
    public class HeadPitchTests
    {
        static AimSwing HeadLed()
        {
            return new AimSwing { PitchFollowsHead = true };
        }

        [Test]
        public void StickForwardOrBack_DoesNotPitchTheGun()
        {
            var s = HeadLed();
            s.Update(new Vector2(0f, 1f), 0f, 1f);
            Assert.AreEqual(0f, s.Aim.y, 1e-4);
            s.Update(new Vector2(0f, -1f), 0f, 1f);
            Assert.AreEqual(0f, s.Aim.y, 1e-4);
        }

        static Vector2 Look(float pitch) => new Vector2(0f, pitch);

        /// <summary>Follows long enough to settle.</summary>
        static void Settle(AimSwing s, Vector2 gaze)
        {
            for (int i = 0; i < 100; i++) s.FollowHeadPitch(gaze, 0.1f);
        }

        [Test]
        public void Pitch_FollowsTheHeadGradually_AndSettlesOnIt()
        {
            var s = HeadLed();
            s.FollowHeadPitch(Look(10f), 0.1f);
            Assert.AreEqual(10f * (1f - Mathf.Exp(-0.1f / 0.6f)), s.Aim.y, 1e-3);   // ~1.5 deg, not 4.5
            Settle(s, Look(10f));
            Assert.AreEqual(10f, s.Aim.y, 1e-4);                                  // lands exactly on the gaze
        }

        [Test]
        public void ABigLook_IsCappedAtTheArmRate()
        {
            var s = HeadLed();
            Settle(s, Look(-10f));
            s.FollowHeadPitch(Look(20f), 0.1f);                                  // 30 deg away: ease would ask 4.6
            Assert.AreEqual(-5.5f, s.Aim.y, 1e-3);                                // 45 deg/s for 0.1 s
        }

        [Test]
        public void SmallHeadMovements_DoNotMoveTheGun()
        {
            var s = HeadLed();
            Settle(s, Look(5f));
            s.FollowHeadPitch(Look(6.5f), 1f);                                   // 1.5 deg: inside the start band
            Assert.AreEqual(5f, s.Aim.y, 1e-4);
            s.FollowHeadPitch(Look(7.5f), 1f);                                   // 2.5 deg: it follows
            Assert.Greater(s.Aim.y, 5f);
            Settle(s, Look(7.5f));
            Assert.AreEqual(7.5f, s.Aim.y, 1e-4);
        }

        [Test]
        public void LookingToTheSide_HoldsThePitch()
        {
            var s = HeadLed();
            Settle(s, Look(5f));
            Settle(s, new Vector2(40f, 15f));                                    // a side console or out the side window
            Assert.AreEqual(5f, s.Aim.y, 1e-4);
            Settle(s, new Vector2(20f, 15f));                                    // back inside 25 deg of the gun: follows
            Assert.AreEqual(15f, s.Aim.y, 1e-4);
        }

        [Test]
        public void Pitch_StaysInsideTheWindow()
        {
            var s = HeadLed();
            Settle(s, Look(40f));
            Assert.AreEqual(20f, s.Aim.y, 1e-4);
            Settle(s, Look(-12f));                                               // just below the window: the gun sits on its stop
            Assert.AreEqual(-10f, s.Aim.y, 1e-4);
        }

        [Test]
        public void LookingDownIntoTheCockpit_HoldsThePitch()
        {
            var s = HeadLed();
            Settle(s, Look(5f));
            Settle(s, Look(-30f));                                               // reading the gauges
            Assert.AreEqual(5f, s.Aim.y, 1e-4);
            Settle(s, Look(-15.5f));                                             // still past PitchMin - HeadHoldBelow (-15)
            Assert.AreEqual(5f, s.Aim.y, 1e-4);
            Settle(s, Look(-14f));                                               // back out: follows again, onto the stop
            Assert.AreEqual(-10f, s.Aim.y, 1e-4);
        }

        [Test]
        public void HeadLedOff_TheStickPitches_AndTheHeadDoesNot()
        {
            var s = new AimSwing();
            s.Update(new Vector2(0f, 1f), 0f, 0.1f);
            Assert.AreEqual(4.5f, s.Aim.y, 1e-4);
            Settle(s, Look(15f));
            Assert.AreEqual(4.5f, s.Aim.y, 1e-4);
        }

        [Test]
        public void YawStillSwings_WithTheHeadLeadingPitch()
        {
            var s = HeadLed();
            s.Update(new Vector2(1f, 1f), 0f, 0.1f);
            Assert.AreEqual(4.5f, s.Aim.x, 1e-4);
            Assert.AreEqual(0f, s.Aim.y, 1e-4);
        }

        [Test]
        public void StickStrength_CountsOnlySideToSide_WhenTheHeadLeads()
        {
            var s = HeadLed();
            Assert.AreEqual(0f, s.StickStrength(new Vector2(0f, 0.9f)), 1e-4);    // a range flick must not break a lock
            Assert.AreEqual(0.5f, s.StickStrength(new Vector2(-0.5f, 0.9f)), 1e-4);
            var old = new AimSwing();
            Assert.AreEqual(1f, old.StickStrength(new Vector2(0.8f, 0.8f)), 1e-4);
            Assert.AreEqual(0.5f, old.StickStrength(new Vector2(0.3f, 0.4f)), 1e-4);
        }

        [Test]
        public void StickFlick_StepsTheRange_OncePerFlick()
        {
            var c = new AimControls { StickFlicksRange = true };
            Assert.AreEqual(+1, c.Update(true, new Vector2(0f, 0.8f), false, false, 0f, false).RangeStep);
            Assert.AreEqual(0, c.Update(true, new Vector2(0f, 0.9f), false, false, 0f, false).RangeStep);
            c.Update(true, new Vector2(0f, 0.1f), false, false, 0f, false);    // back near centre: re-armed
            Assert.AreEqual(-1, c.Update(true, new Vector2(0f, -0.8f), false, false, 0f, false).RangeStep);
        }

        [Test]
        public void StickFlick_IgnoresASideToSideSwing()
        {
            var c = new AimControls { StickFlicksRange = true };
            Assert.AreEqual(0, c.Update(true, new Vector2(0.8f, 0.8f), false, false, 0f, false).RangeStep);
            Assert.AreEqual(0, c.Update(true, new Vector2(-1f, 0.6f), false, false, 0f, false).RangeStep);
        }

        [Test]
        public void StickFlick_ThumbstickStillSteps_AndOffMeansNoFlick()
        {
            var c = new AimControls { StickFlicksRange = true };
            Assert.AreEqual(+1, c.Update(true, Vector2.zero, false, false, 0.9f, false).RangeStep);
            var off = new AimControls();
            Assert.AreEqual(0, off.Update(true, new Vector2(0f, 0.9f), false, false, 0f, false).RangeStep);
        }
    }
}
