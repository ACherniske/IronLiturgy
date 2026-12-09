using IronLiturgy.Core;
using NUnit.Framework;
using UnityEngine;

namespace IronLiturgy.Tests
{
    // Cockpit move plan Task 1b: the windscreen HUD's look, set by AVIONICS, HUD BRT, HUD COLOR and MASTER CAUTION.
    public class HudFaceTests
    {
        static string Compass(float deg)
        {
            var buf = new char[64];
            int n = HudFace.WriteCompass(deg, buf);
            return new string(buf, 0, n);
        }

        [Test]
        public void Brightness_DimToBright()
        {
            Assert.AreEqual(0.35f, HudFace.Brightness(0, 5), 1e-4f);
            Assert.AreEqual(1f, HudFace.Brightness(4, 5), 1e-4f);
            Assert.AreEqual(0.675f, HudFace.Brightness(2, 5), 1e-4f);
            Assert.AreEqual(1f, HudFace.Brightness(0, 1), 1e-4f, "a one-position knob is full bright");
        }

        [Test]
        public void Phosphor_AmberOrGreen_ScaledByBrightness()
        {
            Color amber = HudFace.Phosphor(true, 1f), green = HudFace.Phosphor(false, 1f);
            Assert.Greater(amber.r, amber.g, "amber: red over green");
            Assert.Greater(green.g, green.r, "green: green over red");
            Color dim = HudFace.Phosphor(true, 0.35f);
            Assert.AreEqual(amber.r * 0.35f, dim.r, 1e-4f);
            Assert.AreEqual(1f, dim.a, "alpha stays whole: brightness is the colour's");
        }

        [Test]
        public void Compass_TapeRoundTheNearestTen_Bracketed()
        {
            Assert.AreEqual("330  340 [350] 000  010", Compass(351f));
            Assert.AreEqual("340  350 [000] 010  020", Compass(-2f));
            Assert.AreEqual("070  080 [090] 100  110", Compass(94.9f));
            Assert.AreEqual("340  350 [000] 010  020", Compass(722f), "wraps past a full turn");
        }

        [Test]
        public void Boot_TypesIn_OverBootSeconds()
        {
            Assert.AreEqual(0, HudFace.BootCharacters(0f, 40));
            Assert.AreEqual(20, HudFace.BootCharacters(HudFace.BootSeconds / 2f, 40));
            Assert.AreEqual(40, HudFace.BootCharacters(HudFace.BootSeconds, 40));
            Assert.AreEqual(40, HudFace.BootCharacters(99f, 40));
        }

        [Test]
        public void Range_TheNumberAlone_AutoBoxBlinksInAuto()
        {
            Assert.AreEqual("074", HudText.RangeNumber(73.6f));
            Assert.AreEqual("150", HudText.RangeNumber(150f));
            Assert.AreSame(HudText.RangeNumber(74f), HudText.RangeNumber(74.2f), "cached: no garbage");
            Assert.IsFalse(HudFace.AutoBoxShown(RangeMode.Manual, 0.1f), "MAN: no AUTO box");
            Assert.IsTrue(HudFace.AutoBoxShown(RangeMode.Auto, 0.1f), "AUTO: lit the first half of each second");
            Assert.IsFalse(HudFace.AutoBoxShown(RangeMode.Auto, 0.6f));
        }

        [Test]
        public void Caution_ShownWhileTheMasterCautionIsLit()
        {
            Assert.IsFalse(HudFace.CautionShown(LampMode.Off, 0.1f));
            Assert.IsTrue(HudFace.CautionShown(LampMode.On, 0.7f));
            Assert.IsTrue(HudFace.CautionShown(LampMode.Dim, 0.7f));
            Assert.IsTrue(HudFace.CautionShown(LampMode.Blink, 0.1f), "blinks: lit in the first half of each half second");
            Assert.IsFalse(HudFace.CautionShown(LampMode.Blink, 0.35f));
        }
    }
}
