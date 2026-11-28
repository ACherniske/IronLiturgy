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
    /// Task 13 review (P2E-1, P2E-2): the cannon's trigger on a copy of the Mech prefab. SAFE spends
    /// nothing, armed spends one round and launches a shell from the breech, a pull inside the cycle
    /// is Cycling, an empty gun says Empty, and a disabled aim controller cannot pull the trigger.
    /// The Master Arm panel is started as Unity would (Awake, OnEnable, Start) and armed through its
    /// two switches.
    /// </summary>
    public class CannonFireTests
    {
        const string MechPath = "Assets/_Project/Prefabs/Mech.prefab";
        const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        GameObject _mech;
        Cannon _cannon;
        AimController _aim;
        MasterArmPanel _panel;
        PokeSwitch _cover, _armSwitch;
        readonly List<FireOutcome> _pulled = new List<FireOutcome>();

        static void Call(object o, string method) => o.GetType().GetMethod(method, F)?.Invoke(o, null);

        [SetUp]
        public void SetUp()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MechPath);
            _mech = Object.Instantiate(prefab, new Vector3(0f, 5000f, 0f), Quaternion.identity);
            _cannon = _mech.GetComponentInChildren<Cannon>(true);
            _aim = _mech.GetComponentInChildren<AimController>(true);
            _panel = _mech.GetComponentInChildren<MasterArmPanel>(true);
            Assert.IsNotNull(_cannon, "Cannon");
            Assert.IsNotNull(_aim, "AimController");
            Assert.IsNotNull(_panel, "MasterArmPanel");
            var so = new SerializedObject(_panel);
            _cover = (PokeSwitch)so.FindProperty("cover").objectReferenceValue;
            _armSwitch = (PokeSwitch)so.FindProperty("armSwitch").objectReferenceValue;
            Call(_panel, "Awake");
            Call(_panel, "OnEnable");
            Call(_panel, "Start");
            _pulled.Clear();
            _cannon.TriggerPulled += o => _pulled.Add(o);
            _cannon.Fire.Refill(24);   // Plan 3: the gun feeds from the chain; start with a 24-round chain loaded ready
            // Plan 3 Task 7: the prefab starts dead; these tests are about the trigger on a powered mech.
            var power = _mech.GetComponent<MechPower>();
            power.Sequence.SeatCell();
            for (int i = 0; i < 3; i++) power.Sequence.Flip(i);
            power.Refresh();
        }

        [TearDown]
        public void TearDown()
        {
            if (_panel != null) Call(_panel, "OnDisable");
            if (_cannon != null)
            {
                // Pools made outside the prefab (OnDestroy does not run in edit mode).
                if (typeof(Cannon).GetField("_shells", F).GetValue(_cannon) is Shell[] shells)
                    foreach (var s in shells) if (s != null) Object.DestroyImmediate(s.gameObject);
                if (typeof(Cannon).GetField("_casings", F).GetValue(_cannon) is Rigidbody[] casings)
                    foreach (var c in casings) if (c != null) Object.DestroyImmediate(c.gameObject);
            }

            if (_mech != null) Object.DestroyImmediate(_mech);
        }

        void Arm()
        {
            _cover.Set(true);
            _panel.Tick(Time.time + 1f);
            _armSwitch.Set(true);
            Assert.IsTrue(_panel.Armed, "armed through the cover and the switch");
        }

        List<Shell> ActiveShells()
        {
            var list = new List<Shell>();
            if (typeof(Cannon).GetField("_shells", F).GetValue(_cannon) is Shell[] shells)
                foreach (var s in shells) if (s != null && s.gameObject.activeSelf) list.Add(s);
            return list;
        }

        void PressTrigger(bool down) =>
            typeof(AimController).GetField("<Input>k__BackingField", F).SetValue(_aim, new AimInput(Vector2.zero, down, false, 0, false));

        [Test]
        public void SafePull_SpendsNothing_AndSaysSafe()
        {
            Assert.AreEqual(FireOutcome.Safe, _cannon.PullTrigger());
            Assert.AreEqual(24, _cannon.Fire.Ammo);
            CollectionAssert.AreEqual(new[] { FireOutcome.Safe }, _pulled, "the HUD blinks the arm box on this");
            Assert.AreEqual(0, ActiveShells().Count);
        }

        [Test]
        public void ArmedPull_SpendsOne_AndLaunchesAShellFromTheBreech()
        {
            Arm();
            Assert.AreEqual(FireOutcome.Fired, _cannon.PullTrigger());
            Assert.AreEqual(23, _cannon.Fire.Ammo);
            CollectionAssert.AreEqual(new[] { FireOutcome.Fired }, _pulled);
            var shells = ActiveShells();
            Assert.AreEqual(1, shells.Count, "one shell in flight");
            var so = new SerializedObject(_cannon);
            var breech = (Transform)so.FindProperty("breech").objectReferenceValue;
            var muzzle = (Transform)so.FindProperty("muzzle").objectReferenceValue;
            Assert.Less(Vector3.Distance(breech.position, shells[0].transform.position), 1e-3f, "starts at the breech");
            Assert.Less(Vector3.Angle(muzzle.forward, shells[0].transform.forward), 0.01f, "flies along the bore");
        }

        [Test]
        public void PullInsideTheCycle_IsCycling_ThenItFiresAgain()
        {
            Arm();
            Assert.AreEqual(FireOutcome.Fired, _cannon.PullTrigger());
            Assert.AreEqual(FireOutcome.Cycling, _cannon.PullTrigger());
            _cannon.Tick(0.81f);
            Assert.AreEqual(FireOutcome.Fired, _cannon.PullTrigger());
            Assert.AreEqual(22, _cannon.Fire.Ammo);
        }

        [Test]
        public void EmptyGun_SaysEmpty()
        {
            Arm();
            _cannon.Fire.Refill(1);   // the box's last round
            Assert.AreEqual(FireOutcome.Fired, _cannon.PullTrigger());
            _cannon.Tick(0.81f);
            Assert.AreEqual(FireOutcome.Empty, _cannon.PullTrigger());
            CollectionAssert.AreEqual(new[] { FireOutcome.Fired, FireOutcome.Empty }, _pulled, "the HUD blinks the feed box on Empty");
            Assert.AreEqual(1, ActiveShells().Count, "only the one round was fired");
        }

        [Test]
        public void ArmedShot_LowersTheMountedBoxRounds()
        {
            var feed = (FeedMechanism)new SerializedObject(_cannon).FindProperty("feed").objectReferenceValue;
            var rack = _mech.GetComponentInChildren<AmmoRack>(true);
            Assert.IsNotNull(feed, "feed");
            Assert.IsNotNull(rack, "rack");
            feed.LoadReady(rack);
            Assert.IsNotNull(feed.Mounted, "a full box from the rack");
            int before = feed.Mounted.Rounds;
            Arm();
            Assert.AreEqual(FireOutcome.Fired, _cannon.PullTrigger());
            Assert.AreEqual(before - 1, feed.Mounted.Rounds, "the cannon tells the feed; the box follows");
        }

        [Test]
        public void OnTheChain_NoChain_IsADryClick_AndSpendsNothing()
        {
            Arm();
            _cannon.Fire.Refill(0);   // no box mounted
            Assert.AreEqual(FireOutcome.NoChain, _cannon.PullTrigger());
            CollectionAssert.AreEqual(new[] { FireOutcome.NoChain }, _pulled, "the HUD blinks the feed box on this");
            Assert.AreEqual(0, ActiveShells().Count, "no shell launched");
            Assert.AreEqual(0, _cannon.Fire.Ammo);
        }

        [Test]
        public void TriggerFromTheAimController_Fires_OnlyWhileItIsEnabled()
        {
            Arm();
            PressTrigger(true);
            _cannon.Tick(0.02f);
            Assert.AreEqual(23, _cannon.Fire.Ammo, "an enabled controller's pull fires");
            _aim.enabled = false;
            _cannon.Tick(0.81f);
            Assert.AreEqual(23, _cannon.Fire.Ammo, "a disabled controller's last pull is ignored");
            Assert.AreEqual(1, _pulled.Count);
        }

        [Test]
        public void DisablingTheAimController_ClearsItsTrigger()
        {
            PressTrigger(true);
            Assert.IsTrue(_aim.Input.Fire);
            Call(_aim, "OnDisable");
            Assert.IsFalse(_aim.Input.Fire);
        }
    }
}
