using IronLiturgy.Core;
using NUnit.Framework;

namespace IronLiturgy.Tests
{
    /// <summary>The covered Master Arm switch: the cover must be up to arm, and closing it safes the gun.</summary>
    public class MasterArmTests
    {
        [Test]
        public void Starts_Safe_WithCoverClosed()
        {
            var m = new MasterArm();
            Assert.IsFalse(m.Armed);
            Assert.IsFalse(m.CoverOpen);
        }

        [Test]
        public void Switch_Refused_WhileCoverClosed()
        {
            var m = new MasterArm();
            Assert.IsFalse(m.ToggleSwitch());
            Assert.IsFalse(m.Armed);
        }

        [Test]
        public void Arms_AndSafes_WithCoverOpen()
        {
            var m = new MasterArm();
            m.ToggleCover();
            Assert.IsTrue(m.ToggleSwitch());
            Assert.IsTrue(m.Armed);
            Assert.IsTrue(m.ToggleSwitch());
            Assert.IsFalse(m.Armed);
        }

        [Test]
        public void ClosingCover_ForcesSafe()
        {
            var m = new MasterArm();
            m.ToggleCover();
            m.ToggleSwitch();
            m.ToggleCover();
            Assert.IsFalse(m.CoverOpen);
            Assert.IsFalse(m.Armed);
        }

        [Test]
        public void StartArmed_OpensCoverAndArms()
        {
            var m = new MasterArm(true);
            Assert.IsTrue(m.CoverOpen);
            Assert.IsTrue(m.Armed);
        }
    }
}
