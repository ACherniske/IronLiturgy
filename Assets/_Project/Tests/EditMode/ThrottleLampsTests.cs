using System.Reflection;
using IronLiturgy.Core;
using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The throttle's gear lamps (chair plan Task 4f): ThrottleLamps lights the lamp of the gear the
    /// lever is in while the chair has power (ChairFold's battery), all dark without it. The lever's gear
    /// does not depend on power. A stand-in battery (a GuardedToggle as the kit builds one, as
    /// PilotChairTests makes) on a ChairFold, and a Kit_Throttle instance.
    /// </summary>
    public class ThrottleLampsTests
    {
        const string ThrottlePath = "Assets/_Project/Prefabs/ControlKit/Kit_Throttle.prefab";
        const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic;

        GameObject _scratch;
        GameObject _throttle;
        KitLever _lever;
        KitLamp[] _lamps;
        ThrottleLamps _show;
        PokeSwitch _battery;

        [SetUp]
        public void SetUp()
        {
            _scratch = new GameObject("ThrottleLampsTestScratch");
            var fold = _scratch.AddComponent<ChairFold>();
            _battery = Battery(fold);

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ThrottlePath);
            Assert.IsNotNull(prefab, ThrottlePath + " exists");
            _throttle = (GameObject)PrefabUtility.InstantiatePrefab(prefab, _scratch.transform);
            _lever = _throttle.GetComponent<KitLever>();
            _lamps = new KitLamp[4];
            for (int i = 0; i < 4; i++) _lamps[i] = _throttle.transform.Find("Model/Lamp" + i).GetComponent<KitLamp>();

            _show = _throttle.AddComponent<ThrottleLamps>();
            var so = new SerializedObject(_show);
            so.FindProperty("lever").objectReferenceValue = _lever;
            var lamps = so.FindProperty("lamps");
            lamps.arraySize = 4;
            for (int i = 0; i < 4; i++) lamps.GetArrayElementAtIndex(i).objectReferenceValue = _lamps[i];
            so.FindProperty("power").objectReferenceValue = fold;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_scratch);
        }

        // A guarded toggle as the kit builds one (KitGuardedTests): the battery master, off.
        static PokeSwitch Battery(ChairFold fold)
        {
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

            var part = new GameObject("Battery");
            part.transform.SetParent(fold.transform, false);
            var cover = Switch("Cover", part.transform);
            var toggle = Switch("Toggle", part.transform);
            var g = part.AddComponent<GuardedToggle>();
            typeof(GuardedToggle).GetField("cover", F).SetValue(g, cover);
            typeof(GuardedToggle).GetField("toggle", F).SetValue(g, toggle);
            g.Init();
            typeof(ChairFold).GetField("battery", F).SetValue(fold, g);
            return toggle;
        }

        void AssertLit(int gear, string when)
        {
            for (int i = 0; i < 4; i++)
                Assert.AreEqual(i == gear ? LampMode.On : LampMode.Off, _lamps[i].Mode, "Lamp" + i + " " + when);
        }

        [Test]
        public void Lamps_ShowTheGear_WhenPowered()
        {
            _battery.Set(true, false);
            _lever.Drive(0.6f, false);
            Assert.AreEqual(2, _lever.Band, "set-up: Walk");
            _show.Tick();
            AssertLit(2, "in Walk, powered");
        }

        [Test]
        public void Lamps_Dark_WithoutPower()
        {
            _lever.Drive(0.6f, false);
            _show.Tick();
            AssertLit(-1, "without power");
        }

        [Test]
        public void Lamps_FollowAGearChange_SameTick()
        {
            _battery.Set(true, false);
            _show.Tick();
            AssertLit(1, "in Stop");
            _lever.Drive(0.9f, false);
            _show.Tick();
            AssertLit(3, "the tick after the shove to Fast");
        }

        [Test]
        public void PowerOff_InWalk_KeepsTheGear_LampsDark()
        {
            _battery.Set(true, false);
            _lever.Drive(0.6f, false);
            _show.Tick();
            _battery.Set(false, false);
            _show.Tick();
            Assert.AreEqual(2, _lever.Band, "still Walk");
            AssertLit(-1, "power off");
        }

        [Test]
        public void Tick_AllocatesNothing()
        {
            _battery.Set(true, false);
            _show.Tick();
            // As KitLampTests: GC.GetAllocatedBytesForCurrentThread reads 0 under Unity's Mono, so the
            // profiler's "GC Allocated In Frame", a 1 KB positive control, the least of three windows.
            using (var gc = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory, "GC Allocated In Frame"))
            {
                long start = gc.CurrentValue;
                var control = new byte[1024];
                Assert.GreaterOrEqual(gc.CurrentValue - start, 1024, "the counter must see a known 1 KB allocation");
                System.GC.KeepAlive(control);
                long least = long.MaxValue;
                for (int window = 0; window < 3; window++)
                {
                    long before = gc.CurrentValue;
                    for (int i = 0; i < 100; i++)
                    {
                        _battery.Set(i % 2 == 0, false);
                        _show.Tick();
                    }

                    least = System.Math.Min(least, gc.CurrentValue - before);
                }

                Assert.AreEqual(0, least, "bytes allocated by 100 ticks (least of 3 windows)");
            }
        }
    }
}
