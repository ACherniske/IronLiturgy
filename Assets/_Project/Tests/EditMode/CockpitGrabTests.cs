using IronLiturgy.Core;
using NUnit.Framework;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// Which hands may grab a cockpit control: only a hand actually reaching it (no grabbing
    /// from across the cockpit with the pointer ray), the throttle only for the left hand, the aim stick only for the right.
    /// </summary>
    public class CockpitGrabTests
    {
        [Test]
        public void HandWithinReach_CanGrab()
        {
            Assert.IsTrue(CockpitGrab.Allows(isLeftHand: true, hands: GrabHand.Either, distance: 0.05f, reach: 0.15f));
            Assert.IsTrue(CockpitGrab.Allows(isLeftHand: false, hands: GrabHand.Either, distance: 0.15f, reach: 0.15f), "right at the edge");
        }

        [Test]
        public void HandOutOfReach_CannotGrab()
        {
            Assert.IsFalse(CockpitGrab.Allows(isLeftHand: true, hands: GrabHand.Either, distance: 0.5f, reach: 0.15f));
        }

        [Test]
        public void LeftHandOnly_RefusesTheRightHand()
        {
            Assert.IsFalse(CockpitGrab.Allows(isLeftHand: false, hands: GrabHand.LeftOnly, distance: 0.05f, reach: 0.15f));
            Assert.IsTrue(CockpitGrab.Allows(isLeftHand: true, hands: GrabHand.LeftOnly, distance: 0.05f, reach: 0.15f));
        }

        [Test]
        public void RightHandOnly_RefusesLeftHand()
        {
            Assert.IsFalse(CockpitGrab.Allows(true, GrabHand.RightOnly, 0.05f, 0.1f));
            Assert.IsTrue(CockpitGrab.Allows(false, GrabHand.RightOnly, 0.05f, 0.1f));
        }
    }
}
