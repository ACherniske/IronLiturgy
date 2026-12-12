using IronLiturgy.Core;
using NUnit.Framework;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// Which target the gaze lock is handed each frame, and when the lock tone and the
    /// lost blip play, so a lock never hops from one target to another silently.
    /// </summary>
    public class LockTrackerTests
    {
        private sealed class Plate { }

        private static readonly Plate A = new Plate();
        private static readonly Plate B = new Plate();

        [Test]
        public void NotLocked_OffersTheGazeCandidate()
        {
            var t = new LockTracker<Plate>();
            Assert.AreSame(A, t.Offer(A));
            Assert.IsNull(t.Offer(null));
        }

        [Test]
        public void Lock_GainedOnce_ThenHeldQuietly()
        {
            var t = new LockTracker<Plate>();
            t.Offer(A);
            Assert.AreEqual(LockChange.Gained, t.Settle(true));
            Assert.AreSame(A, t.Locked);
            Assert.AreSame(A, t.Offer(A));
            Assert.AreEqual(LockChange.None, t.Settle(true));
        }

        [Test]
        public void Lock_LostOnce_WhenTheLockDrops()
        {
            var t = new LockTracker<Plate>();
            t.Offer(A);
            t.Settle(true);
            t.Offer(A);
            Assert.AreEqual(LockChange.Lost, t.Settle(false));
            Assert.IsNull(t.Locked);
            t.Offer(A);
            Assert.AreEqual(LockChange.None, t.Settle(false));
        }

        [Test]
        public void NothingLocked_NeverReportsAChange()
        {
            var t = new LockTracker<Plate>();
            t.Offer(null);
            Assert.AreEqual(LockChange.None, t.Settle(false));
            t.Offer(A);
            Assert.AreEqual(LockChange.None, t.Settle(false));
        }

        [Test]
        public void Hop_ToAnotherTarget_OffersNothingForOneFrame_ThenTheNewOne()
        {
            var t = new LockTracker<Plate>();
            t.Offer(A);
            t.Settle(true);

            // A stopped being lockable and the gaze is on B the same frame: hand over nothing,
            // so the lock drops (lost blip) before it can take B (lock tone).
            Assert.IsNull(t.Offer(B));
            Assert.AreEqual(LockChange.Lost, t.Settle(false));

            Assert.AreSame(B, t.Offer(B));
            Assert.AreEqual(LockChange.Gained, t.Settle(true));
            Assert.AreSame(B, t.Locked);
        }

        [Test]
        public void LockedTarget_NoLongerLockable_OffersNothing()
        {
            var t = new LockTracker<Plate>();
            t.Offer(A);
            t.Settle(true);
            Assert.IsNull(t.Offer(null));
            Assert.AreEqual(LockChange.Lost, t.Settle(false));
        }

        [Test]
        public void Settle_LockedWithNothingOffered_IsNotAGain()
        {
            // Guards against a lock reported with no target behind it.
            var t = new LockTracker<Plate>();
            t.Offer(null);
            Assert.AreEqual(LockChange.None, t.Settle(true));
            Assert.IsNull(t.Locked);
        }
    }
}
