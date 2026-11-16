using IronLiturgy.Core;
using NUnit.Framework;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// Which hands may grab a cockpit control: only a hand actually reaching it (no grabbing
    /// from across the cockpit with the pointer ray), and for the throttle only the left hand.
    /// </summary>
    public class CockpitGrabTests
    {
        [Test]
        public void HandWithinReach_CanGrab()
        {
            Assert.IsTrue(CockpitGrab.Allows(isLeftHand: true, leftHandOnly: false, distance: 0.05f, reach: 0.15f));
            Assert.IsTrue(CockpitGrab.Allows(isLeftHand: false, leftHandOnly: false, distance: 0.15f, reach: 0.15f), "right at the edge");
        }

        [Test]
        public void HandOutOfReach_CannotGrab()
        {
            Assert.IsFalse(CockpitGrab.Allows(isLeftHand: true, leftHandOnly: false, distance: 0.5f, reach: 0.15f));
        }

        [Test]
        public void LeftHandOnly_RefusesTheRightHand()
        {
            Assert.IsFalse(CockpitGrab.Allows(isLeftHand: false, leftHandOnly: true, distance: 0.05f, reach: 0.15f));
            Assert.IsTrue(CockpitGrab.Allows(isLeftHand: true, leftHandOnly: true, distance: 0.05f, reach: 0.15f));
        }
    }
}
