using IronLiturgy.Core;
using NUnit.Framework;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The torso's centre detent: one click each time the twist comes back to (or through)
    /// centre, so the pilot can feel the torso line up with the legs.
    /// </summary>
    public class CentreDetentTests
    {
        static bool[] Feed(CentreDetent d, params float[] twists)
        {
            var clicks = new bool[twists.Length];
            for (int i = 0; i < twists.Length; i++) clicks[i] = d.Update(twists[i]);
            return clicks;
        }

        [Test]
        public void CrossingCentre_ClicksOnce()
        {
            CollectionAssert.AreEqual(
                new[] { false, false, false, true, false, false },
                Feed(new CentreDetent(), 10f, 5f, 0.5f, -0.5f, -2f, -5f));
        }

        [Test]
        public void LandingOnCentre_ClicksOnce()
        {
            CollectionAssert.AreEqual(
                new[] { false, false, true, false },
                Feed(new CentreDetent(), 10f, 3f, 0f, 0f));
        }

        [Test]
        public void NearCentre_FromRest_StaysSilent()
        {
            CollectionAssert.AreEqual(
                new[] { false, false, false, false },
                Feed(new CentreDetent(), 0f, 0.5f, 0f, -0.5f));
        }

        [Test]
        public void ClicksAgain_OnlyAfterLeavingByADegree()
        {
            CollectionAssert.AreEqual(
                new[] { false, true, false, false, false, true },
                Feed(new CentreDetent(), 10f, -0.5f, 0.8f, -0.8f, -2f, 0.1f));
        }
    }
}
