using IronLiturgy.Core;
using NUnit.Framework;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The gate turned round (chair plan Task 4f, the throttle): four gears Reverse [0, 0.20), Stop
    /// [0.20, 0.45), Walk [0.45, 0.75), Fast [0.75, 1], the gate at 0.185 inside Reverse. From Stop the
    /// lever can't come back into Reverse unless lifted; forward out of Reverse is free. K8's forward
    /// gate is <see cref="KitLeverTests"/>' and unchanged.
    /// </summary>
    public class GatedDetentsBackTests
    {
        static readonly float[] Edges = { 0f, 0.20f, 0.45f, 0.75f };
        const float Gate = 0.185f;

        static GatedDetents Rule() => new GatedDetents(Edges, 0.03f, 0, Gate, true);

        static GatedDetents InReverse()
        {
            var g = Rule();
            g.Update(0.10f, true);
            Assert.AreEqual(0, g.Current, "set-up: lifted into Reverse");
            return g;
        }

        [Test]
        public void StartsInStop()
        {
            Assert.AreEqual(1, Rule().Current);
        }

        [Test]
        public void FromStop_HoldsAtTheGate_UnlessLifted()
        {
            var g = Rule();
            Assert.AreEqual(Gate, g.Clamp(0.10f, false), 1e-5f, "held at the gate");
            Assert.AreEqual(0.30f, g.Clamp(0.30f, false), 1e-5f, "free in front of it");
            Assert.IsFalse(g.Update(0.185f, false));
            Assert.AreEqual(1, g.Current, "still Stop");
            Assert.IsFalse(g.Update(0.0f, false));
            Assert.AreEqual(1, g.Current, "a hand pulled right back: still Stop");
        }

        [Test]
        public void FastShoveBack_FromFast_StopsAtTheGate()
        {
            var g = Rule();
            g.Update(0.9f, false);
            Assert.AreEqual(3, g.Current, "set-up: Fast");
            Assert.AreEqual(Gate, g.Clamp(0.0f, false), 1e-5f);
            g.Update(0.0f, false);
            Assert.AreEqual(1, g.Current, "one shove back ends in Stop, not Reverse");
        }

        [Test]
        public void Lifted_EntersReverse_ThenTheLiftMayDrop()
        {
            var g = Rule();
            Assert.AreEqual(0.10f, g.Clamp(0.10f, true), 1e-5f, "lifted: past the gate");
            Assert.IsTrue(g.Update(0.10f, true));
            Assert.AreEqual(0, g.Current, "Reverse");
            Assert.AreEqual(0.05f, g.Clamp(0.05f, false), 1e-5f, "behind the gate the lift can drop");
            g.Update(0.05f, false);
            Assert.AreEqual(0, g.Current);
        }

        [Test]
        public void ForwardOutOfReverse_IsFree()
        {
            var g = InReverse();
            Assert.AreEqual(0.6f, g.Clamp(0.6f, false), 1e-5f);
            Assert.IsTrue(g.Update(0.6f, false));
            Assert.AreEqual(2, g.Current, "Walk");
        }

        [Test]
        public void ShutsAgain_OnceForwardOfTheGate()
        {
            var g = InReverse();
            g.Update(0.30f, false);
            Assert.AreEqual(1, g.Current, "set-up: back in Stop");
            Assert.AreEqual(Gate, g.Clamp(0.10f, false), 1e-5f, "the gate holds again");
        }

        [Test]
        public void Release_InReverse_StaysWhereItIs()
        {
            var g = InReverse();
            Assert.AreEqual(0.08f, g.Release(0.08f), 1e-5f);
            Assert.AreEqual(0, g.Current);
        }

        [Test]
        public void Release_BetweenGateAndStop_SettlesToStop()
        {
            var g = Rule();
            Assert.AreEqual(0.20f, g.Release(0.19f), 1e-5f);
            Assert.AreEqual(1, g.Current);
            Assert.AreEqual(0.20f, g.Release(Gate), 1e-5f, "let go right at the gate");
            Assert.AreEqual(1, g.Current);
        }

        [Test]
        public void Release_ElsewhereStays()
        {
            var g = Rule();
            Assert.AreEqual(0.6f, g.Release(0.6f), 1e-5f);
            Assert.AreEqual(2, g.Current);
        }

        // Review finding 2 (2026-12-08): a let-go inside an edge's hysteresis window kept no hysteresis.
        [Test]
        public void Release_InsideAWindow_KeepsTheBand()
        {
            var g = Rule();
            g.Update(0.60f, false);
            g.Update(0.44f, false);
            Assert.AreEqual(2, g.Current, "set-up: still Walk inside the window");
            Assert.AreEqual(0.44f, g.Release(0.44f), 1e-5f, "stays where it is");
            Assert.AreEqual(2, g.Current, "let go: still Walk");

            var h = Rule();
            h.Update(0.46f, false);
            Assert.AreEqual(1, h.Current, "set-up: still Stop just past the edge");
            h.Release(0.46f);
            Assert.AreEqual(1, h.Current, "let go: still Stop");
        }

        [Test]
        public void Release_LiftedJustBehindTheGate_StaysStop()
        {
            var g = Rule();
            g.Update(0.175f, true);
            Assert.AreEqual(1, g.Current, "set-up: behind the gate, inside the window");
            g.Release(0.175f);
            Assert.AreEqual(1, g.Current, "let go: no change into Reverse");
        }

        [Test]
        public void Release_JustOutOfReverse_SettlesIntoStop()
        {
            var g = InReverse();
            g.Update(0.21f, false);
            Assert.AreEqual(0, g.Current, "set-up: still Reverse inside the window");
            Assert.AreEqual(0.20f, g.Release(0.21f), 1e-5f, "on to Stop's stop, not left in Stop's travel reading Reverse");
            Assert.AreEqual(1, g.Current);
        }

        [Test]
        public void Edges_DoNotChatter()
        {
            var g = Rule();
            g.Update(0.60f, false);
            int changes = 0;
            for (int i = 0; i < 20; i++)
                if (g.Update(i % 2 == 0 ? 0.43f : 0.47f, false)) changes++;
            Assert.LessOrEqual(changes, 1);
        }
    }
}
