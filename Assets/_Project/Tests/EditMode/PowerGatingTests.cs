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
    /// The mech is dead until start-up: the mover (built from new GameObjects: a MechMover with its gear
    /// lever, move stick and a MechPower) does not walk or steer its legs while unpowered, and after
    /// power-on waits for the gear lever to pass through Stop; the cannon (on a copy of the Mech prefab)
    /// does nothing on an armed trigger while unpowered.
    /// </summary>
    public class PowerGatingTests
    {
        const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        const float Dt = 1f / 72f;

        readonly List<GameObject> _made = new List<GameObject>();
        MechPower _power;
        MechMover _mover;
        // ThrottleLever and AimStick are XRI interactables; this assembly does not reference XRI, so
        // they are found by name and driven by reflection (as GetComponent("XRSimpleInteractable") elsewhere).
        static readonly System.Type LeverType = System.Type.GetType("IronLiturgy.Mech.ThrottleLever, IronLiturgy.Mech");
        static readonly System.Type StickType = System.Type.GetType("IronLiturgy.Mech.AimStick, IronLiturgy.Mech");
        Component _lever;
        Component _stick;

        void Hold(Vector2 tilt) => StickType.GetMethod("DebugHold").Invoke(_stick, new object[] { tilt });

        GameObject Make(string name)
        {
            var go = new GameObject(name);
            _made.Add(go);
            return go;
        }

        void SetGear(ThrottleStep step)
        {
            var detents = LeverType.GetField("_detents", F).GetValue(_lever);
            typeof(ThrottleDetents).GetProperty("Current", F).SetValue(detents, step);
        }

        void PowerOn()
        {
            _power.Sequence.SeatCell();
            _power.Sequence.Flip(0);
            _power.Sequence.Flip(1);
            _power.Sequence.Flip(2);
            _power.Refresh();
            Assert.IsTrue(_power.Powered);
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
            var mech = Make("Mech");
            _mover = mech.AddComponent<MechMover>();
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

        [Test]
        public void Unpowered_MoveStickTilt_DoesNotWalk()
        {
            SetGear(ThrottleStep.FastWalk);
            Hold(new Vector2(1f, 0f));       // sideways: the legs would steer round
            Quaternion before = _mover.transform.rotation;
            Run(2f);
            Assert.AreEqual(0f, _mover.Motion.Speed, 1e-4, "no walk");
            Assert.Less(Quaternion.Angle(before, _mover.transform.rotation), 0.01f, "no leg steering");
            Hold(new Vector2(0f, 1f));
            for (int i = 0; i < 5; i++) _mover.Tick(Dt, dashPressed: true);
            Assert.IsFalse(_mover.Motion.IsDashing, "X dash does nothing");
            Assert.AreEqual(0f, _mover.Motion.Speed, 1e-4);
        }

        [Test]
        public void PowerOn_InGear_StickTilted_StaysStill()
        {
            SetGear(ThrottleStep.FastWalk);
            Hold(new Vector2(0f, 1f));
            PowerOn();
            Run(1f);
            Assert.AreEqual(0f, _mover.Motion.Speed, 1e-4, "powered, but the lever has not passed Stop");
            SetGear(ThrottleStep.Stop);
            _mover.Tick(Dt);
            SetGear(ThrottleStep.FastWalk);
            Run(1f);
            Assert.Greater(_mover.Motion.Speed, 0.5f, "through Stop and back into gear: it ramps");
        }

        [Test]
        public void Classic_Unpowered_Throttle_DoesNotWalk_ThenWaitsForStop()
        {
            typeof(MechMover).GetField("scheme", F).SetValue(_mover, DriveScheme.Classic);
            SetGear(ThrottleStep.FastWalk);
            Run(2f);
            Assert.AreEqual(0f, _mover.Motion.Speed, 1e-4, "dead: the throttle in Fast does nothing");
            PowerOn();
            Run(1f);
            Assert.AreEqual(0f, _mover.Motion.Speed, 1e-4, "powered, but the throttle has not passed Stop");
            SetGear(ThrottleStep.Stop);
            _mover.Tick(Dt);
            SetGear(ThrottleStep.FastWalk);
            Run(1f);
            Assert.Greater(_mover.Motion.Speed, 0.5f, "through Stop and back: it ramps");
        }

        // ---- The aim controller on a copy of the Mech prefab (end-of-plan review, finding 1)

        GameObject Mech()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Mech.prefab");
            var mech = Object.Instantiate(prefab, new Vector3(0f, 5000f, 0f), Quaternion.identity);
            _made.Add(mech);
            mech.GetComponent<MechMover>().Init();
            mech.GetComponentInChildren<AimController>(true).Init();
            return mech;
        }

        static void PowerOn(GameObject mech)
        {
            var p = mech.GetComponent<MechPower>();
            p.Sequence.SeatCell();
            for (int i = 0; i < 3; i++) p.Sequence.Flip(i);
            p.Refresh();
        }

        static Transform Head(AimController aim) => (Transform)typeof(AimController).GetField("head", F).GetValue(aim);
        static Transform Torso(AimController aim) => (Transform)typeof(AimController).GetField("torso", F).GetValue(aim);

        static void Aim(AimController aim, float seconds)
        {
            for (float t = 0f; t < seconds; t += Dt) aim.Tick(Dt);
        }

        [Test]
        public void Unpowered_GazeOnAPlate_DoesNotLock()
        {
            var mech = Mech();
            var aim = mech.GetComponentInChildren<AimController>(true);
            Transform head = Head(aim);
            var plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _made.Add(plate);
            plate.transform.localScale = new Vector3(2f, 2f, 0.2f);
            plate.transform.position = head.position + head.forward * 30f;
            plate.AddComponent<Lockable>();
            Physics.SyncTransforms();
            Aim(aim, 2f);
            Assert.AreNotEqual(AimState.Locked, aim.Lock.State, "dead: looking at a plate locks nothing");
            Assert.IsNull(aim.LockedTarget);
            PowerOn(mech);
            Aim(aim, 2f);
            Assert.AreEqual(AimState.Locked, aim.Lock.State, "control: powered, the same gaze locks");
        }

        [Test]
        public void Unpowered_HeadPitch_DoesNotMoveTheGun_OrTwistTheTorso()
        {
            var mech = Mech();
            var aim = mech.GetComponentInChildren<AimController>(true);
            Transform head = Head(aim);
            head.rotation = Quaternion.AngleAxis(-12f, Torso(aim).right) * head.rotation;   // look 12 degrees up
            Vector2 before = aim.ArmAim;
            Aim(aim, 2f);
            Assert.AreEqual(before.y, aim.ArmAim.y, 0.01f, "dead: the gun's pitch does not follow the head");
            Assert.AreEqual(0f, aim.Swing.Twist, 0.01f, "dead: the torso stays put");
            PowerOn(mech);
            Aim(aim, 2f);
            Assert.Greater(Mathf.Abs(aim.ArmAim.y - before.y), 1f, "control: powered, the pitch follows the head");
        }

        [Test]
        public void Unpowered_ArmedTrigger_IsSilent()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Mech.prefab");
            var mech = Object.Instantiate(prefab, new Vector3(0f, 5000f, 0f), Quaternion.identity);
            _made.Add(mech);
            var cannon = mech.GetComponentInChildren<Cannon>(true);
            var aim = mech.GetComponentInChildren<AimController>(true);
            var panel = mech.GetComponentInChildren<MasterArmPanel>(true);
            var so = new SerializedObject(panel);
            var cover = (PokeSwitch)so.FindProperty("cover").objectReferenceValue;
            var armSwitch = (PokeSwitch)so.FindProperty("armSwitch").objectReferenceValue;
            foreach (var m in new[] { "Awake", "OnEnable", "Start" }) typeof(MasterArmPanel).GetMethod(m, F)?.Invoke(panel, null);
            cover.Set(true);
            panel.Tick(Time.time + 1f);
            armSwitch.Set(true);
            Assert.IsTrue(panel.Armed, "armed");
            Assert.IsFalse(mech.GetComponent<MechPower>().Powered, "the prefab starts dead");
            cannon.Fire.Refill(12);
            var pulled = new List<FireOutcome>();
            cannon.TriggerPulled += o => pulled.Add(o);
            typeof(AimController).GetField("<Input>k__BackingField", F).SetValue(aim, new AimInput(Vector2.zero, true, false, 0, false));
            cannon.Tick(0.02f);
            Assert.AreEqual(0, pulled.Count, "no click, no TriggerPulled");
            Assert.AreEqual(12, cannon.Fire.Ammo, "nothing spent");
            typeof(MasterArmPanel).GetMethod("OnDisable", F)?.Invoke(panel, null);
            if (typeof(Cannon).GetField("_shells", F).GetValue(cannon) is Shell[] shells)
                foreach (var s in shells) if (s != null) Object.DestroyImmediate(s.gameObject);
            if (typeof(Cannon).GetField("_casings", F).GetValue(cannon) is Rigidbody[] casings)
                foreach (var c in casings) if (c != null) Object.DestroyImmediate(c.gameObject);
        }
    }
}
