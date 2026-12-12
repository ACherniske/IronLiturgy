using System.Linq;
using System.Reflection;
using IronLiturgy.Core;
using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// Overhead panels plan, Task 9: the dome light, set by LIGHTS' CABIN (OFF and five steps) and WHITE / RED,
    /// powered by POWER's BATT through the chair. The rig tests build their own knob, toggle and battery; the
    /// fitting tests read Cockpit_Fitting as saved (opened additively if it is not open), put back every switch
    /// they flick and save nothing.
    /// </summary>
    public class DomeLightTests
    {
        const string ScenePath = "Assets/_Project/Scenes/Cockpit_Fitting.unity";
        const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic;
        const float Dt = 1f / 72f;
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        GameObject _scratch;
        Transform _knobT;
        RotaryKnob _knob;
        PokeSwitch _whiteRed;
        PokeSwitch _batt;
        Light _lamp;
        Renderer _lens;
        DomeLight _dome;

        [SetUp]
        public void SetUp()
        {
            _scratch = new GameObject("DomeRig");
            PokeSwitch Switch(string name, Transform parent)
            {
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                var lever = new GameObject(name + "Lever").transform;
                lever.SetParent(go.transform, false);
                var s = go.AddComponent<PokeSwitch>();
                typeof(PokeSwitch).GetField("lever", F).SetValue(s, lever);
                s.Set(false, false);
                return s;
            }

            var cabin = new GameObject("CABIN");
            cabin.transform.SetParent(_scratch.transform, false);
            _knobT = new GameObject("Knob").transform;
            _knobT.SetParent(cabin.transform, false);
            _knob = cabin.AddComponent<RotaryKnob>();
            Cabin(0);
            _whiteRed = Switch("WHITE_RED", _scratch.transform);

            var batt = new GameObject("BATT");
            batt.transform.SetParent(_scratch.transform, false);
            var cover = Switch("Cover", batt.transform);
            _batt = Switch("Toggle", batt.transform);
            var g = batt.AddComponent<GuardedToggle>();
            typeof(GuardedToggle).GetField("cover", F).SetValue(g, cover);
            typeof(GuardedToggle).GetField("toggle", F).SetValue(g, _batt);
            g.Init();
            var fold = new GameObject("Chair").AddComponent<ChairFold>();
            fold.transform.SetParent(_scratch.transform, false);
            typeof(ChairFold).GetField("battery", F).SetValue(fold, g);

            _lamp = new GameObject("Light").AddComponent<Light>();
            _lamp.transform.SetParent(_scratch.transform, false);
            _lamp.type = LightType.Point;
            var lens = GameObject.CreatePrimitive(PrimitiveType.Cube);
            lens.name = "Lens";
            lens.transform.SetParent(_scratch.transform, false);
            _lens = lens.GetComponent<Renderer>();

            _dome = _scratch.AddComponent<DomeLight>();
            _dome.Bind(_knob, _whiteRed, fold, _lamp, _lens);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_scratch);

        void Cabin(int step) => _knob.Bind(_knobT, 6, 30f, start: step, zero: -75f);

        Color LensGlow()
        {
            var block = new MaterialPropertyBlock();
            _lens.GetPropertyBlock(block);
            return block.GetColor(EmissionId);
        }

        static void Near(Color want, Color got, string what)
        {
            Assert.AreEqual(want.r, got.r, 0.01f, what + " (r)");
            Assert.AreEqual(want.g, got.g, 0.01f, what + " (g)");
            Assert.AreEqual(want.b, got.b, 0.01f, what + " (b)");
        }

        // ---- the rig ---------------------------------------------------------------------------

        [Test]
        public void Cabin_DimsToOff()
        {
            _batt.Set(true, false);
            float last = float.MaxValue;
            for (int step = 5; step >= 1; step--)
            {
                Cabin(step);
                _dome.Tick(Dt);
                Assert.IsTrue(_lamp.enabled, $"step {step}: lit");
                Assert.AreEqual(DomeLight.Steps[step], _lamp.intensity, 1e-4f, $"step {step}: its intensity");
                Assert.Less(_lamp.intensity, last, $"step {step}: dimmer than the one above");
                Assert.AreEqual(DomeLight.Steps[step] / DomeLight.Steps[5], _dome.Level, 1e-4f, $"step {step}: Level");
                Assert.Greater(LensGlow().maxColorComponent, 0f, $"step {step}: the lens glows");
                last = _lamp.intensity;
            }
            Cabin(0);
            _dome.Tick(Dt);
            Assert.IsFalse(_lamp.enabled, "OFF: the light out");
            Assert.AreEqual(0f, _dome.Level, "OFF: Level 0");
            Assert.AreEqual(0f, LensGlow().maxColorComponent, "OFF: the lens dark");
        }

        [Test]
        public void WhiteRed_ChangesTheColour()
        {
            _batt.Set(true, false);
            Cabin(5);
            _dome.Tick(Dt);
            Assert.IsFalse(_dome.Red, "WHITE");
            Near(DomeLight.White, _lamp.color, "white");
            float white = _lamp.intensity;
            _whiteRed.Set(true, false);
            _dome.Tick(Dt);
            Assert.IsTrue(_dome.Red, "RED");
            Near(DomeLight.RedGlow, _lamp.color, "red");
            Assert.AreEqual(white * DomeLight.RedFactor, _lamp.intensity, 1e-4f, "red at 0.6 of white");
            Assert.AreEqual(0.6f, DomeLight.RedFactor, 1e-4f, "the design's 0.6");
            Color glow = LensGlow();
            Assert.Greater(glow.r, glow.g * 3f, "the lens glows red");
            _whiteRed.Set(false, false);
            _dome.Tick(Dt);
            Near(DomeLight.White, _lamp.color, "white again");
            Assert.AreEqual(white, _lamp.intensity, 1e-4f, "full white again");
        }

        [Test]
        public void CabinSetWhileDark_LightsAtThatLevel_WhenBattComesOn()
        {
            Cabin(3);
            _dome.Tick(Dt);
            Assert.IsFalse(_lamp.enabled, "no BATT: dark whatever CABIN says");
            Assert.AreEqual(0f, _dome.Level, "no BATT: Level 0");
            _batt.Set(true, false);
            _dome.Tick(Dt);
            Assert.IsTrue(_lamp.enabled, "BATT on: lit");
            Assert.AreEqual(DomeLight.Steps[3], _lamp.intensity, 1e-4f, "at the step CABIN was left on");
        }

        [Test]
        public void BattOff_DomeOff()
        {
            _batt.Set(true, false);
            Cabin(5);
            _dome.Tick(Dt);
            Assert.IsTrue(_lamp.enabled, "setup: lit");
            _batt.Set(false, false);
            _dome.Tick(Dt);
            Assert.IsFalse(_lamp.enabled, "BATT off: out");
            Assert.AreEqual(0f, _dome.Level, "Level 0");
            Assert.AreEqual(0f, LensGlow().maxColorComponent, "the lens dark");
        }

        [Test]
        public void Tick_NoGarbage()
        {
            void Run()
            {
                _batt.Set(true, false);
                _dome.Tick(Dt);
                _whiteRed.Set(true, false);
                _dome.Tick(Dt);
                _dome.Tick(Dt);
                _whiteRed.Set(false, false);
                _dome.Tick(Dt);
                _batt.Set(false, false);
                _dome.Tick(Dt);
            }

            Cabin(4);
            Run();
            Run();
            long before = System.GC.GetAllocatedBytesForCurrentThread();
            Run();
            long after = System.GC.GetAllocatedBytesForCurrentThread();
            Assert.AreEqual(0, after - before, "on, red, white, off: no garbage");
        }

        [Test]
        public void Tick_WritesOnlyOnAChange()
        {
            _batt.Set(true, false);
            Cabin(5);
            _dome.Tick(Dt);
            _lamp.intensity = 123f;   // a write would put it back
            _dome.Tick(Dt);
            Assert.AreEqual(123f, _lamp.intensity, "nothing changed: nothing written");
            Cabin(4);
            _dome.Tick(Dt);
            Assert.AreEqual(DomeLight.Steps[4], _lamp.intensity, 1e-4f, "a change: written");
        }

        // ---- the fitting -----------------------------------------------------------------------

        Scene _scene;
        bool _opened;

        Transform Fitting()
        {
            Assert.IsTrue(System.IO.File.Exists(ScenePath), "no " + ScenePath);
            _scene = SceneManager.GetSceneByPath(ScenePath);
            _opened = !_scene.isLoaded;
            if (_opened) _scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            var fitting = _scene.GetRootGameObjects().FirstOrDefault(g => g.name == "Fitting")?.transform;
            Assert.IsNotNull(fitting, "a root Fitting");
            return fitting;
        }

        void CloseFitting()
        {
            if (_opened) EditorSceneManager.CloseScene(_scene, true);
            _opened = false;
        }

        [Test]
        public void Dome_InTheSlot_AtZMinus022()
        {
            try
            {
                Transform fitting = Fitting();
                Assert.IsNull(fitting.Find("CabinLight"), "the bare CabinLight is gone");
                var domes = fitting.GetComponentsInChildren<DomeLight>(true);
                Assert.AreEqual(1, domes.Length, "one dome light");
                DomeLight dome = domes[0];
                Assert.AreEqual("DOME", dome.name, "the slot's DOME");
                Assert.AreEqual(fitting.Find("Panels/Panel_Slot"), dome.transform.parent, "in the slot");
                Assert.IsNotNull(dome.GetComponent<KitPart>(), "a Kit_Dome");
                var so = new SerializedObject(dome);
                var lamp = (Light)so.FindProperty("lamp").objectReferenceValue;
                Assert.IsNotNull(lamp, "its lamp");
                Assert.IsTrue(lamp.transform.IsChildOf(dome.transform), "the lamp under the dome");
                Assert.AreEqual(0f, lamp.transform.position.x, 0.01f, "on the centre line");
                Assert.AreEqual(3.56f, lamp.transform.position.y, 0.02f, "just under the ceiling");
                Assert.AreEqual(-0.22f, lamp.transform.position.z, 0.01f, "at z -0.22 (design zone 12)");
                Assert.AreEqual(LightmapBakeType.Realtime, lamp.lightmapBakeType, "realtime");
                Assert.AreEqual(LightType.Point, lamp.type, "a point light");
                Assert.AreEqual(dome.GetComponentsInChildren<Renderer>(true).First(r => r.name == "Lens"), so.FindProperty("lens").objectReferenceValue, "its lens");
                // Wired to LIGHTS and the chair's power.
                Transform lights = fitting.Find("Panels/Panel_Lights");
                Assert.IsNotNull(lights, "Fitting/Panels/Panel_Lights");
                var cabin = lights.Find("CABIN").GetComponent<RotaryKnob>();
                Assert.AreSame(cabin, so.FindProperty("cabin").objectReferenceValue, "CABIN");
                Assert.AreEqual(6, cabin.Positions, "CABIN: OFF and five steps");
                Assert.AreSame(lights.Find("WHITE_RED").GetComponentInChildren<PokeSwitch>(), so.FindProperty("whiteRed").objectReferenceValue, "WHITE / RED");
                Assert.AreSame(fitting.Find("PilotChair").GetComponent<ChairFold>(), so.FindProperty("power").objectReferenceValue, "the chair's power");
            }
            finally { CloseFitting(); }
        }

        [Test]
        public void Fitting_OpensDark_BattBringsTheDomeUp()
        {
            // Cockpit finish Task 8: the dome is on the bus (CABIN LT's breaker), live with the key ON and BATT on.
            KeySwitch key = null;
            PokeSwitch batt = null;
            bool was = false;
            DomeLight dome = null;
            try
            {
                Transform fitting = Fitting();
                dome = fitting.GetComponentsInChildren<DomeLight>(true).Single();
                var lamp = (Light)new SerializedObject(dome).FindProperty("lamp").objectReferenceValue;
                batt = fitting.Find("Panels/Panel_Power/BATT").GetComponent<GuardedToggle>().Toggle;
                var cabin = fitting.Find("Panels/Panel_Lights/CABIN").GetComponent<RotaryKnob>();
                Assert.IsFalse(lamp.enabled, "saved dark: BATT is off");
                Assert.AreEqual(5, cabin.Index, "CABIN starts at BRT");
                Assert.IsFalse(fitting.Find("Panels/Panel_Lights/WHITE_RED").GetComponentInChildren<PokeSwitch>().IsOn, "WHITE");
                was = batt.IsOn;
                key = (KeySwitch)new SerializedObject(fitting.GetComponent<CockpitStartup>()).FindProperty("masterKey").objectReferenceValue;
                batt.Set(true, false);
                dome.Tick(Dt);
                Assert.IsFalse(lamp.enabled, "BATT on, the key on its hook: the bus dead, dark");
                key.SeatAndTurnOn();
                dome.Tick(Dt);
                Assert.IsTrue(lamp.enabled, "the key ON too: lit");
                Assert.AreEqual(1f, dome.Level, 1e-4f, "at full");
                Near(DomeLight.White, lamp.color, "white");
            }
            finally
            {
                if (key != null) key.ColdStart();
                if (batt != null) { batt.Set(was, false); dome?.Tick(Dt); }
                CloseFitting();
            }
        }

        [Test]
        public void Lights_AllFourInTheirSlots()
        {
            try
            {
                Transform panel = Fitting().Find("Panels/Panel_Lights");
                Assert.IsNotNull(panel, "Fitting/Panels/Panel_Lights");
                PanelZone z = CockpitLayout.Zone("Lights");
                foreach (PanelSlot s in PanelPacker.Pack(z))
                {
                    Transform part = panel.Find(s.Control.Id);
                    Assert.IsNotNull(part, s.Control.Id + " on the panel");
                    Assert.IsNotNull(part.GetComponent<KitPart>(), s.Control.Id + " is a kit part");
                    Vector2 at = PanelPacker.Reading(z, s);
                    Assert.AreEqual(at.x, part.localPosition.x, 0.001f, s.Control.Id + " in its slot (across)");
                    Assert.AreEqual(at.y, part.localPosition.z, 0.001f, s.Control.Id + " in its slot (up)");
                }
            }
            finally { CloseFitting(); }
        }
    }
}
