using System.Collections.Generic;
using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// Review R5: the cockpit shell stops the gaze ray (MechParts colliders), so the gaze dot can hide
    /// instead of being drawn far away over a surface half a metre from the eye; the windows stay clear.
    /// Works on a copy of the Mech prefab placed high above the scene.
    /// </summary>
    public class CockpitShellTests
    {
        const string PrefabPath = "Assets/_Project/Prefabs/Mech.prefab";
        const float Reach = 5f;

        static readonly string[] Shell =
        {
            "FrontPanel", "Roof", "Floor", "Console_L", "Console_R", "Wall_L", "Wall_R", "Wall_Back",
            "SeatBack", "Post_FL", "Post_FR", "Post_ML", "Post_MR", "Rail_Top_Front", "Rail_Sill_Front",
            "Rail_Top_L", "Rail_Top_R", "Rail_Sill_L", "Rail_Sill_R",
        };

        GameObject _mech;
        Transform _eye;
        int _parts;

        [SetUp]
        public void SetUp()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            _mech = Object.Instantiate(prefab, new Vector3(0f, 5000f, 0f), Quaternion.identity);
            Physics.SyncTransforms();
            var hud = _mech.GetComponentInChildren<AimHud>(true);
            _eye = (Transform)new SerializedObject(hud).FindProperty("eyePoint").objectReferenceValue;
            _parts = LayerMask.GetMask("MechParts");
        }

        [TearDown]
        public void TearDown()
        {
            if (_mech != null) Object.DestroyImmediate(_mech);
        }

        bool Blocked(Vector3 toward) =>
            Physics.Raycast(_eye.position, toward.normalized, Reach, _parts, QueryTriggerInteraction.Ignore);

        [Test]
        public void AimHud_HidesTheDotOnMechParts()
        {
            var hud = _mech.GetComponentInChildren<AimHud>(true);
            var mask = new SerializedObject(hud).FindProperty("cockpitMask");
            Assert.IsNotNull(mask, "AimHud has no cockpitMask");
            Assert.AreEqual(_parts, mask.intValue & _parts, "cockpitMask must include MechParts");
        }
    }
}
