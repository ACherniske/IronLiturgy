using IronLiturgy.Core;
using NUnit.Framework;

namespace IronLiturgy.Tests
{
    /// <summary>Cold start: seat the cell, then switches 1, 2, 3 in order; power comes on at switch 3.</summary>
    public class StartupSequenceTests
    {
        [Test]
        public void Starts_Dead()
        {
            var s = new StartupSequence();
            Assert.IsFalse(s.CellSeated);
            Assert.AreEqual(0, s.SwitchesOn);
            Assert.IsFalse(s.Powered);
        }

        [Test]
        public void Switches_Dead_WithoutCell()
        {
            var s = new StartupSequence();
            Assert.AreEqual(SwitchResult.Dead, s.Flip(0));
            Assert.AreEqual(0, s.SwitchesOn);
        }

        [Test]
        public void InOrder_PowersOnAtSwitch3()
        {
            var s = new StartupSequence();
            Assert.IsTrue(s.SeatCell());
            Assert.AreEqual(SwitchResult.Accepted, s.Flip(0));
            Assert.AreEqual(SwitchResult.Accepted, s.Flip(1));
            Assert.IsFalse(s.Powered);
            Assert.AreEqual(SwitchResult.Accepted, s.Flip(2));
            Assert.IsTrue(s.Powered);
        }

        [Test]
        public void WrongSwitch_Refused_ProgressKept()
        {
            var s = new StartupSequence();
            s.SeatCell();
            s.Flip(0);
            Assert.AreEqual(SwitchResult.Wrong, s.Flip(2));
            Assert.AreEqual(1, s.SwitchesOn);
            Assert.IsFalse(s.Powered);
            Assert.AreEqual(SwitchResult.Accepted, s.Flip(1));
        }

        [Test]
        public void AlreadyOn_Ignored()
        {
            var s = new StartupSequence();
            s.SeatCell();
            s.Flip(0);
            Assert.AreEqual(SwitchResult.AlreadyOn, s.Flip(0));
            Assert.AreEqual(1, s.SwitchesOn);
        }

        [Test]
        public void SeatCell_OnlyOnce()
        {
            var s = new StartupSequence();
            Assert.IsTrue(s.SeatCell());
            Assert.IsFalse(s.SeatCell());
        }

        [Test]
        public void ColdStart_ResetsEverything()
        {
            var s = new StartupSequence(true);
            s.ColdStart();
            Assert.IsFalse(s.Powered);
            Assert.IsFalse(s.CellSeated);
            Assert.AreEqual(0, s.SwitchesOn);
            Assert.AreEqual(SwitchResult.Dead, s.Flip(0));
        }

        [Test]
        public void Powered_IgnoresASwitchPastTheThird()
        {
            var s = new StartupSequence(true);
            Assert.AreEqual(SwitchResult.Wrong, s.Flip(3));
            Assert.AreEqual(3, s.SwitchesOn);
            Assert.IsTrue(s.Powered, "power does not drop silently");
        }

        [Test]
        public void StartPowered_SkipsTheSequence()
        {
            var s = new StartupSequence(true);
            Assert.IsTrue(s.Powered);
            Assert.IsTrue(s.CellSeated);
            Assert.AreEqual(3, s.SwitchesOn);
        }
    }
}
