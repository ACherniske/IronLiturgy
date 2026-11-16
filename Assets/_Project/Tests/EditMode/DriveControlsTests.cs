using IronLiturgy.Core;
using NUnit.Framework;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The pivot-turn stick and dash button only work while the pilot holds the throttle.
    /// </summary>
    public class DriveControlsTests
    {
        const float Dt = 0.016f;

        static (DriveControls controls, PivotTurn turn, MechMotion motion) Make(TurnMode mode = TurnMode.Snap)
        {
            var turn = new PivotTurn { Mode = mode };
            var motion = new MechMotion(new DashHeat());
            return (new DriveControls(turn, motion), turn, motion);
        }

        [Test]
        public void NotHeld_StickPushed_DoesNotTurn()
        {
            var (c, _, _) = Make();
            var f = c.Update(false, 1f, false, ThrottleStep.Walk, Dt);
            Assert.AreEqual(0f, f.Yaw);
            Assert.IsFalse(f.Snapped);
        }

        [Test]
        public void Held_Flick_SnapsOnce()
        {
            var (c, _, _) = Make();
            var first = c.Update(true, 1f, false, ThrottleStep.Walk, Dt);
            Assert.AreEqual(45f, first.Yaw);
            Assert.IsTrue(first.Snapped);

            var still = c.Update(true, 1f, false, ThrottleStep.Walk, Dt);
            Assert.AreEqual(0f, still.Yaw);
            Assert.IsFalse(still.Snapped);
        }

        [Test]
        public void Released_RearmsSnap_EvenWithStickStillPushed()
        {
            var (c, _, _) = Make();
            c.Update(true, 1f, false, ThrottleStep.Walk, Dt);      // snap
            c.Update(false, 1f, false, ThrottleStep.Walk, Dt);     // let go; snap re-arms
            var regrab = c.Update(true, 1f, false, ThrottleStep.Walk, Dt);
            Assert.AreEqual(45f, regrab.Yaw);
        }

        [Test]
        public void Smooth_Held_TurnsContinuously_WithoutSnapFeedback()
        {
            var (c, turn, _) = Make(TurnMode.Smooth);
            turn.SmoothDegreesPerSecond = 90f;
            turn.SmoothEaseSeconds = 0f;
            var f = c.Update(true, 0.5f, false, ThrottleStep.Walk, 1f);
            Assert.AreEqual(45f, f.Yaw, 1e-4);
            Assert.IsFalse(f.Snapped);
        }

        [Test]
        public void NotHeld_DashPressed_DoesNothing()
        {
            var (c, _, motion) = Make();
            var f = c.Update(false, 0f, true, ThrottleStep.Walk, Dt);
            Assert.AreEqual(DashOutcome.None, f.Dash);
            Assert.IsFalse(motion.IsDashing);
        }

        [Test]
        public void Held_DashPressed_StartsDash()
        {
            var (c, _, motion) = Make();
            var f = c.Update(true, 0f, true, ThrottleStep.Walk, Dt);
            Assert.AreEqual(DashOutcome.Started, f.Dash);
            Assert.IsTrue(motion.IsDashing);
        }

        [Test]
        public void Held_DashInReverse_GoesBackward()
        {
            var (c, _, motion) = Make();
            c.Update(true, 0f, true, ThrottleStep.Reverse, Dt);
            motion.Tick(ThrottleStep.Reverse, Dt);
            Assert.AreEqual(-10f, motion.Speed, 1e-4);   // dash speed backward, not reverse creep
        }

        [Test]
        public void Held_PressDuringDash_IsIgnoredNotRefused()
        {
            var (c, _, _) = Make();
            c.Update(true, 0f, true, ThrottleStep.Walk, Dt);
            var again = c.Update(true, 0f, true, ThrottleStep.Walk, Dt);
            Assert.AreEqual(DashOutcome.None, again.Dash);
        }

        [Test]
        public void Held_ThirdDashInARow_IsRefused()
        {
            var (c, _, motion) = Make();
            Assert.AreEqual(DashOutcome.Started, c.Update(true, 0f, true, ThrottleStep.Walk, Dt).Dash);
            motion.Tick(ThrottleStep.Walk, 1.5f);
            Assert.AreEqual(DashOutcome.Started, c.Update(true, 0f, true, ThrottleStep.Walk, Dt).Dash);
            motion.Tick(ThrottleStep.Walk, 1.5f);
            Assert.AreEqual(DashOutcome.Refused, c.Update(true, 0f, true, ThrottleStep.Walk, Dt).Dash);
            Assert.IsFalse(motion.IsDashing);
        }

        [Test]
        public void ReleasedMidDash_DashKeepsGoing()
        {
            var (c, _, motion) = Make();
            c.Update(true, 0f, true, ThrottleStep.Walk, Dt);
            c.Update(false, 0f, false, ThrottleStep.Walk, Dt);
            Assert.IsTrue(motion.IsDashing);
        }

        [Test]
        public void Smooth_Held_PlantsAFootEveryStep()
        {
            var (c, turn, _) = Make(TurnMode.Smooth);
            turn.SmoothDegreesPerSecond = 30f;
            turn.SmoothEaseSeconds = 0f;
            for (int i = 0; i < 4; i++)   // 3 deg per frame: 12 deg, no step yet
            {
                Assert.AreEqual(Foot.None, c.Update(true, 1f, false, ThrottleStep.Walk, 0.1f).Step);
            }
            Assert.AreEqual(Foot.Right, c.Update(true, 1f, false, ThrottleStep.Walk, 0.1f).Step);
        }

        [Test]
        public void Snap_DoesNotPlantFootsteps()
        {
            var (c, _, _) = Make(TurnMode.Snap);
            var f = c.Update(true, 1f, false, ThrottleStep.Walk, Dt);
            Assert.IsTrue(f.Snapped);
            Assert.AreEqual(Foot.None, f.Step);
        }
    }
}
