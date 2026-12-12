using IronLiturgy.Core;
using NUnit.Framework;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The chain-fed reload steps: open the breech lid, mount a box, lay the chain, close the lid,
    /// pull the prime lever. Out-of-order steps are refused; opening the lid loses the prime and
    /// kicks out only an empty box.
    /// </summary>
    public class ChainFeedTests
    {
        [Test]
        public void Starts_NoBox_LidClosed()
        {
            var f = new ChainFeed();
            Assert.AreEqual(FeedStatus.NoBox, f.Status);
            Assert.IsFalse(f.LidOpen);
            Assert.AreEqual(0, f.Rounds);
        }

        [Test]
        public void MountedWithTheLidShut_SaysOpenLid()
        {
            var f = new ChainFeed();
            Assert.IsTrue(f.MountBox(12));
            Assert.AreEqual(FeedStatus.OpenLid, f.Status, "the chain cannot be laid with the lid shut");
            f.OpenLid();
            Assert.AreEqual(FeedStatus.LayChain, f.Status);
        }

        [Test]
        public void FullRitual_MakesReady()
        {
            var f = new ChainFeed();
            f.OpenLid();
            Assert.IsTrue(f.MountBox(12)); Assert.AreEqual(FeedStatus.LayChain, f.Status);
            Assert.IsTrue(f.LayChain()); Assert.AreEqual(FeedStatus.CloseLid, f.Status);
            Assert.IsTrue(f.CloseLid()); Assert.AreEqual(FeedStatus.Prime, f.Status);
            Assert.IsTrue(f.Prime()); Assert.AreEqual(FeedStatus.Ready, f.Status);
            Assert.AreEqual(12, f.Rounds);
        }

        [Test]
        public void LayChain_NeedsOpenLid_AndABox()
        {
            var f = new ChainFeed();
            Assert.IsFalse(f.LayChain(), "no box");
            f.MountBox(12);
            Assert.IsFalse(f.LayChain(), "lid shut");
            f.OpenLid();
            Assert.IsTrue(f.LayChain());
            Assert.IsFalse(f.LayChain(), "already laid");
        }

        [Test]
        public void Prime_NeedsChainLaid_AndLidClosed()
        {
            var f = new ChainFeed();
            f.OpenLid(); f.MountBox(12); f.CloseLid();
            Assert.IsFalse(f.Prime(), "chain not laid");
            f.OpenLid(); f.LayChain();
            Assert.IsFalse(f.Prime(), "lid open");
            f.CloseLid();
            Assert.IsTrue(f.Prime());
            Assert.IsFalse(f.Prime(), "already primed");
        }

        [Test]
        public void OpeningLid_LosesThePrime_ButKeepsALiveBox()
        {
            var f = new ChainFeed();
            f.LoadReady(12);
            Assert.IsTrue(f.OpenLid(), "it was shut");   // weapon arm Task 5: true when the lid was shut (was: an eject)
            Assert.IsFalse(f.OpenLid(), "already open");
            Assert.IsTrue(f.BoxMounted);
            Assert.AreEqual(FeedStatus.CloseLid, f.Status);
            f.CloseLid();
            Assert.AreEqual(FeedStatus.Prime, f.Status);
            Assert.IsFalse(f.TakeRound());
        }

        [Test]
        public void TakeRound_OnlyWhenReady_AndRunsOut()
        {
            var f = new ChainFeed();
            Assert.IsFalse(f.TakeRound());
            f.LoadReady(2);
            Assert.IsTrue(f.TakeRound());
            Assert.IsTrue(f.TakeRound());
            Assert.AreEqual(FeedStatus.Empty, f.Status);
            Assert.IsFalse(f.TakeRound());
            Assert.AreEqual(0, f.Rounds);
        }

        [Test]
        public void OpenLid_LeavesAnEmptyBoxMounted()
        {
            // Weapon arm plan Task 5 (design 6): opening the lid no longer throws the box out; the tip lever does.
            var f = new ChainFeed();
            f.LoadReady(1);
            f.TakeRound();
            Assert.IsTrue(f.BoxMounted);
            Assert.IsFalse(f.MountBox(12));
            Assert.AreEqual(FeedStatus.Empty, f.Status, "empty, lid shut: open the lid");
            Assert.IsTrue(f.OpenLid());
            Assert.IsTrue(f.BoxMounted, "still mounted");
            Assert.AreEqual(FeedStatus.DumpBox, f.Status, "empty, lid open: dump it");
        }

        [Test]
        public void Dump_OnlyWithTheLidOpen()
        {
            var f = new ChainFeed();
            Assert.IsFalse(f.CanDump);
            Assert.IsFalse(f.Dump(), "no box");
            f.LoadReady(1);
            f.TakeRound();
            Assert.IsFalse(f.CanDump, "lid shut: the belt isn't free");
            Assert.IsFalse(f.Dump());
            Assert.IsTrue(f.BoxMounted);
            f.OpenLid();
            Assert.IsTrue(f.CanDump);
            Assert.IsTrue(f.Dump());
            Assert.IsFalse(f.BoxMounted);
            Assert.IsFalse(f.ChainLaid);
            Assert.AreEqual(FeedStatus.NoBox, f.Status);
            Assert.IsFalse(f.Dump(), "nothing left to dump");
        }

        [Test]
        public void Dump_TakesAFullBoxToo()
        {
            var f = new ChainFeed();
            f.LoadReady(12);
            f.OpenLid();
            Assert.IsTrue(f.Dump(), "a full box goes too, and is lost");
            Assert.IsFalse(f.BoxMounted);
            Assert.AreEqual(0, f.Rounds);
            Assert.IsTrue(f.MountBox(12), "the mount takes the next box");
        }

        [Test]
        public void MountBox_Refused_WhenOccupied_OrBoxEmpty()
        {
            var f = new ChainFeed();
            Assert.IsFalse(f.MountBox(0));
            Assert.IsTrue(f.MountBox(12));
            Assert.IsFalse(f.MountBox(12));
            Assert.AreEqual(12, f.Rounds);
        }

        [Test]
        public void LoadReady_SkipsTheRitual_AndClearResets()
        {
            var f = new ChainFeed();
            f.LoadReady(4);
            Assert.AreEqual(FeedStatus.Ready, f.Status);
            Assert.AreEqual(4, f.Rounds);
            Assert.IsFalse(f.LidOpen);
            f.Clear();
            Assert.AreEqual(FeedStatus.NoBox, f.Status);
            Assert.AreEqual(0, f.Rounds);
        }
    }
}
