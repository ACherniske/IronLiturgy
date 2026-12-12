using NUnit.Framework;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>Vector checks shared by the EditMode tests.</summary>
    internal static class VectorAsserts
    {
        /// <summary>Each component of <paramref name="actual"/> within 1e-4 of <paramref name="expected"/>.</summary>
        public static void AssertVec(Vector3 expected, Vector3 actual)
        {
            Assert.AreEqual(expected.x, actual.x, 1e-4, "x of " + actual.ToString("F5"));
            Assert.AreEqual(expected.y, actual.y, 1e-4, "y of " + actual.ToString("F5"));
            Assert.AreEqual(expected.z, actual.z, 1e-4, "z of " + actual.ToString("F5"));
        }
    }
}
