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
        public void CockpitSurfaces_StopTheGaze()
        {
            var open = new List<string>();
            var byName = new Dictionary<string, List<Renderer>>();
            foreach (var r in _mech.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!byName.TryGetValue(r.name, out var list)) byName[r.name] = list = new List<Renderer>();
                list.Add(r);
            }

            foreach (string name in Shell)
            {
                Assert.IsTrue(byName.ContainsKey(name), "no piece named " + name);
                foreach (var r in byName[name])
                {
                    if (!Blocked(r.bounds.center - _eye.position)) open.Add(name);
                }
            }

            Assert.IsTrue(byName.ContainsKey("Backing") && byName["Backing"].Count == 2, "expected the two readout backings");
            foreach (var r in byName["Backing"])
            {
                if (!Blocked(r.bounds.center - _eye.position)) open.Add("Backing under " + r.transform.parent.name);
            }

            Assert.IsEmpty(open, "the gaze passes through: " + string.Join(", ", open));
        }

        [Test]
        public void Windows_LeaveTheGazeClear()
        {
            var shut = new List<string>();
            Vector2[] looks = { new(0f, 0f), new(0f, 15f), new(20f, 5f), new(-20f, 5f), new(50f, 5f), new(-50f, 5f) };
            foreach (Vector2 look in looks)
            {
                Vector3 dir = _eye.rotation * (Quaternion.Euler(-look.y, look.x, 0f) * Vector3.forward);
                if (Blocked(dir)) shut.Add($"yaw {look.x} pitch {look.y}");
            }

            Assert.IsEmpty(shut, "the window is blocked at: " + string.Join(", ", shut));
        }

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
