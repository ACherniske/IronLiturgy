using System;
using System.Linq;
using IronLiturgy.Core;
using NUnit.Framework;

namespace IronLiturgy.Tests
{
    /// <summary>The cockpit's electrics as rules (cockpit finish Task 8): the bus, and a breaker per circuit.</summary>
    public class ElectricBusTests
    {
        static readonly Circuit[] All = (Circuit[])Enum.GetValues(typeof(Circuit));

        static ElectricBus Live()
        {
            var bus = new ElectricBus();
            bus.Set(true, true);
            return bus;
        }

        [Test]
        public void SixteenCircuits_InTheBreakersOrder()
        {
            // The order BREAKERS prints them in (CockpitLayout), so the builder binds breaker i to circuit i.
            string[] printed = { "BATT", "GEN_L", "GEN_R", "APU", "AVNX", "GYRO", "HUD", "RADIO", "CABIN_LT", "BEACON",
                                 "FLOODS", "FAN", "SHUTTER", "COOLANT", "ARM", "FEED" };
            Assert.AreEqual(16, All.Length);
            for (int i = 0; i < All.Length; i++) Assert.AreEqual(printed[i], ElectricBus.BreakerId(All[i]), All[i] + "'s breaker");
            var zone = CockpitLayout.Zone("Breakers");
            var ids = zone.Controls.Where(c => c.Kit == KitKind.Breaker).Select(c => c.Id).ToArray();
            CollectionAssert.AreEqual(printed, ids, "the panel's breakers, in order");
        }

        [Test]
        public void Has_FalseWhenKeyOrBattOff()
        {
            var bus = new ElectricBus();
            foreach (var (key, batt) in new[] { (false, false), (true, false), (false, true) })
            {
                bus.Set(key, batt);
                Assert.IsFalse(bus.Live, $"key {key}, BATT {batt}: dead");
                Assert.That(All.All(c => !bus.Has(c)), $"key {key}, BATT {batt}: no circuit has power");
            }
            bus.Set(true, true);
            Assert.IsTrue(bus.Live, "key and BATT: live");
            Assert.That(All.All(bus.Has), "every breaker starts in: every circuit has power");
        }

        [Test]
        public void EveryBreaker_KillsAndRestoresItsCircuit([ValueSource(nameof(All))] Circuit pulled)
        {
            ElectricBus bus = Live();
            bus.SetBreaker(pulled, false);
            Assert.IsFalse(bus.Has(pulled), pulled + " pulled: dead");
            Assert.IsFalse(bus.BreakerIn(pulled), "its breaker out");
            foreach (Circuit other in All.Where(c => c != pulled))
                Assert.AreEqual(pulled != Circuit.Batt, bus.Has(other),
                    pulled == Circuit.Batt ? other + " dies with the battery's breaker" : other + " untouched by " + pulled);
            bus.SetBreaker(pulled, true);
            Assert.That(All.All(bus.Has), pulled + " pushed in: everything back");
        }

        [Test]
        public void BreakerOut_StaysOut_ThroughAPowerCycle()
        {
            ElectricBus bus = Live();
            bus.SetBreaker(Circuit.Fan, false);
            bus.Set(false, true);
            bus.Set(true, true);
            Assert.IsFalse(bus.Has(Circuit.Fan), "the key cycled: FAN's breaker still out");
            Assert.IsTrue(bus.Has(Circuit.Hud), "the rest back");
        }
        // ---- Task 9: the sources and the volts ----

        static void Run(ElectricBus bus, float seconds)
        {
            for (float s = 0f; s < seconds; s += 0.1f) bus.Tick(0.1f);
        }

        [Test]
        public void BattOn_Jumps24_ThenSags()
        {
            var bus = new ElectricBus();
            Assert.AreEqual(0f, bus.Volts, "dead: no volts");
            bus.Set(true, true);
            Assert.AreEqual(24f, bus.Volts, 1e-3f, "BATT on: straight to 24");
            Run(bus, 10f);
            Assert.AreEqual(24f - 10f * ElectricBus.SagPerSecond, bus.Volts, 0.02f, "battery alone: sags 0.05 V/s");
            Assert.IsFalse(bus.Low, "23.5 V: not low");
        }

        [Test]
        public void Apu_Holds26()
        {
            ElectricBus bus = Live();
            bus.SetSources(false, false, false, false, true);
            Run(bus, 30f);
            Assert.AreEqual(26f, bus.Volts, 1e-3f, "the APU carries 26");
            Assert.IsFalse(bus.Carried, "the APU alone isn't the carry");
        }

        [Test]
        public void BothGensOnline_Carried28()
        {
            ElectricBus bus = Live();
            bus.SetSources(true, true, true, true, true);
            Assert.IsTrue(bus.Carried, "both generators online: carried");
            Assert.AreEqual(28f, bus.Volts, 1e-3f);
            bus.SetSources(true, false, true, true, true);
            Assert.IsFalse(bus.Carried, "one generator off: not carried");
            Assert.AreEqual(26f, bus.Volts, 1e-3f, "back on the APU");
        }

        [Test]
        public void GenOff_DriveRunning_LampAmber()
        {
            ElectricBus bus = Live();
            bus.SetSources(false, true, true, true, true);
            Assert.IsTrue(bus.GenOff(0), "GEN L off, its drive running: GEN OFF L");
            Assert.IsFalse(bus.GenOff(1), "GEN R online: dark");
            bus.SetSources(true, true, true, true, true);
            bus.SetBreaker(Circuit.GenL, false);
            Assert.IsTrue(bus.GenOff(0), "GEN L's breaker out: off line, lit");
            Assert.IsFalse(bus.Carried, "and no carry");
            bus.SetBreaker(Circuit.GenL, true);
            bus.SetSources(true, true, false, true, true);
            Assert.IsFalse(bus.GenOff(0), "its drive stopped: nothing to say, dark");
            bus.Set(false, true);
            bus.SetSources(false, false, true, true, false);
            Assert.IsFalse(bus.GenOff(0) || bus.GenOff(1), "the bus dead: every legend dark");
        }

