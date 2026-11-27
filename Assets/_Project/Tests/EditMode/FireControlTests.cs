using IronLiturgy.Core;
using NUnit.Framework;

namespace IronLiturgy.Tests
{
    /// <summary>One shot per pull: SAFE dry-clicks, the 0.8 s cycle blocks, and ammo never goes negative.</summary>
    public class FireControlTests
    {
        [Test]
        public void Fires_WhenArmedAndReady()
        {
            var f = new FireControl();
            Assert.AreEqual(FireOutcome.Fired, f.TryFire(true));
            Assert.AreEqual(23, f.Ammo);
        }

        [Test]
        public void Safe_DryClick_LosesNoAmmo_AndDoesNotStartTheCycle()
        {
            var f = new FireControl();
            Assert.AreEqual(FireOutcome.Safe, f.TryFire(false));
            Assert.AreEqual(24, f.Ammo);
            Assert.AreEqual(FireOutcome.Fired, f.TryFire(true));
        }

        [Test]
        public void Cycle_BlocksFor0_8Seconds()
        {
            var f = new FireControl();
            f.TryFire(true);
            Assert.AreEqual(FireOutcome.Cycling, f.TryFire(true));
            Assert.AreEqual(23, f.Ammo);
            f.Tick(0.79f);
            Assert.AreEqual(FireOutcome.Cycling, f.TryFire(true));
            f.Tick(0.02f);
            Assert.AreEqual(FireOutcome.Fired, f.TryFire(true));
            Assert.AreEqual(22, f.Ammo);
        }

        [Test]
        public void Empty_NeverGoesNegative()
        {
            var f = new FireControl(1);
            f.TryFire(true);
            f.Tick(1f);
            Assert.AreEqual(FireOutcome.Empty, f.TryFire(true));
            Assert.AreEqual(0, f.Ammo);
        }

        [Test]
        public void Refill_SetsAmmo()
        {
            var f = new FireControl(1);
            f.TryFire(true);
            f.Refill(24);
            Assert.AreEqual(24, f.Ammo);
        }
    }
}
