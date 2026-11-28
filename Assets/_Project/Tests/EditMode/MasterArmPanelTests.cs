using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// Task 10: the covered Master Arm switch in the Mech prefab: wired to the panel and the aim HUD,
    /// the closed cover sits over the switch, and the panel is on the front panel to the right of the
    /// aim stick. Works on a copy of the prefab placed high above the scene; the poke behaviour itself
    /// is checked in Play (builders/P2T10_Play.cs) and on the headset.
    /// </summary>
    public class MasterArmPanelTests
    {
        const string PrefabPath = "Assets/_Project/Prefabs/Mech.prefab";

        GameObject _mech;
        MasterArmPanel _panel;
        PokeSwitch _cover;
        PokeSwitch _switch;
        Transform _eye;

        [SetUp]
        public void SetUp()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            _mech = Object.Instantiate(prefab, new Vector3(0f, 5000f, 0f), Quaternion.identity);
            Physics.SyncTransforms();
            var hud = _mech.GetComponentInChildren<AimHud>(true);
            _eye = (Transform)new SerializedObject(hud).FindProperty("eyePoint").objectReferenceValue;
            _panel = _mech.GetComponentInChildren<MasterArmPanel>(true);
            if (_panel != null)
            {
                var so = new SerializedObject(_panel);
                _cover = (PokeSwitch)so.FindProperty("cover").objectReferenceValue;
                _switch = (PokeSwitch)so.FindProperty("armSwitch").objectReferenceValue;
            }
        }

        [TearDown]
        public void TearDown()
        {
            if (_mech != null) Object.DestroyImmediate(_mech);
        }

        [Test]
        public void Panel_IsWired_ToBothSwitchesAndTheHud()
        {
            Assert.IsNotNull(_panel, "a MasterArmPanel in the Mech prefab");
            Assert.IsNotNull(_cover, "cover");
            Assert.IsNotNull(_switch, "arm switch");
            Assert.AreNotSame(_cover, _switch);
            Assert.IsFalse(new SerializedObject(_panel).FindProperty("startArmed").boolValue, "starts SAFE");

            int parts = LayerMask.NameToLayer("MechParts");
            foreach (var s in new[] { _cover, _switch })
            {
                Assert.IsNotNull(s.GetComponent("XRSimpleInteractable"), s.name + " interactable");
                Assert.IsNotNull(s.GetComponent("XRPokeFilter"), s.name + " poke filter");
                var colliders = s.GetComponentsInChildren<Collider>(true);
                Assert.IsNotEmpty(colliders, s.name + " collider");
                foreach (var c in colliders) Assert.AreEqual(parts, c.gameObject.layer, c.name + " on MechParts");
            }

            Assert.IsTrue(new SerializedObject(_cover).FindProperty("pokeFromTheOtherSideWhenOn").boolValue,
                "the raised cover is poked from the pilot's side");

            var hud = _mech.GetComponentInChildren<AimHud>(true);
            Assert.AreSame(_panel, new SerializedObject(hud).FindProperty("masterArm").objectReferenceValue, "the HUD arm box reads the panel");
        }

        [Test]
        public void ClosedCover_SitsOverTheSwitch()
        {
            Assert.IsNotNull(_switch, "arm switch");
            var cover = new SerializedObject(_cover);
            var lever = (Transform)cover.FindProperty("lever").objectReferenceValue;
            float off = cover.FindProperty("offAngle").floatValue;
            Assert.Less(Quaternion.Angle(lever.localRotation, Quaternion.Euler(off, 0f, 0f)), 0.01f, "built in its closed pose");

            int parts = LayerMask.GetMask("MechParts");
            Vector3 target = _switch.GetComponentInChildren<Collider>().bounds.center;
            foreach (var from in new[] { _eye.position, target + Vector3.up * 0.3f })
            {
                Assert.IsTrue(Physics.Raycast(from, (target - from).normalized, out RaycastHit hit, 2f, parts, QueryTriggerInteraction.Ignore));
                Assert.AreSame(_cover, hit.collider.GetComponentInParent<PokeSwitch>(),
                    $"from {(from == _eye.position ? "the eye" : "above")} the first thing hit is the cover, not {hit.collider.name}");
            }
        }

        [Test]
        public void Panel_SitsOnTheFrontPanel_RightOfTheAimStick()
        {
            Assert.IsNotNull(_switch, "arm switch");
            Transform frontPanel = null, aimStick = null;
            foreach (var t in _mech.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "FrontPanel") frontPanel = t;
                if (t.name == "AimStick") aimStick = t;
            }

            Bounds top = frontPanel.GetComponent<Renderer>().bounds;
            Vector3 p = _switch.transform.position;
            Assert.Greater(_eye.InverseTransformPoint(p).x, _eye.InverseTransformPoint(aimStick.position).x + 0.1f, "right of the aim stick");
            Assert.That(p.y, Is.InRange(top.max.y - 0.005f, top.max.y + 0.06f), "on the top of the front panel");
            Assert.That(p.z, Is.InRange(top.min.z, top.max.z), "over the front panel");
            Assert.That(p.x, Is.InRange(top.min.x, top.max.x), "over the front panel");
        }
    }
}
