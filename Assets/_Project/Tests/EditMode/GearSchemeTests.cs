using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The chair throttle in each drive scheme (owner, 2026-12-08): Modern (the default, and with no mover)
    /// has no reverse gear, so the gate stays shut even to a lift and the R lettering hides; Classic keeps
    /// all four gears and shows it.
    /// </summary>
    public class GearSchemeTests
    {
        const string PrefabPath = "Assets/_Project/Prefabs/ControlKit/Kit_Throttle.prefab";

        GameObject _part;
        GameObject _mech;
        KitLever _kit;
        GearScheme _scheme;
        GameObject _rMark;

        [SetUp]
        public void SetUp()
        {
            _part = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath));
            _kit = _part.GetComponent<KitLever>();
            _rMark = _part.transform.Find("Lettering/Gear0").gameObject;
            _scheme = _part.AddComponent<GearScheme>();
            var so = new SerializedObject(_scheme);
            so.FindProperty("lever").objectReferenceValue = _kit;
            so.FindProperty("reverseMark").objectReferenceValue = _rMark;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        [TearDown]
        public void TearDown()
        {
            if (_part != null) Object.DestroyImmediate(_part);
            if (_mech != null) Object.DestroyImmediate(_mech);
        }

        void UseMover(DriveScheme scheme)
        {
            if (_mech == null) _mech = new GameObject("Mech", typeof(MechMover));
            var mso = new SerializedObject(_mech.GetComponent<MechMover>());
            mso.FindProperty("scheme").enumValueIndex = (int)scheme;
            mso.ApplyModifiedPropertiesWithoutUndo();
            var so = new SerializedObject(_scheme);
            so.FindProperty("mover").objectReferenceValue = _mech.GetComponent<MechMover>();
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        [Test]
        public void NoMover_ReadsModern_GateLockedAndRHidden()
        {
            _scheme.Tick();
            Assert.IsTrue(_kit.GateLocked, "no mover: Modern, no reverse");
            Assert.IsFalse(_rMark.activeSelf, "R hidden");
            _kit.Drive(0.05f, true);
            Assert.AreEqual(1, _kit.Band, "a lift can't reach Reverse");
        }

        [Test]
        public void Classic_UnlocksTheGateAndShowsR()
        {
            UseMover(DriveScheme.Classic);
            _scheme.Tick();
            Assert.IsFalse(_kit.GateLocked, "Classic: Reverse is a gear");
            Assert.IsTrue(_rMark.activeSelf, "R shown");
            _kit.Drive(0.05f, true);
            Assert.AreEqual(0, _kit.Band, "lifted into Reverse");
        }

        [Test]
        public void SchemeChange_FollowsOnTheNextTick()
        {
            UseMover(DriveScheme.Classic);
            _scheme.Tick();
            UseMover(DriveScheme.Modern);
            _scheme.Tick();
            Assert.IsTrue(_kit.GateLocked, "back to Modern: locked");
            Assert.IsFalse(_rMark.activeSelf, "R hidden again");
        }
    }
}
