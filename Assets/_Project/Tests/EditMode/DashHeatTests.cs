using IronLiturgy.Core;
using NUnit.Framework;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// Rules for the dash heat meter: each dash costs heat, heat cools when not dashing,
    /// and a coolant purge empties it at once but then has to recharge.
    /// </summary>
    public class DashHeatTests
    {
        [Test]
        public void Dash_RefusedWhenHeatInsufficient()
        {
            var h = new DashHeat();
            Assert.IsTrue(h.TryStartDash()); Assert.IsTrue(h.TryStartDash());
            Assert.IsFalse(h.TryStartDash()); Assert.AreEqual(1f, h.Heat, 1e-4);
        }

        [Test]
        public void Heat_CoolsOnlyWhenNotDashing_AndNeverNegative()
        {
            var h = new DashHeat(); h.TryStartDash();
            h.Tick(1f, dashing: true);    Assert.AreEqual(0.5f, h.Heat, 1e-4);
            h.Tick(100f, dashing: false); Assert.AreEqual(0f, h.Heat, 1e-4);
        }

        [Test]
        public void Heat_CoolsAtRefillRate()
        {
            var h = new DashHeat(); h.TryStartDash();
            h.Tick(1f, dashing: false); Assert.AreEqual(0.35f, h.Heat, 1e-4);
        }

        [Test]
        public void Purge_ClearsHeat_ThenCoolsDown()
        {
            var h = new DashHeat(); h.TryStartDash(); h.TryStartDash();
            Assert.IsTrue(h.TryPurge()); Assert.AreEqual(0f, h.Heat);
            Assert.IsFalse(h.TryPurge());
            h.Tick(20f, false); Assert.IsTrue(h.TryPurge());
        }

        [Test]
        public void PurgeCooldown_CountsDownWhileDashing_AndStopsAtZero()
        {
            var h = new DashHeat();
            h.TryPurge();
            Assert.AreEqual(20f, h.PurgeCooldownRemaining, 1e-4);
            h.Tick(5f, dashing: true);  Assert.AreEqual(15f, h.PurgeCooldownRemaining, 1e-4);
            h.Tick(60f, dashing: false); Assert.AreEqual(0f, h.PurgeCooldownRemaining);
        }

        [Test]
        public void PurgeSecondsShown_RoundsUp_SoZeroMeansReady()
        {
            var h = new DashHeat();
            Assert.AreEqual(0, h.PurgeSecondsShown);
            h.TryPurge();
            Assert.AreEqual(20, h.PurgeSecondsShown);
            h.Tick(19.7f, dashing: false);                     // 0.3 s left: a pull still clunks
            Assert.AreEqual(1, h.PurgeSecondsShown);
            h.Tick(0.3f, dashing: false);
            Assert.AreEqual(0, h.PurgeSecondsShown);
        }

        [Test]
        public void Dash_IgnoredWhileDashing()
        {
            var m = new MechMotion(new DashHeat());
            Assert.IsTrue(m.RequestDash(ThrottleStep.Walk));
            Assert.IsFalse(m.RequestDash(ThrottleStep.Walk));
            Assert.AreEqual(0.5f, m.Heat.Heat, 1e-4);
        }
    }
}
