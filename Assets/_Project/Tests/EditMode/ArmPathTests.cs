using System;
using System.Collections.Generic;
using IronLiturgy.Core;
using NUnit.Framework;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The settings screen's swing arm (Part B, Task 4, design D7.2): one number from 0 (stowed) to 1
    /// (deployed) poses the arm; the grabbing hand moves that number only by its motion along the path,
    /// at a capped speed; it latches near 1, both ends need a break-out pull, and let go it stays.
    /// The test arm is a plain arc: two 0.3 m links in line, the shoulder swinging 0 to 90 degrees, so
    /// the handle runs a quarter circle of radius 0.6 m in the bracket's XZ plane.
    /// </summary>
    public class ArmPathTests
    {
        const float Dt = 1f / 90f;

        static ArmPath Arc(float value = 0f)
        {
            var arm = new ArmPath(0.3f, 0.3f,
                new[] { 0f, 0.5f, 1f },
                new[] { new ArmPose(0f, 0f, 0f, 0f), new ArmPose(45f, 0f, 0f, 0f), new ArmPose(90f, 0f, 0f, 0f) });
            arm.Value = value;
            return arm;
        }

        static void Run(ArmPath arm, float seconds)
        {
            for (float t = 0f; t < seconds; t += Dt) arm.Tick(Dt);
        }

        /// <summary>Grab the handle where it is, move the hand to the path point <paramref name="to"/>, run.</summary>
        static void Pull(ArmPath arm, float to, float seconds = 1f)
        {
            arm.BeginGrab(arm.HandleAt(arm.Value));
            arm.Drag(arm.HandleAt(to));
            Run(arm, seconds);
        }

        [Test]
        public void HandleAt_ForwardKinematics()
        {
            var arc = Arc();
            AssertNear(new Vector3(0f, 0f, 0.6f), arc.HandleAt(0f));
            AssertNear(new Vector3(0.6f, 0f, 0f), arc.HandleAt(1f));
            float h = 0.6f * Mathf.Sqrt(0.5f);
            AssertNear(new Vector3(h, 0f, h), arc.HandleAt(0.5f));

            // Shoulder 90 puts the upper link on +X; elbow -90 turns the forearm back to +Z; the screen's
            // yaw 90 and tilt 90 carry the handle offset (0.5, 0, 0.5) to (0, -0.5, -0.5).
            var bent = new ArmPath(1f, 1f, new[] { 0f, 1f },
                new[] { new ArmPose(90f, -90f, 90f, 90f), new ArmPose(90f, -90f, 90f, 90f) })
            { HandleOffset = new Vector3(0.5f, 0f, 0.5f) };
            AssertNear(new Vector3(1f, -0.5f, 0.5f), bent.HandleAt(0.3f));
        }

        [Test]
        public void Pose_LerpsBetweenStops()
        {
            var arm = new ArmPath(0.3f, 0.3f, new[] { 0f, 0.5f, 1f },
                new[] { new ArmPose(0f, 0f, 0f, 0f), new ArmPose(40f, -20f, 10f, 4f), new ArmPose(100f, 0f, 30f, 0f) });
            arm.Value = 0.25f;
            var p = arm.Pose();
            Assert.AreEqual(20f, p.ShoulderYaw, 1e-4f);
            Assert.AreEqual(-10f, p.ElbowYaw, 1e-4f);
            Assert.AreEqual(5f, p.ScreenYaw, 1e-4f);
            Assert.AreEqual(2f, p.ScreenTilt, 1e-4f);
            arm.Value = 0.75f;
            p = arm.Pose();
            Assert.AreEqual(70f, p.ShoulderYaw, 1e-4f);
            Assert.AreEqual(-10f, p.ElbowYaw, 1e-4f);
            Assert.AreEqual(20f, p.ScreenYaw, 1e-4f);
            Assert.AreEqual(2f, p.ScreenTilt, 1e-4f);
            arm.Value = 1f;
            Assert.AreEqual(100f, arm.Pose().ShoulderYaw, 1e-4f);
        }

        [Test]
        public void StartsStowed()
        {
            var arm = Arc();
            Assert.AreEqual(0f, arm.Value);
            Assert.IsTrue(arm.IsStowed);
            Assert.IsFalse(arm.IsLatched);
        }

        [Test]
        public void Grab_PullAlongPath_ValueFollows()
        {
            var arm = Arc(0.5f);
            Pull(arm, 0.6f);
            Assert.AreEqual(0.6f, arm.Value, 0.005f);
            Assert.AreEqual(0.6f, arm.Goal, 0.005f);
            arm.Drag(arm.HandleAt(0.3f));
            Run(arm, 1f);
            Assert.AreEqual(0.3f, arm.Value, 0.005f, "pushed back, it follows back");
            Assert.IsFalse(arm.IsLatched);
            Assert.IsFalse(arm.IsStowed);
        }

        [Test]
        public void Grab_KeepsTheHandsOffset()
        {
            // Grabbed 5 cm off the handle: the grab itself moves nothing, and moving the hand along the
            // path moves the arm as if it had grabbed the handle dead on.
            var arm = Arc(0.5f);
            var off = new Vector3(0f, 0.05f, 0f);
            arm.BeginGrab(arm.HandleAt(0.5f) + off);
            arm.Drag(arm.HandleAt(0.5f) + off);
            Run(arm, 0.5f);
            Assert.AreEqual(0.5f, arm.Value, 0.005f);
            arm.Drag(arm.HandleAt(0.7f) + off);
            Run(arm, 1f);
            Assert.AreEqual(0.7f, arm.Value, 0.005f);
        }

        [Test]
        public void Speed_Capped()
        {
            var arm = Arc();
            arm.BeginGrab(arm.HandleAt(0f));
            arm.Drag(arm.HandleAt(1f));   // the hand jumps to the end
            arm.Tick(0.1f);
            Assert.Greater(arm.Value, 0f);
            Assert.LessOrEqual(arm.Value, 0.25f + 1e-5f);
            Run(arm, 1f);
            Assert.AreEqual(1f, arm.Value, "gets there in the end");
        }

        [Test]
        public void Latch_At097_SnapsTo1()
        {
            var arm = Arc(0.9f);
            Pull(arm, 0.96f);
            Assert.AreEqual(0.96f, arm.Value, 0.005f);
            Assert.IsFalse(arm.IsLatched, "short of the latch");
            arm.Drag(arm.HandleAt(0.975f));
            Run(arm, 0.5f);
            Assert.AreEqual(1f, arm.Value);
            Assert.IsTrue(arm.IsLatched);
            Assert.AreEqual(1f, arm.Goal);
        }

        [Test]
        public void Latched_SmallPull_Holds()
        {
            var arm = Arc(1f);
            Assert.IsTrue(arm.IsLatched);
            Pull(arm, 0.95f);   // 0.05 back, inside the 0.08 break-out
            Assert.AreEqual(1f, arm.Value);
            Assert.IsTrue(arm.IsLatched);
        }

        [Test]
        public void Latched_BreakOut_Leaves()
        {
            var arm = Arc(1f);
            Pull(arm, 0.85f);
            Assert.AreEqual(0.85f, arm.Value, 0.005f);
            Assert.IsFalse(arm.IsLatched);
        }

        [Test]
        public void Stowed_Holds_UntilBreakOut()
        {
            var arm = Arc();
            Pull(arm, 0.05f);
            Assert.AreEqual(0f, arm.Value);
            Assert.IsTrue(arm.IsStowed);
            arm.Drag(arm.HandleAt(0.15f));
            Run(arm, 1f);
            Assert.AreEqual(0.15f, arm.Value, 0.005f);
            Assert.IsFalse(arm.IsStowed);
        }

        [Test]
        public void PushedHome_Stows()
        {
            var arm = Arc(0.3f);
            Pull(arm, 0f);
            Assert.AreEqual(0f, arm.Value);
            Assert.IsTrue(arm.IsStowed);
        }

        [Test]
        public void PushedNearHome_CatchStows()
        {
            var arm = Arc(0.3f);
            Pull(arm, 0.05f);
            Assert.AreEqual(0.05f, arm.Value, 0.005f, "short of the catch, it stays");
            Assert.IsFalse(arm.IsStowed);
            arm.Drag(arm.HandleAt(0.02f));
            Run(arm, 0.5f);
            Assert.AreEqual(0f, arm.Value, "inside the catch, it goes flush");
            Assert.IsTrue(arm.IsStowed);
            Assert.AreEqual(0f, arm.Goal);
        }

        [Test]
        public void LetGo_MidWay_Stays()
        {
            var arm = Arc(0.5f);
            Pull(arm, 0.6f);
            float v = arm.Value;
            arm.EndGrab();
            Run(arm, 1f);
            Assert.AreEqual(v, arm.Value);
            Assert.AreEqual(v, arm.Goal);
        }

        [Test]
        public void LetGo_WhileMoving_StopsWhereItIs()
        {
            var arm = Arc(0.2f);
            arm.BeginGrab(arm.HandleAt(0.2f));
            arm.Drag(arm.HandleAt(0.8f));
            arm.Tick(0.1f);   // part way: 0.45
            float v = arm.Value;
            arm.EndGrab();
            Run(arm, 1f);
            Assert.AreEqual(v, arm.Value);
            Assert.Less(arm.Value, 0.8f);
        }

        [Test]
        public void Drag_NotGrabbed_ChangesNothing()
        {
            var arm = Arc(0.5f);
            arm.Drag(arm.HandleAt(0.9f));
            Run(arm, 1f);
            Assert.AreEqual(0.5f, arm.Value);
        }

        [Test]
        public void Arm_NaNHand_ChangesNothing()
        {
            var arm = Arc(0.5f);
            arm.BeginGrab(arm.HandleAt(0.5f));
            arm.Drag(arm.HandleAt(0.6f));
            float goal = arm.Goal;
            arm.Drag(new Vector3(float.NaN, 0f, 0f));
            arm.Drag(new Vector3(0f, float.PositiveInfinity, 0f));
            Assert.AreEqual(goal, arm.Goal);
            Run(arm, 1f);
            Assert.AreEqual(0.6f, arm.Value, 0.005f);
            Assert.IsFalse(float.IsNaN(arm.Value));

            var fresh = Arc(0.5f);
            fresh.BeginGrab(new Vector3(float.NaN, 0f, 0f));   // a lost hand cannot start a grab
            fresh.Drag(fresh.HandleAt(0.9f));
            Run(fresh, 1f);
            Assert.AreEqual(0.5f, fresh.Value);
        }

        [Test]
        public void ZeroDt_ChangesNothing()
        {
            var arm = Arc(0.5f);
            arm.BeginGrab(arm.HandleAt(0.5f));
            arm.Drag(arm.HandleAt(0.9f));
            arm.Tick(0f);
            arm.Tick(-0.1f);
            arm.Tick(float.NaN);
            Assert.AreEqual(0.5f, arm.Value);
        }

        [Test]
        public void HandOffPath_UsesMotionAlongPath()
        {
            var arm = Arc(0.5f);
            var handle = arm.HandleAt(0.5f);
            arm.BeginGrab(handle);
            arm.Drag(handle + new Vector3(0f, 0.2f, 0f));   // straight up, out of the arc's plane
            Run(arm, 1f);
            Assert.AreEqual(0.5f, arm.Value, 0.005f);
            arm.Drag(handle * 1.5f);                         // straight out from the shoulder
            Run(arm, 1f);
            Assert.AreEqual(0.5f, arm.Value, 0.005f);
            arm.Drag(arm.HandleAt(0.7f) * 1.5f + new Vector3(0f, 0.2f, 0f));   // off the path, but along it too
            Run(arm, 1f);
            Assert.AreEqual(0.7f, arm.Value, 0.01f);
        }

        [Test]
        public void Value_SetClampsAndSetsTheEnds()
        {
            var arm = Arc(2f);
            Assert.AreEqual(1f, arm.Value);
            Assert.IsTrue(arm.IsLatched);
            arm.Value = -1f;
            Assert.AreEqual(0f, arm.Value);
            Assert.IsTrue(arm.IsStowed);
            Assert.IsFalse(arm.IsLatched);
            arm.Value = 0.4f;
            Assert.AreEqual(0.4f, arm.Goal);
            Assert.IsFalse(arm.IsStowed);
        }

        // ---- Phase D (design 13): the lift, the return assist and the trip home ----------------------------

        [Test]
        public void HandleAt_Lift_RaisesTheFore()
        {
            var flat = new ArmPath(0.22f, 0.2f, new[] { 0f, 1f }, new[] { new ArmPose(0f, 0f, 0f, 0f), new ArmPose(0f, 0f, 0f, 0f) });
            var up = new ArmPath(0.22f, 0.2f, new[] { 0f, 1f }, new[] { new ArmPose(0f, 0f, 0f, 0f, 0f), new ArmPose(0f, 60f, 0f, 0f, 0f) });
            Vector3 d = up.HandleAt(1f) - flat.HandleAt(1f);
            Assert.AreEqual(0.22f * Mathf.Sin(60f * Mathf.Deg2Rad), d.y, 1e-4f, "the parallelogram lifts the elbow on its circle");
            Assert.AreEqual(0.22f * (Mathf.Cos(60f * Mathf.Deg2Rad) - 1f), d.z, 1e-4f, "and its reach shrinks as cos");
            Assert.AreEqual(0f, d.x, 1e-5f);
            Assert.AreEqual(30f, up.PoseAt(0.5f).Lift, 1e-4f, "the lift runs in a line between stops");
        }

        [Test]
        public void HandleAt_ScreenPivot_IsOnTheForearmsEnd()
        {
            var arm = Arc();
            Vector3 before = arm.HandleAt(1f);
            arm.ScreenPivot = new Vector3(0f, 0.05f, 0f);
            Assert.AreEqual(0.05f, (arm.HandleAt(1f) - before).y, 1e-5f, "the screen's hinge over the yoke");
        }

        [Test]
        public void LetGo_UnderHomeAt_GoesHome_Stowed()
        {
            var arm = Arc();
            Pull(arm, 0.12f);
            Assert.AreEqual(0.12f, arm.Value, 0.01f, "pulled out a little");
            arm.EndGrab();
            Run(arm, 1f);
            Assert.IsTrue(arm.IsStowed, "let go near home, it goes home");
            Assert.AreEqual(0f, arm.Value);
        }

        [Test]
        public void LetGo_PastHomeAt_Stays()
        {
            var arm = Arc();
            Pull(arm, 0.2f);
            float v = arm.Value;
            arm.EndGrab();
            Run(arm, 1f);
            Assert.AreEqual(v, arm.Value, 1e-6f, "past the return assist it stays where let go");
        }

        [Test]
        public void SendHome_OneSecondEndToEnd_ThenStowed()
        {
            var arm = Arc(1f);
            arm.SendHome();
            Assert.IsTrue(arm.IsHoming);
            Run(arm, 0.5f);
            Assert.AreEqual(0.5f, arm.Value, 0.03f, "half way in half a second");
            Assert.IsTrue(arm.IsHoming);
            Run(arm, 0.6f);
            Assert.IsTrue(arm.IsStowed, "home in a second");
            Assert.IsFalse(arm.IsHoming, "the trip is over");
        }

        [Test]
        public void SendHome_WhileGrabbed_Ignored()
        {
            var arm = Arc(1f);
            arm.BeginGrab(arm.HandleAt(1f));
            arm.SendHome();
            Assert.IsFalse(arm.IsHoming);
            Run(arm, 1f);
            Assert.AreEqual(1f, arm.Value, "a held arm stays under the hand");
        }

        [Test]
        public void Stop_MidTrip_StaysWhereItIs()
        {
            var arm = Arc(1f);
            arm.SendHome();
            Run(arm, 0.3f);
            float v = arm.Value;
            arm.Stop();
            Assert.IsFalse(arm.IsHoming);
            Run(arm, 1f);
            Assert.AreEqual(v, arm.Value, 1e-6f, "stopped, it stays");
            Assert.Greater(v, 0.5f, "stopped part way");
        }

        [Test]
        public void Grab_MidTrip_TakesItOver()
        {
            var arm = Arc(1f);
            arm.SendHome();
            Run(arm, 0.3f);
            float v = arm.Value;
            arm.BeginGrab(arm.HandleAt(v));
            Assert.IsFalse(arm.IsHoming, "a hand takes it from the trip home");
            Run(arm, 0.5f);
            Assert.AreEqual(v, arm.Value, 1e-3f, "a still hand holds it there");
        }

        // ---- Task 18a (overhead design 7): the drop and the trip out ---------------------------------------

        static ArmPath Dropping(float value = 0f)
        {
            // The hatch mount's shape: drop to 0.6 by 0.30, all of it by 0.55; the tilt turns from 0.30 on.
            var arm = new ArmPath(0f, 0f, new[] { 0f, 0.30f, 0.55f, 1f }, new[]
            {
                new ArmPose(0f, 0f, 0f, 0f, 90f, 0f),
                new ArmPose(0f, 0f, 0f, 0f, 90f, 0.075f),
                new ArmPose(0f, 0f, 0f, 0f, 45f, 0.125f),
                new ArmPose(0f, 0f, 0f, 0f, -37f, 0.125f),
            }) { HandleOffset = new Vector3(0f, -0.12f, 0f) };
            arm.Value = value;
            return arm;
        }

        [Test]
        public void HandleAt_Drop_LowersTheHandle()
        {
            var still = new ArmPath(0.22f, 0.2f, new[] { 0f, 1f }, new[] { new ArmPose(30f, 20f, 10f, 5f, 15f, 0f), new ArmPose(30f, 20f, 10f, 5f, 15f, 0f) });
            var down = new ArmPath(0.22f, 0.2f, new[] { 0f, 1f }, new[] { new ArmPose(30f, 20f, 10f, 5f, 15f, 0f), new ArmPose(30f, 20f, 10f, 5f, 15f, 0.125f) });
            Vector3 d = down.HandleAt(1f) - still.HandleAt(1f);
            Assert.AreEqual(-0.125f, d.y, 1e-3f, "the whole arm slides down by the drop");
            Assert.AreEqual(0f, d.x, 1e-5f);
            Assert.AreEqual(0f, d.z, 1e-5f);
        }

        [Test]
        public void PoseAt_Drop_LerpsBetweenStops()
        {
            var arm = Dropping();
            Assert.AreEqual(0.0375f, arm.PoseAt(0.15f).Drop, 1e-5f, "half way to the first stop");
            Assert.AreEqual(0.1f, arm.PoseAt(0.425f).Drop, 1e-5f, "half way between the stops");
            Assert.AreEqual(0.125f, arm.PoseAt(0.8f).Drop, 1e-5f, "all of it past 0.55");
            Assert.AreEqual(0f, new ArmPose(1f, 2f, 3f, 4f).Drop, "the old constructors drop nothing");
            Assert.AreEqual(0f, new ArmPose(1f, 2f, 3f, 4f, 5f).Drop);
        }

        [Test]
        public void SendOut_OneSecondEndToEnd_ThenLatched()
        {
            var arm = Dropping();
            arm.SendOut();
            Assert.IsTrue(arm.IsSendingOut);
            Run(arm, 0.5f);
            Assert.AreEqual(0.5f, arm.Value, 0.03f, "half way in half a second");
            Assert.IsFalse(arm.IsLatched);
            Run(arm, 0.6f);
            Assert.IsTrue(arm.IsLatched, "out in a second");
            Assert.IsFalse(arm.IsSendingOut, "the trip is over");
        }

        [Test]
        public void SendOut_WhileGrabbed_Ignored()
        {
            var arm = Dropping();
            arm.BeginGrab(arm.HandleAt(0f));
            arm.SendOut();
            Assert.IsFalse(arm.IsSendingOut);
            Run(arm, 1f);
            Assert.AreEqual(0f, arm.Value, "a held arm stays under the hand");
            var latched = Dropping(1f);
            latched.SendOut();
            Assert.IsFalse(latched.IsSendingOut, "already out");
        }

        [Test]
        public void Grab_DuringSendOut_HoldsWhereItIs()
        {
            var arm = Dropping();
            arm.SendOut();
            Run(arm, 0.4f);
            float v = arm.Value;
            arm.BeginGrab(arm.HandleAt(v));
            Assert.IsFalse(arm.IsSendingOut, "a hand takes it from the trip");
            Run(arm, 0.5f);
            Assert.AreEqual(v, arm.Value, 1e-3f, "a still hand holds it there");
        }

        [Test]
        public void Stop_EndsTheTripOut()
        {
            var arm = Dropping();
            arm.SendOut();
            Run(arm, 0.3f);
            float v = arm.Value;
            arm.Stop();
            Assert.IsFalse(arm.IsSendingOut);
            Run(arm, 1f);
            Assert.AreEqual(v, arm.Value, 1e-6f, "stopped, it stays");
        }

        [Test]
        public void SendHome_DuringSendOut_TurnsBack()
        {
            var arm = Dropping();
            arm.SendOut();
            Run(arm, 0.4f);
            arm.SendHome();
            Assert.IsFalse(arm.IsSendingOut);
            Assert.IsTrue(arm.IsHoming);
            Run(arm, 0.6f);
            Assert.IsTrue(arm.IsStowed, "home from where it turned");
            Assert.IsFalse(arm.IsLatched);
        }

        // ---- Headset check (owner, 2026-12-08): "It should follow its set path on a pull straight down" ----

        // A hand pulled straight down from the grip, a step a frame, then let go; the arm's value at each step.
        static List<float> PullStraight(ArmPath arm, float from, float metres, float step = 0.004f)
        {
            var seen = new List<float>();
            Vector3 start = arm.HandleAt(from);
            arm.BeginGrab(start);
            int n = Mathf.CeilToInt(Mathf.Abs(metres) / step);
            for (int k = 1; k <= n + 30; k++)
            {
                float d = Mathf.Min(k, n) * step * Mathf.Sign(metres);
                arm.Drag(start + Vector3.down * d);
                arm.Tick(Dt);
                seen.Add(arm.Value);
            }
            arm.EndGrab();
            Run(arm, 0.5f);
            return seen;
        }

        [Test]
        public void PullDown_StraightDown_LatchesOnTheSetPath()
        {
            var arm = Dropping();
            arm.PullDown = true;
            PullStraight(arm, 0f, 0.50f);
            Assert.IsTrue(arm.IsLatched, $"a straight pull runs the whole path (value {arm.Value:F3})");
        }

        [Test]
        public void PullDown_StraightDown_TheBarStaysWithTheHandThroughTheDrop()
        {
            var arm = Dropping();
            arm.PullDown = true;
            Vector3 start = arm.HandleAt(0f);
            arm.BeginGrab(start);
            for (int k = 1; k <= 18; k++)   // 7 cm down: inside the first stop's straight drop
            {
                arm.Drag(start + Vector3.down * (k * 0.004f));
                Run(arm, 0.1f);
            }
            float handY = start.y - 18 * 0.004f;
            Assert.AreEqual(handY, arm.HandleAt(arm.Value).y, 0.004f, "the bar comes down with the hand");
        }

        [Test]
        public void PullDown_StraightUpFromLatched_Stows()
        {
            var arm = Dropping(1f);
            arm.PullDown = true;
            PullStraight(arm, 1f, -0.50f);
            Assert.IsTrue(arm.IsStowed, $"a straight push up runs it home (value {arm.Value:F3})");
        }

        [Test]
        public void PullDown_HandFollowingThePath_StillLatches()
        {
            var arm = Dropping();
            arm.PullDown = true;
            arm.BeginGrab(arm.HandleAt(0f));
            for (int k = 1; k <= 100; k++)
            {
                arm.Drag(arm.HandleAt(k / 100f));
                arm.Tick(Dt);
            }
            Run(arm, 0.3f);
            Assert.IsTrue(arm.IsLatched, "a hand that rides the bar the whole way latches it");
        }

        [Test]
        public void PullDown_Off_TheOldNearestPoint_StopsShort()
        {
            var arm = Dropping();   // the swing arm's own rule: the path point nearest the hand
            PullStraight(arm, 0f, 0.50f);
            Assert.IsFalse(arm.IsLatched, "without the hatch's pull a straight-down hand stops where the path swings away");
        }

        [Test]
        public void BadPath_Throws()
        {
            var pose = new ArmPose(0f, 0f, 0f, 0f);
            Assert.Throws<ArgumentException>(() => new ArmPath(0.3f, 0.3f, new[] { 0f, 1f }, new[] { pose }));
            Assert.Throws<ArgumentException>(() => new ArmPath(0.3f, 0.3f, new float[0], new ArmPose[0]));
            Assert.Throws<ArgumentException>(() => new ArmPath(0.3f, 0.3f, new[] { 0.6f, 0.4f }, new[] { pose, pose }));
        }

        static void AssertNear(Vector3 expected, Vector3 actual, float tol = 1e-4f)
        {
            Assert.Less((expected - actual).magnitude, tol, $"expected {expected}, got {actual}");
        }
    }
}
