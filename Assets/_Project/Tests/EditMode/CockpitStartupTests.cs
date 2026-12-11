using System.Linq;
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
    /// The five-step start-up working in the fitting (cockpit move plan, Task 6): CockpitStartup reads the panel
    /// controls into the StartupChecklist each Tick and writes the APU and DRIVE needles, the DRIVE OFF legends and the
    /// shutter. Each control is driven through its own seam (KeySwitch seat and barrel, BATT set, APU Drive, starter
    /// Drive, cutoff Set, LEG LOCKS Drive), ticked at 72 Hz. Each test runs on a copy of the fitting in the runner's
    /// scene, so the fitting itself is never changed.
    /// </summary>
    public class CockpitStartupTests
    {
        const string ScenePath = "Assets/_Project/Scenes/Cockpit_Fitting.unity";
        const float Dt = 1f / 72f;

        Scene _scene;
        bool _opened;
        Transform _rig;
        CockpitStartup _startup;
        KeySwitch _key;
        GuardedToggle _batt;
        RotaryKnob _apu;
        PushButton _starterL, _starterR;
        LeverLockToggle _cutoffL, _cutoffR;
        PullHandle _locks;
        NeedleGauge _apuRpm, _driveL, _driveR;
        KitLamp _offL, _offR;
        ThreeWaySwitch _shutterSwitch;
        CircuitBreaker _shutterBreaker;
        Shutter _shutter;
        int _on, _off;

        [SetUp]
        public void SetUp()
        {
            Assert.IsTrue(System.IO.File.Exists(ScenePath), "no " + ScenePath);
            _scene = SceneManager.GetSceneByPath(ScenePath);
            _opened = !_scene.isLoaded;
            if (_opened) _scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            GameObject fitting = _scene.GetRootGameObjects().FirstOrDefault(g => g.name == "Fitting");
            Assert.IsNotNull(fitting, "a root Fitting");
            Assert.AreNotEqual(_scene, SceneManager.GetActiveScene(), "the copy goes in the runner's scene, not the fitting");
            _rig = Object.Instantiate(fitting).transform;

            _startup = _rig.GetComponent<CockpitStartup>();
            Assert.IsNotNull(_startup, "the fitting runs the start-up (MV6_Startup)");
            _key = Find<KeySwitch>("Panels/Panel_Power/MASTER_KEY");
            _batt = Find<GuardedToggle>("Panels/Panel_Power/BATT");
            _apu = Find<RotaryKnob>("Panels/Panel_Power/APU");
            _apuRpm = Find<NeedleGauge>("Panels/Panel_Power/APU_RPM");
            _starterL = Find<PushButton>("Panels/Panel_Legs/STARTER_L");
            _starterR = Find<PushButton>("Panels/Panel_Legs/STARTER_R");
            _cutoffL = Find<LeverLockToggle>("Panels/Panel_Legs/CUTOFF_IDLE_L");
            _cutoffR = Find<LeverLockToggle>("Panels/Panel_Legs/CUTOFF_IDLE_R");
            _locks = _rig.Find("Panels/Panel_Legs/LEG_LOCKS").GetComponentInChildren<PullHandle>(true);
            Assert.IsNotNull(_locks, "LEG LOCKS is a pull handle");
            _driveL = Find<NeedleGauge>("Panels/Panel_Legs/DRIVE_L");
            _driveR = Find<NeedleGauge>("Panels/Panel_Legs/DRIVE_R");
            _offL = Find<KitLamp>("Panels/Panel_Legs/L_DRIVE_OFF");
            _offR = Find<KitLamp>("Panels/Panel_Legs/R_DRIVE_OFF");
            _shutterSwitch = Find<ThreeWaySwitch>("Panels/Panel_Comms/SHUTTER");
            _shutterBreaker = Find<CircuitBreaker>("Panels/Panel_Breakers/SHUTTER");
            _shutter = Find<Shutter>("Shutter");

            _on = _off = 0;
            _startup.PoweredOn += () => _on++;
            _startup.PoweredOff += () => _off++;
            _startup.ColdStart();
        }

        [TearDown]
        public void TearDown()
        {
            if (_rig != null) Object.DestroyImmediate(_rig.gameObject);
            if (_opened) EditorSceneManager.CloseScene(_scene, true);
        }

        T Find<T>(string path) where T : Component
        {
            Transform t = _rig.Find(path);
            Assert.IsNotNull(t, "no " + path);
            T c = t.GetComponent<T>();
            Assert.IsNotNull(c, path + " has no " + typeof(T).Name);
            return c;
        }

        // Every control and the start-up, one 72 Hz frame at a time.
        void Run(float seconds)
        {
            for (float t = 0f; t < seconds; t += Dt)
            {
                _apu.Tick(Dt);
                _starterL.Tick(Dt);
                _starterR.Tick(Dt);
                _cutoffL.Tick(Dt);
                _cutoffR.Tick(Dt);
                _locks.Step(Dt);
                _shutterSwitch.Tick(Dt);
                _startup.Tick(Dt);
                _shutter.Tick(Dt);
            }
        }

        void KeyOn()
        {
            _key.Seat();
            _key.Barrel.Drive(_key.Barrel.StepDegrees);
            _key.Barrel.EndDrive();
        }

        void KeyOff()
        {
            _key.Barrel.Drive(0f);
            _key.Barrel.EndDrive();
        }

        void BattOn()
        {
            _batt.Cover.Set(true);
            _batt.Toggle.Set(true);
        }

        void ApuToRunning()
        {
            _apu.Drive(_apu.SpringFrom * _apu.StepDegrees);
            Run(StartupChecklist.ApuSeconds * StartupChecklist.Mark + 0.3f);
            _apu.EndDrive();
            Run(0.2f);
        }

        void Starters(bool l, bool r)
        {
            _starterL.Drive(l ? 0.01f : 0f);
            _starterR.Drive(r ? 0.01f : 0f);
        }

        void StartDrive(int leg)
        {
            Starters(leg == 0, leg == 1);
            Run(StartupChecklist.DriveSeconds * StartupChecklist.Mark + 0.3f);
            (leg == 0 ? _cutoffL : _cutoffR).Set(true);
            Starters(false, false);
            Run(0.2f);
        }

        void LocksHome()
        {
            _locks.Drive(0f);
            Run(0.1f);
            _locks.EndDrive();
            Run(0.2f);
        }

        // Which throw of SHUTTER the printed CLOSE (or OPEN) sits by: the lever's tip, thrown each way from AUTO,
        // moves toward one label and away from the other.
        ThreeWay ThrowBy(string printed)
        {
            Transform comms = _rig.Find("Panels/Panel_Comms");
            var close = comms.GetComponentsInChildren<TMPro.TMP_Text>(true).First(t => t.text == "CLOSE").transform.position;
            var open = comms.GetComponentsInChildren<TMPro.TMP_Text>(true).First(t => t.text == "OPEN").transform.position;
            var lever = (Transform)new SerializedObject(_shutterSwitch).FindProperty("lever").objectReferenceValue;
            Vector3 Tip(ThreeWay s)
            {
                _shutterSwitch.Set(s, false);
                _shutterSwitch.Tick(1f);
                return lever.TransformPoint(Vector3.up * 0.02f);
            }

            Vector3 centre = Tip(ThreeWay.Centre);
            Vector3 down = Tip(ThreeWay.Down);
            _shutterSwitch.Set(ThreeWay.Centre, false);
            _shutterSwitch.Tick(1f);
            bool downIsClose = Vector3.Dot(down - centre, close - open) > 0f;
            return (printed == "CLOSE") == downIsClose ? ThreeWay.Down : ThreeWay.Up;
        }

        [Test]
        public void Fan_StartsAtOff()
        {
            // Deferred clean-up (owner 2026-12-09): the three-way switches started in the middle (FAN on LO).
            var fan = Find<ThreeWaySwitch>("Panels/Panel_Environment/FAN");
            Transform panel = fan.transform.parent;
            Vector3 Label(string text) => panel.GetComponentsInChildren<TMPro.TMP_Text>(true)
                .Where(t => t.text == text).OrderBy(t => Vector3.Distance(t.transform.position, fan.transform.position)).First().transform.position;
            var lever = (Transform)new SerializedObject(fan).FindProperty("lever").objectReferenceValue;
            Vector3 Tip(ThreeWay w)
            {
                fan.Set(w, false);
                fan.Tick(1f);
                return lever.TransformPoint(Vector3.up * 0.02f);
            }

            Vector3 centre = Tip(ThreeWay.Centre), down = Tip(ThreeWay.Down);
            ThreeWay off = Vector3.Dot(down - centre, Label("OFF") - Label("HI")) > 0f ? ThreeWay.Down : ThreeWay.Up;
            Assert.AreEqual(off, (ThreeWay)new SerializedObject(fan).FindProperty("start").intValue, "FAN starts at OFF");
            Assert.AreEqual(ThreeWay.Centre, (ThreeWay)new SerializedObject(_shutterSwitch).FindProperty("start").intValue, "SHUTTER at AUTO");
            Assert.AreEqual(ThreeWay.Centre, (ThreeWay)new SerializedObject(Find<ThreeWaySwitch>("Panels/Panel_Master/ANN_LT")).FindProperty("start").intValue, "ANN LT at BRT");
        }

        [Test]
        public void Cutoffs_GatesFlushWithTheConsole_BatsStandOut()
        {
            // Deferred clean-up (owner 2026-12-09): LEGS' CUTOFF gates stood 8-12 mm above the console on their bushings.
            Transform legs = _rig.Find("Panels/Panel_Legs");
            var plate = legs.Find("Plate").GetComponent<MeshFilter>();
            float face = legs.InverseTransformPoint(plate.transform.TransformPoint(plate.sharedMesh.bounds.max)).y;
            foreach (string id in new[] { "CUTOFF_IDLE_L", "CUTOFF_IDLE_R" })
            {
                Transform kit = legs.Find(id + "/KitLeverLock");
                var gate = kit.Find("Base").GetComponent<MeshFilter>();
                float top = legs.InverseTransformPoint(gate.transform.TransformPoint(gate.sharedMesh.bounds.max)).y;
                Assert.Greater(top - face, 0f, id + ": the gate's top shows (no z-fight with the plate)");
                Assert.Less(top - face, 0.0006f, id + ": the gate flush with the console");
                var bat = kit.Find("Bat").GetComponent<MeshFilter>();
                float tip = float.MinValue;
                foreach (var v in bat.sharedMesh.vertices) tip = Mathf.Max(tip, legs.InverseTransformPoint(bat.transform.TransformPoint(v)).y);
                Assert.Greater(tip - face, 0.018f, id + ": the bat still stands out to be lifted and thrown");
            }
        }

        [Test]
        public void StarterLamps_LitWhileCranking()
        {
            // Deferred clean-up (owner 2026-12-09): the STARTER buttons' lamps never lit.
            var lampL = Find<KitLamp>("Panels/Panel_Legs/STARTER_L");
            var lampR = Find<KitLamp>("Panels/Panel_Legs/STARTER_R");
            KeyOn();
            BattOn();
            Starters(true, false);
            Run(0.2f);
            Assert.AreEqual(LampMode.Off, lampL.Mode, "held before the APU runs: nothing to crank with, dark");
            Starters(false, false);
            ApuToRunning();
            Starters(true, false);
            Run(0.5f);
            Assert.AreEqual(LampMode.On, lampL.Mode, "held, cranking: lit");
            Assert.AreEqual(LampMode.Off, lampR.Mode, "the other starter dark");
            Starters(false, false);
            Run(0.1f);
            Assert.AreEqual(LampMode.Off, lampL.Mode, "let go: out");
            StartDrive(0);
            Starters(true, false);
            Run(0.2f);
            Assert.AreEqual(LampMode.Off, lampL.Mode, "the drive running: the starter's out of it, dark");
        }

        [Test]
        public void Fitting_ColdStart_NotPowered()
        {
            _startup.PowerUp();
            _startup.ColdStart();
            Run(1f);

            Assert.IsFalse(_startup.Powered, "cold");
            Assert.AreEqual(StartStep.Key, _startup.Checklist.Step, "waiting on the key");
            Assert.AreEqual(KeyState.Out, _key.State, "the key out of the keyhole");
            Assert.IsFalse(_batt.IsOn, "BATT off");
            Assert.IsFalse(_batt.CoverOpen, "its guard down");
            Assert.AreEqual(0, _apu.Index, "the APU at OFF");
            Assert.IsFalse(_cutoffL.IsOn || _cutoffR.IsOn, "both cutoffs at CUTOFF");
            Assert.IsTrue(_locks.IsLatched && _locks.Pull01 > 0.5f, "the leg locks out (set)");
            Assert.AreEqual(0f, _shutter.Open01, "the shutter shut");
            Assert.AreEqual(0f, _apuRpm.Target, "APU needle at zero");
            Assert.AreEqual(0f, _driveL.Target, "left drive needle at zero");
            Assert.AreEqual(0f, _driveR.Target, "right drive needle at zero");
            Assert.AreEqual(LampMode.Off, _offL.Mode, "no power, no legend");
        }

        [Test]
        public void Fitting_FiveSteps_Powered_ShutterOpens()
        {
            KeyOn();
            Run(0.2f);
            Assert.AreEqual(StartStep.Battery, _startup.Checklist.Step, "1. the key ON");
            BattOn();
            Run(0.2f);
            Assert.AreEqual(StartStep.Apu, _startup.Checklist.Step, "2. BATT on");
            ApuToRunning();
            Assert.AreEqual(1, _apu.Index, "the APU springs back from START to ON");
            Assert.AreEqual(StartStep.Drives, _startup.Checklist.Step, "3. the APU running");

            Starters(true, true);
            Run(StartupChecklist.DriveSeconds * StartupChecklist.Mark + 0.3f);
            Assert.IsTrue(_starterL.IsDown && _starterR.IsDown, "both starters held");
            _cutoffL.Set(true);
            _cutoffR.Set(true);
            Starters(false, false);
            Run(0.2f);
            Assert.AreEqual(StartStep.LegLocks, _startup.Checklist.Step, "4. both drives running");
            Assert.AreEqual(0, _on, "not powered yet");

            LocksHome();
            Assert.IsTrue(_startup.Powered, "5. the leg locks home: powered");
            Assert.AreEqual(1, _on, "PoweredOn once");
            Run(2f);
            Assert.AreEqual(1f, _shutter.Open01, 1e-4f, "SHUTTER at AUTO: the plates wind up on power");
        }

        [Test]
        public void Needles_FollowTheRpm()
        {
            KeyOn();
            BattOn();
            _apu.Drive(_apu.SpringFrom * _apu.StepDegrees);
            Run(3f);
            Assert.Greater(_startup.Checklist.ApuRpm01, 0.3f, "the APU spinning up");
            Assert.AreEqual(_startup.Checklist.ApuRpm01, _apuRpm.Target, 1e-5f, "APU RPM reads the APU");
            Run(4f);
            _apu.EndDrive();
            Run(0.2f);

            Starters(true, false);
            Run(2f);
            Assert.Greater(_startup.Checklist.DriveRpm01(0), 0.2f, "the left drive cranking");
            Assert.AreEqual(_startup.Checklist.DriveRpm01(0), _driveL.Target, 1e-5f, "DRIVE L reads the left drive");
            Assert.AreEqual(0f, _driveR.Target, "DRIVE R still at zero");
            Starters(false, false);
            Run(1f);
            Assert.AreEqual(_startup.Checklist.DriveRpm01(0), _driveL.Target, 1e-5f, "and follows it winding down");
        }

        [Test]
        public void DriveOffLegends_LitUntilRunning()
        {
            Run(0.2f);
            Assert.AreEqual(LampMode.Off, _offL.Mode, "dead: dark");
            KeyOn();
            BattOn();
            Run(0.2f);
            Assert.AreEqual(LampMode.On, _offL.Mode, "power on, drive stopped: L DRIVE OFF lit");
            Assert.AreEqual(LampMode.On, _offR.Mode, "and R DRIVE OFF");
            ApuToRunning();
            StartDrive(0);
            Assert.IsTrue(_startup.Checklist.DriveRunning(0), "the left drive running");
            Assert.AreEqual(LampMode.Off, _offL.Mode, "running: L DRIVE OFF out");
            Assert.AreEqual(LampMode.On, _offR.Mode, "R DRIVE OFF still lit");
            KeyOff();
            Run(0.2f);
            Assert.AreEqual(LampMode.Off, _offL.Mode, "the key OFF: dead, dark");
            Assert.AreEqual(LampMode.Off, _offR.Mode, "both");
        }

        [Test]
        public void PowerUp_ControlsAtPowered_TickKeepsPowered()
        {
            _startup.PowerUp();
            Assert.IsTrue(_startup.Powered, "powered at once");
            Assert.AreEqual(1, _on, "PoweredOn");
            Assert.AreEqual(KeyState.On, _key.State, "the key in and ON");
            Assert.IsTrue(_batt.IsOn, "BATT on");
            Assert.AreEqual(1, _apu.Index, "the APU at ON");
            Assert.IsTrue(_cutoffL.IsOn && _cutoffR.IsOn, "both cutoffs at IDLE");
            Assert.Less(_locks.Pull01, CockpitStartup.LocksHomeBelow, "the leg locks home");
            Assert.IsFalse(_locks.IsLatched, "unlatched");
            Assert.AreEqual(1f, _shutter.Open01, "the shutter up at once");

            Run(3f);
            Assert.IsTrue(_startup.Powered, "the controls keep it powered");
            Assert.AreEqual(1, _on, "no second PoweredOn");
            Assert.AreEqual(0, _off, "no PoweredOff");
            Assert.AreEqual(1f, _apuRpm.Target, "APU at full");
            Assert.AreEqual(1f, _driveL.Target, "left drive at full");
            Assert.AreEqual(1f, _driveR.Target, "right drive at full");
            Assert.AreEqual(LampMode.Off, _offL.Mode, "no DRIVE OFF legends");
            Assert.AreEqual(LampMode.Off, _offR.Mode, "no DRIVE OFF legends");
            Assert.AreEqual(1f, _shutter.Open01, "still up");
        }

        [Test]
        public void ColdStart_PutsMasterArmSafe()
        {
            var arm = Find<GuardedToggle>("Panels/Panel_Armament/MASTER_ARM");
            Assert.AreSame(arm, new SerializedObject(_startup).FindProperty("masterArm").objectReferenceValue, "the start-up knows MASTER ARM");
            _startup.PowerUp();
            arm.Init();
            arm.Cover.Set(true);
            arm.Toggle.Set(true);
            KeyOff();
            Run(0.2f);
            Assert.IsTrue(arm.IsOn, "power lost by hand: MASTER ARM left where it was (owner ruling)");
            _startup.ColdStart();
            Assert.IsFalse(arm.CoverOpen, "Cold Start shuts its guard");
            Assert.IsFalse(arm.IsOn, "and so drops it to SAFE");
        }

        [Test]
        public void ShutterSwitch_CloseAutoOpen_BreakerHoldsThePlates()
        {
            ThreeWay close = ThrowBy("CLOSE"), open = ThrowBy("OPEN");
            Assert.AreNotEqual(close, open, "CLOSE and OPEN are the two throws");

            _shutterSwitch.Set(open);
            Run(2f);
            Assert.AreEqual(0f, _shutter.Open01, "OPEN, unpowered: nothing winds it up");

            _shutterSwitch.Set(ThreeWay.Centre);
            _startup.PowerUp();
            Run(0.5f);
            Assert.AreEqual(1f, _shutter.Open01, 1e-4f, "AUTO, powered: up");
            _shutterSwitch.Set(close);
            Run(2f);
            Assert.AreEqual(0f, _shutter.Open01, 1e-4f, "CLOSE shuts it, powered or not");
            _shutterSwitch.Set(ThreeWay.Centre);
            Run(2f);
            Assert.AreEqual(1f, _shutter.Open01, 1e-4f, "back to AUTO: up again");

            _shutterSwitch.Set(close);
            Run(0.5f);
            float part = _shutter.Open01;
            Assert.That(part, Is.InRange(0.05f, 0.95f), "part way down");
            _shutterBreaker.Set(false, true);
            Run(2f);
            Assert.AreEqual(part, _shutter.Open01, 1e-5f, "the SHUTTER breaker pulled: the plates stay where they are");
            _shutterSwitch.Set(ThreeWay.Centre);
            Run(2f);
            Assert.AreEqual(part, _shutter.Open01, 1e-5f, "dead drive: AUTO moves nothing either");
            _shutterBreaker.Set(true, true);
            Run(2f);
            Assert.AreEqual(1f, _shutter.Open01, 1e-4f, "breaker in: AUTO winds it up");

            _shutterSwitch.Set(open);
            KeyOff();
            Run(2f);
            Assert.IsFalse(_startup.Powered, "the key OFF: power gone");
            Assert.AreEqual(1, _off, "PoweredOff");
            Assert.AreEqual(1f, _shutter.Open01, 1e-4f, "OPEN holds it up without power");
            _shutterSwitch.Set(ThreeWay.Centre);
            Run(2f);
            Assert.AreEqual(0f, _shutter.Open01, 1e-4f, "AUTO, unpowered: shut");
        }
    }
}
