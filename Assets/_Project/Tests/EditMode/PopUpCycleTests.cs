using IronLiturgy.Core;
using NUnit.Framework;

namespace IronLiturgy.Tests
{
    /// <summary>A pop-up target: rises, stays up, drops; scores once while rising or up; expires once, even on a hitch.</summary>
    public class PopUpCycleTests
    {
        [Test]
        public void PopUp_RisesThenStaysUp()
        {
            var c = new PopUpCycle();
            Assert.IsTrue(c.PopUp());
            c.Tick(0.2f);
            Assert.AreEqual(TargetState.Rising, c.State);
            Assert.AreEqual(0.5f, c.Raise01, 1e-4);
            c.Tick(0.2f);
            Assert.AreEqual(TargetState.Up, c.State);
            Assert.AreEqual(1f, c.Raise01, 1e-4);
        }

        [Test]
        public void Expires_Once_ThenDrops()
        {
            var c = new PopUpCycle();
            c.PopUp();
            c.Tick(0.4f);
            Assert.IsFalse(c.Tick(5.9f));
            Assert.IsTrue(c.Tick(0.2f));
            Assert.AreEqual(TargetState.Dropping, c.State);
            Assert.IsFalse(c.Tick(0.4f));
            Assert.AreEqual(TargetState.Down, c.State);
            Assert.AreEqual(0f, c.Raise01, 1e-4);
        }

        [Test]
        public void LargeDt_ExpiresOnce()
        {
            var c = new PopUpCycle();
            c.PopUp();
            Assert.IsTrue(c.Tick(100f));
            Assert.AreEqual(TargetState.Down, c.State);
            Assert.IsFalse(c.Tick(100f));
        }

        [Test]
        public void Hit_OnlyOnce_AndOnlyWhileUpOrRising()
        {
            var c = new PopUpCycle();
            Assert.IsFalse(c.Hit());   // down
            c.PopUp();
            c.Tick(0.1f);
            Assert.IsTrue(c.CanBeHit);
            Assert.IsTrue(c.Hit());
            Assert.AreEqual(TargetState.Broken, c.State);
            Assert.IsFalse(c.Hit());
            Assert.IsFalse(c.CanBeHit);
            var d = new PopUpCycle();
            d.PopUp();
            d.Tick(6.5f);              // dropping
            Assert.IsFalse(d.Hit());
        }

        [Test]
        public void Broken_DoesNotExpire_AndPopsUpAgain()
        {
            var c = new PopUpCycle();
            c.PopUp();
            c.Tick(0.5f);
            c.Hit();
            Assert.IsFalse(c.Tick(100f));
            Assert.AreEqual(TargetState.Broken, c.State);
            Assert.IsTrue(c.PopUp());
            Assert.AreEqual(TargetState.Rising, c.State);
            Assert.AreEqual(0f, c.SecondsUp, 1e-4);
        }

        [Test]
        public void PopUp_Ignored_WhileAlreadyUp()
        {
            var c = new PopUpCycle();
            c.PopUp();
            c.Tick(1f);
            Assert.IsFalse(c.PopUp());
        }

        [Test]
        public void SecondsUp_CountsFromPopUp()
        {
            var c = new PopUpCycle();
            c.PopUp();
            c.Tick(0.4f);
            c.Tick(1.1f);
            Assert.AreEqual(1.5f, c.SecondsUp, 1e-4);
        }

        [Test]
        public void ResetDown_FromAnyState_LeavesItDownAndQuiet()
        {
            // Plan 4's trial manager puts every target down between trials (Task 12 hook).
            var c = new PopUpCycle();
            c.PopUp();
            c.Tick(1f);
            c.ResetDown();
            Assert.AreEqual(TargetState.Down, c.State);
            Assert.AreEqual(0f, c.Raise01);
            Assert.IsFalse(c.CanBeHit);
            Assert.IsFalse(c.Tick(100f), "a reset target never expires");
            Assert.IsTrue(c.PopUp(), "and pops up again");

            var broken = new PopUpCycle();
            broken.PopUp();
            broken.Tick(0.5f);
            broken.Hit();
            broken.ResetDown();
            Assert.AreEqual(TargetState.Down, broken.State);
        }
    }
}
