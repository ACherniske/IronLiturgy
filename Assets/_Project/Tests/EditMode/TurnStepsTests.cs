using IronLiturgy.Core;
using NUnit.Framework;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// While the mech turns in place it plants a foot every few degrees, so a smooth turn
    /// can carry a thud and an alternating left/right pulse.
    /// </summary>
    public class TurnStepsTests
    {
        static Foot Feed(TurnSteps s, float yawPerFrame, int frames)
        {
            var last = Foot.None;
            for (int i = 0; i < frames; i++)
            {
                var f = s.Update(yawPerFrame);
                if (f != Foot.None) last = f;
            }
            return last;
        }

        [Test]
        public void Defaults_StepEvery15Degrees()
        {
            Assert.AreEqual(15f, new TurnSteps().StepDegrees);
        }

        [Test]
        public void NoStep_BeforeStepDegrees()
        {
            var s = new TurnSteps();
            Assert.AreEqual(Foot.None, Feed(s, 1f, 14));
            Assert.AreNotEqual(Foot.None, s.Update(1f));   // the 15th degree plants a foot
        }

        [Test]
        public void StepsAlternate_StartingOnTheTurnSide()
        {
            var right = new TurnSteps();
            Assert.AreEqual(Foot.Right, Feed(right, 5f, 3));
            Assert.AreEqual(Foot.Left, Feed(right, 5f, 3));
            Assert.AreEqual(Foot.Right, Feed(right, 5f, 3));

            var left = new TurnSteps();
            Assert.AreEqual(Foot.Left, Feed(left, -5f, 3));
            Assert.AreEqual(Foot.Right, Feed(left, -5f, 3));
        }

        [Test]
        public void Stopping_ForgetsPartialStep_AndRestartsOnTurnSide()
        {
            var s = new TurnSteps();
            Feed(s, 5f, 3);                                // Right planted
            Feed(s, 5f, 2);                                // 10 deg toward the next
            s.Update(0f);                                  // stop
            Assert.AreEqual(Foot.None, Feed(s, 5f, 2));    // only 10 deg since the stop
            Assert.AreEqual(Foot.Right, s.Update(5f));     // fresh turn leads with the turn side again
        }

        [Test]
        public void ReversingDirection_ForgetsPartialStep()
        {
            var s = new TurnSteps();
            Feed(s, 5f, 2);                                // 10 deg right
            Assert.AreEqual(Foot.None, Feed(s, -5f, 2));   // 10 deg left: no step yet
            Assert.AreEqual(Foot.Left, s.Update(-5f));
        }
    }
}
