using System.Collections.Generic;
using IronLiturgy.Core;
using NUnit.Framework;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// Torso assist (owner, headset 2026-11-28: "it would be nice if at this point the body
    /// compensated and turned to help fit the aim"; ruled: toward a plate, not wherever the pilot
    /// looks). A plate the pilot looks at past the gun's lock reach (yaw window or allowance, less
    /// the gain margin) turns the torso toward it once it has stayed there
    /// <see cref="AimSwing.AssistDelay"/>, no faster than the twist rate, until the plate sits
    /// <see cref="AimSwing.AssistInset"/> inside the reach. The stick and a return to centre win.
    /// Also <see cref="GazePick"/>: a plate within 2 deg of the gaze counts though the gaze ray misses it.
    /// </summary>
    public class TwistAssistTests
    {
        const float Dt = 1f / 72f;

        // Pinned gun (stick window 0), 6 deg arm allowance, 1 deg gain margin: a lock starts within 5 deg.
        static AimSwing Swing() => new AimSwing { YawLimit = 0f, ArmYawAllowance = 6f, LockGainMargin = 1f, TwistLimit = 90f };

        // Runs the swing with a plate fixed in the world at plateYaw (hull-relative): each frame the
        // assist goal is the plate's yaw against the torso, as the controller hands it over.
        static float Run(AimSwing s, float plateYaw, float seconds, Vector2 stick = default)
        {
            float maxRate = 0f;
            for (float t = 0f; t < seconds; t += Dt)
            {
                s.SetTwistAssist(plateYaw - s.Twist);
                s.Update(stick, 0f, Dt);
                maxRate = Mathf.Max(maxRate, Mathf.Abs(s.TwistRate));
            }
            return maxRate;
        }

        [Test]
        public void APlatePastTheReach_TurnsTheTorsoTowardIt()
        {
            var s = Swing();
            Run(s, 9f, 1f);
            Assert.Greater(s.Twist, 0.5f, "turned right toward it");
            var l = Swing();
            Run(l, -9f, 1f);
            Assert.Less(l.Twist, -0.5f, "and left");
        }

        [Test]
        public void TheTorso_SettlesWithThePlateInsideTheLockReach()
        {
            var s = Swing();
            Run(s, 12f, 6f);
            float off = 12f - s.Twist;
            Assert.That(off, Is.InRange(3.8f, 5f), "the plate ends inside the 5 deg lock reach, about 1 deg in");
            Assert.AreEqual(0f, s.TwistRate, 0.05f, "and the torso has stopped");
        }

        [Test]
        public void AGlance_ShorterThanTheDelay_TurnsNothing()
        {
            var s = Swing();
            for (float t = 0f; t < 0.25f; t += Dt)
            {
                s.SetTwistAssist(9f);
                s.Update(Vector2.zero, 0f, Dt);
            }
            s.SetTwistAssist(float.NaN);
            for (float t = 0f; t < 1f; t += Dt) s.Update(Vector2.zero, 0f, Dt);
            Assert.AreEqual(0f, s.Twist, 1e-4);
        }

        [Test]
        public void APlateInsideTheReach_TurnsNothing()
        {
            var s = Swing();
            Run(s, 4.5f, 2f);
            Assert.AreEqual(0f, s.Twist, 1e-4);
        }

        [Test]
        public void TheTurn_IsNoFasterThanTheTwistRate()
        {
            var s = Swing();
            float max = Run(s, 60f, 3f);
            Assert.LessOrEqual(max, s.TwistDegreesPerSecond + 1e-3f);
            Assert.Greater(max, 0.5f * s.TwistDegreesPerSecond, "a far plate turns at a good pace");
        }

        [Test]
        public void TheStick_Wins()
        {
            var s = Swing();
            Run(s, -20f, 1f, new Vector2(1f, 0f));    // plate to the left, stick hard right
            Assert.Greater(s.Twist, 0f);
        }

        [Test]
        public void AReturnToCentre_Wins()
        {
            var s = Swing();
            Run(s, 30f, 2f);
            Assert.Greater(s.Twist, 5f);
            s.ReturnToCentre();
            Run(s, 30f, 5f);
            Assert.AreEqual(0f, s.Twist, 1e-4, "home, though the plate is still past the reach");
        }

        [Test]
        public void NoGoal_TurnsNothing()
        {
            var s = Swing();
            for (float t = 0f; t < 2f; t += Dt)
            {
                s.SetTwistAssist(float.NaN);
                s.Update(Vector2.zero, 0f, Dt);
            }
            Assert.AreEqual(0f, s.Twist);
        }

        [Test]
        public void GazePick_TakesTheNearestPlate_Within2Degrees()
        {
            var aims = new List<Vector2> { new Vector2(10f, 0f), new Vector2(1.5f, 0.5f), new Vector2(-1f, 0.2f) };
            Assert.AreEqual(2, GazePick.Nearest(new Vector2(-0.5f, 0f), aims, 2f));
            Assert.AreEqual(1, GazePick.Nearest(new Vector2(1f, 0f), aims, 2f));
            var two = new List<Vector2> { new Vector2(0.5f, 0f), new Vector2(1.8f, 0f) };
            Assert.AreEqual(0, GazePick.Nearest(Vector2.zero, two, 2f), "both within 2 deg: the nearer, not the last");
        }

        [Test]
        public void GazePick_NothingWithin2Degrees_IsNone()
        {
            var aims = new List<Vector2> { new Vector2(10f, 0f), new Vector2(0f, 2.5f) };
            Assert.AreEqual(-1, GazePick.Nearest(Vector2.zero, aims, 2f));
            Assert.AreEqual(-1, GazePick.Nearest(Vector2.zero, new List<Vector2>(), 2f));
        }
    }
}
