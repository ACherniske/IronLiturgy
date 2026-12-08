using IronLiturgy.Core;
using NUnit.Framework;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The free arm's solve (settings screen plan, Task 10), with the model's numbers (KitSwingScreen: lift bar
    /// 22 cm, forearm 20 cm, the screen's hinge 5 cm over the yoke, the right grip and the face's middle in the
    /// screen's frame, lift up to 60 deg, yoke yaw -170..10, tilt 0..45). Targets come from the arm's own
    /// forward kinematics at known joints, with the eye put where those joints' face looks, so the solve has
    /// one right answer.
    /// </summary>
    public class FreeArmTests
    {
        const float L = 0.22f, F = 0.20f;
        static readonly Vector2 YawLimits = new Vector2(-170f, 10f), TiltLimits = new Vector2(0f, 45f);
        static readonly ArmJoints Stowed = new ArmJoints(180f, 0f, -180f, -90f, 0f);

        static FreeArm Arm() => new FreeArm(L, F, 60f, YawLimits, TiltLimits)
        {
            ScreenPivot = new Vector3(0f, 0.05f, 0f),
            HandleOffset = new Vector3(0.152f, 0.113f, -0.019f),
            FaceCentre = new Vector3(0f, 0.113f, -0.0195f),
        };

        // Joints across the arm's range, elbow on its side (negative), aim within the limits.
        static System.Collections.Generic.IEnumerable<ArmJoints> Grid()
        {
            for (float s = 0f; s <= 220f; s += 40f)
            for (float lift = 0f; lift <= 60f; lift += 20f)
            for (float e = -160f; e <= -20f; e += 35f)
            for (float y = -150f; y <= 0f; y += 50f)
            for (float t = 0f; t <= 40f; t += 20f)
                yield return new ArmJoints(s, lift, e, y, t);
        }

        static void AssertNear(Vector3 expected, Vector3 actual, float tol, string what) =>
            Assert.LessOrEqual(Vector3.Distance(expected, actual), tol, $"{what}: expected {expected:F4}, got {actual:F4}");

        [Test]
        public void Solve_ReachesThePoint()
        {
            var arm = Arm();
            int n = 0;
            foreach (var j in Grid())
            {
                Vector3 target = arm.GripAt(j);
                Vector3 eye = arm.CentreAt(j) + FreeArm.FaceAt(j) * 0.6f;   // where these joints' face looks
                var got = arm.Solve(target, eye, Stowed);
                AssertNear(target, arm.GripAt(got), 0.002f, $"from {j}, got {got}");
                n++;
            }

            Assert.Greater(n, 500);
        }

        [Test]
        public void Solve_OutOfReach_EdgeOfReach()
        {
            var arm = Arm();
            arm.HandleOffset = Vector3.zero;
            arm.ScreenPivot = Vector3.zero;   // the held point is the wrist: the reach is the links'

            // Far out at shoulder height: straight out, flat, toward the hand.
            var j = arm.Solve(new Vector3(1.5f, 0f, 0.8f), new Vector3(float.NaN, 0f, 0f), Stowed);
            Vector3 w = arm.WristAt(j);
            Assert.AreEqual(0f, j.Lift, 1e-3f, "flat");
            Assert.AreEqual(L + F, new Vector2(w.x, w.z).magnitude, 0.001f, "at the edge of reach");
            Assert.Less(Vector3.Angle(new Vector3(w.x, 0f, w.z), new Vector3(1.5f, 0f, 0.8f)), 0.5f, "toward the hand");

            // Far above: lifted all the way, still toward the hand.
            j = arm.Solve(new Vector3(0.1f, 2f, 0.3f), new Vector3(float.NaN, 0f, 0f), Stowed);
            w = arm.WristAt(j);
            Assert.AreEqual(60f, j.Lift, 1e-3f, "lifted to the top");
            Assert.AreEqual(L * Mathf.Sin(60f * Mathf.Deg2Rad), w.y, 0.001f, "as high as it goes");
            Assert.Less(Vector3.Angle(new Vector3(w.x, 0f, w.z), new Vector3(0.1f, 0f, 0.3f)), 0.5f, "toward the hand");

            // Below the shoulder: it doesn't droop below level.
            j = arm.Solve(new Vector3(0.2f, -0.5f, 0.1f), new Vector3(float.NaN, 0f, 0f), Stowed);
            Assert.AreEqual(0f, j.Lift, 1e-3f, "no lower than level");
        }

        [Test]
        public void Solve_ElbowAwayFromTheWall()
        {
            // The elbow always on the side the stowed and deployed poses use, away from the wall the bracket is
            // on: cross(wrist, elbow) points up.
            var arm = Arm();
            var eye = new Vector3(0.53f, 0.5f, -0.29f);
            var from = Stowed;
            for (float x = -0.4f; x <= 0.4f; x += 0.05f)
            for (float y = -0.1f; y <= 0.3f; y += 0.1f)
            for (float z = -0.4f; z <= 0.4f; z += 0.05f)
            {
                var j = arm.Solve(new Vector3(x, y, z), eye, from);
                Vector3 e = arm.ElbowAt(j), w = arm.WristAt(j);
                float side = w.z * e.x - w.x * e.z;
                Assert.GreaterOrEqual(side, -1e-6f, $"target ({x:F2}, {y:F2}, {z:F2}): {j}");
                from = j;
            }
        }

        [Test]
        public void Solve_Lift_FromHeight()
        {
            var arm = Arm();
            var eye = new Vector3(0.53f, 0.5f, -0.29f);
            float last = -1f;
            for (float y = 0.0f; y <= 0.18f; y += 0.03f)
            {
                var target = new Vector3(0.15f, y + 0.17f, 0.2f);   // the grip sits ~0.16 m over the wrist
                var j = arm.Solve(target, eye, Stowed);
                Vector3 elbow = arm.ElbowAt(j), wrist = arm.WristAt(j);
                Assert.AreEqual(elbow.y, wrist.y, 1e-4f, "the forearm stays level");
                Assert.AreEqual(L * Mathf.Sin(j.Lift * Mathf.Deg2Rad), elbow.y, 1e-4f, "the elbow on the lift's circle");
                AssertNear(target, arm.GripAt(j), 0.002f, "the grip at the hand");
                Assert.Greater(j.Lift, last, "a higher hand lifts it more");
                last = j.Lift;
            }

            Assert.Greater(last, 30f, "it does lift");
        }

        [Test]
        public void Solve_FacesTheEye_WithinLimits()
        {
            var arm = Arm();
            var target = new Vector3(0.1f, 0.2f, 0.1f);

            // In front of the face: it looks straight at the eye.
            foreach (var eye in new[] { new Vector3(0.53f, 0.5f, -0.29f), new Vector3(0.6f, 0.3f, 0.2f), new Vector3(0.7f, 0.6f, -0.1f) })
            {
                var j = arm.Solve(target, eye, Stowed);
                Assert.LessOrEqual(Vector3.Angle(FreeArm.FaceAt(j), eye - arm.CentreAt(j)), 1f, $"eye {eye}: {j}");
                AssertNear(target, arm.GripAt(j), 0.002f, "and the grip still at the hand");
            }

            // An eye the yoke can't turn to (behind, low): the joints stop at their limits.
            foreach (var eye in new[] { new Vector3(-1f, -2f, 0.1f), new Vector3(0.1f, -2f, 2f), new Vector3(0.1f, 3f, -2f) })
            {
                var j = arm.Solve(target, eye, Stowed);
                Assert.GreaterOrEqual(j.ScreenYaw, YawLimits.x - 1e-3f, $"eye {eye}: {j}");
                Assert.LessOrEqual(j.ScreenYaw, YawLimits.y + 1e-3f, $"eye {eye}: {j}");
                Assert.GreaterOrEqual(j.Tilt, TiltLimits.x - 1e-3f, $"eye {eye}: {j}");
                Assert.LessOrEqual(j.Tilt, TiltLimits.y + 1e-3f, $"eye {eye}: {j}");
            }

            // The aim turns no faster than asked.
            var slow = arm.Solve(target, new Vector3(0.53f, 0.5f, -0.29f), Stowed, 5f);
            Assert.LessOrEqual(Mathf.Abs(Mathf.DeltaAngle(Stowed.Shoulder + Stowed.Elbow + Stowed.ScreenYaw,
                slow.Shoulder + slow.Elbow + slow.ScreenYaw)), 5.01f, "yaw step capped");
            Assert.LessOrEqual(Mathf.Abs(slow.Tilt - Stowed.Tilt), 5.01f, "tilt step capped");
        }

        [Test]
        public void Solve_YokeLimit_OnTheSideItIsOn()
        {
            // An eye the yoke can't turn to: it stops at the limit it reaches turning the short way from where it
            // is, never the other one (a spin of most of a turn in one frame), even where that one is nearer the
            // eye round the circle.
            var arm = Arm();
            arm.ScreenPivot = arm.HandleOffset = arm.FaceCentre = Vector3.zero;   // the aim doesn't move the wrist
            foreach (var (from, rel, want) in new[]
                     {
                         (new ArmJoints(90f, 0f, -90f, 5f, 0f), 120f, YawLimits.y),      // nearer -170 round the circle
                         (new ArmJoints(90f, 0f, -90f, -165f, 0f), 60f, YawLimits.x),   // nearer 10 round the circle
                     })
            {
                Vector3 target = arm.WristAt(from);
                float w = (from.Shoulder + from.Elbow + rel) * Mathf.Deg2Rad;   // the yaw that would face the eye
                Vector3 eye = target + 5f * new Vector3(-Mathf.Sin(w), 0f, -Mathf.Cos(w));
                var j = arm.Solve(target, eye, from);
                Assert.AreEqual(from.Shoulder + from.Elbow, j.Shoulder + j.Elbow, 0.05f, "the rig: the forearm stays");
                Assert.AreEqual(want, j.ScreenYaw, 1e-3f, $"from {from}: {j}");
            }
        }

        [Test]
        public void Solve_NaN_ChangesNothing()
        {
            var arm = Arm();
            var from = new ArmJoints(150f, 20f, -120f, -60f, 10f);
            var eye = new Vector3(0.53f, 0.5f, -0.29f);
            foreach (var bad in new[] { new Vector3(float.NaN, 0f, 0f), new Vector3(0f, float.PositiveInfinity, 0f), new Vector3(0f, 0f, float.NegativeInfinity) })
            {
                var j = arm.Solve(bad, eye, from);
                Assert.AreEqual(from.ToString(), j.ToString(), "a lost hand changes nothing");
            }

            // A lost eye keeps the aim it had.
            var target = arm.GripAt(new ArmJoints(120f, 30f, -90f, -60f, 10f));
            var kept = arm.Solve(target, new Vector3(float.NaN, 0f, 0f), from);
            Assert.AreEqual(0f, Mathf.DeltaAngle(from.Shoulder + from.Elbow + from.ScreenYaw, kept.Shoulder + kept.Elbow + kept.ScreenYaw), 0.01f, "yaw kept");
            Assert.AreEqual(from.Tilt, kept.Tilt, 1e-3f, "tilt kept");
            AssertNear(target, arm.GripAt(kept), 0.002f, "and it still reaches");
        }
    }
}
