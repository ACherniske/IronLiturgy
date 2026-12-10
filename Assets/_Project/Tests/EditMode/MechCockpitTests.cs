using System.Linq;
using IronLiturgy.Mech;
using NUnit.Framework;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The new cockpit nested in the mech (cockpit move plan, Task 7): the fitting saved as Cockpit_New.prefab (without its
    /// Outside scenery or its own PilotSeat) sits at Mech/Body/Hips/Torso/Cockpit's origin, which is the mech's own, so
    /// the fitting's mech-space layout lands where it was built. Under Cockpit only PilotEyePoint (with the mech's XR rig)
    /// and the new cockpit are left; every old part is gone.
    /// </summary>
    public class MechCockpitTests
    {
        const string MechPath = "Assets/_Project/Prefabs/Mech.prefab";
        const string NewPath = "Assets/_Project/Prefabs/Cockpit/Cockpit_New.prefab";
        const string CockpitPath = "Body/Hips/Torso/Cockpit";

        GameObject _root;
        Transform _cockpit;

        [SetUp]
        public void SetUp()
        {
            _root = PrefabUtility.LoadPrefabContents(MechPath);
            _cockpit = _root.transform.Find(CockpitPath);
            Assert.IsNotNull(_cockpit, "the mech's Cockpit");
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null) PrefabUtility.UnloadPrefabContents(_root);
        }

        [Test]
        public void Mech_HasTheNewCockpit_AtTheOrigin()
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(NewPath);
            Assert.IsNotNull(asset, "the fitting saved as " + NewPath);
            Transform nest = _cockpit.Find("Cockpit_New");
            Assert.IsNotNull(nest, "Cockpit_New under Cockpit");
            Assert.IsTrue(PrefabUtility.IsAnyPrefabInstanceRoot(nest.gameObject), "an instance of the prefab, so a fitting change carries over");
            Assert.AreEqual(NewPath, PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(nest.gameObject), "of Cockpit_New");
            Assert.AreEqual(Vector3.zero, nest.localPosition, "at the origin");
            Assert.AreEqual(Quaternion.identity, nest.localRotation, "unturned");
            Assert.AreEqual(Vector3.one, nest.localScale, "unscaled");
            Assert.Less(_root.transform.InverseTransformPoint(nest.position).magnitude, 1e-5f, "the Cockpit's origin is the mech's");
            Assert.IsNotNull(nest.GetComponent<CockpitStartup>(), "the start-up came with it");
            Assert.IsNotNull(nest.Find("Panels/Panel_Power/MASTER_KEY")?.GetComponent<KeySwitch>(), "the panels came with it");
            Assert.IsNotNull(nest.Find("PilotChair")?.GetComponent<ChairFold>(), "the chair came with it");
        }

        [Test]
        public void Mech_OldPartsGone()
        {
            string[] old =
            {
                "Throttle", "AimStick", "MoveStick", "PurgePull", "MasterArm", "CellSlot", "CellBracket", "StartupPanel",
                "SwingScreen", "Cabin", "ShellColliders", "AmmoRack", "Feed", "Hud", "AimGlass", "AimPanel", "Shutter",
            };
            var left = old.Where(n => _cockpit.Find(n) != null).ToArray();
            Assert.IsEmpty(left, "old parts under Cockpit");
            var children = _cockpit.Cast<Transform>().Select(t => t.name).OrderBy(n => n).ToArray();
            CollectionAssert.AreEqual(new[] { "Cockpit_New", "PilotEyePoint" }, children, "only the eye point and the new cockpit");
        }

        [Test]
        public void Mech_EyePointAndRigKept()
        {
            Transform eye = _cockpit.Find("PilotEyePoint");
            Assert.IsNotNull(eye, "PilotEyePoint kept");
            Assert.Less(Vector3.Distance(new Vector3(0f, 3.20f, -0.25f), eye.localPosition), 1e-4f, "where the fitting's EyePoint is");
            Assert.IsNotNull(eye.GetComponentInChildren<XROrigin>(true), "the mech's XR rig under it");
            Assert.IsNotNull(_cockpit.GetComponent<CockpitVolume>(), "Cockpit's CockpitVolume kept");
            var seat = _root.GetComponent<PilotSeat>();
            Assert.IsNotNull(seat, "the mech's PilotSeat");
            Assert.AreSame(eye, new SerializedObject(seat).FindProperty("eyePoint").objectReferenceValue, "seats the pilot at PilotEyePoint");
        }

        [Test]
        public void Mech_CockpitCollidersOnMechParts()
        {
            // The mech's body, gaze and range rays skip MechParts; a solid cockpit collider on Default would block them.
            int parts = LayerMask.NameToLayer("MechParts"), loose = LayerMask.NameToLayer("CockpitLoose");
            Assert.GreaterOrEqual(parts, 0, "a MechParts layer");
            Transform nest = _cockpit.Find("Cockpit_New");
            Assert.IsNotNull(nest, "Cockpit_New under Cockpit");
            var wrong = nest.GetComponentsInChildren<Collider>(true)
                .Where(c => !c.isTrigger && c.gameObject.layer != parts && c.gameObject.layer != loose)
                .Select(c => c.name + " on " + LayerMask.LayerToName(c.gameObject.layer)).ToArray();
            Assert.IsEmpty(wrong, "solid colliders off MechParts / CockpitLoose");
        }

        [Test]
        public void Mech_OnlyOneRig()
        {
            Assert.AreEqual(1, _root.GetComponentsInChildren<XROrigin>(true).Length, "one XR rig");
            Assert.AreEqual(1, _root.GetComponentsInChildren<PilotSeat>(true).Length, "one PilotSeat (the fitting's own not exported)");
            Assert.AreEqual(1, _root.GetComponentsInChildren<Camera>(true).Length, "one camera, the rig's");
            Transform nest = _cockpit.Find("Cockpit_New");
            Assert.IsNotNull(nest, "Cockpit_New under Cockpit");
            Assert.IsNull(nest.Find("Outside"), "the fitting's outside scenery not exported");
        }
    }
}
