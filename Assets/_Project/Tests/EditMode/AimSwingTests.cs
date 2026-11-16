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
    }
}
