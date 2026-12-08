using System.Collections.Generic;
using IronLiturgy.Core;
using NUnit.Framework;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The chair's fold rule (plan 2026-12-06 pilot chair, Task 4): 0 out, 1 in, about 1.5 s eased;
    /// turns back from where it is; a held stick keeps a locked-in fold from leaving but never stops
    /// one already moving; one event per arrival, even on a long frame.
    /// </summary>
    public class FoldSwingTests
    {
        const float Dt = 1f / 72f;
        const float MaxStep = 1f / (72f * 1.5f) + 1e-4f;

        // Ticks for about this many seconds; returns the events that were not None.
        static List<FoldEvent> Run(FoldSwing f, bool wantIn, bool held, float seconds)
        {
            var events = new List<FoldEvent>();
            int n = (int)System.Math.Round(seconds * 72f);
            for (int i = 0; i < n; i++)
            {
                FoldEvent e = f.Tick(wantIn, held, Dt);
                if (e != FoldEvent.None) events.Add(e);
            }

            return events;
        }

        static FoldSwing LockedInRule()
        {
            var f = new FoldSwing();
            Run(f, true, false, 2f);
            Assert.IsTrue(f.LockedIn, "setup: locked in");
            return f;
        }

        [Test]
        public void Starts_Out_AndLocked()
        {
            var f = new FoldSwing();
            Assert.AreEqual(0f, f.Position);
            Assert.IsTrue(f.LockedOut);
            Assert.IsFalse(f.LockedIn);
        }

        [Test]
        public void WantIn_ReachesIn_InAboutOneAndAHalfSeconds()
        {
            var f = new FoldSwing();
            Run(f, true, false, 1.40f);
            Assert.IsFalse(f.LockedIn, "in already at 1.40 s");
            Assert.Greater(f.Position, 0.85f);
            Run(f, true, false, 0.15f);
            Assert.IsTrue(f.LockedIn, "not in by 1.55 s");
            Assert.AreEqual(1f, f.Position);
        }

        [Test]
        public void Eased_IsSlowAtTheEnds()
        {
            var f = new FoldSwing();
            f.Tick(true, false, 0.15f);
            Assert.AreEqual(0.1f, f.Position, 1e-4f);
            Assert.Less(f.Eased, 0.1f);
            f.Tick(true, false, 0.6f);
            Assert.AreEqual(0.5f, f.Position, 1e-4f);
            Assert.AreEqual(0.5f, f.Eased, 0.01f);
        }

        [Test]
        public void Reverse_MidSwing_TurnsBackFromWhereItIs()
        {
            var f = new FoldSwing();
            Run(f, true, false, 0.75f);
            Assert.AreEqual(0.5f, f.Position, 0.01f);
            float last = f.Position;
            for (int i = 0; i < 72; i++)
            {
                f.Tick(false, false, Dt);
                Assert.Less(f.Position, last + 1e-6f, "tick " + i + " did not fall");
                Assert.LessOrEqual(last - f.Position, MaxStep, "tick " + i + " jumped");
                last = f.Position;
            }

            Assert.AreEqual(0f, f.Position, 1e-4f);
            Assert.IsTrue(f.LockedOut);
        }

        [Test]
        public void HeldStick_KeepsBothIn_UntilBothReleased()
        {
            var f = LockedInRule();
            List<FoldEvent> waiting = Run(f, false, true, 3f);
            CollectionAssert.IsEmpty(waiting, "events while held");
            Assert.IsTrue(f.LockedIn);
            Assert.AreEqual(1f, f.Position);
            Assert.AreEqual(FoldEvent.StartedOut, f.Tick(false, false, Dt));
            Run(f, false, false, 1.40f);
            Assert.IsFalse(f.LockedOut, "out already");
            Run(f, false, false, 0.15f);
            Assert.IsTrue(f.LockedOut);
        }

        [Test]
        public void Held_NeverStartsOrStopsAMovingFold()
        {
            var f = new FoldSwing();
            Run(f, true, false, 0.5f);
            float p = f.Position;
            Run(f, true, true, 0.5f);
            Assert.Greater(f.Position, p + 0.3f, "held stopped a fold moving in");
            Run(f, true, true, 0.6f);
            Assert.IsTrue(f.LockedIn);

            Run(f, false, false, 0.5f);
            p = f.Position;
            Assert.Less(p, 0.9f);
            Run(f, false, true, 0.5f);
            Assert.Less(f.Position, p - 0.3f, "held stopped a fold moving out");
            Run(f, false, true, 0.6f);
            Assert.IsTrue(f.LockedOut);
        }

        [Test]
        public void BatteryBackOn_WhileWaiting_NothingMoves()
        {
            var f = LockedInRule();
            Run(f, false, true, 1f);
            Assert.AreEqual(FoldEvent.None, f.Tick(true, true, Dt));
            Assert.AreEqual(FoldEvent.None, f.Tick(true, false, Dt));
            Assert.IsTrue(f.LockedIn);
            Assert.AreEqual(1f, f.Position);
        }

        [Test]
        public void Events_FireOncePerArrival()
        {
            var f = new FoldSwing();
            var events = Run(f, true, false, 2f);
            events.AddRange(Run(f, false, false, 2f));
            CollectionAssert.AreEqual(
                new[] { FoldEvent.StartedIn, FoldEvent.LockedIn, FoldEvent.StartedOut, FoldEvent.LockedOut },
                events);
        }

        [Test]
        public void LongFrame_ClampsAtTheEnd_AndLocksOnce()
        {
            var f = new FoldSwing();
            Assert.AreEqual(FoldEvent.LockedIn, f.Tick(true, false, 5f));
            Assert.AreEqual(1f, f.Position);
            Assert.AreEqual(1f, f.Eased);
            Assert.AreEqual(FoldEvent.None, f.Tick(true, false, 5f));
            Assert.AreEqual(FoldEvent.LockedOut, f.Tick(false, false, 0.5f * 5f));
            Assert.AreEqual(0f, f.Position);
            Assert.AreEqual(FoldEvent.None, f.Tick(false, false, 5f));
        }

        [Test]
        public void ZeroDt_ChangesNothing()
        {
            var f = new FoldSwing();
            Assert.AreEqual(FoldEvent.None, f.Tick(true, false, 0f));
            Assert.AreEqual(FoldEvent.None, f.Tick(true, false, -1f));
            Assert.AreEqual(FoldEvent.None, f.Tick(true, false, float.NaN));
            Assert.AreEqual(0f, f.Position);
            Assert.IsTrue(f.LockedOut);
        }
    }
}
