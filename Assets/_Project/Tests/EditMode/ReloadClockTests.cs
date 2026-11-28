using IronLiturgy.Core;
using NUnit.Framework;

namespace IronLiturgy.Tests
{
    /// <summary>Times each reload from the empty box's kick-out to the prime; the first chain is not a reload.</summary>
    public class ReloadClockTests
    {
        [Test]
        public void Times_FromKickOutToPrime()
        {
            var c = new ReloadClock();
            c.Started(); c.Tick(1.5f); c.Tick(1f);
            Assert.AreEqual(2.5f, c.Finished(), 1e-4);
            Assert.AreEqual(2.5f, c.LastSeconds, 1e-4);
            Assert.AreEqual(1, c.Count);
            Assert.IsFalse(c.Running);
        }

        [Test]
        public void Average_OverReloads()
        {
            var c = new ReloadClock();
            c.Started(); c.Tick(2.5f); c.Finished();
            c.Started(); c.Tick(3.5f); c.Finished();
            Assert.AreEqual(3f, c.AverageSeconds, 1e-4);
            Assert.AreEqual(2, c.Count);
        }

        [Test]
        public void Finished_WithoutStart_IsNotAReload()
        {
            var c = new ReloadClock();
            c.Tick(5f);
            Assert.AreEqual(-1f, c.Finished());
            Assert.AreEqual(0, c.Count);
            Assert.AreEqual(0f, c.AverageSeconds);
        }

        [Test]
        public void Cancel_StopsWithoutCounting()
        {
            var c = new ReloadClock();
            c.Started(); c.Tick(2f); c.Finished();
            c.Started(); c.Tick(20f);
            c.Cancel();
            Assert.IsFalse(c.Running);
            Assert.AreEqual(1, c.Count, "a cancelled reload is not counted");
            Assert.AreEqual(2f, c.AverageSeconds, 1e-4);
            c.Started(); c.Tick(6f);
            Assert.AreEqual(6f, c.Finished(), 1e-4, "the next reload starts from zero");
        }

        [Test]
        public void SecondStart_DoesNotRestartTheClock()
        {
            var c = new ReloadClock();
            c.Started(); c.Tick(2f); c.Started(); c.Tick(1f);
            Assert.AreEqual(3f, c.Finished(), 1e-4);
        }
    }
}
