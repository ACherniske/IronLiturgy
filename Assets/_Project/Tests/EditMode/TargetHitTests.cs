using IronLiturgy.Core;
using NUnit.Framework;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>Task 12: a scored hit measures its miss across the plate's face, not through its depth.</summary>
    public class TargetHitTests
    {
        [Test]
        public void Offset_IsAcrossTheFace_IgnoringDepth()
        {
            Vector3 centre = new Vector3(10f, 3f, -60f);
            Vector3 normal = Vector3.left;   // the face looks west
            Vector3 point = centre + normal * 0.04f + Vector3.forward * 0.3f + Vector3.up * 0.4f;

            var hit = TargetHit.At(point, centre, normal, 75f, 2.5f);

            Assert.AreEqual(0.5f, hit.OffsetFromCentre, 1e-5f);
            Assert.AreEqual(75f, hit.Range);
            Assert.AreEqual(2.5f, hit.SecondsUp);
        }

        [Test]
        public void DeadCentre_IsZero()
        {
            var hit = TargetHit.At(new Vector3(0f, 1f, 0.04f), new Vector3(0f, 1f, 0f), Vector3.forward, 25f, 0f);
            Assert.AreEqual(0f, hit.OffsetFromCentre, 1e-6f);
        }
    }
}
