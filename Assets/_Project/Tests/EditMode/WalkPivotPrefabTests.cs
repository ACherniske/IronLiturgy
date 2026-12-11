using IronLiturgy.Mech;
using NUnit.Framework;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The walk's two pivots in the Mech prefab: Hips carries the whole torso (view included) for
    /// the slow hip motion; Cabin, inside the cockpit, carries only shell visuals for the landing
    /// jolt. Nothing a hand or fingertip uses, the view, the HUD, or any collider rides Cabin, so a
    /// jolt can never jitter a stick, flick a switch or shove a loose box.
    /// </summary>
    public class WalkPivotPrefabTests
    {
        const string PrefabPath = "Assets/_Project/Prefabs/Mech.prefab";
        GameObject _root;
        Transform _cockpit;
        Transform _cabin;

        [SetUp]
        public void SetUp()
        {
            _root = PrefabUtility.LoadPrefabContents(PrefabPath);
            _cockpit = _root.transform.Find("Body/Hips/Torso/Cockpit");
            _cabin = _cockpit != null ? _cockpit.Find("Cabin") : null;
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null) PrefabUtility.UnloadPrefabContents(_root);
        }

        [Test]
        public void Torso_RidesTheHips()
        {
            Assert.IsNotNull(_root.transform.Find("Body/Hips/Torso"));
            Assert.IsNull(_root.transform.Find("Body/Torso"));
            var hips = _root.transform.Find("Body/Hips");
            Assert.AreEqual(1.75f, hips.localPosition.y, 1e-3f, "hips pivot at pelvis height");
            Assert.AreEqual(0f, hips.localPosition.x, 1e-4f);
            Assert.AreEqual(0f, hips.localPosition.z, 1e-4f);
            Assert.AreEqual(0f, _root.transform.Find("Body/Hips/Torso").position.y, 1e-3f, "torso stays where it was");
        }
    }
}
