using IronLiturgy.Core;
using NUnit.Framework;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The canopy HUD's text boxes (range, arm state, ammo, gear) and where an aim direction
    /// lands on the flat canopy glass (the pitch marker's scale).
    /// </summary>
    public class HudTextTests
    {
        [Test]
        public void Range_Formats()
        {
            Assert.AreEqual("RNG 074 AUTO", HudText.Range(74.4f, RangeMode.Auto, false));
            Assert.AreEqual("RNG 050 MAN", HudText.Range(50f, RangeMode.Manual, false));
            Assert.AreEqual("RNG 074 LASE", HudText.Range(73.6f, RangeMode.Manual, true));
        }

        [Test]
        public void ArmAndAmmo_Format()
        {
            Assert.AreEqual("SAFE", HudText.Arm(false));
            Assert.AreEqual("ARMED", HudText.Arm(true));
            Assert.AreEqual("AMMO 07", HudText.Ammo(7));
            Assert.AreEqual("AMMO 24", HudText.Ammo(24));
        }

        [Test]
        public void Gear_Formats()
        {
            Assert.AreEqual("GEAR N", HudText.Gear(ThrottleStep.Stop));
            Assert.AreEqual("GEAR N", HudText.Gear(ThrottleStep.Reverse));
            Assert.AreEqual("GEAR WALK", HudText.Gear(ThrottleStep.Walk));
            Assert.AreEqual("GEAR FAST", HudText.Gear(ThrottleStep.FastWalk));
        }

        [Test]
        public void Envelope_MapsAnglesOntoGlass()
        {
            Assert.AreEqual(Vector2.zero, EnvelopeMap.ToGlass(Vector2.zero, 0.87f));
            var p = EnvelopeMap.ToGlass(new Vector2(20f, 0f), 0.87f);
            Assert.AreEqual(0.3167f, p.x, 1e-3);
            Assert.AreEqual(0f, p.y, 1e-4);
            var q = EnvelopeMap.ToGlass(new Vector2(0f, -10f), 0.87f);
            Assert.AreEqual(-0.1534f, q.y, 1e-3);
        }

        [Test]
        public void Envelope_PitchSpreadsWithYaw()
        {
            // Off to the side the glass is farther along the ray, so the same pitch sits higher.
            var p = EnvelopeMap.ToGlass(new Vector2(20f, 10f), 0.87f);
            Assert.AreEqual(0.3167f, p.x, 1e-3);
            Assert.AreEqual(0.1633f, p.y, 1e-3);
        }
    }
}
