using System.Reflection;
using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// Task 13 review (P2E-2): the Master Arm panel's rules on a copy of the Mech prefab, started as
    /// Unity would (Awake, OnEnable, Start) and driven through its two switches. It starts SAFE with
    /// the switch locked; the switch unlocks only <c>unlockDelay</c> (0.5 s) after the cover opens;
    /// closing the cover snaps an armed switch back to SAFE and locks it; a switch thrown under the
    /// closed cover stays SAFE.
    /// </summary>
    public class MasterArmPanelRulesTests
    {
        const string MechPath = "Assets/_Project/Prefabs/Mech.prefab";
        const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        GameObject _mech;
        MasterArmPanel _panel;
        PokeSwitch _cover, _armSwitch;

        static void Call(object o, string method) => o.GetType().GetMethod(method, F)?.Invoke(o, null);

        [SetUp]
        public void SetUp()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MechPath);
            _mech = Object.Instantiate(prefab, new Vector3(0f, 5000f, 0f), Quaternion.identity);
            _panel = _mech.GetComponentInChildren<MasterArmPanel>(true);
            Assert.IsNotNull(_panel, "MasterArmPanel");
            var so = new SerializedObject(_panel);
            _cover = (PokeSwitch)so.FindProperty("cover").objectReferenceValue;
            _armSwitch = (PokeSwitch)so.FindProperty("armSwitch").objectReferenceValue;
            Assert.IsFalse(so.FindProperty("startArmed").boolValue, "the prefab starts SAFE");
            Call(_panel, "Awake");
            Call(_panel, "OnEnable");
            Call(_panel, "Start");
        }

        [TearDown]
        public void TearDown()
        {
            if (_panel != null) Call(_panel, "OnDisable");
            if (_mech != null) Object.DestroyImmediate(_mech);
        }

        [Test]
        public void Cover_LockedUntilPoweredOn_AndClosesOnPoweredOff()
        {
            // Plan 3 Task 7: the prefab starts dead; the cover takes no pokes until power-on, and
            // a Cold Start closes it, which snaps the switch back to SAFE and locks it.
            var power = _mech.GetComponent<MechPower>();
            Assert.IsNotNull(power, "MechPower on the Mech");
            Assert.IsFalse(power.Powered);
            Assert.IsTrue(_cover.Locked, "dead: a poke on the cover buzzes");
            power.Sequence.SeatCell();
            power.Sequence.Flip(0);
            power.Sequence.Flip(1);
            power.Sequence.Flip(2);
            power.Refresh();
            Assert.IsFalse(_cover.Locked, "powered: the cover opens to a poke");
            _cover.Set(true);
            _panel.Tick(Time.time + 1f);
            _armSwitch.Set(true);
            Assert.IsTrue(_panel.Armed);
            power.ColdStart();
            Assert.IsFalse(_panel.CoverOpen, "the cover closes on power-off");
            Assert.IsFalse(_panel.Armed, "SAFE");
            Assert.IsTrue(_armSwitch.Locked);
            Assert.IsTrue(_cover.Locked, "and is locked again");
        }

        [Test]
        public void StartArmed_OnADeadMech_StartsSafe()
        {
            // The startArmed testing box on a dead mech (end-of-plan review, finding 5): a fresh
            // copy with startArmed on, started as Unity would; dead, so it starts SAFE and locked.
            Call(_panel, "OnDisable");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MechPath);
            var mech = Object.Instantiate(prefab, new Vector3(0f, 6000f, 0f), Quaternion.identity);
            try
            {
                var panel = mech.GetComponentInChildren<MasterArmPanel>(true);
                var so = new SerializedObject(panel);
                so.FindProperty("startArmed").boolValue = true;
                so.ApplyModifiedPropertiesWithoutUndo();
                var cover = (PokeSwitch)so.FindProperty("cover").objectReferenceValue;
                Call(panel, "Awake");
                Call(panel, "OnEnable");
                Call(panel, "Start");
                Assert.IsFalse(panel.Armed, "dead: SAFE");
                Assert.IsFalse(panel.CoverOpen, "cover down");
                Assert.IsTrue(cover.Locked, "and locked until power-on");
                Call(panel, "OnDisable");
            }
            finally
            {
                Object.DestroyImmediate(mech);
            }
        }

        [Test]
        public void Starts_Safe_CoverDown_SwitchLocked()
        {
            Assert.IsFalse(_panel.Armed);
            Assert.IsFalse(_panel.CoverOpen);
            Assert.IsFalse(_armSwitch.IsOn);
            Assert.IsTrue(_armSwitch.Locked);
        }

        [Test]
        public void SwitchUnlocks_OnlyHalfASecondAfterTheCoverOpens()
        {
            float opened = Time.time;
            _cover.Set(true);
            Assert.IsTrue(_panel.CoverOpen);
            Assert.IsTrue(_armSwitch.Locked, "still locked as the cover opens");
            _panel.Tick(opened + 0.45f);
            Assert.IsTrue(_armSwitch.Locked, "still locked at 0.45 s");
            _panel.Tick(opened + 0.55f);
            Assert.IsFalse(_armSwitch.Locked, "unlocked at 0.55 s");
        }

        [Test]
        public void ClosingTheCover_WhileArmed_SnapsBackToSafe_AndLocks()
        {
            _cover.Set(true);
            _panel.Tick(Time.time + 1f);
            _armSwitch.Set(true);
            Assert.IsTrue(_panel.Armed);
            _cover.Set(false);
            Assert.IsFalse(_panel.Armed);
            Assert.IsFalse(_armSwitch.IsOn, "the lever is thrown back");
            Assert.IsTrue(_armSwitch.Locked);
        }

        [Test]
        public void SwitchThrownUnderTheClosedCover_StaysSafe()
        {
            _armSwitch.Set(true);
            Assert.IsFalse(_panel.Armed);
            Assert.IsFalse(_armSwitch.IsOn, "the lever snaps back");
        }
    }
}
