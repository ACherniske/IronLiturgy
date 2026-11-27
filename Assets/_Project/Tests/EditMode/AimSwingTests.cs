using IronLiturgy.Core;
using NUnit.Framework;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// Rules for swinging the arm cannon with the right stick, and twisting the torso
    /// when the arm is held against its yaw stop.
    /// </summary>
    public class AimSwingTests
    {
        private static readonly Vector2 Right = new Vector2(1, 0);

        /// <summary>A fresh swing with the arm already at its right yaw stop.</summary>
        private static AimSwing Pinned()
        {
            var s = new AimSwing();
            s.SetAim(new Vector2(20, 0));
            return s;
        }

        [Test]
        public void Arm_SwingsAtCappedSpeed()
        {
            var s = new AimSwing();
            s.Update(Right, 0f, 0.2f);
            Assert.AreEqual(9f, s.Aim.x, 1e-4);
        }

        [Test]
        public void Arm_StopsAtLimits_OnLargeDt()
        {
            var s = new AimSwing();
            s.Update(new Vector2(1, 1), 0f, 10f);
            Assert.AreEqual(20f, s.Aim.x, 1e-4);
            Assert.AreEqual(20f, s.Aim.y, 1e-4);
            s.Update(new Vector2(0, -1), 0f, 10f);
            Assert.AreEqual(-10f, s.Aim.y, 1e-4);
        }

        [Test]
        public void Deadzone_NoMotion()
        {
            var s = new AimSwing();
            s.Update(new Vector2(0.1f, -0.1f), 0f, 1f);
            Assert.AreEqual(Vector2.zero, s.Aim);
        }

        [Test]
        public void Twist_OnlyWhenArmPinned()
        {
            var s = new AimSwing();
            Assert.AreEqual(0f, s.Update(Right, 0f, 0.2f));
            Assert.IsFalse(s.YawPinned);
            Assert.AreEqual(0f, s.Twist);
        }

        [Test]
        public void Twist_EasesIn_ThenCapsAt30()
        {
            var s = Pinned();
            Assert.AreEqual(1.875f, s.Update(Right, 0f, 0.125f), 1e-4); // rate 15 after half the ease
            Assert.AreEqual(15f, s.TwistRate, 1e-4);
            s.Update(Right, 0f, 0.5f);
            Assert.AreEqual(30f, s.TwistRate, 1e-4);
        }

        [Test]
        public void Twist_WindsDown_WhenStickReleased()
        {
            var s = Pinned();
            s.Update(Right, 0f, 0.5f); // at 30
            s.Update(Vector2.zero, 0f, 0.125f);
            Assert.AreEqual(15f, s.TwistRate, 1e-4);
            s.Update(Vector2.zero, 0f, 0.125f);
            Assert.AreEqual(0f, s.TwistRate, 1e-4);
        }

        [Test]
        public void Twist_StopsAtLimit_AndWindsDown()
        {
            var s = Pinned();
            float last = 0f;
            for (int i = 0; i < 100; i++)
            {
                s.Update(Right, 0f, 0.1f);
                Assert.LessOrEqual(s.Twist, 45f);
                last = s.Twist;
            }

            Assert.AreEqual(45f, last, 1e-3);
            Assert.AreEqual(0f, s.TwistRate);
        }

        [Test]
        public void Twist_StopsAtLimit_OnLargeDt()
        {
            var s = Pinned();
            s.Update(Right, 0f, 10f);                 // one long frame hitch
            Assert.AreEqual(45f, s.Twist, 1e-4);
            s.Update(new Vector2(-1, 0), 0f, 0.016f); // unpin: no aim left at the stop
            s.SetAim(new Vector2(-20, 0));
            s.Update(new Vector2(-1, 0), 0f, 10f);
            Assert.AreEqual(-45f, s.Twist, 1e-4);
        }

        [Test]
        public void Twist_GivesWay_ToHullPivot()
        {
            var s = Pinned();
            for (int i = 0; i < 20; i++) s.Update(Right, 20f, 0.1f);
            Assert.AreEqual(15f, s.TwistRate, 1e-4); // 20 + 15 = 35
            s.Update(Right, 35f, 0.1f);
            Assert.AreEqual(0f, s.TwistRate, 1e-4);

            var t = Pinned();
            for (int i = 0; i < 10; i++) t.Update(Right, -35f, 0.1f);
            Assert.AreEqual(30f, t.TwistRate, 1e-4); // opposite ways: own cap only
        }

        [Test]
        public void Twist_NeverReversed_ByFastHullTurn()
        {
            var s = Pinned();
            s.Update(Right, 0f, 0.5f);                          // twisting right at 30
            float before = s.Twist;
            Assert.AreEqual(0f, s.Update(Right, 2800f, 0.016f)); // one snap-turn frame
            Assert.AreEqual(0f, s.TwistRate);
            Assert.AreEqual(before, s.Twist);
        }

        [Test]
        public void ReversingStick_UnpinsArmAtOnce()
        {
            var s = Pinned();
            s.Update(new Vector2(-1, 0), 0f, 0.2f);
            Assert.AreEqual(11f, s.Aim.x, 1e-4);
            Assert.IsFalse(s.YawPinned);
        }

        [Test]
        public void SetAim_ClampsToWindow()
        {
            var s = new AimSwing();
            s.SetAim(new Vector2(-50f, 50f));
            Assert.AreEqual(new Vector2(-20f, 20f), s.Aim);
        }

        /// <summary>A swing with the torso twisted to +45 and the stick let go.</summary>
        private static AimSwing TwistedRight()
        {
            var s = Pinned();
            for (int i = 0; i < 200; i++) s.Update(Right, 0f, 0.02f);
            for (int i = 0; i < 20; i++) s.Update(Vector2.zero, 0f, 0.02f);
            Assert.AreEqual(45f, s.Twist, 1e-4);
            return s;
        }

        [Test]
        public void Return_WindsTheTorsoBackToZero_AndStopsThere()
        {
            var s = TwistedRight();
            s.ReturnToCentre();
            Assert.IsTrue(s.Returning);
            for (int i = 0; i < 200; i++)
            {
                s.Update(Vector2.zero, 0f, 0.02f);
                Assert.GreaterOrEqual(s.Twist, 0f, "never overshoots past centre");
                Assert.LessOrEqual(Mathf.Abs(s.TwistRate), 30f + 1e-4f);
            }
            Assert.AreEqual(0f, s.Twist);
            Assert.AreEqual(0f, s.TwistRate);
            Assert.IsFalse(s.Returning);
        }

        [Test]
        public void Return_EasesIn_AndBrakesOntoCentre()
        {
            var s = TwistedRight();
            s.ReturnToCentre();
            s.Update(Vector2.zero, 0f, 0.02f);
            Assert.AreEqual(-2.4f, s.TwistRate, 1e-3, "ramps at 30 deg/s per 0.25 s");
            for (int i = 0; i < 200 && s.Returning; i++)
            {
                float left = s.Twist;
                s.Update(Vector2.zero, 0f, 0.02f);
                Assert.LessOrEqual(Mathf.Abs(s.TwistRate), Mathf.Sqrt(2f * 120f * left) + 1e-3f);
            }
        }

        [Test]
        public void Return_PushingIntoAStop_HandsBackToTheStick()
        {
            var s = TwistedRight();
            s.ReturnToCentre();
            for (int i = 0; i < 25; i++) s.Update(Vector2.zero, 0f, 0.02f);
            Assert.Less(s.TwistRate, 0f);
            for (int i = 0; i < 25; i++) s.Update(Right, 0f, 0.02f);
            Assert.IsFalse(s.Returning);
            Assert.Greater(s.TwistRate, 0f);
        }

        [Test]
        public void Return_GivesWay_ToHullPivotTheSameWay()
        {
            var s = TwistedRight();
            s.ReturnToCentre();
            for (int i = 0; i < 25; i++) s.Update(Vector2.zero, -35f, 0.02f);
            Assert.AreEqual(0f, s.TwistRate);
            Assert.AreEqual(45f, s.Twist, 1e-4);
        }

        /// <summary>
        /// Biggest one-frame twist-rate change a return may make at dt 0.02: the ease (120 deg/s^2,
        /// 2.4 per frame), and on the last frame onto centre the discrete brake's final step,
        /// which is at most (1 + sqrt 5) times that.
        /// </summary>
        private const float MaxBrakeStep = 3.3f * 2.4f;

        /// <summary>
        /// Runs a return with the stick let go until it lands (or <paramref name="frames"/> run out)
        /// and reports the twist range, the fastest twist rate and the biggest one-frame rate change.
        /// </summary>
        private static (float min, float max, float maxRate, float maxStep) RunReturn(
            AimSwing s, float dt, int frames, float hull = 0f)
        {
            float min = s.Twist, max = s.Twist, maxRate = 0f, maxStep = 0f;
            for (int i = 0; i < frames && s.Returning; i++)
            {
                float rateBefore = s.TwistRate;
                s.Update(Vector2.zero, hull, dt);
                min = Mathf.Min(min, s.Twist);
                max = Mathf.Max(max, s.Twist);
                maxRate = Mathf.Max(maxRate, Mathf.Abs(s.TwistRate));
                maxStep = Mathf.Max(maxStep, Mathf.Abs(s.TwistRate - rateBefore));
            }
            return (min, max, maxRate, maxStep);
        }

        [Test]
        public void Return_FromTheLeft_LandsOnZero()
        {
            var s = new AimSwing();
            s.SetAim(new Vector2(-20f, 0f));
            for (int i = 0; i < 200; i++) s.Update(-Right, 0f, 0.02f);
            for (int i = 0; i < 20; i++) s.Update(Vector2.zero, 0f, 0.02f);
            Assert.AreEqual(-45f, s.Twist, 1e-4);

            s.ReturnToCentre();
            var r = RunReturn(s, 0.02f, 300);
            Assert.LessOrEqual(r.max, 0f, "never overshoots past centre");
            Assert.AreEqual(0f, s.Twist);
            Assert.IsFalse(s.Returning);
        }

        [Test]
        public void Return_OnLongFrames_LandsOnZero_WithoutOvershoot()
        {
            foreach (float dt in new[] { 0.1f, 0.25f, 0.5f, 1f })
            {
                var s = TwistedRight();
                s.ReturnToCentre();
                var r = RunReturn(s, dt, 50);
                Assert.GreaterOrEqual(r.min, 0f, $"dt {dt}: never overshoots past centre");
                Assert.LessOrEqual(r.maxRate, 30f + 1e-4f, $"dt {dt}");
                Assert.AreEqual(0f, s.Twist, $"dt {dt}");
                Assert.IsFalse(s.Returning, $"dt {dt}");
            }
        }

        [Test]
        public void Return_WithInstantEase_LandsOnZero()
        {
            var s = new AimSwing { TwistEaseSeconds = 0f };
            s.SetAim(new Vector2(20f, 0f));
            for (int i = 0; i < 100; i++) s.Update(Right, 0f, 0.02f);
            s.Update(Vector2.zero, 0f, 0.02f);
            Assert.AreEqual(45f, s.Twist, 1e-4);

            s.ReturnToCentre();
            var r = RunReturn(s, 0.02f, 300);
            Assert.GreaterOrEqual(r.min, 0f);
            Assert.AreEqual(0f, s.Twist);
            Assert.IsFalse(s.Returning);
        }

        [Test]
        public void Return_StartedWhileTurningAway_EasesBackAndLands()
        {
            var s = Pinned();
            for (int i = 0; i < 30; i++) s.Update(Right, 0f, 0.02f);
            float start = s.Twist;
            Assert.AreEqual(30f, s.TwistRate, 1e-4);

            s.ReturnToCentre();
            var r = RunReturn(s, 0.02f, 300);
            Assert.LessOrEqual(r.max, start + 3.75f + 1e-3f, "coasts no further than the ease allows");
            Assert.LessOrEqual(r.maxStep, MaxBrakeStep, "never brakes harder than the ease");
            Assert.AreEqual(0f, s.Twist);
            Assert.IsFalse(s.Returning);
        }

        [Test]
        public void Return_CarriesOn_OnceTheHullStopsTurning()
        {
            var s = TwistedRight();
            s.ReturnToCentre();
            for (int i = 0; i < 25; i++) s.Update(Vector2.zero, -35f, 0.02f);
            Assert.AreEqual(45f, s.Twist, 1e-4);

            RunReturn(s, 0.02f, 300);
            Assert.AreEqual(0f, s.Twist);
            Assert.IsFalse(s.Returning);
        }

        [Test]
        public void Return_StartedFastNearCentre_EasesDownInsteadOfBraking()
        {
            // Torso swinging home at full rate, 3 deg from centre: too fast to stop on centre
            // (easing down from 30 deg/s at 120 deg/s^2 takes 3.75 deg).
            var s = TwistedRight();
            for (int i = 0; i < 300 && s.Twist > 3f; i++) s.Update(-Right, 0f, 0.02f);
            Assert.AreEqual(-30f, s.TwistRate, 1e-4);
            float start = s.Twist;

            s.ReturnToCentre();
            float before = s.TwistRate;
            s.Update(Vector2.zero, 0f, 0.02f);
            Assert.LessOrEqual(Mathf.Abs(s.TwistRate - before), 2.4f + 1e-3f, "the first frame eases, it does not brake");

            var r = RunReturn(s, 0.02f, 300);
            Assert.LessOrEqual(r.maxStep, MaxBrakeStep, "never brakes harder than the ease");
            Assert.Less(r.min, 0f, "swings a little past centre");
            Assert.GreaterOrEqual(r.min, start - 3.75f, "but no further than easing down takes");
            Assert.AreEqual(0f, s.Twist);
            Assert.IsFalse(s.Returning);
        }

        [Test]
        public void Return_SwingingPast_StalledByTheHull_StillLandsOnZero()
        {
            var s = TwistedRight();
            for (int i = 0; i < 300 && s.Twist > 3f; i++) s.Update(-Right, 0f, 0.02f);
            s.ReturnToCentre();
            s.Update(Vector2.zero, 0f, 0.02f);

            // The hull pivots left at the comfort cap: the torso gives way and stops short of centre.
            for (int i = 0; i < 10; i++) s.Update(Vector2.zero, -35f, 0.02f);
            Assert.AreEqual(0f, s.TwistRate);
            Assert.Greater(s.Twist, 0f);

            RunReturn(s, 0.02f, 300);
            Assert.AreEqual(0f, s.Twist, "winds home once the hull stops");
            Assert.IsFalse(s.Returning);
        }

        [Test]
        public void Return_AtCentre_DoesNothing()
        {
            var s = new AimSwing();
            s.ReturnToCentre();
            Assert.IsFalse(s.Returning);
            s.Update(Vector2.zero, 0f, 0.02f);
            Assert.AreEqual(0f, s.Twist);
        }

        [Test]
        public void Clamp_KeepsAnAimInsideTheWindow_WithoutMovingTheArm()
        {
            var s = new AimSwing();
            Assert.AreEqual(new Vector2(20f, -10f), s.Clamp(new Vector2(26f, -14f)));
            Assert.AreEqual(new Vector2(-20f, 20f), s.Clamp(new Vector2(-30f, 25f)));
            Assert.AreEqual(new Vector2(5f, 5f), s.Clamp(new Vector2(5f, 5f)));
            Assert.AreEqual(Vector2.zero, s.Aim);
        }

        [Test]
        public void Twist_BrakesOntoTheStop()
        {
            // Each frame the twist rate is no faster than the ease could still brake from.
            var s = Pinned();
            float accel = s.TwistDegreesPerSecond / s.TwistEaseSeconds;
            for (int i = 0; i < 300; i++)
            {
                float left = 45f - s.Twist;
                s.Update(Right, 0f, 0.02f);
                Assert.LessOrEqual(s.TwistRate, Mathf.Sqrt(2f * accel * left) + 1e-3f, "frame " + i);
            }
            Assert.AreEqual(45f, s.Twist, 1e-3);
        }

        [Test]
        public void ZeroDt_WithInstantEase_StaysFinite()
        {
            var s = Pinned();
            s.TwistEaseSeconds = 0f;
            s.Update(Right, 0f, 0f);                    // paused frame
            Assert.IsFalse(float.IsNaN(s.Twist));
            Assert.IsFalse(float.IsNaN(s.TwistRate));
            s.Update(Right, 0f, 0.1f);
            Assert.AreEqual(3f, s.Twist, 1e-4);
        }

        [Test]
        public void FollowLegs_KeepsTheTorsoHeading()
        {
            // The legs turn 10 right under a torso twisted 45 right: it is now 35 right of them.
            var s = TwistedRight();
            s.FollowLegs(10f, steering: true);
            Assert.AreEqual(35f, s.Twist, 1e-4);
        }

        [Test]
        public void FollowLegs_ClampsAtTheLimit()
        {
            var s = TwistedRight();
            s.FollowLegs(-10f, steering: true);
            Assert.AreEqual(45f, s.Twist, 1e-4);
            s.FollowLegs(100f, steering: true);
            Assert.AreEqual(-45f, s.Twist, 1e-4);
        }

        [Test]
        public void FollowLegs_CancelsAReturn()
        {
            var s = TwistedRight();
            s.ReturnToCentre();
            s.FollowLegs(5f, steering: true);
            Assert.IsFalse(s.Returning);
            Assert.AreEqual(40f, s.Twist, 1e-4);
        }

        [Test]
        public void FollowLegs_StandingStill_LeavesAReturnRunning()
        {
            // The drive reports a leg turn of 0 every frame the legs stand still.
            var s = TwistedRight();
            s.ReturnToCentre();
            s.FollowLegs(0f, steering: true);
            Assert.IsTrue(s.Returning);
            Assert.AreEqual(45f, s.Twist, 1e-4);
        }

        [Test]
        public void FollowLegs_WindingDown_LeavesAReturnRunning()
        {
            // B pressed just after letting go of the move stick: the legs are still easing to a
            // stop, but nobody is steering, so the return carries on and lands on centre.
            var s = TwistedRight();
            s.ReturnToCentre();
            s.FollowLegs(5f, steering: false);
            Assert.IsTrue(s.Returning);
            Assert.AreEqual(40f, s.Twist, 1e-4);
            for (int i = 0; i < 400; i++)
            {
                s.FollowLegs(i < 10 ? 0.3f : 0f, steering: false);
                s.Update(Vector2.zero, 0f, 0.02f);
            }
            Assert.AreEqual(0f, s.Twist, 1e-4);
            Assert.IsFalse(s.Returning);
        }

        [Test]
        public void Pinned_StickTwistsAtOnce()
        {
            var s = new AimSwing { YawLimit = 0f };
            s.Update(Right, 0f, 0.02f);
            Assert.Greater(s.Twist, 0f, "the torso starts turning on the first frame");
            Assert.AreEqual(0f, s.Aim.x, "the gun stays pinned to the torso");
        }

        [Test]
        public void ClampArm_AllowsTheLockAllowance_NotMore()
        {
            var s = new AimSwing { YawLimit = 0f };
            Assert.AreEqual(new Vector2(6f, 20f), s.ClampArm(new Vector2(10f, 30f)));
            Assert.AreEqual(new Vector2(-3f, -10f), s.ClampArm(new Vector2(-3f, -20f)));
            Assert.AreEqual(0f, s.Clamp(new Vector2(3f, 0f)).x, "the stick's own window stays 0");

            var wide = new AimSwing();   // the +-20 fallback window is wider than the allowance
            Assert.AreEqual(20f, wide.ClampArm(new Vector2(25f, 0f)).x);
        }

        [Test]
        public void LegDrag_AtTheStop_KeepsTheViewTurning()
        {
            const float dt = 0.02f;
            var s = new AimSwing { YawLimit = 0f, TwistLimit = 90f, LegsFollowAtStop = true };
            float lastView = 0f, maxChange = 0f;
            for (int i = 0; i < 400; i++)
            {
                float twisted = s.Update(Right, 0f, dt);
                float view = (twisted + s.LegDrag) / dt;   // the view turns by the twist plus the legs
                maxChange = Mathf.Max(maxChange, Mathf.Abs(view - lastView));
                lastView = view;
            }

            Assert.AreEqual(90f, s.Twist, 1e-4, "the torso stays on its stop");
            Assert.AreEqual(30f, lastView, 1e-3, "the legs carry the turn on at the twist rate");
            Assert.AreEqual(30f * dt, s.LegDrag, 1e-4);
            Assert.LessOrEqual(maxChange, 2.4f + 1e-3f, "no jump in the turn at the hand-over");

            // Let go: the turn winds down at the ease, carried by the legs, and stops.
            s.Update(Vector2.zero, 0f, dt);
            Assert.AreEqual((30f - 2.4f) * dt, s.LegDrag, 1e-4);
            for (int i = 0; i < 50; i++) s.Update(Vector2.zero, 0f, dt);
            Assert.AreEqual(0f, s.LegDrag);
            Assert.AreEqual(90f, s.Twist, 1e-4);
        }

        [Test]
        public void FollowLegs_AtTheStop_ReturnsWhatItCannotTakeUp()
        {
            var s = new AimSwing { TwistLimit = 90f };
            Assert.AreEqual(0f, s.FollowLegs(-88f, steering: true), 1e-4);
            Assert.AreEqual(88f, s.Twist, 1e-4);
            // 5 more degrees left: the torso can only take 2 before its stop; 3 are left over.
            Assert.AreEqual(-3f, s.FollowLegs(-5f, steering: false), 1e-4);
            Assert.AreEqual(90f, s.Twist, 1e-4);
        }

        [Test]
        public void LegsWindingDownIntoTheStop_DoNotTurnTheView()
        {
            // Review finding: the legs swing left under the torso while the aim stick pushes the
            // torso right into its stop. Letting go of the move stick near the stop leaves the legs
            // winding down; whatever the torso cannot take up must stop the legs, not turn the view.
            const float dt = 0.02f;
            var s = new AimSwing { YawLimit = 0f, TwistLimit = 90f, LegsFollowAtStop = true };
            var legs = new LegSteer();
            float root = 0f, lastRate = float.NaN, maxChange = 0f;
            bool clipped = false;
            for (int i = 0; i < 300; i++)
            {
                float view = root + s.Twist;
                Vector2 move = s.Twist < 84f && i < 200 ? Vector2.left : Vector2.zero;
                var f = legs.Update(move, s.Twist, 2.5f, dt);
                float leftOver = s.FollowLegs(f.Yaw, steering: move != Vector2.zero);
                clipped |= f.Yaw != 0f && Mathf.Abs(s.Twist) >= 90f;
                root += f.Yaw - leftOver;     // the legs turn only as far as the torso can follow
                s.Update(Right, 0f, dt);
                root += s.LegDrag;            // the torso on its stop drags the legs
                float rate = (root + s.Twist - view) / dt;
                if (!float.IsNaN(lastRate)) maxChange = Mathf.Max(maxChange, Mathf.Abs(rate - lastRate));
                lastRate = rate;
            }

            Assert.IsTrue(clipped, "the case happened: the legs were still winding down at the stop");
            Assert.AreEqual(90f, s.Twist, 1e-4);
            Assert.AreEqual(30f, lastRate, 1e-3, "the view turns on at the twist rate");
            Assert.LessOrEqual(maxChange, 2.4f + 1e-3f, "no dip in the view's turn");
        }

        [Test]
        public void LegDrag_Off_StopsAsBefore()
        {
            var s = new AimSwing { YawLimit = 0f, TwistLimit = 90f };
            for (int i = 0; i < 400; i++)
            {
                s.Update(Right, 0f, 0.02f);
                Assert.AreEqual(0f, s.LegDrag);
            }

            Assert.AreEqual(90f, s.Twist, 1e-4);
            Assert.AreEqual(0f, s.TwistRate);
        }

        [Test]
        public void InArmReach_PinnedGun_UsesTheAllowance()
        {
            var s = new AimSwing { YawLimit = 0f, ArmYawAllowance = 6f, PitchMin = -10f, PitchMax = 20f };
            Assert.IsTrue(s.InArmReach(new Vector2(5.9f, 0f)));
            Assert.IsTrue(s.InArmReach(new Vector2(-6f, 19f)));
            Assert.IsFalse(s.InArmReach(new Vector2(6.1f, 0f)));
            Assert.IsFalse(s.InArmReach(new Vector2(-7f, 0f)));
            Assert.IsFalse(s.InArmReach(new Vector2(0f, 20.5f)));
            Assert.IsFalse(s.InArmReach(new Vector2(0f, -10.5f)));
        }

        [Test]
        public void InArmReach_WideWindow_UsesTheWindow()
        {
            var s = new AimSwing { YawLimit = 20f, ArmYawAllowance = 6f };
            Assert.IsTrue(s.InArmReach(new Vector2(15f, 0f)));
            Assert.IsTrue(s.InArmReach(new Vector2(-20f, 0f)));
            Assert.IsFalse(s.InArmReach(new Vector2(21f, 0f)));
        }

        // Review R4: a new lock starts 1 deg inside the reach; a held lock keeps the full reach.

        [Test]
        public void GainReach_PinnedGun_StartsALockOneDegreeInside()
        {
            var s = new AimSwing { YawLimit = 0f, ArmYawAllowance = 6f, PitchMin = -10f, PitchMax = 20f };
            Assert.AreEqual(1f, s.LockGainMargin);
            Assert.IsTrue(s.InGainReach(new Vector2(4.9f, 0f)));
            Assert.IsTrue(s.InGainReach(new Vector2(-5f, 0f)));
            Assert.IsFalse(s.InGainReach(new Vector2(5.5f, 0f)));
            Assert.IsFalse(s.InGainReach(new Vector2(-5.5f, 0f)));
            Assert.IsTrue(s.InArmReach(new Vector2(5.5f, 0f)), "a held lock keeps the full reach");
        }

        [Test]
        public void GainReach_PitchEdges_AlsoOneDegreeInside()
        {
            var s = new AimSwing { YawLimit = 0f, ArmYawAllowance = 6f, PitchMin = -10f, PitchMax = 20f };
            Assert.IsTrue(s.InGainReach(new Vector2(0f, 18.9f)));
            Assert.IsFalse(s.InGainReach(new Vector2(0f, 19.5f)));
            Assert.IsTrue(s.InGainReach(new Vector2(0f, -8.9f)));
            Assert.IsFalse(s.InGainReach(new Vector2(0f, -9.5f)));
            Assert.IsTrue(s.InArmReach(new Vector2(0f, 19.5f)));
            Assert.IsTrue(s.InArmReach(new Vector2(0f, -9.5f)));
        }

        [Test]
        public void GainReach_WideWindow_OneDegreeInsideTheWindow()
        {
            var s = new AimSwing { YawLimit = 20f, ArmYawAllowance = 6f };
            Assert.IsTrue(s.InGainReach(new Vector2(18.9f, 0f)));
            Assert.IsFalse(s.InGainReach(new Vector2(19.5f, 0f)));
            Assert.IsTrue(s.InArmReach(new Vector2(19.5f, 0f)));
        }

        // Review R1: a broken lock leaves the gun where it was, even with the gun pinned.

        [Test]
        public void HoldAim_PinnedGun_KeepsTheYawUntilTheStickMovesIt()
        {
            var s = new AimSwing { YawLimit = 0f, ArmYawAllowance = 6f };
            s.HoldAim(new Vector2(5f, 3f));
            Assert.AreEqual(new Vector2(5f, 3f), s.Aim);
            for (int i = 0; i < 50; i++) s.Update(Vector2.zero, 0f, 0.02f);
            Assert.AreEqual(5f, s.Aim.x, 1e-4);
            Assert.AreEqual(3f, s.Aim.y, 1e-4);
            s.Update(new Vector2(0f, 1f), 0f, 0.02f);   // pitch only: the yaw stays
            Assert.AreEqual(5f, s.Aim.x, 1e-4);
            Assert.AreEqual(3.9f, s.Aim.y, 1e-4);
        }

        [Test]
        public void HeldYaw_ComesBackIn_ButNeverGoesFurtherOut()
        {
            var s = new AimSwing { YawLimit = 0f, ArmYawAllowance = 6f };
            s.HoldAim(new Vector2(5f, 0f));
            s.Update(Right, 0f, 0.02f);                  // further out: the arm is on its stop, the torso turns
            Assert.AreEqual(5f, s.Aim.x, 1e-4);
            Assert.IsTrue(s.YawPinned);
            var left = new Vector2(-1f, 0f);
            s.Update(left, 0f, 0.02f);                   // back in at the arm rate
            Assert.AreEqual(4.1f, s.Aim.x, 1e-4);
            Assert.IsFalse(s.YawPinned);
            for (int i = 0; i < 10; i++) s.Update(left, 0f, 0.02f);
            Assert.AreEqual(0f, s.Aim.x, 1e-4);          // inside the window it stops at 0 as before
            Assert.IsTrue(s.YawPinned);
        }

        [Test]
        public void HoldAim_ClampsToTheArmReach()
        {
            var s = new AimSwing { YawLimit = 0f, ArmYawAllowance = 6f, PitchMin = -10f, PitchMax = 20f };
            s.HoldAim(new Vector2(-50f, 50f));
            Assert.AreEqual(new Vector2(-6f, 20f), s.Aim);
        }
    }
}
