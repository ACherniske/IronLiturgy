using IronLiturgy.Core;
using NUnit.Framework;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// Modern drive: the move stick's direction is judged from the pilot's view, and the legs
    /// step round by themselves to walk that way (forward, or backward for the rear half).
    /// Twist is the torso against the legs, right positive; a leg turn to the right lowers it.
    /// </summary>
    public class LegSteerTests
    {
        private static LegSteer Run(LegSteer s, Vector2 stick, ref float twist, float gear, float seconds, float dt = 0.02f)
        {
            for (float t = 0; t < seconds; t += dt)
            {
                var f = s.Update(stick, twist, gear, dt);
                twist -= f.Yaw;
            }

            return s;
        }

        [Test]
        public void CentredStick_LegsStayPut_AndNoSpeed()
        {
            var s = new LegSteer();
            var f = s.Update(Vector2.zero, 40f, 4f, 0.02f);
            Assert.AreEqual(0f, f.Yaw);
            Assert.AreEqual(0f, f.TargetSpeed);
        }

        [Test]
        public void Neutral_NoMovement_HoweverTheStickIsTilted()
        {
            var s = new LegSteer();
            float twist = 30f;
            Run(s, Vector2.up, ref twist, 0f, 1f);
            Assert.AreEqual(30f, twist, 1e-4);
        }

        [Test]
        public void Neutral_TiltedStick_StillPicksTheWayToDash()
        {
            // Review finding: back up, shift to neutral, hold the stick forward: X must dash forward.
            var s = new LegSteer();
            s.Update(Vector2.down, 0f, 2.5f, 0.02f);
            Assert.IsTrue(s.WalkingBackward);
            var f = s.Update(Vector2.up, 0f, 0f, 0.02f);
            Assert.IsFalse(s.WalkingBackward);
            Assert.AreEqual(0f, f.Yaw);
            Assert.AreEqual(0f, f.TargetSpeed);
        }

        [Test]
        public void StickForward_LegsComeRoundToTheTorso()
        {
            // Twist 60: the legs point 60 degrees left of the view.
            var s = new LegSteer();
            float twist = 60f;
            Run(s, Vector2.up, ref twist, 4f, 5f);
            Assert.AreEqual(0f, twist, 1e-3);
            Assert.IsFalse(s.WalkingBackward);
        }

        [Test]
        public void OwnerScenario_StickLeft_WithTorsoRight_HoldsTheCourse()
        {
            // The legs are already 90 degrees left of the view, so "left as I see it" is straight on.
            var s = new LegSteer();
            var f = s.Update(Vector2.left, 90f, 4f, 0.02f);
            Assert.AreEqual(0f, f.Yaw, 1e-4);
            Assert.AreEqual(4f, f.TargetSpeed, 1e-3);
        }

        [Test]
        public void OwnerScenario_AfterBackingUp_StillHoldsTheCourse()
        {
            // Backing up leaves backward mode on; a sideways stick then picks the mode the legs
            // already suit (here forward, 0 turn), not the stale one (a 180-degree turn).
            var s = new LegSteer();
            s.Update(Vector2.down, 0f, 4f, 0.02f);
            Assert.IsTrue(s.WalkingBackward);
            var f = s.Update(Vector2.left, 90f, 4f, 0.02f);
            Assert.IsFalse(s.WalkingBackward);
            Assert.AreEqual(0f, f.Yaw, 1e-4);
            Assert.AreEqual(4f, f.TargetSpeed, 1e-3);
        }

        [Test]
        public void Sideways_WithTheLegsFacingAway_WalksBackward()
        {
            // The legs point 90 degrees left of the view and the stick says right: walking
            // backward needs no turn, walking forward would need 180.
            var s = new LegSteer();
            var f = s.Update(Vector2.right, 90f, 4f, 0.02f);
            Assert.IsTrue(s.WalkingBackward);
            Assert.AreEqual(0f, f.Yaw, 1e-4);
            Assert.AreEqual(-1.5f, f.TargetSpeed, 1e-3);
        }

        [Test]
        public void StickBack_WalksBackward_WithoutTurningTheLegs()
        {
            var s = new LegSteer();
            var f = s.Update(Vector2.down, 0f, 4f, 0.02f);
            Assert.AreEqual(0f, f.Yaw, 1e-4);
            Assert.AreEqual(-1.5f, f.TargetSpeed, 1e-3);
            Assert.IsTrue(s.WalkingBackward);
        }

        [Test]
        public void HalfTilt_HalfTheGearSpeed()
        {
            var s = new LegSteer();
            Assert.AreEqual(1.25f, s.Update(new Vector2(0f, 0.5f), 0f, 2.5f, 0.02f).TargetSpeed, 1e-3);
        }

        [Test]
        public void LegsStillComingRound_SlowTheMech()
        {
            // 60 degrees still to turn: cos 60 = 0.5 of the gear's speed.
            var s = new LegSteer();
            Assert.AreEqual(2f, s.Update(Vector2.up, 60f, 4f, 1e-4f).TargetSpeed, 0.05f);
        }

        [Test]
        public void Turn_EasesIn_AndNeverExceedsTheRate()
        {
            var s = new LegSteer();
            float twist = 90f, max = 0f, first = 0f;
            for (int i = 0; i < 100; i++)
            {
                var f = s.Update(Vector2.up, twist, 4f, 0.02f);
                twist -= f.Yaw;
                if (i == 0) first = Mathf.Abs(f.Yaw) / 0.02f;
                max = Mathf.Max(max, Mathf.Abs(f.Yaw) / 0.02f);
            }

            Assert.Less(first, 5f);
            Assert.AreEqual(35f, max, 0.01f);
        }

        [Test]
        public void LargeDt_LandsOnTheWantedHeading_WithoutOvershoot()
        {
            var s = new LegSteer();
            var f = s.Update(Vector2.up, 60f, 4f, 10f);
            Assert.AreEqual(60f, f.Yaw, 1e-3);
        }

        [Test]
        public void ExactlySideways_DoesNotFlipBetweenForwardAndBackward()
        {
            var s = new LegSteer();
            s.Update(Vector2.right, 0f, 4f, 0.02f);
            Assert.IsFalse(s.WalkingBackward);
            s.Update(new Vector2(1f, -0.1f), 0f, 4f, 0.02f);   // about 96 degrees
            Assert.IsFalse(s.WalkingBackward);
            s.Update(new Vector2(1f, -0.5f), 0f, 4f, 0.02f);   // about 117 degrees
            Assert.IsTrue(s.WalkingBackward);
            s.Update(new Vector2(1f, -0.1f), 0f, 4f, 0.02f);
            Assert.IsTrue(s.WalkingBackward);
        }

        [Test]
        public void WantedHeading_NeverPutsTheTorsoPast90()
        {
            var s = new LegSteer();
            float twist = 0f;
            for (int deg = -180; deg <= 180; deg += 15)
            {
                var st = new Vector2(Mathf.Sin(deg * Mathf.Deg2Rad), Mathf.Cos(deg * Mathf.Deg2Rad));
                Run(s, st, ref twist, 4f, 8f);
                Assert.LessOrEqual(Mathf.Abs(twist), 90.001f);
            }
        }

        [Test]
        public void LettingGo_MidTurn_StopsTheLegsSmoothly()
        {
            var s = new LegSteer();
            float twist = 90f;
            Run(s, Vector2.up, ref twist, 4f, 1f);
            float at = twist;
            Run(s, Vector2.zero, ref twist, 4f, 1f);
            Assert.Less(Mathf.Abs(at - twist), 5f);   // the 0.25 s ease winds down over about 4.4 degrees
            Assert.AreEqual(0f, s.Update(Vector2.zero, twist, 4f, 0.02f).Yaw);
        }

        [Test]
        public void TurningInPlace_PlantsAFootEvery15Degrees()
        {
            // 80 degrees to turn = 5 plants.
            var s = new LegSteer();
            float twist = 80f;
            int steps = 0;
            for (int i = 0; i < 400; i++)
            {
                var f = s.Update(Vector2.up, twist, 4f, 0.02f);
                twist -= f.Yaw;
                if (f.Step != Foot.None) steps++;
            }

            Assert.AreEqual(5, steps);
        }
    }
}
