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

        [Test]
        public void Cabin_HoldsNothingInteractive_AndNoColliders()
        {
            Assert.IsNotNull(_cabin, "Cockpit/Cabin");
            Assert.IsEmpty(_cabin.GetComponentsInChildren<PokeSwitch>(true));
            foreach (var c in _cabin.GetComponentsInChildren<Component>(true))
            {
                string ns = c.GetType().Namespace ?? "";
                Assert.IsFalse(ns.StartsWith("UnityEngine.XR.Interaction"), $"XRI {c.GetType().Name} on {c.name} rides the cabin");
            }
            Assert.IsEmpty(_cabin.GetComponentsInChildren<AimStick>(true));
            Assert.IsEmpty(_cabin.GetComponentsInChildren<ThrottleLever>(true));
            Assert.IsEmpty(_cabin.GetComponentsInChildren<PullHandle>(true));
            Assert.IsEmpty(_cabin.GetComponentsInChildren<Collider>(true));
            Assert.IsEmpty(_cabin.GetComponentsInChildren<Camera>(true));
            Assert.IsEmpty(_cabin.GetComponentsInChildren<XROrigin>(true));
        }

        [Test]
        public void ViewAndControls_AreNotUnderCabin()
        {
            foreach (string name in new[] { "PilotEyePoint", "AimStick", "MoveStick", "Throttle", "PurgePull", "Feed",
                                            "AmmoRack", "CellSlot", "CellBracket", "StartupPanel", "MasterArm", "Hud", "AimGlass", "AimPanel" })
            {
                var t = _cockpit.Find(name);
                Assert.IsNotNull(t, name + " directly under Cockpit");
                Assert.IsFalse(t.IsChildOf(_cabin), name + " must not ride the cabin");
            }
        }

        [Test]
        public void ShellColliders_StayOnTheSteadySide()
        {
            var steady = _cockpit.Find("ShellColliders");
            Assert.IsNotNull(steady, "Cockpit/ShellColliders");
            Assert.IsFalse(steady.IsChildOf(_cabin));
            foreach (string name in new[] { "Floor_Col", "Wall_L_Col", "Wall_R_Col", "Wall_Back_Col", "Roof_Col", "FrontPanel_Col" })
            {
                var t = steady.Find(name);
                Assert.IsNotNull(t, name);
                var col = t.GetComponent<Collider>();
                Assert.IsNotNull(col, name + " collider");
                Assert.IsTrue(col.enabled, name + " enabled");
                Assert.IsNull(t.GetComponent<Renderer>(), name + " has no renderer");
            }
        }

        [Test]
        public void Cabin_HoldsTheShellVisuals()
        {
            foreach (string name in new[] { "Floor", "Roof", "Wall_L", "Wall_R", "Wall_Back", "CanopyFrame", "FrontPanel", "Seat", "Label_GEAR" })
            {
                var t = _cabin.Find(name);
                Assert.IsNotNull(t, "Cabin/" + name);
                Assert.IsNotNull(t.GetComponentInChildren<Renderer>(true), name + " renderer");
            }
        }
    }
}
