using IronLiturgy.Core;
using NUnit.Framework;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The slow layer of the walk: the hips rise through each swing and lean and roll toward the
    /// planted foot. The whole torso rides it, view included, so it eases and never snaps.
    /// </summary>
    public class HipMotionTests
    {
        const float Dt = 1f / 90f;

        static GaitFrame Swing(Foot swinging, float phase) =>
            new GaitFrame(default, swinging, phase, new Vector2(-0.7f, 0f), new Vector2(0.7f, 0f), false);

        static readonly GaitFrame Rest =
            new GaitFrame(default, Foot.None, 0f, new Vector2(-0.7f, 0f), new Vector2(0.7f, 0f), true);

        static HipPose Hold(HipMotion h, GaitFrame g, float seconds)
        {
            HipPose p = default;
            for (int i = 0; i < (int)(seconds / Dt); i++) p = h.Update(g, Dt);
            return p;
        }

        [Test]
        public void Bob_PeaksMidSwing_ZeroAtThePlant()
        {
            var h = new HipMotion();
            Assert.AreEqual(0.04f, Hold(h, Swing(Foot.Left, 0.5f), 1f).Bob, 1e-3f);
            Assert.AreEqual(0f, Hold(h, Swing(Foot.Left, 0f), 1f).Bob, 1e-3f);
        }

        [Test]
        public void Sway_AndRoll_LeanTowardThePlantedFoot()
        {
            var right = Hold(new HipMotion(), Swing(Foot.Left, 0.5f), 1f);   // right foot planted
            Assert.AreEqual(0.03f, right.Sway, 1e-3f);
            Assert.AreEqual(1.5f, right.Roll, 0.05f);
            var left = Hold(new HipMotion(), Swing(Foot.Right, 0.5f), 1f);   // left foot planted
            Assert.AreEqual(-0.03f, left.Sway, 1e-3f);
            Assert.AreEqual(-1.5f, left.Roll, 0.05f);
        }

        [Test]
        public void Hips_DoNotSnap_OnAPlant()
        {
            var h = new HipMotion();
            var before = Hold(h, Swing(Foot.Left, 0.9f), 1f);
            var after = h.Update(Swing(Foot.Right, 0f), Dt);
            Assert.LessOrEqual(Mathf.Abs(after.Sway - before.Sway), 0.03f * Dt / 0.08f + 1e-4f);
            Assert.LessOrEqual(Mathf.Abs(after.Roll - before.Roll), 1.5f * Dt / 0.08f + 1e-3f);
        }

        [Test]
        public void Resting_SettlesToZero()
        {
            var h = new HipMotion();
            Hold(h, Swing(Foot.Left, 0.5f), 1f);
            var p = Hold(h, Rest, 1f);
            Assert.Less(Mathf.Abs(p.Bob), 1e-3f);
            Assert.Less(Mathf.Abs(p.Sway), 1e-3f);
            Assert.Less(Mathf.Abs(p.Roll), 1e-3f);
        }

        [Test]
        public void ScaleZero_NoMotion()
        {
            var h = new HipMotion { Scale = 0f };
            var p = Hold(h, Swing(Foot.Left, 0.5f), 1f);
            Assert.AreEqual(0f, p.Bob);
            Assert.AreEqual(0f, p.Sway);
            Assert.AreEqual(0f, p.Roll);
        }

        [Test]
        public void ZeroDt_ChangesNothing()
        {
            var h = new HipMotion();
            var before = Hold(h, Swing(Foot.Left, 0.3f), 0.1f);
            var after = h.Update(Swing(Foot.Right, 0.8f), 0f);
            Assert.AreEqual(before.Bob, after.Bob);
            Assert.AreEqual(before.Sway, after.Sway);
            Assert.AreEqual(before.Roll, after.Roll);
        }
    }
}
