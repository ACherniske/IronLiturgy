using NUnit.Framework;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// Proves the EditMode test harness compiles and runs. Every later task's
    /// rule tests live beside this file in the same assembly.
    /// </summary>
    public class SmokeTests
    {
        [Test]
        public void Harness_Runs()
        {
            Assert.Pass();
        }
    }
}
