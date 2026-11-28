using IronLiturgy.Core;
using NUnit.Framework;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The servo whir follows the faster of the arm and the torso, and the stop knocks
    /// (a buzz at the arm's yaw stop, a thud at the twist limit) play once per arrival.
    /// </summary>
    public class ServoFeedbackTests
    {
        [Test]
        public void Level_FollowsTheFasterOfArmAndTwist()
        {
            var f = new ServoFeedback();
            f.Update(22.5f, 0f, false, false);
            Assert.AreEqual(0.5f, f.Level, 1e-4);
            f.Update(9f, -15f, false, false);
            Assert.AreEqual(0.5f, f.Level, 1e-4);
            f.Update(-45f, 15f, false, false);
            Assert.AreEqual(1f, f.Level, 1e-4);
        }

        [Test]
        public void Level_TopsOutAtOne()
        {
            var f = new ServoFeedback();
            f.Update(90f, 60f, false, false);
            Assert.AreEqual(1f, f.Level, 1e-4);
        }

        [Test]
        public void Level_SilentWhenStill_AndUnderHeadTremor()
        {
            var f = new ServoFeedback();
            f.Update(0f, 0f, false, false);
            Assert.AreEqual(0f, f.Level);
            f.Update(1f, 0.5f, false, false);   // a nudge following a steady head
            Assert.AreEqual(0f, f.Level);
        }

        [Test]
        public void ArmStop_KnocksOnce_PerArrival()
        {
            var f = new ServoFeedback();
            f.Update(45f, 0f, false, false);
            Assert.IsFalse(f.ArmStopHit);
            f.Update(45f, 0f, true, false);
            Assert.IsTrue(f.ArmStopHit);
            f.Update(0f, 30f, true, false);      // pinned: the torso twists on
            Assert.IsFalse(f.ArmStopHit);
            f.Update(0f, 30f, true, false);
            Assert.IsFalse(f.ArmStopHit);
        }

        [Test]
        public void ArmStop_KnocksAgain_AfterLeavingTheStop()
        {
            var f = new ServoFeedback();
            f.Update(45f, 0f, true, false);
            Assert.IsTrue(f.ArmStopHit);
            f.Update(-45f, 0f, false, false);
            Assert.IsFalse(f.ArmStopHit);
            f.Update(45f, 0f, true, false);
            Assert.IsTrue(f.ArmStopHit);
        }

        [Test]
        public void TwistStop_KnocksOnce_AndOnlyForTheTwist()
        {
            var f = new ServoFeedback();
            f.Update(45f, 0f, true, false);
            Assert.IsFalse(f.TwistStopHit);
            f.Update(0f, 30f, true, true);
            Assert.IsTrue(f.TwistStopHit);
            Assert.IsFalse(f.ArmStopHit);
            f.Update(0f, 0f, true, true);
            Assert.IsFalse(f.TwistStopHit);
            f.Update(0f, -30f, false, false);
            f.Update(0f, -30f, false, true);
            Assert.IsTrue(f.TwistStopHit);
        }

        [Test]
        public void ToeIn_WhirsWhileTheRangeSlews()
        {
            // The toe-in turns the arm only about 2.7 deg/s, far below a full whir; while the
            // range is still moving the whir holds at least the slew level so it can be heard.
            var f = new ServoFeedback();
            f.Update(2.7f, 0f, false, false, true);
            Assert.AreEqual(f.SlewLevel, f.Level, 1e-5);
            f.Update(2.7f, 0f, false, false, false);
            Assert.AreEqual(2.7f / 45f, f.Level, 1e-5);
            f.Update(45f, 0f, false, false, true);
            Assert.AreEqual(1f, f.Level, 1e-5);
            f.Update(0f, 0f, false, false);
            Assert.AreEqual(0f, f.Level);
        }
    }
}
