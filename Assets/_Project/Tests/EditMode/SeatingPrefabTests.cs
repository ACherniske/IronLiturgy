using IronLiturgy.Mech;
using NUnit.Framework;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// Pilot seating in the Proving Ground's mech (Task 4e, owner: "apply this to all scenes"): the
    /// rig tracks head-relative so Meta's recenter moves it, the seat is wired, and B only winds the
    /// torso back.
    /// </summary>
    public class SeatingPrefabTests
    {
        const string MechPath = "Assets/_Project/Prefabs/Mech.prefab";

        GameObject _mech;

        [SetUp]
        public void SetUp()
        {
            _mech = AssetDatabase.LoadAssetAtPath<GameObject>(MechPath);
            Assert.IsNotNull(_mech, "no " + MechPath);
        }

        [Test]
        public void MechRig_TracksDevice()
        {
            var origin = _mech.GetComponentInChildren<XROrigin>(true);
            Assert.IsNotNull(origin, "an XR Origin");
            Assert.AreEqual(XROrigin.TrackingOriginMode.Device, origin.RequestedTrackingOriginMode);
        }

        [Test]
        public void MechSeat_HasEyeAndOrigin()
        {
            var seat = _mech.GetComponentInChildren<PilotSeat>(true);
            Assert.IsNotNull(seat, "a PilotSeat");
            var so = new SerializedObject(seat);
            Assert.IsNotNull(so.FindProperty("eyePoint").objectReferenceValue, "eyePoint");
            Assert.AreEqual(_mech.GetComponentInChildren<XROrigin>(true), so.FindProperty("origin").objectReferenceValue, "origin");
            Assert.IsNull(so.FindProperty("recenterAction"), "the seat has no B recenter");
        }

        [Test]
        public void B_ReturnsTheTorso()
        {
            var aim = _mech.GetComponentInChildren<AimController>(true);
            Assert.IsNotNull(aim, "an AimController");
            var action = new SerializedObject(aim).FindProperty("returnTorsoAction").objectReferenceValue;
            Assert.IsNotNull(action, "the torso return's input resolves");
            Assert.AreEqual("Mech/ReturnTorso", action.name);
            string json = System.IO.File.ReadAllText("Assets/_Project/Input/Mech.inputactions");
            StringAssert.Contains("\"path\": \"<XRController>{RightHand}/{SecondaryButton}\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"\",\n                    \"action\": \"ReturnTorso\"",
                json.Replace("\r\n", "\n"), "B is bound to it");
        }
    }
}
