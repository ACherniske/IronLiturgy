using IronLiturgy.Core;
using NUnit.Framework;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The flick rule behind the cockpit switches: a fingertip in the zone, its travel along the flick
    /// direction (+ toward on), one flip per pass at 1.5 cm, re-armed by leaving the zone.
    /// </summary>
    public class FlickRuleTests
    {
        [Test]
        public void Enter_IsTouched_Once()
        {
            var r = new FlickRule(false);
            Assert.AreEqual(FlickResult.Touched, r.Step(true, 0f, false));
            Assert.AreEqual(FlickResult.None, r.Step(true, 0f, false));
        }

        [Test]
        public void PushTowardOn_Flips_AndPushingFurtherDoesNothing()
        {
            var r = new FlickRule(false);
            r.Step(true, 0f, false);
            Assert.AreEqual(FlickResult.Flipped, r.Step(true, 0.016f, false));
            Assert.IsTrue(r.IsOn);
            Assert.AreEqual(FlickResult.None, r.Step(true, 0.05f, false));
            Assert.IsTrue(r.IsOn);
        }

        [Test]
        public void PushAwayFromOn_WhileOff_DoesNothing_AndCostsNoTravel()
        {
            var r = new FlickRule(false);
            r.Step(true, 0f, false);
            Assert.AreEqual(FlickResult.None, r.Step(true, -0.03f, false), "the anchor slides to -0.03");
            Assert.AreEqual(FlickResult.None, r.Step(true, -0.016f, false), "0.014 of travel");
            Assert.AreEqual(FlickResult.Flipped, r.Step(true, -0.014f, false), "0.016 of travel");
        }

        [Test]
        public void SlowPush_FlipsAtThreshold()
        {
            var r = new FlickRule(false);
            r.Step(true, 0f, false);
            for (int i = 1; i <= 20; i++)
            {
                FlickResult got = r.Step(true, i / 1000f, false);
                if (i < 15) Assert.AreEqual(FlickResult.None, got, $"{i} mm");
                if (i == 15) Assert.AreEqual(FlickResult.Flipped, got, "flips at 15 mm");
            }
        }

        [Test]
        public void WhileOn_PushingBack_FlipsOff()
        {
            var r = new FlickRule(true);
            r.Step(true, 0f, false);
            Assert.AreEqual(FlickResult.Flipped, r.Step(true, -0.016f, false));
            Assert.IsFalse(r.IsOn);
        }

        [Test]
        public void OnePass_OneFlip_ReArmsOnLeaving()
        {
            var r = new FlickRule(false);
            r.Step(true, 0f, false);
            r.Step(true, 0.016f, false);
            Assert.AreEqual(FlickResult.None, r.Step(true, -0.03f, false), "no flip back in the same pass");
            Assert.IsTrue(r.IsOn);
            Assert.AreEqual(FlickResult.None, r.Step(false, 0f, false));
            Assert.AreEqual(FlickResult.Touched, r.Step(true, 0f, false));
            Assert.AreEqual(FlickResult.Flipped, r.Step(true, -0.016f, false));
            Assert.IsFalse(r.IsOn);
        }

        [Test]
        public void Locked_Refuses_Once_AndKeepsTheState()
        {
            var r = new FlickRule(false);
            r.Step(true, 0f, true);
            Assert.AreEqual(FlickResult.Refused, r.Step(true, 0.016f, true));
            Assert.IsFalse(r.IsOn);
            Assert.AreEqual(FlickResult.None, r.Step(true, 0.05f, true));
        }

        [Test]
        public void SetWhileInside_DoesNotFlipUntilTheFingerLeaves()
        {
            var r = new FlickRule(false);
            r.Step(true, 0f, false);
            r.Set(true);
            Assert.IsTrue(r.IsOn);
            Assert.AreEqual(FlickResult.None, r.Step(true, -0.03f, false), "still the same pass");
            Assert.IsTrue(r.IsOn);
            r.Step(false, 0f, false);
            r.Step(true, 0f, false);
            Assert.AreEqual(FlickResult.Flipped, r.Step(true, -0.016f, false));
        }

        [Test]
        public void Follow01_RisesWithTravel_AndIsZeroWhenDisarmed()
        {
            var r = new FlickRule(false);
            r.Step(true, 0f, false);
            r.Step(true, 0.0075f, false);
            Assert.AreEqual(0.5f, r.Follow01, 1e-4f);
            r.Step(true, 0.016f, false);
            Assert.AreEqual(0f, r.Follow01);
        }

        [Test]
        public void Entry_FromTheZoneFace_CountsTheEntryFrame()
        {
            // Final review 2: a fast flick crosses the face between frames; the travel from the face counts.
            var r = new FlickRule(false);
            Assert.AreEqual(FlickResult.Flipped, r.Step(true, 0.02f, false, 0f));
            Assert.IsTrue(r.IsOn);
        }

        [Test]
        public void Entry_MovingAwayFromOn_IsJustATouch()
        {
            var r = new FlickRule(false);
            Assert.AreEqual(FlickResult.Touched, r.Step(true, 0f, false, 0.02f), "came in moving toward off");
            Assert.AreEqual(FlickResult.None, r.Step(true, 0.014f, false));
            Assert.AreEqual(FlickResult.Flipped, r.Step(true, 0.016f, false), "the anchor slid to the entry point");
        }

        [Test]
        public void Step_AllocatesNothing()
        {
            var r = new FlickRule(false);
            r.Step(true, 0f, false);
            using (var gc = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory, "GC Allocated In Frame"))
            {
                long start = gc.CurrentValue;
                var control = new byte[1024];
                Assert.GreaterOrEqual(gc.CurrentValue - start, 1024, "the counter must see a known 1 KB allocation");
                System.GC.KeepAlive(control);

                long least = long.MaxValue;
                int flips = 0;
                for (int window = 0; window < 3; window++)
                {
                    long before = gc.CurrentValue;
                    for (int i = 0; i < 1000; i++)
                    {
                        if (r.Step((i % 50) != 49, (i % 50) * 0.001f, false) == FlickResult.Flipped) flips++;
                    }

                    least = System.Math.Min(least, gc.CurrentValue - before);
                }

                Assert.Greater(flips, 0);
                Assert.AreEqual(0, least, "bytes allocated by 1000 steps (least of 3 windows)");
            }
        }
    }
}
