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

        [Test]
        public void Socket_AlwaysAllowed()
        {
            Assert.IsTrue(CockpitGrab.Allows(GrabberKind.Socket, true, GrabHand.RightOnly, float.PositiveInfinity, 0.1f),
                "a socket takes an item however far and whichever hand the item is marked for");
        }

        [Test]
        public void OtherInteractors_Refused_HandsFollowTheOldRule()
        {
            Assert.IsFalse(CockpitGrab.Allows(GrabberKind.Other, false, GrabHand.Either, 0.01f, 0.1f), "ray, gaze or poke");
            Assert.IsTrue(CockpitGrab.Allows(GrabberKind.Hand, false, GrabHand.Either, 0.05f, 0.1f), "hand in reach");
            Assert.IsFalse(CockpitGrab.Allows(GrabberKind.Hand, false, GrabHand.Either, 0.2f, 0.1f), "hand out of reach");
        }
    }
}
