using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using IronLiturgy.Core;
using IronLiturgy.Mech;
using NUnit.Framework;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Comfort;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The cockpit's settings (settings screen, Task 7): settings.json loads before the mech's first
    /// frame and pushes every row into its target; a pilot's change applies at once and is saved;
    /// RECENTER SEAT runs the seat and is never saved; a missing file is quiet, a broken one warns once.
    /// </summary>
    public class CockpitSettingsTests
    {
        const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        readonly List<GameObject> _made = new List<GameObject>();
        string _dir;
        string _path;
        float _volume;
        MechMover _mover;
        AimController _aim;
        MechGait _gait;
        MechVignetteProvider _vignette;

        GameObject Make(string name)
        {
            var go = new GameObject(name);
            _made.Add(go);
            return go;
        }

        [SetUp]
        public void SetUp()
        {
            _volume = AudioListener.volume;
            _dir = Path.Combine(Path.GetTempPath(), "IronLiturgyTests", System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _path = Path.Combine(_dir, "settings.json");

            _mover = Make("Mech").AddComponent<MechMover>();
            _aim = Make("Aim").AddComponent<AimController>();
            _gait = Make("Gait").AddComponent<MechGait>();
            var vg = Make("Vignette");
            var controller = vg.AddComponent<TunnelingVignetteController>();
            _vignette = vg.AddComponent<MechVignetteProvider>();
            typeof(MechVignetteProvider).GetField("controller", F).SetValue(_vignette, controller);
            _vignette.Init();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var go in _made) if (go != null) Object.DestroyImmediate(go);
            _made.Clear();
            AudioListener.volume = _volume;
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        // The settings wired to this test's targets, on this test's file; not started.
        CockpitSettings Settings(PilotSeat seat = null)
        {
            var s = Make("Settings").AddComponent<CockpitSettings>();
            typeof(CockpitSettings).GetField("mover", F).SetValue(s, _mover);
            typeof(CockpitSettings).GetField("aim", F).SetValue(s, _aim);
            typeof(CockpitSettings).GetField("gait", F).SetValue(s, _gait);
            typeof(CockpitSettings).GetField("vignette", F).SetValue(s, _vignette);
            typeof(CockpitSettings).GetField("seat", F).SetValue(s, seat);
            s.FilePath = _path;
            return s;
        }

        // What Unity does at load: Awake, which EditMode does not call by itself.
        static void Awake(CockpitSettings s) => typeof(CockpitSettings).GetMethod("Awake", F).Invoke(s, null);

        static CockpitSettings Started(CockpitSettings s)
        {
            Awake(s);
            return s;
        }

        void WriteFile(string body) => File.WriteAllText(_path, "{\n  \"version\": 1" + body + "\n}\n");

        [Test]
        public void Awake_LoadsAndApplies_BeforeTargetsTick()
        {
            var order = typeof(CockpitSettings).GetCustomAttribute<DefaultExecutionOrder>();
            Assert.IsNotNull(order, "runs at a set order");
            Assert.AreEqual(-200, order.order, "before every target's Awake and Update");

            WriteFile(",\n  \"drive\": \"CLASSIC\",\n  \"sway\": 40,\n  \"aim\": \"STICK\"");
            var s = Settings();
            Awake(s);

            Assert.AreEqual(1, s.Model.Get(SettingId.Drive), "loaded");
            Assert.AreEqual(DriveScheme.Classic, _mover.Scheme);
            Assert.AreEqual(0.4f, _gait.Sway, 1e-5f);
            Assert.AreEqual(AimMode.StickOnly, _aim.Mode);
        }

        [Test]
        public void Change_AppliesSameFrame_AndSaves()
        {
            var s = Started(Settings());
            Assert.AreEqual(1f, _gait.Sway, 1e-5f);

            Assert.AreEqual(StepResult.Changed, s.Model.Step(SettingId.Sway, -1));

            Assert.AreEqual(0.9f, _gait.Sway, 1e-5f, "applied in the same call");
            Assert.IsTrue(File.Exists(_path), "saved");
            StringAssert.Contains("\"sway\": 90", File.ReadAllText(_path));
        }

        [Test]
        public void Recenter_Calls_Seat_NotSaved()
        {
            // A seated pilot off to one side of the eye point (PilotSeatTests' rig).
            var root = Make("Cabin");
            var eye = new GameObject("PilotEyePoint").transform;
            eye.SetParent(root.transform, false);
            eye.localPosition = new Vector3(0f, 3.2f, 0.5f);
            var originGo = new GameObject("XR Origin");
            originGo.transform.SetParent(eye, false);
            var origin = originGo.AddComponent<XROrigin>();
            var offset = new GameObject("Camera Offset").transform;
            offset.SetParent(originGo.transform, false);
            var cam = new GameObject("Main Camera").AddComponent<Camera>();
            cam.transform.SetParent(offset, false);
            origin.CameraFloorOffsetObject = offset.gameObject;
            origin.Camera = cam;
            cam.transform.localPosition = new Vector3(0.3f, 1.2f, 0.1f);
            var seat = root.AddComponent<PilotSeat>();
            typeof(PilotSeat).GetField("origin", F).SetValue(seat, origin);
            typeof(PilotSeat).GetField("eyePoint", F).SetValue(seat, eye);

            var s = Started(Settings(seat));
            Assert.IsFalse(File.Exists(_path), "a load writes nothing");
            Assert.Greater(Vector3.Distance(cam.transform.position, eye.position), 0.1f);

            Assert.AreEqual(StepResult.Ran, s.Model.Step(SettingId.RecenterSeat, 1));

            Assert.Less(Vector3.Distance(cam.transform.position, eye.position), 1e-3f, "the seat recentred");
            Assert.IsFalse(File.Exists(_path), "RECENTER SEAT is never saved");
        }

        [Test]
        public void MissingFile_Defaults_NoWarning()
        {
            var s = Started(Settings());

            LogAssert.NoUnexpectedReceived();
            foreach (var row in s.Model.Rows) Assert.AreEqual(row.Default, s.Model.Get(row.Id), row.Label);
            Assert.AreEqual(DriveScheme.Modern, _mover.Scheme);
            Assert.AreEqual(VignetteLevel.Off, _vignette.Level);
            Assert.AreEqual(1f, AudioListener.volume, 1e-5f);
            Assert.IsFalse(File.Exists(_path), "a missing file is not written back at load");
        }

        [Test]
        public void BrokenFile_Defaults_OneWarning()
        {
            File.WriteAllText(_path, "{ \"drive\": \"CLASSIC\", oops");
            LogAssert.Expect(LogType.Warning, new Regex("settings"));

            var s = Started(Settings());

            LogAssert.NoUnexpectedReceived();
            foreach (var row in s.Model.Rows) Assert.AreEqual(row.Default, s.Model.Get(row.Id), row.Label);
            Assert.AreEqual(DriveScheme.Modern, _mover.Scheme);
        }

        [Test]
        public void EveryRow_ReachesItsTarget()
        {
            var s = Started(Settings());
            var m = s.Model;

            m.Step(SettingId.Drive, 1);
            Assert.AreEqual(DriveScheme.Classic, _mover.Scheme, "DRIVE");
            m.Step(SettingId.Twist, 1);
            Assert.AreEqual(TurnMode.Snap, _aim.TwistMode, "TWIST snap");
            Assert.AreEqual(30f, _aim.SnapDegrees, 1e-5f, "TWIST SNAP 30");
            m.Step(SettingId.Twist, 1);
            Assert.AreEqual(45f, _aim.SnapDegrees, 1e-5f, "TWIST SNAP 45");
            m.Step(SettingId.Aim, 1);
            Assert.AreEqual(AimMode.StickOnly, _aim.Mode, "AIM");
            m.Step(SettingId.LockCone, 1);
            Assert.AreEqual(1.5f, _aim.LockScale, 1e-5f, "LOCK CONE LARGE");
            m.Step(SettingId.LockCone, -1);
            m.Step(SettingId.LockCone, -1);
            Assert.AreEqual(0.75f, _aim.LockScale, 1e-5f, "LOCK CONE SMALL");
            m.Step(SettingId.Range, 1);
            Assert.AreEqual(RangeMode.Manual, _aim.Range.Mode, "RANGE");
            m.Step(SettingId.InvertPitch, 1);
            Assert.IsTrue(_aim.InvertPitch, "INVERT PITCH");
            m.Step(SettingId.Sway, -1);
            Assert.AreEqual(0.9f, _gait.Sway, 1e-5f, "SWAY");
            m.Step(SettingId.Shake, -1);
            Assert.AreEqual(0.4f, _gait.Shake, 1e-5f, "SHAKE (from its 50 % default)");
            Assert.IsTrue(_gait.RideJolt, "RIDE JOLT on by default");
            m.Step(SettingId.RideJolt, -1);
            Assert.IsFalse(_gait.RideJolt, "RIDE JOLT off");
            m.Step(SettingId.Vignette, 1);
            Assert.AreEqual(VignetteLevel.Low, _vignette.Level, "VIGNETTE LOW");
            m.Step(SettingId.Vignette, 1);
            Assert.AreEqual(VignetteLevel.High, _vignette.Level, "VIGNETTE HIGH");
            m.Step(SettingId.Volume, -1);
            Assert.AreEqual(0.9f, AudioListener.volume, 1e-5f, "VOLUME");
            m.Step(SettingId.Checklist, 1);
            Assert.IsTrue(s.CrewAssist, "CHECKLIST");

            // And back: a RESET reaches the target too.
            m.Reset(SettingId.Twist);
            Assert.AreEqual(TurnMode.Smooth, _aim.TwistMode, "TWIST reset");
            m.Reset(SettingId.Range);
            Assert.AreEqual(RangeMode.Auto, _aim.Range.Mode, "RANGE reset");
        }

        [Test]
        public void Volume_SetsListener()
        {
            WriteFile(",\n  \"volume\": 30");
            Started(Settings());
            Assert.AreEqual(0.3f, AudioListener.volume, 1e-5f);
        }

        [Test]
        public void Range_TogglesOnlyWhenItDiffers()
        {
            // The range is already Manual (the aim set up and switched before the settings load).
            _aim.Init();
            _aim.Range.ToggleMode();
            Assert.AreEqual(RangeMode.Manual, _aim.Range.Mode);
            WriteFile(",\n  \"range\": \"MANUAL\"");

            Started(Settings());

            Assert.AreEqual(RangeMode.Manual, _aim.Range.Mode, "a saved MANUAL leaves Manual alone");
        }

        [Test]
        public void SaveFails_OneWarning_RetriesNextChange()
        {
            Directory.CreateDirectory(_path);   // a folder where the file should go: every write fails
            var s = Started(Settings());
            LogAssert.Expect(LogType.Warning, new Regex("settings"));

            s.Model.Step(SettingId.Sway, -1);
            s.Model.Step(SettingId.Sway, -1);
            LogAssert.NoUnexpectedReceived();
            Assert.AreEqual(0.8f, _gait.Sway, 1e-5f, "still applied");

            Directory.Delete(_path);
            s.Model.Step(SettingId.Sway, -1);
            StringAssert.Contains("\"sway\": 70", File.ReadAllText(_path), "saved on the next change");
        }
            [Test]
        public void RangeButton_MovesTheRow_AndSaves()
        {
            // Owner ruling (Task 8, "follow"): the aim stick's own range button moves the RANGE row and saves it.
            var s = Started(Settings());
            int raised = 0;
            s.Model.Changed += id => { if (id == SettingId.Range) raised++; };

            _aim.Range.ToggleMode();
            Assert.AreEqual(1, s.Model.Get(SettingId.Range), "row follows to MANUAL");
            Assert.AreEqual(1, raised, "raised, so the screen redraws");
            StringAssert.Contains("\"range\": \"MANUAL\"", File.ReadAllText(_path), "saved");

            _aim.Range.ToggleMode();
            Assert.AreEqual(0, s.Model.Get(SettingId.Range), "and back to AUTO");
            StringAssert.Contains("\"range\": \"AUTO\"", File.ReadAllText(_path));
        }

        [Test]
        public void RangeRow_TogglesTheAimOnce_NoEcho()
        {
            var s = Started(Settings());
            int raised = 0;
            s.Model.Changed += id => raised++;

            s.Model.Step(SettingId.Range, 1);

            Assert.AreEqual(RangeMode.Manual, _aim.Range.Mode, "the row switched the range");
            Assert.AreEqual(1, s.Model.Get(SettingId.Range));
            Assert.AreEqual(1, raised, "the switch's own echo raises nothing more");
        }
            [Test]
        public void Screen_ShowsTheseSettings_FromTheLoad()
        {
            // Owner ruling (Task 7, "A"): the screen is bound to these settings at placement; it reads them
            // once they are loaded (this Awake, at -200, before the screen's own).
            WriteFile(",\n  \"drive\": \"CLASSIC\"");
            var screen = Make("Screen").AddComponent<SettingsScreen>();
            var s = Settings();
            typeof(CockpitSettings).GetField("screen", F).SetValue(s, screen);
            Awake(s);

            Assert.AreSame(s.Model, screen.Menu.Model, "the screen reads the cockpit's settings");
            Assert.AreEqual(1, screen.Menu.Model.Get(SettingId.Drive), "as loaded");
        }

        [Test]
        public void Showcase_KeepsItsOwnFile()
        {
            var s = Make("Settings").AddComponent<CockpitSettings>();
            typeof(CockpitSettings).GetField("showcase", F).SetValue(s, true);
            Awake(s);
            StringAssert.StartsWith(Application.temporaryCachePath, s.FilePath, "a scratch file");
            Assert.AreNotEqual(Path.Combine(Application.persistentDataPath, "settings.json"), s.FilePath, "never the pilot's");
            if (File.Exists(s.FilePath)) File.Delete(s.FilePath);
        }
    }
}
