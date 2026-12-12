using IronLiturgy.Core;
using NUnit.Framework;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// Rules for how the mech's forward speed responds to the throttle and to roller dashes.
    /// </summary>
    public class MechMotionTests
    {
        [Test]
        public void Motion_RampsToWalk()
        {
            var m = new MechMotion(new DashHeat());
            m.Tick(ThrottleStep.Walk, 0.5f); Assert.AreEqual(1.5f, m.Speed, 1e-4);
            m.Tick(ThrottleStep.Walk, 5f);   Assert.AreEqual(2.5f, m.Speed, 1e-4);
        }

        [Test]
        public void Motion_StartsStopped()
        {
            var m = new MechMotion(new DashHeat());
            Assert.AreEqual(0f, m.Speed);
            Assert.IsFalse(m.IsDashing);
        }

        [Test]
        public void Motion_DashCompletes_RegardlessOfThrottleHeld()
        {
            var m = new MechMotion(new DashHeat());
            Assert.IsTrue(m.RequestDash(ThrottleStep.Stop));
            m.Tick(ThrottleStep.Stop, 1.0f); Assert.IsTrue(m.IsDashing); Assert.AreEqual(10f, m.Speed, 1e-4);
            m.Tick(ThrottleStep.Stop, 0.6f); Assert.IsFalse(m.IsDashing);
        }

        [Test]
        public void Motion_ReverseDashGoesBackward()
        {
            var m = new MechMotion(new DashHeat());
            m.RequestDash(ThrottleStep.Reverse); m.Tick(ThrottleStep.Reverse, 0.1f);
            Assert.AreEqual(-10f, m.Speed, 1e-4);
        }

        [Test]
        public void Motion_AfterDash_DeceleratesFastThenSettlesOnThrottle()
        {
            var m = new MechMotion(new DashHeat());
            m.RequestDash(ThrottleStep.Walk);
            m.Tick(ThrottleStep.Walk, 1.5f);                  // dash just ends
            Assert.IsFalse(m.IsDashing);
            m.Tick(ThrottleStep.Walk, 0.5f);                  // exit decel 8 m/s^2: 10 -> 6
            Assert.AreEqual(6f, m.Speed, 1e-4);
            m.Tick(ThrottleStep.Walk, 10f);
            Assert.AreEqual(2.5f, m.Speed, 1e-4);
        }

        [Test]
        public void Motion_ExposesItsHeat()
        {
            var heat = new DashHeat();
            Assert.AreSame(heat, new MechMotion(heat).Heat);
        }

        [Test]
        public void TargetSpeed_RampsLikeAThrottleStep()
        {
            var m = new MechMotion(new DashHeat());
            m.Tick(2.5f, 0.5f); Assert.AreEqual(1.5f, m.Speed, 1e-4);
            m.Tick(2.5f, 5f);   Assert.AreEqual(2.5f, m.Speed, 1e-4);
        }

        [Test]
        public void TargetSpeed_Backward()
        {
            var m = new MechMotion(new DashHeat());
            m.Tick(-1.5f, 5f);
            Assert.AreEqual(-1.5f, m.Speed, 1e-4);
        }

        [Test]
        public void Dash_ByDirection_GoesBackward()
        {
            var m = new MechMotion(new DashHeat());
            Assert.IsTrue(m.RequestDash(-1f));
            m.Tick(0f, 0.1f);
            Assert.AreEqual(-10f, m.Speed, 1e-4);
        }

        [Test]
        public void IsRolling_ThroughDashAndItsBraking_FalseAfter()
        {
            var m = new MechMotion(new DashHeat());
            Assert.IsFalse(m.IsRolling);
            Assert.IsTrue(m.RequestDash(1f));
            m.Tick(2.5f, 1.4f);
            Assert.IsTrue(m.IsDashing); Assert.IsTrue(m.IsRolling);
            m.Tick(2.5f, 0.2f);
            Assert.IsFalse(m.IsDashing);
            Assert.IsTrue(m.IsRolling, "still braking down from 10 m/s");
            for (int i = 0; i < 200 && m.Speed != 2.5f; i++) m.Tick(2.5f, 0.02f);
            Assert.AreEqual(2.5f, m.Speed, 1e-4);
            Assert.IsFalse(m.IsRolling);
        }
    }
}
