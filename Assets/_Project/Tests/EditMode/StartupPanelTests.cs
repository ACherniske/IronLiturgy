using System.Collections.Generic;
using System.Reflection;
using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The three-switch start-up bank without Play: a MechPower, a StartupPanel and three PokeSwitches
    /// from new GameObjects, poked through the switches' own onChanged. A wrong switch springs back
    /// after 0.3 s and keeps the progress; a dead switch (no cell) springs back silently; Cold Start
    /// powers off once and frees the switches.
    /// </summary>
    public class StartupPanelTests
    {
        const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        readonly List<GameObject> _made = new List<GameObject>();
        MechPower _power;
        StartupPanel _panel;
        PokeSwitch[] _sw;
        int _on, _off;

        GameObject Make(string name)
        {
            var go = new GameObject(name);
            _made.Add(go);
            return go;
        }

        [SetUp]
        public void SetUp()
        {
            _power = Make("Power").AddComponent<MechPower>();
            _sw = new PokeSwitch[3];
            for (int i = 0; i < 3; i++) _sw[i] = Make($"Switch_{i + 1}").AddComponent<PokeSwitch>();
            _panel = Make("Panel").AddComponent<StartupPanel>();
            typeof(StartupPanel).GetField("power", F).SetValue(_panel, _power);
            typeof(StartupPanel).GetField("switches", F).SetValue(_panel, _sw);
            _power.Init();
            _panel.Init();
            _on = 0;
            _off = 0;
            _power.PoweredOn += () => _on++;
            _power.PoweredOff += () => _off++;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var go in _made) if (go != null) Object.DestroyImmediate(go);
            _made.Clear();
        }

        [Test]
        public void WrongSwitch_SpringsBack_AndKeepsProgress()
        {
            _power.Sequence.SeatCell();
            _sw[0].Set(true);
            _sw[2].Set(true);
            _panel.Tick(0.29f);
            Assert.IsTrue(_sw[2].IsOn, "still up at 0.29 s");
            _panel.Tick(0.31f);
            Assert.IsFalse(_sw[2].IsOn, "sprung back at 0.31 s");
            Assert.AreEqual(1, _power.Sequence.SwitchesOn, "progress kept");
            Assert.IsTrue(_sw[0].IsOn);
            Assert.IsTrue(_sw[0].Locked, "an accepted switch stays on");
            Assert.AreEqual(1, _panel.BuzzCount, "the wrong switch buzzed");
            Assert.AreEqual(StartupPanel.Lamp.Green, _panel.LampOf(0));
        }

        [Test]
        public void DeadSwitch_SpringsBack_WithoutABuzz()
        {
            _sw[0].Set(true);
            _panel.Tick(0.31f);
            Assert.IsFalse(_sw[0].IsOn, "sprung back");
            Assert.AreEqual(0, _panel.BuzzCount, "no power, no buzz");
            Assert.AreEqual(StartupPanel.Lamp.Off, _panel.LampOf(0), "no power, no lamp");
            Assert.AreEqual(0, _power.Sequence.SwitchesOn);
        }

        [Test]
        public void AcceptedSwitch_CancelsAnEarlierSpringBack()
        {
            // Mashing (end-of-plan review, finding 2): switch 3 poked too early, then 2, then 3 again
            // inside 0.3 s. Once accepted, switch 3 must stay on and green.
            _power.Sequence.SeatCell();
            _sw[0].Set(true);
            _sw[2].Set(true);                 // wrong: springs back at 0.3 s
            _panel.Tick(0.1f);
            _sw[1].Set(true);                 // accepted
            _sw[2].Set(false);                // the pilot flicks it back
            _panel.Tick(0.15f);
            _sw[2].Set(true);                 // now accepted
            Assert.IsTrue(_power.Powered);
            _panel.Tick(0.31f);
            Assert.IsTrue(_sw[2].IsOn, "an accepted switch does not spring back");
            Assert.IsTrue(_sw[2].Locked);
            Assert.AreEqual(StartupPanel.Lamp.Green, _panel.LampOf(2), "green, not blinking red");
        }

        [Test]
        public void StartPowered_SwitchesStartOnLockedAndGreen()
        {
            var power = Make("PoweredPower").AddComponent<MechPower>();
            typeof(MechPower).GetField("startPowered", F).SetValue(power, true);
            var sw = new PokeSwitch[3];
            for (int i = 0; i < 3; i++) sw[i] = Make($"P_Switch_{i + 1}").AddComponent<PokeSwitch>();
            var panel = Make("PoweredPanel").AddComponent<StartupPanel>();
            typeof(StartupPanel).GetField("power", F).SetValue(panel, power);
            typeof(StartupPanel).GetField("switches", F).SetValue(panel, sw);
            power.Init();
            panel.Init();
            typeof(StartupPanel).GetMethod("Start", F).Invoke(panel, null);
            for (int i = 0; i < 3; i++)
            {
                Assert.IsTrue(sw[i].IsOn, $"switch {i + 1} on");
                Assert.IsTrue(sw[i].Locked, $"switch {i + 1} locked");
                Assert.AreEqual(StartupPanel.Lamp.Green, panel.LampOf(i));
            }
        }

        [Test]
        public void ColdStart_RaisesPoweredOffOnce_AndUnlocksTheSwitches()
        {
            _power.Sequence.SeatCell();
            _sw[0].Set(true);
            _sw[1].Set(true);
            _sw[2].Set(true);
            Assert.IsTrue(_power.Powered);
            Assert.AreEqual(1, _on, "PoweredOn once");
            _power.ColdStart();
            Assert.AreEqual(1, _off, "PoweredOff once");
            for (int i = 0; i < 3; i++)
            {
                Assert.IsFalse(_sw[i].IsOn, $"switch {i + 1} off");
                Assert.IsFalse(_sw[i].Locked, $"switch {i + 1} unlocked");
                Assert.AreEqual(StartupPanel.Lamp.Off, _panel.LampOf(i));
            }
        }
    }
}
