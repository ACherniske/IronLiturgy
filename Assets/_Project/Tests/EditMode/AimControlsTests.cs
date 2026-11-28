using IronLiturgy.Core;
using NUnit.Framework;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// Right-hand aim inputs: they count only while the hand holds the aim stick, and a
    /// thumbstick flick steps the range once per flick.
    /// </summary>
    public class AimControlsTests
    {
        [Test]
        public void NotHeld_EverythingIgnored()
        {
            var a = new AimControls().Update(false, new Vector2(1, 1), true, true, 1f, true);
            Assert.AreEqual(Vector2.zero, a.Tilt);
            Assert.IsFalse(a.Fire);
            Assert.IsFalse(a.Lase);
            Assert.AreEqual(0, a.RangeStep);
            Assert.IsFalse(a.ToggleMode);
        }

        [Test]
        public void Held_PassesTiltFireLaseAndModeClick()
        {
            var a = new AimControls().Update(true, new Vector2(0.3f, -0.4f), true, true, 0f, true);
            Assert.AreEqual(new Vector2(0.3f, -0.4f), a.Tilt);
            Assert.IsTrue(a.Fire);
            Assert.IsTrue(a.Lase);
            Assert.IsTrue(a.ToggleMode);
        }

        [Test]
        public void ReturnTorso_OnlyWhileHeld()
        {
            var c = new AimControls();
            Assert.IsTrue(c.Update(true, Vector2.zero, false, false, 0f, false, returnPressed: true).ReturnTorso);
            Assert.IsFalse(c.Update(false, Vector2.zero, false, false, 0f, false, returnPressed: true).ReturnTorso);
            Assert.IsFalse(c.Update(true, Vector2.zero, false, false, 0f, false).ReturnTorso);
        }

        [Test]
        public void RangeFlick_StepsOncePerFlick()
        {
            var c = new AimControls();
            Assert.AreEqual(+1, c.Update(true, Vector2.zero, false, false, 0.9f, false).RangeStep);
            Assert.AreEqual(0, c.Update(true, Vector2.zero, false, false, 0.9f, false).RangeStep);
            Assert.AreEqual(0, c.Update(true, Vector2.zero, false, false, 0.1f, false).RangeStep);
            Assert.AreEqual(-1, c.Update(true, Vector2.zero, false, false, -0.9f, false).RangeStep);
        }

        [Test]
        public void RangeFlick_ReArmsOnRelease()
        {
            var c = new AimControls();
            c.Update(true, Vector2.zero, false, false, 0.9f, false);
            c.Update(false, Vector2.zero, false, false, 0.9f, false);      // let go: reads centred, re-arms
            Assert.AreEqual(+1, c.Update(true, Vector2.zero, false, false, 0.9f, false).RangeStep);
        }
    }
}
