using System.Collections.Generic;
using System.Reflection;
using IronLiturgy.Core;
using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The STICK ONLY aim setting (settings screen, Task 3): no head lock, no head-led pitch, no
    /// range flick and no gaze marks on the HUD; the stick does all the aiming. Also the run-time
    /// lock cone scale and invert pitch. The aim tests run on a powered copy of the Mech prefab.
    /// </summary>
    public class StickOnlyTests
    {
        const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        const float Dt = 1f / 72f;

        readonly List<GameObject> _made = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (var go in _made) if (go != null) Object.DestroyImmediate(go);
            _made.Clear();
        }

        // ---- GazeLock on its own

        [Test]
        public void GazeLock_Disabled_NeverLocks()
        {
            var off = new GazeLock { Enabled = false };
            var on = new GazeLock();
            for (float t = 0f; t < 2f; t += Dt)
            {
                Assert.AreEqual(AimState.Free, off.Update(Vector2.zero, Vector2.zero, true, Vector2.zero, true, 0f, Dt));
                on.Update(Vector2.zero, Vector2.zero, true, Vector2.zero, true, 0f, Dt);
            }

            Assert.AreEqual(AimState.Locked, on.State, "control: enabled, the same gaze locks");
        }

        [Test]
        public void GazeLock_DisabledWhileLocked_FreeNextUpdate()
        {
            var g = new GazeLock();
            g.Update(Vector2.zero, Vector2.zero, true, Vector2.zero, true, 0f, Dt);
            Assert.AreEqual(AimState.Locked, g.State);
            g.Enabled = false;
            Assert.AreEqual(AimState.Free, g.Update(Vector2.zero, Vector2.zero, true, Vector2.zero, true, 0f, Dt));
        }

        // ---- The aim controller on a powered copy of the Mech prefab

        GameObject Mech(out AimController aim)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Mech.prefab");
            var mech = Object.Instantiate(prefab, new Vector3(0f, 5000f, 0f), Quaternion.identity);
            _made.Add(mech);
            mech.GetComponent<MechMover>().Init();
            aim = mech.GetComponentInChildren<AimController>(true);
            aim.Init();
            var p = mech.GetComponent<MechPower>();
            p.Init();
            p.Init();
            if (p.Startup != null) p.Startup.PowerUp();   // cockpit move Task 8: the new cockpit's start-up
            else
            {
                p.Sequence.SeatCell();
                for (int i = 0; i < 3; i++) p.Sequence.Flip(i);
            }

            p.Refresh();
            Assert.IsTrue(p.Powered);
            return mech;
        }

        static Transform Head(AimController aim) => (Transform)typeof(AimController).GetField("head", F).GetValue(aim);
        static Transform Torso(AimController aim) => (Transform)typeof(AimController).GetField("torso", F).GetValue(aim);

        static void Hold(AimController aim, Vector2 tilt)
        {
            var stick = typeof(AimController).GetField("stick", F).GetValue(aim);
            stick.GetType().GetMethod("DebugHold").Invoke(stick, new object[] { tilt });
        }

        static void Aim(AimController aim, float seconds)
        {
            for (float t = 0f; t < seconds; t += Dt) aim.Tick(Dt);
        }

        // A plate the head looks straight at, 30 m out, turned yawDegrees from the head's forward.
        GameObject LookAtPlate(AimController aim, float yawDegrees = 0f)
        {
            Transform head = Head(aim);
            head.rotation = Quaternion.AngleAxis(yawDegrees, Torso(aim).up) * head.rotation;
            var plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _made.Add(plate);
            plate.transform.localScale = new Vector3(2f, 2f, 0.2f);
            plate.transform.position = head.position + head.forward * 30f;
            plate.transform.rotation = Quaternion.LookRotation(head.forward);
            plate.AddComponent<Lockable>();
            Physics.SyncTransforms();
            return plate;
        }

        [Test]
        public void StickOnly_WhileLocked_DropsLock()
        {
            Mech(out AimController aim);
            LookAtPlate(aim);
            Aim(aim, 2f);
            Assert.IsNotNull(aim.LockedTarget, "control: head lock takes the plate");
            int lost = 0;
            aim.LockLost += () => lost++;
            aim.Mode = AimMode.StickOnly;
            aim.Tick(Dt);
            Assert.IsNull(aim.LockedTarget);
            Assert.AreEqual(1, lost);
            Aim(aim, 1f);
            Assert.IsNull(aim.LockedTarget, "still looking at it: no lock");
            Assert.AreEqual(1, lost, "lost once");
            Assert.AreEqual(AimState.Free, aim.Lock.State, "no nudge either");
        }

        [Test]
        public void StickOnly_StickPitchesGun()
        {
            Mech(out AimController aim);
            Transform head = Head(aim);
            head.rotation = Quaternion.AngleAxis(8f, Torso(aim).right) * head.rotation;   // look 8 degrees down
            aim.Mode = AimMode.StickOnly;
            float before = aim.Swing.Aim.y;
            Hold(aim, new Vector2(0f, -1f));   // pull back: aim up (invert off)
            Aim(aim, 0.5f);
            Assert.Greater(aim.Swing.Aim.y, before + 10f, "the stick raises the gun; the head looking down is ignored");
        }

        [Test]
        public void InvertPitch_FlipsStickPitch()
        {
            Mech(out AimController aim);
            aim.Mode = AimMode.StickOnly;
            aim.InvertPitch = true;
            Assert.IsTrue(aim.InvertPitch);
            float before = aim.Swing.Aim.y;
            Hold(aim, new Vector2(0f, -1f));   // pull back: with invert, aim down
            Aim(aim, 0.2f);
            Assert.Less(aim.Swing.Aim.y, before - 3f);
        }

        [Test]
        public void StickOnly_FlickDoesNotStepRange()
        {
            Mech(out AimController aim);
            aim.Mode = AimMode.StickOnly;
            foreach (float y in new[] { 0.9f, 0f, -0.9f, 0f, 0.9f })
            {
                Hold(aim, new Vector2(0f, y));
                aim.Tick(Dt);
                Assert.AreEqual(0, aim.Input.RangeStep, "y " + y);
            }

            aim.Mode = AimMode.StickHeadLock;
            Hold(aim, Vector2.zero);
            aim.Tick(Dt);
            Hold(aim, new Vector2(0f, 0.9f));
            aim.Tick(Dt);
            Assert.AreEqual(1, aim.Input.RangeStep, "control: head lock, a forward flick steps the range");
        }

        [Test]
        public void StickOnly_LookingAtAPlatePastTheReach_DoesNotTurnTheTorso()
        {
            Mech(out AimController aim);
            LookAtPlate(aim, 8f);   // inside the 10 deg box, past the pinned gun's lock reach
            aim.Mode = AimMode.StickOnly;
            Aim(aim, 2f);
            Assert.AreEqual(0f, aim.Swing.Twist, 0.01f, "no torso assist without head lock");
            aim.Mode = AimMode.StickHeadLock;
            Aim(aim, 2f);
            Assert.Greater(aim.Swing.Twist, 1f, "control: head lock, the torso turns toward it");
        }

        [Test]
        public void StickOnly_Back_RestoresInspectorPitch()
        {
            Mech(out AimController aim);
            Assert.AreEqual(AimMode.StickHeadLock, aim.Mode, "the default");
            aim.Mode = AimMode.StickOnly;
            Assert.IsFalse(aim.Swing.PitchFollowsHead);
            Assert.IsFalse(aim.Lock.Enabled);
            aim.Mode = AimMode.StickHeadLock;
            Assert.IsTrue(aim.Swing.PitchFollowsHead, "the prefab's head-led pitch");
            Assert.IsTrue(aim.Lock.Enabled);

            typeof(AimController).GetField("pitchFromHead", F).SetValue(aim, false);
            aim.Mode = AimMode.StickOnly;
            aim.Mode = AimMode.StickHeadLock;
            Assert.IsFalse(aim.Swing.PitchFollowsHead, "Inspector off stays off");
        }

        [Test]
        public void LockScale_ScalesZoneAndCones()
        {
            Mech(out AimController aim);
            Assert.AreEqual(1f, aim.LockScale);
            aim.LockScale = 1.5f;
            Assert.AreEqual(15f, aim.Lock.ZoneHalfYaw, 1e-4);
            Assert.AreEqual(7.5f, aim.Lock.ZoneHalfPitch, 1e-4);
            Assert.AreEqual(3f, aim.Lock.ZoneMargin, 1e-4);
            Assert.AreEqual(6f, aim.Lock.LockCone, 1e-4);
            Assert.AreEqual(9f, aim.Lock.ReleaseCone, 1e-4);

            aim.Mode = AimMode.StickOnly;   // any other push of the settings keeps the scale
            aim.Mode = AimMode.StickHeadLock;
            Assert.AreEqual(15f, aim.Lock.ZoneHalfYaw, 1e-4);

            aim.LockScale = 1f;
            Assert.AreEqual(10f, aim.Lock.ZoneHalfYaw, 1e-4);
            Assert.AreEqual(4f, aim.Lock.LockCone, 1e-4);
        }

        [Test]
        public void TwistSettings_PassToTheSwing()
        {
            Mech(out AimController aim);
            aim.TwistMode = TurnMode.Snap;
            aim.SnapDegrees = 45f;
            Assert.AreEqual(TurnMode.Snap, aim.Swing.TwistMode);
            Assert.AreEqual(45f, aim.Swing.SnapDegrees);
            Assert.AreEqual(TurnMode.Snap, aim.TwistMode);
            Assert.AreEqual(45f, aim.SnapDegrees);
        }

        // ---- The HUD

        [Test]
        public void AimHud_HidesGazeInStickOnly()
        {
            var mech = Mech(out AimController aim);
            var hud = mech.GetComponentInChildren<AimHud>(true);
            foreach (var m in new[] { "OnEnable", "Start" }) typeof(AimHud).GetMethod(m, F)?.Invoke(hud, null);
            typeof(AimHud).GetMethod("OnPoweredOn", F).Invoke(hud, null);
            for (int i = 0; i < 10 && !hud.HudUp; i++) hud.StepPower(0.5f);
            Assert.IsTrue(hud.HudUp);
            var dot = (Transform)typeof(AimHud).GetField("gazeDot", F).GetValue(hud);
            var zone = (Transform)typeof(AimHud).GetField("gazeZone", F).GetValue(hud);
            MethodInfo late = typeof(AimHud).GetMethod("LateUpdate", F);
            aim.Tick(Dt);

            late.Invoke(hud, null);
            Assert.IsTrue(dot.gameObject.activeSelf, "control: head lock shows the gaze dot");
            Assert.IsTrue(zone.gameObject.activeSelf, "control: and the take-over box");

            aim.Mode = AimMode.StickOnly;
            aim.Tick(Dt);
            late.Invoke(hud, null);
            Assert.IsFalse(dot.gameObject.activeSelf, "stick only: no gaze dot");
            Assert.IsFalse(zone.gameObject.activeSelf, "stick only: no take-over box");

            aim.Mode = AimMode.StickHeadLock;
            aim.Tick(Dt);
            late.Invoke(hud, null);
            Assert.IsTrue(dot.gameObject.activeSelf);
            Assert.IsTrue(zone.gameObject.activeSelf);
            typeof(AimHud).GetMethod("OnDisable", F)?.Invoke(hud, null);
        }
    }
}