        [Test]
        public void GensSkipped_ApuCarrying_Flickers()
        {
            ElectricBus bus = Live();
            bus.SetSources(false, false, false, false, true);
            Assert.IsFalse(bus.Flicker, "starting on the APU: steady");
            bus.SetSources(false, false, true, true, true);
            Assert.IsTrue(bus.Flicker, "both drives running, the generators skipped, the APU carrying: flicker");
            bus.SetSources(true, true, true, true, true);
            Assert.IsFalse(bus.Flicker, "the generators on: steady");
            int dips = 0, frames = 0;
            for (float s = 0f; s < 10f; s += 1f / 72f, frames++)
                if (ElectricBus.FlickerLevel(s) < 0.9f) dips++;
            Assert.That(dips, Is.GreaterThan(frames / 20).And.LessThan(frames / 2), "dips now and then, lit most of the time");
            Assert.That(Enumerable.Range(0, 720).Select(f => ElectricBus.FlickerLevel(f / 72f)).Min(), Is.GreaterThan(0.2f), "never out");
        }

        [Test]
        public void ApuOff_WithoutCarry_SagsToLow_HudAndCrtsDrop()
        {
            ElectricBus bus = Live();
            bus.SetSources(false, false, true, true, true);
            Run(bus, 5f);
            bus.SetSources(false, false, true, true, false);
            Assert.AreEqual(24f, bus.Volts, 0.01f, "the APU off: back on the battery, still charged");
            Run(bus, 30f);
            Assert.IsFalse(bus.Low, "22.5 V: not yet");
            Assert.IsTrue(bus.Has(Circuit.Hud) && bus.Has(Circuit.Avnx), "HUD and the CRTs still up");
            Run(bus, 15f);
            Assert.Less(bus.Volts, 22f);
            Assert.IsTrue(bus.Low, "under 22 V: BUS LOW");
            Assert.IsFalse(bus.Has(Circuit.Hud), "the HUD drops out");
            Assert.IsFalse(bus.Has(Circuit.Avnx), "the CRTs drop out");
            Assert.IsTrue(bus.Has(Circuit.Fan) && bus.Has(Circuit.Arm), "the rest hold on");
            bus.SetSources(false, false, true, true, true);
            Assert.IsFalse(bus.Low, "the APU back on: 26 V");
            Assert.IsTrue(bus.Has(Circuit.Hud), "the HUD back");
        }

        [Test]
        public void GenOnBeforeDrive_NotOnline_NoJam()
        {
            ElectricBus bus = Live();
            bus.SetSources(true, true, false, false, true);
            Assert.IsFalse(bus.GenOnline(0) || bus.GenOnline(1), "GEN on before the drives: neither online");
            Assert.IsFalse(bus.Carried);
            Assert.IsFalse(bus.GenOff(0) || bus.GenOff(1), "no legend: the drives aren't running");
            Assert.AreEqual(26f, bus.Volts, 1e-3f, "the APU still carries");
            bus.SetSources(true, true, true, false, true);
            Assert.IsTrue(bus.GenOnline(0), "the left drive up: the left generator online");
            Assert.IsFalse(bus.GenOnline(1), "the right still waiting on its drive");
            bus.SetSources(true, true, false, true, true);
            Assert.IsFalse(bus.GenOnline(0), "and the other way round");
            Assert.IsTrue(bus.GenOnline(1));
            bus.SetSources(true, true, true, true, true);
            Assert.IsTrue(bus.Carried, "the drives come up: online on their own, nothing to reset");
        }

        [Test]
        public void ApuOff_WhileCarried_NoChange()
        {
            ElectricBus bus = Live();
            bus.SetSources(true, true, true, true, true);
            Run(bus, 2f);
            bus.SetSources(true, true, true, true, false);
            Run(bus, 120f);
            Assert.IsTrue(bus.Carried);
            Assert.AreEqual(28f, bus.Volts, 1e-3f, "carried: 28 whatever the APU does");
            Assert.IsFalse(bus.Flicker || bus.Low);
        }

        [Test]
        public void Battery_RechargesWhileCarried_KeepsItsChargeOff()
        {
            ElectricBus bus = Live();
            Run(bus, 20f);
            float sagged = bus.Volts;
            bus.Set(false, true);
            Run(bus, 60f);
            bus.Set(true, true);
            Assert.AreEqual(sagged, bus.Volts, 0.01f, "the key off a minute: the battery kept its charge");
            bus.SetSources(true, true, true, true, false);
            Run(bus, 30f);
            bus.SetSources(false, false, false, false, false);
            Assert.AreEqual(24f, bus.Volts, 0.01f, "carried a while: the battery charged back to 24");
        }

        [Test]
        public void Hot_BattAlone_NotTheKey()
        {
            var bus = new ElectricBus();
            bus.Set(false, true);
            Assert.IsTrue(bus.HasHot(Circuit.CabinLt), "BATT alone powers the battery circuits (the dome)");
            Assert.IsFalse(bus.Has(Circuit.CabinLt), "the main bus needs the key");
            bus.SetBreaker(Circuit.CabinLt, false);
            Assert.IsFalse(bus.HasHot(Circuit.CabinLt), "CAB LT's breaker still cuts it");
            bus.SetBreaker(Circuit.CabinLt, true);
            bus.SetBreaker(Circuit.Batt, false);
            Assert.IsFalse(bus.HasHot(Circuit.CabinLt), "and BATT's");
        }
    }
}
