using IronLiturgy.Core;
using NUnit.Framework;

namespace IronLiturgy.Tests
{
    /// <summary>After power-on the mech drives only once the gear lever has passed through Stop; power loss re-arms it.</summary>
    public class NeutralInterlockTests
    {
        [Test]
        public void Dead_NeverDrives()
        {
            Assert.IsFalse(new NeutralInterlock().Update(false, ThrottleStep.Stop));
        }

        [Test]
        public void PowerOn_InGear_WaitsForStop()
        {
            var n = new NeutralInterlock();
            Assert.IsFalse(n.Update(true, ThrottleStep.Walk));
            Assert.IsTrue(n.Update(true, ThrottleStep.Stop));
            Assert.IsTrue(n.Update(true, ThrottleStep.FastWalk));
        }

        [Test]
        public void PowerLoss_RearmsTheInterlock()
        {
            var n = new NeutralInterlock();
            n.Update(true, ThrottleStep.Stop);
            Assert.IsFalse(n.Update(false, ThrottleStep.Walk));
            Assert.IsFalse(n.Update(true, ThrottleStep.Walk));
        }
    }
}
