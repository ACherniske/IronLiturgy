using System;
using System.Linq;
using System.Reflection;
using IronLiturgy.Core;
using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The cockpit's electrical hub in the fitting (cockpit finish Task 8): CockpitElectrics on Fitting reads the key,
    /// BATT and BREAKERS' sixteen breakers, and the systems built so far ask it for power. A breaker pulled with its
    /// system working stops it where it is; pushed back in, it carries on from there (Review Focus 1). Runs on a copy
    /// of the fitting with the hub's inputs set by hand (never saved).
    /// </summary>
    public class CockpitElectricsTests
    {
        const string ScenePath = "Assets/_Project/Scenes/Cockpit_Fitting.unity";
        const string MechPath = "Assets/_Project/Prefabs/Mech.prefab";
        const float Dt = 1f / 72f;
        Scene _scene;
        bool _opened;
        Transform _rig;
        CockpitElectrics _hub;

        [SetUp]
        public void SetUp()
        {
            _scene = SceneManager.GetSceneByPath(ScenePath);
            _opened = !_scene.isLoaded;
            if (_opened) _scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            _rig = Object.Instantiate(_scene.GetRootGameObjects().First(g => g.name == "Fitting")).transform;
            _hub = _rig.GetComponent<CockpitElectrics>();
        }

        [TearDown]
        public void TearDown()
        {
            if (_rig != null) Object.DestroyImmediate(_rig.gameObject);
            if (_opened) EditorSceneManager.CloseScene(_scene, true);
        }

        // The hub's inputs by hand: the bus live, every breaker in.
        void LiveByHand()
        {
            Assert.IsNotNull(_hub, "Fitting has a CockpitElectrics");
            _hub.Bind(null, null, new CircuitBreaker[ElectricBus.Count]);
            _hub.Bus.Set(true, true);
        }

        [Test]
        public void Wired_KeyBattAndSixteenBreakersByName()
        {
            Assert.IsNotNull(_hub, "Fitting has a CockpitElectrics");
            var so = new SerializedObject(_hub);
            var startup = new SerializedObject(_rig.GetComponent<CockpitStartup>());
            Assert.AreSame(startup.FindProperty("masterKey").objectReferenceValue, so.FindProperty("masterKey").objectReferenceValue, "the master key");
            Assert.AreSame(startup.FindProperty("battery").objectReferenceValue, so.FindProperty("battery").objectReferenceValue, "BATT");
            var breakers = so.FindProperty("breakers");
            Assert.AreEqual(ElectricBus.Count, breakers.arraySize, "a breaker per circuit");
            foreach (Circuit c in Enum.GetValues(typeof(Circuit)))
            {
                var expected = _rig.Find("Panels/Panel_Breakers/" + ElectricBus.BreakerId(c))?.GetComponentInChildren<CircuitBreaker>(true);
                Assert.IsNotNull(expected, ElectricBus.BreakerId(c) + " on BREAKERS");
                Assert.AreSame(expected, breakers.GetArrayElementAtIndex((int)c).objectReferenceValue, c + "'s breaker");
            }
        }

        [Test]
        public void Consumers_AskTheHub()
        {
            foreach (MonoBehaviour m in new MonoBehaviour[]
                     {
                         _rig.GetComponentInChildren<CockpitFan>(true), _rig.GetComponent<CockpitStartup>(),
                         _rig.GetComponentInChildren<WindscreenHud>(true), _rig.GetComponentInChildren<DomeLight>(true),
                     })
            {
                Assert.IsNotNull(m, "a consumer in the fitting");
                Assert.AreSame(_hub, new SerializedObject(m).FindProperty("electrics").objectReferenceValue, m.GetType().Name + " asks the hub");
            }
            GameObject mech = PrefabUtility.LoadPrefabContents(MechPath);
            try
            {
                var cannon = mech.GetComponentInChildren<Cannon>(true);
                var hub = mech.GetComponentsInChildren<CockpitElectrics>(true);
                Assert.AreEqual(1, hub.Length, "one hub in the mech");
                Assert.AreSame(hub[0], new SerializedObject(cannon).FindProperty("electrics").objectReferenceValue, "the cannon asks it");
            }
            finally { PrefabUtility.UnloadPrefabContents(mech); }
        }

        [Test]
        public void Breaker_TracksItsCircuit_AndRaisesTheChange()
        {
            LiveByHand();
            Circuit? changed = null;
            bool to = true;
            _hub.CircuitChanged += (c, has) => { changed = c; to = has; };
            _hub.Tick();
            _hub.Bus.SetBreaker(Circuit.Radio, false);
            _hub.Tick();
            Assert.AreEqual(Circuit.Radio, changed, "RADIO's change raised");
            Assert.IsFalse(to, "to dead");
            Assert.IsFalse(_hub.Has(Circuit.Radio));
            Assert.IsTrue(_hub.Has(Circuit.Hud), "the rest live");
        }

        [Test]
        public void Fan_PulledSpinsDown_PushedSpinsBackUp()
        {
            LiveByHand();
            var fan = _rig.GetComponentInChildren<CockpitFan>(true);
            var sw = (ThreeWaySwitch)new SerializedObject(fan).FindProperty("fanSwitch").objectReferenceValue;
            sw.Set(ThreeWay.Up, false);
            for (float t = 0f; t < 3f; t += Dt) fan.Tick(Dt);
            float running = fan.Revs;
            Assert.Greater(running, 0f, "FAN on: turning");
            _hub.Bus.SetBreaker(Circuit.Fan, false);
            for (float t = 0f; t < 6f; t += Dt) fan.Tick(Dt);
            Assert.Less(fan.Revs, 0.05f * running, "FAN's breaker out: it runs down");
            _hub.Bus.SetBreaker(Circuit.Fan, true);
            for (float t = 0f; t < 3f; t += Dt) fan.Tick(Dt);
            Assert.Greater(fan.Revs, 0.9f * running, "pushed in: back up, the switch where it was");
        }

        [Test]
        public void Hud_PulledMidBoot_Holds_PushedResumes()
        {
            LiveByHand();
            var hud = _rig.GetComponentInChildren<WindscreenHud>(true);
            var avionics = (PokeSwitch)new SerializedObject(hud).FindProperty("avionics").objectReferenceValue;
            if (avionics != null) avionics.Set(true, false);
            hud.Refresh(0f);
            hud.Refresh(0.4f);
            Assert.IsTrue(hud.Shown, "AVIONICS on, HUD in: shown");
            float booted = hud.BootElapsed;
            Assert.Greater(booted, 0.3f, "part way through its boot");
            _hub.Bus.SetBreaker(Circuit.Hud, false);
            hud.Refresh(0.6f);
            hud.Refresh(2.0f);
            Assert.IsFalse(hud.Shown, "HUD's breaker out: dark");
            Assert.AreEqual(booted, hud.BootElapsed, 1e-4f, "its boot held where it was");
            _hub.Bus.SetBreaker(Circuit.Hud, true);
            hud.Refresh(2.1f);
            hud.Refresh(2.2f);
            Assert.IsTrue(hud.Shown, "pushed in: shown again");
            Assert.Greater(hud.BootElapsed, booted, "the boot carries on");
            Assert.Less(hud.BootElapsed, booted + 0.5f, "from where it was, not from the top");
        }

        [Test]
        public void DomeLight_PulledDark_PushedLit()
        {
            LiveByHand();
            var dome = _rig.GetComponentInChildren<DomeLight>(true);
            var knob = (RotaryKnob)new SerializedObject(dome).FindProperty("cabin").objectReferenceValue;
            knob.Drive(knob.StepDegrees);
            knob.EndDrive();
            var lamp = (Light)new SerializedObject(dome).FindProperty("lamp").objectReferenceValue;
            dome.Tick(Dt);
            Assert.IsTrue(lamp.enabled, "CABIN on: lit");
            _hub.Bus.SetBreaker(Circuit.CabinLt, false);
            dome.Tick(Dt);
            Assert.IsFalse(lamp.enabled, "CABIN LT's breaker out: dark");
            _hub.Bus.SetBreaker(Circuit.CabinLt, true);
            dome.Tick(Dt);
            Assert.IsTrue(lamp.enabled, "pushed in: lit at the knob's setting");
        }

        [Test]
        public void ShutterBreaker_ReadThroughTheHub()
        {
            LiveByHand();
            var startup = _rig.GetComponent<CockpitStartup>();
            Assert.IsTrue(startup.ShutterFed, "SHTR in: the shutter may move");
            _hub.Bus.SetBreaker(Circuit.Shutter, false);
            Assert.IsFalse(startup.ShutterFed, "SHTR out: it holds where it is");
            _hub.Bus.SetBreaker(Circuit.Shutter, true);
            Assert.IsTrue(startup.ShutterFed, "back in");
        }

        [Test]
        public void ArmAndFeed_PulledTheTriggerDoesNothing_PushedItFires()
        {
            const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            var mech = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(MechPath), new Vector3(0f, 5000f, 0f), Quaternion.identity);
            var cannon = mech.GetComponentInChildren<Cannon>(true);
            try
            {
                mech.GetComponent<MechPower>().Init();
                mech.GetComponentInChildren<CockpitStartup>(true).PowerUp();
                var arm = (GuardedToggle)new SerializedObject(cannon).FindProperty("armSwitch").objectReferenceValue;
                arm.Init();
                arm.Cover.Set(true);
                arm.Toggle.Set(true);
                cannon.Fire.Refill(6);
                var hub = mech.GetComponentsInChildren<CockpitElectrics>(true).Single();
                var breakers = new SerializedObject(hub).FindProperty("breakers");
                var armBreaker = (CircuitBreaker)breakers.GetArrayElementAtIndex((int)Circuit.Arm).objectReferenceValue;
                var feedBreaker = (CircuitBreaker)breakers.GetArrayElementAtIndex((int)Circuit.Feed).objectReferenceValue;

                armBreaker.Set(false, false);
                Assert.AreEqual(FireOutcome.Safe, cannon.PullTrigger(), "ARM out: safe, MASTER ARM on or not");
                Assert.IsTrue(cannon.Armed, "MASTER ARM itself left where it was");
                armBreaker.Set(true, false);
                feedBreaker.Set(false, false);
                Assert.AreEqual(FireOutcome.NoChain, cannon.PullTrigger(), "FEED out: no round comes up");
                Assert.AreEqual(6, cannon.Fire.Ammo, "nothing spent while either was out");
                feedBreaker.Set(true, false);
                Assert.AreEqual(FireOutcome.Fired, cannon.PullTrigger(), "both in: it fires, the chain where it was");
                Assert.AreEqual(5, cannon.Fire.Ammo, "one round spent");
            }
            finally
            {
                if (typeof(Cannon).GetField("_shells", F).GetValue(cannon) is Shell[] shells)
                    foreach (var s in shells) if (s != null) Object.DestroyImmediate(s.gameObject);
                if (typeof(Cannon).GetField("_casings", F).GetValue(cannon) is Rigidbody[] casings)
                    foreach (var c in casings) if (c != null) Object.DestroyImmediate(c.gameObject);
                Object.DestroyImmediate(mech);
            }
        }
    }
}
