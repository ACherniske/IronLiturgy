using IronLiturgy.Core;
using NUnit.Framework;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// Rules for turning the pilot's hand position into the throttle lever's angle.
    /// Points are in the lever pivot's local space: +Y up the handle, +Z forward.
    /// </summary>
    public class LeverArcTests
    {
        const float Eps = 1e-4f;

        // A hand point on the unit circle at the given angle (degrees) from straight up, tilted forward.
        static Vector3 HandAt(float degrees)
        {
            float r = degrees * Mathf.Deg2Rad;
            return new Vector3(0f, Mathf.Cos(r), Mathf.Sin(r));
        }

        [Test]
        public void StartsAtStopCenter()
        {
            var arc = new LeverArc(35f, 0.325f);
            Assert.AreEqual(0.325f, arc.Normalized, Eps);
            Assert.AreEqual(-12.25f, arc.Angle, Eps);
        }

        [Test]
        public void HandAngle_ForwardIsPositive_BackIsNegative()
        {
            Assert.AreEqual(0f, LeverArc.HandAngle(new Vector3(0f, 1f, 0f)), Eps);
            Assert.AreEqual(45f, LeverArc.HandAngle(new Vector3(0f, 1f, 1f)), Eps);
            Assert.AreEqual(-45f, LeverArc.HandAngle(new Vector3(0f, 1f, -1f)), Eps);
        }

        [Test]
        public void HandAngle_IgnoresSidewaysOffset()
        {
            Assert.AreEqual(45f, LeverArc.HandAngle(new Vector3(0.3f, 1f, 1f)), Eps);
        }

        [Test]
        public void HandAngle_BelowPivot_SaturatesBySide_NoWrap()
        {
            Assert.Greater(LeverArc.HandAngle(new Vector3(0f, -1f, 0.2f)), 80f);
            Assert.Less(LeverArc.HandAngle(new Vector3(0f, -1f, 0.2f)), 90.001f);
            Assert.Less(LeverArc.HandAngle(new Vector3(0f, -1f, -0.2f)), -80f);
            Assert.Greater(LeverArc.HandAngle(new Vector3(0f, -1f, -0.2f)), -90.001f);
        }

        [Test]
        public void Grab_DoesNotJumpTheLever()
        {
            var arc = new LeverArc(35f, 0.325f);
            arc.BeginGrab(HandAt(20f));       // hand well forward of the handle
            arc.Drag(HandAt(20f));
            Assert.AreEqual(0.325f, arc.Normalized, Eps);
        }

        [Test]
        public void Drag_MovesLeverByHandSwing()
        {
            var arc = new LeverArc(35f, 0.325f);
            arc.BeginGrab(HandAt(0f));
            arc.Drag(HandAt(14f));            // 14 of 70 degrees = +0.2
            Assert.AreEqual(0.525f, arc.Normalized, Eps);
            Assert.AreEqual(1.75f, arc.Angle, Eps);
        }

        [Test]
        public void Drag_ClampsAtBothEnds()
        {
            var arc = new LeverArc(35f, 0.325f);
            arc.BeginGrab(HandAt(0f));
            arc.Drag(HandAt(80f));
            Assert.AreEqual(1f, arc.Normalized, Eps);
            Assert.AreEqual(35f, arc.Angle, Eps);
            arc.Drag(HandAt(-80f));
            Assert.AreEqual(0f, arc.Normalized, Eps);
            Assert.AreEqual(-35f, arc.Angle, Eps);
        }

        [Test]
        public void Drag_BackFromClamp_ReturnsWithoutDrift()
        {
            var arc = new LeverArc(35f, 0.325f);
            arc.BeginGrab(HandAt(0f));
            arc.Drag(HandAt(80f));
            arc.Drag(HandAt(0f));
            Assert.AreEqual(0.325f, arc.Normalized, Eps);
        }

        [Test]
        public void Release_KeepsSetting_RegrabElsewhereDoesNotJump()
        {
            var arc = new LeverArc(35f, 0.325f);
            arc.BeginGrab(HandAt(0f));
            arc.Drag(HandAt(28f));            // +0.4 -> 0.725
            Assert.AreEqual(0.725f, arc.Normalized, Eps);

            arc.BeginGrab(HandAt(-10f));      // new grab, hand somewhere else
            arc.Drag(HandAt(-10f));
            Assert.AreEqual(0.725f, arc.Normalized, Eps);
        }
    }
}
