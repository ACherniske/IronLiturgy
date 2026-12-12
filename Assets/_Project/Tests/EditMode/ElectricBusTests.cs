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
    }
}
