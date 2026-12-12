using IronLiturgy.Core;
using NUnit.Framework;
using UnityEngine;
using static IronLiturgy.Tests.VectorAsserts;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// Where the guns aim so their lines cross at the set range, and how far a shell
    /// passes to the side when the target is nearer or farther than that range.
    /// </summary>
    public class ConvergenceTests
    {
        [Test]
        public void AimPoint_StraightAhead()
        {
            AssertVec(new Vector3(0, 3.2f, 50f), Convergence.AimPoint(new Vector3(0, 3.2f, 0), Vector2.zero, 50f));
        }

        [Test]
        public void ArmDirection_ToesInTowardTheAimLine()
        {
            var d = Convergence.ArmDirection(new Vector3(1, 0, 0), new Vector3(0, 0, 50));
            Assert.AreEqual(-1.1458f, AimMath.YawPitch(d).x, 1e-3);   // atan(1/50)
            Assert.AreEqual(1f, d.magnitude, 1e-5);
        }

        [Test]
        public void Miss_ZeroAtSetRange()
        {
            Assert.AreEqual(0f, Convergence.MissOffset(1f, 50f, 50f), 1e-5);
        }

        [Test]
        public void Miss_CrossesOver_BeyondSetRange()
        {
            Assert.AreEqual(-1f, Convergence.MissOffset(1f, 50f, 100f), 1e-5);
        }

        [Test]
        public void Miss_StaysOnGunSide_Inside()
        {
            Assert.AreEqual(0.5f, Convergence.MissOffset(1f, 50f, 25f), 1e-5);
        }

        [Test]
        public void Miss_MatchesArmLine()
        {
            // The formula agrees with the geometry.
            var d = Convergence.ArmDirection(new Vector3(1, 0, 0), new Vector3(0, 0, 50));
            float xAt100 = 1f + d.x / d.z * 100f;
            Assert.AreEqual(Convergence.MissOffset(1f, 50f, 100f), xAt100, 1e-4);
        }
    }
}
