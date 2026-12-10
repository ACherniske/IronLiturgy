using System.Collections.Generic;
using System.Reflection;
using IronLiturgy.Core;
using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Comfort;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The run-time setters the settings screen drives (settings screen, Task 3): the drive scheme
    /// (a change while moving holds the mech until the gear lever passes Stop, plan Decision 1),
    /// the vignette level (Off / Low / High, plan Decision 3), and a snap twist counted as a snap by
    /// the vignette and, past the twist stop in Modern, by the legs (owner ruling 2026-12-05, option A).
    /// </summary>
    public class SettingsTargetsTests
    {
        const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        const float Dt = 1f / 72f;

        readonly List<GameObject> _made = new List<GameObject>();
        static readonly System.Type LeverType = System.Type.GetType("IronLiturgy.Mech.ThrottleLever, IronLiturgy.Mech");
        static readonly System.Type StickType = System.Type.GetType("IronLiturgy.Mech.AimStick, IronLiturgy.Mech");
        MechPower _power;
        MechMover _mover;
        Component _lever;
        Component _stick;

        GameObject Make(string name)
        {
            var go = new GameObject(name);
            _made.Add(go);
            return go;
        }

        void Hold(Vector2 tilt) => StickType.GetMethod("DebugHold").Invoke(_stick, new object[] { tilt });

        void SetGear(ThrottleStep step)
        {
            var detents = LeverType.GetField("_detents", F).GetValue(_lever);
            typeof(ThrottleDetents).GetProperty("Current", F).SetValue(detents, step);
        }

        static void PowerOn(MechPower p)
        {
            p.Init();
            if (p.Startup != null) p.Startup.PowerUp();   // cockpit move Task 8: the new cockpit's start-up
            else
            {
                p.Sequence.SeatCell();
                for (int i = 0; i < 3; i++) p.Sequence.Flip(i);
            }

            p.Refresh();
            Assert.IsTrue(p.Powered);
        }

        void Run(float seconds)
        {
            for (float t = 0f; t < seconds; t += Dt) _mover.Tick(Dt);
        }

        [SetUp]
        public void SetUp()
        {
            _power = Make("Power").AddComponent<MechPower>();
            _lever = Make("GearLever").AddComponent(LeverType);
            _stick = Make("MoveStick").AddComponent(StickType);
            _mover = Make("Mech").AddComponent<MechMover>();
            typeof(MechMover).GetField("throttle", F).SetValue(_mover, _lever);
            typeof(MechMover).GetField("moveStick", F).SetValue(_mover, _stick);
            typeof(MechMover).GetField("power", F).SetValue(_mover, _power);
            _power.Init();
            _mover.Init();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var go in _made) if (go != null) Object.DestroyImmediate(go);
            _made.Clear();
        }

        // Modern, powered, through Stop and into Walk with the move stick forward: walking at 2.5 m/s.
        void Walk()
        {
            PowerOn(_power);
            SetGear(ThrottleStep.Stop);
            _mover.Tick(Dt);
            SetGear(ThrottleStep.Walk);
            Hold(new Vector2(0f, 1f));
            Run(3f);
            Assert.Greater(_mover.Motion.Speed, 2f, "walking");
        }

        // ---- Drive scheme

        [Test]
        public void SetScheme_WhileMoving_HoldsUntilNeutral()
        {
            Walk();
            _mover.SetScheme(DriveScheme.Classic);
            Assert.AreEqual(DriveScheme.Classic, _mover.Scheme);
            _mover.Tick(Dt);
            Assert.IsFalse(_mover.CanDrive, "held: the lever has not passed Stop since the change");
            Run(4f);
            Assert.AreEqual(0f, _mover.Motion.Speed, 1e-3, "Walk on the throttle does not drive yet: it ramps to a stop");
            SetGear(ThrottleStep.Stop);
            _mover.Tick(Dt);
            SetGear(ThrottleStep.Walk);
            Run(2f);
            Assert.Greater(_mover.Motion.Speed, 1f, "through Stop and back into Walk: it drives");
        }

        [Test]
        public void SetScheme_Same_KeepsDriving()
        {
            Walk();
            _mover.SetScheme(DriveScheme.Modern);
            _mover.Tick(Dt);
            Assert.IsTrue(_mover.CanDrive, "no change, no hold");
            Assert.Greater(_mover.Motion.Speed, 2f);
        }

        // ---- Vignette

        MechVignetteProvider Vignette(AimController aim = null)
        {
            var go = Make("Vignette");
            var controller = go.AddComponent<TunnelingVignetteController>();
            var v = go.AddComponent<MechVignetteProvider>();
            typeof(MechVignetteProvider).GetField("controller", F).SetValue(v, controller);
            typeof(MechVignetteProvider).GetField("mover", F).SetValue(v, _mover);
            typeof(MechVignetteProvider).GetField("aim", F).SetValue(v, aim);
            v.Init();
            return v;
        }

        [Test]
        public void Vignette_Off_NoRequests()
        {
            Walk();
            var v = Vignette();
            Assert.AreEqual(VignetteLevel.Off, v.Level, "off by default");
            for (int i = 0; i < 10; i++) { _mover.Tick(Dt); v.Tick(Dt); }
            Assert.IsFalse(v.MoveRequested, "off: walking asks for nothing");
            Assert.IsFalse(v.DashRequested);

            v.Level = VignetteLevel.Low;
            _mover.Tick(Dt);
            v.Tick(Dt);
            Assert.IsTrue(v.MoveRequested, "control: low, walking closes it in");

            v.Level = VignetteLevel.Off;
            Assert.IsFalse(v.MoveRequested, "switched off: the request ends at once");
            _mover.Tick(Dt);
            v.Tick(Dt);
            Assert.IsFalse(v.MoveRequested);
        }

        [Test]
        public void Vignette_High_SmallerAperture()
        {
            var v = Vignette();
            v.Level = VignetteLevel.Low;
            Assert.AreEqual(0.80f, v.vignetteParameters.apertureSize, 1e-4, "low: today's walk");
            Assert.AreEqual(0.60f, v.DashParameters.apertureSize, 1e-4, "low: today's dash");
            v.Level = VignetteLevel.High;
            Assert.AreEqual(0.65f, v.vignetteParameters.apertureSize, 1e-4);
            Assert.AreEqual(0.50f, v.DashParameters.apertureSize, 1e-4);
            Assert.AreEqual(0.3f, v.vignetteParameters.easeInTime, 1e-4, "high keeps the walk's ease");
            Assert.AreEqual(0.08f, v.DashParameters.easeInTime, 1e-4, "high keeps the dash's fast close");
        }

        [Test]
        public void SnapTwist_CountsAsSnapForVignette()
        {
            // A bare aim controller: its frame flags are set by hand (the mover stands still).
            var aim = Make("Aim").AddComponent<AimController>();
            var v = Vignette(aim);
            v.Level = VignetteLevel.Low;
            typeof(AimController).GetField("<SnappedThisFrame>k__BackingField", F).SetValue(aim, true);
            typeof(AimController).GetField("<TwistDeltaThisFrame>k__BackingField", F).SetValue(aim, 45f);
            _mover.Tick(Dt);
            v.Tick(Dt);
            Assert.IsTrue(v.MoveRequested, "the step");
            typeof(AimController).GetField("<SnappedThisFrame>k__BackingField", F).SetValue(aim, false);
            typeof(AimController).GetField("<TwistDeltaThisFrame>k__BackingField", F).SetValue(aim, 0f);
            for (float t = 0f; t < 0.2f; t += Dt) { _mover.Tick(Dt); v.Tick(Dt); }
            Assert.IsTrue(v.MoveRequested, "a snap holds the vignette after the step (a smooth turn would end it)");
            for (float t = 0f; t < 0.4f; t += Dt) { _mover.Tick(Dt); v.Tick(Dt); }
            Assert.IsFalse(v.MoveRequested, "the hold runs out");
        }

        // ---- Snap twist past the stop reaches the legs as a snap (option A)

        GameObject PoweredMech(out MechMover mover, out AimController aim)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Mech.prefab");
            var mech = Object.Instantiate(prefab, new Vector3(0f, 5000f, 0f), Quaternion.identity);
            _made.Add(mech);
            mover = mech.GetComponent<MechMover>();
            mover.Init();
            aim = mech.GetComponentInChildren<AimController>(true);
            aim.Init();
            var p = mech.GetComponent<MechPower>();
            p.Init();
            PowerOn(p);
            return mech;
        }

        static void HoldAim(AimController aim, Vector2 tilt)
        {
            var stick = typeof(AimController).GetField("stick", F).GetValue(aim);
            stick.GetType().GetMethod("DebugHold").Invoke(stick, new object[] { tilt });
        }

        // One tilt right then back to centre; returns (aim snaps, leg snaps, leg yaw on the leg snap frame).
        static (int aimSnaps, int legSnaps, float legYaw) Tilt(MechMover mover, AimController aim)
        {
            int aimSnaps = 0, legSnaps = 0;
            float legYaw = 0f;
            foreach (float x in new[] { 1f, 0f })
            {
                HoldAim(aim, new Vector2(x, 0f));
                for (float t = 0f; t < 0.2f; t += Dt)
                {
                    mover.Tick(Dt);
                    aim.Tick(Dt);
                    if (aim.SnappedThisFrame) aimSnaps++;
                    if (mover.SnappedThisFrame) { legSnaps++; legYaw += mover.YawDeltaThisFrame; }
                }
            }

            return (aimSnaps, legSnaps, legYaw);
        }

        [Test]
        public void SnapTwist_AtTheStop_ReachesTheLegsAsASnap()
        {
            PoweredMech(out MechMover mover, out AimController aim);
            Assert.AreEqual(DriveScheme.Modern, mover.Scheme);
            aim.TwistMode = TurnMode.Snap;
            aim.SnapDegrees = 45f;

            Assert.AreEqual((1, 0, 0f), Tilt(mover, aim), "45: the torso steps, the legs stay");
            Assert.AreEqual((1, 0, 0f), Tilt(mover, aim), "90: the torso reaches its stop");
            Assert.AreEqual(90f, aim.Swing.Twist, 0.01f);
            var third = Tilt(mover, aim);
            Assert.AreEqual(1, third.aimSnaps);
            Assert.AreEqual(1, third.legSnaps, "the whole step goes to the legs, as a snap");
            Assert.AreEqual(45f, third.legYaw, 0.01f);
        }

        [Test]
        public void SnapFlag_ClearsWhenPowerDrops()
        {
            var mech = PoweredMech(out MechMover mover, out AimController aim);
            aim.TwistMode = TurnMode.Snap;
            HoldAim(aim, new Vector2(1f, 0f));
            bool snapped = false;
            for (int i = 0; i < 10 && !snapped; i++)
            {
                mover.Tick(Dt);
                aim.Tick(Dt);
                snapped = aim.SnappedThisFrame;
            }

            Assert.IsTrue(snapped, "control: a tilt steps");
            mech.GetComponent<MechPower>().ColdStart();
            mover.Tick(Dt);
            aim.Tick(Dt);
            Assert.IsFalse(aim.SnappedThisFrame, "dead: no step is reported (no thud every frame)");
        }
    }
}
