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

        // Plan 3: fire control on the chain feed.

        [Test]
        public void NoChain_DryClick()
        {
            var f = new FireControl(new ChainFeed());
            Assert.AreEqual(FireOutcome.NoChain, f.TryFire(true));
            Assert.AreEqual(0, f.Ammo);
        }

        [Test]
        public void Safe_ComesBeforeNoChain()
        {
            Assert.AreEqual(FireOutcome.Safe, new FireControl(new ChainFeed()).TryFire(false));
        }

        [Test]
        public void Fires_FromTheChain()
        {
            var feed = new ChainFeed();
            feed.LoadReady(4);
            var f = new FireControl(feed);
            Assert.AreEqual(FireOutcome.Fired, f.TryFire(true));
            Assert.AreEqual(3, feed.Rounds);
            Assert.AreEqual(3, f.Ammo);
        }

        [Test]
        public void ChainNotPrimed_IsNoChain()
        {
            var feed = new ChainFeed();
            feed.OpenLid(); feed.MountBox(4); feed.LayChain(); feed.CloseLid();
            Assert.AreEqual(FireOutcome.NoChain, new FireControl(feed).TryFire(true));
            Assert.AreEqual(4, feed.Rounds);
        }

        [Test]
        public void Empty_AfterTheLastRound()
        {
            var feed = new ChainFeed();
            feed.LoadReady(1);
            var f = new FireControl(feed);
            f.TryFire(true);
            f.Tick(1f);
            Assert.AreEqual(FireOutcome.Empty, f.TryFire(true));
            Assert.AreEqual(0, f.Ammo);
            feed.OpenLid();   // weapon arm Task 5: the empty box stays mounted with the lid open (DumpBox)
            Assert.AreEqual(FireOutcome.Empty, f.TryFire(true), "still Empty, not NoChain");
        }

        [Test]
        public void Refill_LoadsTheChainReady()
        {
            var feed = new ChainFeed();
            var f = new FireControl(feed);
            f.Refill(12);
            Assert.AreEqual(FeedStatus.Ready, feed.Status);
            Assert.AreEqual(12, f.Ammo);
        }
    }
}
