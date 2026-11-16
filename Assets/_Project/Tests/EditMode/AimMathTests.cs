using IronLiturgy.Core;
using NUnit.Framework;
using UnityEngine;
using static IronLiturgy.Tests.VectorAsserts;

namespace IronLiturgy.Tests
{
    /// <summary>Converting between (yaw, pitch) in degrees and a direction, and the true angle between two aims.</summary>
    public class AimMathTests
    {
        [Test]
        public void Direction_Axes()
        {
            AssertVec(new Vector3(0, 0, 1), AimMath.Direction(new Vector2(0, 0)));
            AssertVec(new Vector3(1, 0, 0), AimMath.Direction(new Vector2(90, 0)));
            AssertVec(new Vector3(0, 1, 0), AimMath.Direction(new Vector2(0, 90)));
        }

        [Test]
        public void YawPitch_RoundTrips()
        {
            var a = new Vector2(-17f, 12f);
            var b = AimMath.YawPitch(AimMath.Direction(a));
            Assert.AreEqual(a.x, b.x, 1e-3);
            Assert.AreEqual(a.y, b.y, 1e-3);
        }

        [Test]
        public void Separation_IsTrueAngle()
        {
            Assert.AreEqual(3f, AimMath.Separation(new Vector2(0, 0), new Vector2(3, 0)), 1e-3);
            Assert.AreEqual(5f, AimMath.Separation(new Vector2(0, 60), new Vector2(10, 60)), 0.05); // not 10
        }
    }
}
