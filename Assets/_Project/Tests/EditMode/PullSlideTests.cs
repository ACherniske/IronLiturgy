using IronLiturgy.Core;
using NUnit.Framework;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// Rules for the overhead purge pull: the handle slides down (local -Y) with the hand,
    /// stops at its full travel, and springs back up when let go. Hand heights are the
    /// hand's local Y in the handle's mount, so pulling down makes them smaller.
    /// </summary>
    public class PullSlideTests
    {
        const float Eps = 1e-4f;

        [Test]
        public void StartsAtRest()
        {
            var slide = new PullSlide(0.15f, 0.6f);
            Assert.AreEqual(0f, slide.Travel, Eps);
            Assert.AreEqual(0f, slide.Pull01, Eps);
        }

        [Test]
        public void Drag_FollowsTheHandDownFromWhereItGrabbed()
        {
            var slide = new PullSlide(0.15f, 0.6f);
            slide.BeginGrab(0.02f);
            slide.Drag(-0.05f);
            Assert.AreEqual(0.07f, slide.Travel, Eps);
            Assert.AreEqual(0.07f / 0.15f, slide.Pull01, Eps);
        }

        [Test]
        public void Drag_StopsAtFullTravel()
        {
            var slide = new PullSlide(0.15f, 0.6f);
            slide.BeginGrab(0f);
            slide.Drag(-1f);
            Assert.AreEqual(0.15f, slide.Travel, Eps);
            Assert.AreEqual(1f, slide.Pull01, Eps);
        }

        [Test]
        public void Drag_CannotPushAboveRest()
        {
            var slide = new PullSlide(0.15f, 0.6f);
            slide.BeginGrab(0f);
            slide.Drag(0.1f);
            Assert.AreEqual(0f, slide.Travel, Eps);
        }

        [Test]
        public void Regrab_MidTravel_DoesNotJump()
        {
            var slide = new PullSlide(0.15f, 0.6f);
            slide.BeginGrab(0f);
            slide.Drag(-0.10f);
            slide.Spring(0.05f);                     // let go: 0.10 -> 0.07
            slide.BeginGrab(0.30f);                  // grab again with the hand somewhere else
            slide.Drag(0.30f);
            Assert.AreEqual(0.07f, slide.Travel, Eps);
            slide.Drag(0.28f);
            Assert.AreEqual(0.09f, slide.Travel, Eps);
        }

        [Test]
        public void Spring_ReturnsAtReturnSpeed_AndStopsAtRest()
        {
            var slide = new PullSlide(0.15f, 0.6f);
            slide.BeginGrab(0f);
            slide.Drag(-0.15f);
            slide.Spring(0.1f);
            Assert.AreEqual(0.09f, slide.Travel, Eps);
            slide.Spring(1f);
            Assert.AreEqual(0f, slide.Travel, Eps);
        }
    }
}
