using System.Linq;
using IronLiturgy.Core;
using IronLiturgy.Mech;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// Overhead panels plan, Task 8: the POWER panel in Cockpit_Fitting complete, its guarded BATT the chair's
    /// battery master (design 12.2: it works without the MASTER KEY), powering the chair and the settings
    /// screen; the throttle's second toggle is FLOODS now and powers nothing. Reads the scene as saved (opened
    /// additively if it is not the open scene); every switch it flicks is put back and nothing is saved.
    /// </summary>
    public class PowerPanelTests
    {
        const string ScenePath = "Assets/_Project/Scenes/Cockpit_Fitting.unity";
        const float Dt = 1f / 72f;

        Scene _scene;
        bool _opened;
        Transform _fitting;
        Transform _panel;
        ChairFold _fold;
        GuardedToggle _batt;
        SwingArm _arm;
        SettingsScreen _screen;
        SettingsCall _call;

        [SetUp]
        public void SetUp()
        {
            Assert.IsTrue(System.IO.File.Exists(ScenePath), "no " + ScenePath);
            _scene = SceneManager.GetSceneByPath(ScenePath);
            _opened = !_scene.isLoaded;
            if (_opened) _scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            _fitting = _scene.GetRootGameObjects().FirstOrDefault(g => g.name == "Fitting")?.transform;
            Assert.IsNotNull(_fitting, "a root Fitting");
            _panel = _fitting.Find("Panels/Panel_Power");
            Assert.IsNotNull(_panel, "Fitting/Panels/Panel_Power");
            _fold = _fitting.Find("PilotChair").GetComponent<ChairFold>();
            Transform batt = _panel.Find("BATT");
            Assert.IsNotNull(batt, "POWER's BATT");
            _batt = batt.GetComponent<GuardedToggle>();
            Transform unit = _fitting.Find("FlipScreen");
            _arm = unit.GetComponent<SwingArm>();
            _screen = unit.GetComponent<SettingsScreen>();
            _call = unit.GetComponent<SettingsCall>();
        }

        [TearDown]
        public void TearDown()
        {
            if (_opened) EditorSceneManager.CloseScene(_scene, true);
        }

        PokeSwitch Floods() => _fitting.Find("PilotChair/GearLever/Toggles/Toggle1").GetComponentInChildren<PokeSwitch>();

        [Test]
        public void Batt_IsTheChairsBattery_Aux2IsNot()
        {
            var so = new SerializedObject(_fold);
            Assert.AreSame(_batt, so.FindProperty("battery").objectReferenceValue, "ChairFold.battery is POWER's BATT");
            Assert.IsNull(so.FindProperty("powerSwitch").objectReferenceValue, "no demo power switch");
        }

        [Test]
        public void Batt_PowersTheChairAndTheScreen()
        {
            bool was = _batt.Toggle.IsOn;
            var key = _panel.Find("MASTER_KEY").GetComponent<KeySwitch>();
            Assert.IsNotNull(key, "the MASTER KEY's KeySwitch");
            Assert.AreNotEqual(KeyState.On, key.State, "the key is not turned on (it lives on its hook)");
            try
            {
                _batt.Toggle.Set(true, false);
                _screen.Tick(Dt);
                Assert.IsTrue(_fold.BatteryOn, "BATT on: the chair has power, the key off");
                Assert.IsTrue(_screen.Lit, "and the screen's tube is on");
                _batt.Toggle.Set(false, false);
                _screen.Tick(Dt);
                Assert.IsFalse(_fold.BatteryOn, "BATT off: the chair dark");
                Assert.IsFalse(_screen.Lit, "and the screen");
            }
            finally
            {
                _batt.Toggle.Set(was, false);
                _screen.Tick(Dt);
            }
        }

        [Test]
        public void Aux2_NowFloods_PowersNothing()
        {
            PokeSwitch floods = Floods();
            Assert.IsNotNull(floods, "the throttle's second toggle");
            var label = _fitting.Find("PilotChair/GearLever/Toggles/Toggle1").GetComponentInChildren<TextMeshPro>(true);
            Assert.IsNotNull(label, "its plate's label");
            Assert.AreEqual("FLOODS", label.text);
            bool was = floods.IsOn, batt = _batt.Toggle.IsOn;
            try
            {
                _batt.Toggle.Set(false, false);
                floods.Set(true, false);
                _screen.Tick(Dt);
                Assert.IsFalse(_fold.BatteryOn, "FLOODS on, BATT off: no power");
                Assert.IsFalse(_screen.Lit, "the screen dark");
                _batt.Toggle.Set(true, false);
                floods.Set(false, false);
                _screen.Tick(Dt);
                Assert.IsTrue(_fold.BatteryOn, "FLOODS off, BATT on: power");
                Assert.IsTrue(_screen.Lit);
            }
            finally
            {
                floods.Set(was, false);
                _batt.Toggle.Set(batt, false);
                _screen.Tick(Dt);
            }
        }

        [Test]
        public void BattOff_ScreenDown_GoesDark_BarStillWorks()
        {
            bool was = _batt.Toggle.IsOn;
            float arm = _arm.Value;
            try
            {
                _batt.Toggle.Set(true, false);
                _arm.Value = 0f;
                Assert.IsTrue(_call.Press(), "powered: the release drops it");
                for (int k = 0; k < 108; k++) _arm.Tick(Dt);
                Assert.IsTrue(_arm.IsLatched, "latched down");
                _screen.Tick(Dt);
                Assert.IsTrue(_screen.Live, "down and live");

                _batt.Toggle.Set(false, false);
                _screen.Tick(Dt);
                Assert.IsFalse(_screen.Lit, "BATT off: the tube dark");
                Assert.IsFalse(_screen.Live, "the keys dead");
                Assert.IsFalse(_call.Press(), "the release does nothing");
                for (int k = 0; k < 72; k++) _arm.Tick(Dt);
                Assert.IsTrue(_arm.IsLatched, "it stays down");

                Assert.IsTrue(_arm.BeginGrab(Hand.Right, _arm.GripWorld(1f)), "a hand on the pull bar");
                for (int k = 1; k <= 90; k++)
                {
                    _arm.Drag(Hand.Right, _arm.GripWorld(Mathf.Max(0f, 1f - k / 60f)));
                    _arm.Tick(Dt);
                }
                _arm.EndGrab(Hand.Right);
                for (int k = 0; k < 72; k++) _arm.Tick(Dt);
                Assert.IsTrue(_arm.IsStowed, "the bar is mechanical: it pushes it home unpowered");
            }
            finally
            {
                _batt.Toggle.Set(was, false);
                _arm.Value = arm;
                _screen.Tick(Dt);
            }
        }

        [Test]
        public void Fitting_OpensCold()
        {
            Assert.IsFalse(_batt.IsOn, "BATT off");
            Assert.IsFalse(_batt.CoverOpen, "its cover closed");
            Assert.IsFalse(_fold.BatteryOn, "the chair unpowered");
            _fold.Init();
            Assert.IsFalse(_fold.SticksFree, "the sticks up, out of reach");
            Assert.IsTrue(_arm.IsStowed, "the screen stowed");
            _screen.Tick(Dt);
            Assert.IsFalse(_screen.Lit, "and dark");
        }

        [Test]
        public void Power_AllTenInTheirSlots_Labelled()
        {
            PanelZone z = CockpitLayout.Zone("Power");
            Assert.AreEqual(10, z.Controls.Count, "POWER's ten controls");
            PanelSlot[] slots = PanelPacker.Pack(z);
            string[] printed = _panel.Find("Labels").GetComponentsInChildren<TMP_Text>(true).Select(t => t.text).ToArray();
            foreach (PanelSlot s in slots)
            {
                PanelControl c = s.Control;
                Transform part = _panel.Find(c.Id);
                Assert.IsNotNull(part, c.Id + " on the panel");
                Assert.IsNotNull(part.GetComponent<KitPart>(), c.Id + " is a kit part");
                Vector2 at = PanelPacker.Reading(z, s);
                Assert.AreEqual(at.x, part.localPosition.x, 0.001f, c.Id + " in its slot (across)");
                Assert.AreEqual(at.y, part.localPosition.z, 0.001f, c.Id + " in its slot (up)");
                if (c.Kit == KitKind.Legend || c.Kit == KitKind.LegendButton)
                {
                    var legend = part.GetComponentsInChildren<TMP_Text>(true).FirstOrDefault(t => t.name == "Legend");
                    Assert.IsNotNull(legend, c.Id + ": a legend light's own text");
                    Assert.AreEqual(c.Label, legend.text, c.Id + " reads its name");
                    Assert.IsNotNull(part.GetComponent<KitLamp>(), c.Id + ": a lamp");
                }
                else
                {
                    Assert.Contains(PanelPacker.Printed(z, c), printed, c.Id + " labelled");
                }
            }
            Assert.IsEmpty(_panel.Cast<Transform>().Where(t => t.name.EndsWith("_LegendPlaceholder")).Select(t => t.name).ToArray(),
                "no legend placeholders left");
        }
    }
}
