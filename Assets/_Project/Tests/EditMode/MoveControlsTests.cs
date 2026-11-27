using IronLiturgy.Core;
using NUnit.Framework;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>Left-hand drive inputs count only while the hand holds the move stick.</summary>
    public class MoveControlsTests
    {
        [Test]
        public void NotHeld_EverythingIgnored()
        {
            var m = new MoveControls().Update(false, new Vector2(1, 1), true);
            Assert.AreEqual(Vector2.zero, m.Tilt);
            Assert.IsFalse(m.Dash);
        }

        [Test]
        public void Held_PassesTiltAndDash()
        {
            var m = new MoveControls().Update(true, new Vector2(0.3f, -0.4f), true);
            Assert.AreEqual(new Vector2(0.3f, -0.4f), m.Tilt);
            Assert.IsTrue(m.Dash);
        }
    }
}
