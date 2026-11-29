using System.Collections.Generic;
using IronLiturgy.Core;
using NUnit.Framework;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The simulated gait: two virtual feet that lift, swing and plant, so every footfall the
    /// pilot feels lines up with what the mech is doing (walking, backing up, stepping round,
    /// stopping, rolling on a dash, snapping round).
    /// </summary>
    public class GaitPlannerTests
    {
        const float Dt = 1f / 90f;

        /// <summary>Runs 90 Hz frames at a steady speed and turn rate; returns the plants.</summary>
        static List<FootPlant> Walk(GaitPlanner g, float speed, float seconds, float yawPerSecond = 0f,
                                    List<GaitFrame> frames = null, bool rolling = false)
        {
            var plants = new List<FootPlant>();
            int n = (int)System.Math.Round(seconds / Dt);
            for (int i = 0; i < n; i++)
            {
                var f = g.Update(speed * Dt, yawPerSecond * Dt, rolling, false, Dt);
                if (f.Plant.Foot != Foot.None) plants.Add(f.Plant);
                frames?.Add(f);
            }
            return plants;
        }

        [Test]
        public void StrideTable_FollowsThePoints()
        {
            var g = new GaitPlanner();
            Assert.AreEqual(0.9f, g.StrideAt(0.2f), 1e-4f);
            Assert.AreEqual(1.6f, g.StrideAt(2.5f), 1e-4f);
            Assert.AreEqual(2.2f, g.StrideAt(4f), 1e-4f);
            Assert.AreEqual(2.2f, g.StrideAt(9f), 1e-4f);
            Assert.AreEqual(1.6f, g.StrideAt(-2.5f), 1e-4f);
            Assert.AreEqual(1.25f, g.StrideAt(1.5f), 1e-4f);
        }

        [Test]
        public void Walking_FeetAlternate_NeverBothUp()
        {
            var g = new GaitPlanner();
            var frames = new List<GaitFrame>();
            var plants = Walk(g, 2.5f, 10f, 0f, frames);
            Assert.Greater(plants.Count, 10);
            for (int i = 1; i < plants.Count; i++)
                Assert.AreNotEqual(plants[i - 1].Foot, plants[i].Foot, $"plant {i} repeated a foot");
            foreach (var f in frames)
                Assert.IsTrue(f.Swinging == Foot.None || f.Swinging == Foot.Left || f.Swinging == Foot.Right);
            // a plant frame never also reports the other foot in the air
            foreach (var f in frames)
                if (f.Plant.Foot != Foot.None) Assert.AreEqual(Foot.None, f.Swinging);
        }

        [Test]
        public void Cadence_FollowsSpeedOverStride()
        {
            Assert.AreEqual(25f / 1.6f, Walk(new GaitPlanner(), 2.5f, 10f).Count, 1.0f);
            Assert.AreEqual(40f / 2.2f, Walk(new GaitPlanner(), 4f, 10f).Count, 1.0f);
        }

        [Test]
        public void FastWalk_PlantsHarderThanWalk()
        {
            var walk = Walk(new GaitPlanner(), 2.5f, 3f);
            var fast = Walk(new GaitPlanner(), 4f, 3f);
            Assert.AreEqual(StepKind.Walk, walk[1].Kind);
            Assert.AreEqual(0.625f, walk[1].Strength, 0.01f);
            Assert.AreEqual(1.0f, fast[1].Strength, 0.01f);
        }

        [Test]
        public void PlantedFoot_StaysPutOnTheGround()
        {
            var g = new GaitPlanner();
            Walk(g, 2.5f, 1f);
            var prev = g.Update(2.5f * Dt, 0f, false, false, Dt);
            for (int i = 0; i < 30; i++)
            {
                var f = g.Update(2.5f * Dt, 0f, false, false, Dt);
                if (f.Plant.Foot == Foot.None && prev.Plant.Foot == Foot.None)
                {
                    if (f.Swinging == Foot.Left) Assert.AreEqual(prev.Right.y - 2.5f * Dt, f.Right.y, 1e-4f);
                    if (f.Swinging == Foot.Right) Assert.AreEqual(prev.Left.y - 2.5f * Dt, f.Left.y, 1e-4f);
                }
                prev = f;
            }
        }

        [Test]
        public void Lands_HalfAStrideAhead_ForwardAndBehind_Backward()
        {
            var fwd = Walk(new GaitPlanner(), 2.5f, 3f);
            Assert.AreEqual(0.8f, fwd[1].Position.y, 0.02f);
            var back = Walk(new GaitPlanner(), -1.5f, 3f);
            Assert.AreEqual(-0.625f, back[1].Position.y, 0.02f);
        }

        [Test]
        public void SteppingRound_PlantsEveryTurnStep_LeadingWithTheTurnSide()
        {
            var plants = Walk(new GaitPlanner(), 0f, 3f, 35f);
            Assert.AreEqual(7f, plants.Count, 1.0f);
            Assert.AreEqual(Foot.Right, plants[0].Foot);
            foreach (var p in plants)
            {
                Assert.AreEqual(StepKind.Turn, p.Kind);
                Assert.AreEqual(0.4f, p.Strength, 1e-4f);
            }
            Assert.AreEqual(Foot.Left, Walk(new GaitPlanner(), 0f, 1f, -35f)[0].Foot);
        }

        [Test]
        public void FastTurn_StepRateCapped()
        {
            Assert.LessOrEqual(Walk(new GaitPlanner(), 0f, 2f, 400f).Count, 6);
        }

        [Test]
        public void LongFrame_PlantsAtMostOnce()
        {
            var g = new GaitPlanner();
            Walk(g, 4f, 1f);
            // a hitch: one 0.2 s frame, then a run of them
            for (int i = 0; i < 20; i++)
            {
                var f = g.Update(4f * 0.2f, 0f, false, false, 0.2f);
                Assert.IsTrue(f.Plant.Foot == Foot.None || f.Swinging == Foot.None);
            }
            // two plants in 20 long frames would need two per frame for 4 m/s · 4 s / 2.2 m ≈ 7 steps
            var g2 = new GaitPlanner();
            int plants = 0;
            for (int i = 0; i < 20; i++)
                if (g2.Update(4f * 0.2f, 0f, false, false, 0.2f).Plant.Foot != Foot.None) plants++;
            Assert.LessOrEqual(plants, 10);
        }

        [Test]
        public void Reversing_MidSwing_LandsBehind_WithoutAnExtraPlant()
        {
            var g = new GaitPlanner();
            Walk(g, 2.5f, 2f);
            GaitFrame f;
            int guard = 0;
            do { f = g.Update(2.5f * Dt, 0f, false, false, Dt); }
            while ((f.Swinging == Foot.None || f.Phase < 0.5f) && ++guard < 500);
            Assert.Less(guard, 500);

            var turned = g.Update(-1.5f * Dt, 0f, false, false, Dt);
            Assert.AreEqual(Foot.None, turned.Plant.Foot, "no plant on the reversal frame");
            var next = Walk(g, -1.5f, 2f);
            Assert.Less(next[0].Position.y, 0f);
        }

        [Test]
        public void Stopping_SquaresUp_WithOneSoftPlant_ThenRests()
        {
            var g = new GaitPlanner();
            Walk(g, 2.5f, 3f);
            var frames = new List<GaitFrame>();
            var plants = Walk(g, 0f, 2f, 0f, frames);
            Assert.AreEqual(1, plants.Count);
            Assert.AreEqual(StepKind.Square, plants[0].Kind);
            Assert.AreEqual(0.35f, plants[0].Strength, 1e-4f);
            var last = frames[frames.Count - 1];
            Assert.AreEqual(last.Left.y, last.Right.y, 0.01f);
            Assert.IsTrue(last.Resting);
            Assert.AreEqual(0, Walk(g, 0f, 3f).Count);
        }

        [Test]
        public void Rolling_NoSteps_ThenOneHeavyPlant()
        {
            var g = new GaitPlanner();
            Walk(g, 2.5f, 2f);
            var frames = new List<GaitFrame>();
            var rolled = Walk(g, 10f, 2.5f, 0f, frames, rolling: true);
            Assert.AreEqual(0, rolled.Count);
            var a = frames[1];
            var b = frames[frames.Count - 1];
            Assert.AreEqual(a.Left.y, b.Left.y, 1e-5f);
            Assert.AreEqual(a.Right.y, b.Right.y, 1e-5f);
            Assert.AreEqual(Foot.None, b.Swinging);

            var end = g.Update(2.5f * Dt, 0f, false, false, Dt);
            Assert.AreNotEqual(Foot.None, end.Plant.Foot);
            Assert.AreEqual(StepKind.Heavy, end.Plant.Kind);
            Assert.AreEqual(1f, end.Plant.Strength, 1e-4f);
            Assert.Greater(Walk(g, 2.5f, 2f).Count, 1, "walking resumes");
        }

        [Test]
        public void Snap_SquaresFeet_WithOneHeavyPlantOnTheTurnSide()
        {
            var g = new GaitPlanner();
            Walk(g, 2.5f, 1.3f);
            var f = g.Update(0f, 45f, false, true, Dt);
            Assert.AreEqual(Foot.Right, f.Plant.Foot);
            Assert.AreEqual(StepKind.Heavy, f.Plant.Kind);
            Assert.AreEqual(-0.7f, f.Left.x, 1e-4f); Assert.AreEqual(0f, f.Left.y, 1e-4f);
            Assert.AreEqual(0.7f, f.Right.x, 1e-4f); Assert.AreEqual(0f, f.Right.y, 1e-4f);
            Assert.AreEqual(Foot.Left, new GaitPlanner().Update(0f, -45f, false, true, Dt).Plant.Foot);
        }

        [Test]
        public void ZeroDt_ChangesNothing()
        {
            var g = new GaitPlanner();
            Walk(g, 2.5f, 1.1f);
            var before = g.Update(2.5f * Dt, 0f, false, false, Dt);
            var after = g.Update(0.1f, 5f, false, false, 0f);
            Assert.AreEqual(Foot.None, after.Plant.Foot);
            Assert.AreEqual(before.Left, after.Left);
            Assert.AreEqual(before.Right, after.Right);
            Assert.AreEqual(before.Phase, after.Phase);
            Assert.AreEqual(before.Swinging, after.Swinging);
        }
    }
}
