using System.Collections.Generic;
using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// Task 12: the test range in ProvingGround. A firing pad; four lanes at 25 / 50 / 75 / 100 m,
    /// three targets each, every target facing the pad and in plain view of it with all plates up;
    /// a RangeTestLoop that holds all twelve; Task 8's dummy plates gone. Reads the scene as saved
    /// (opened additively if it is not the open scene); plates raised only on the loaded copy and
    /// put back, nothing saved.
    /// </summary>
    public class RangeLanesTests
    {
        const string ScenePath = "Assets/_Project/Scenes/ProvingGround.unity";
        const float EyeHeight = 3.2f;

        Scene _scene;
        bool _opened;
        bool _listed;
        Transform _pad;
        readonly List<RangeTarget> _targets = new List<RangeTarget>();
        RangeTestLoop _loop;

        [SetUp]
        public void SetUp()
        {
            _scene = SceneManager.GetSceneByPath(ScenePath);
            _listed = _scene.IsValid();   // in the Hierarchy, loaded or not
            _opened = !_scene.isLoaded;
            if (_opened) _scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            _targets.Clear();
            _pad = null;
            _loop = null;
            foreach (var root in _scene.GetRootGameObjects())
            {
                _targets.AddRange(root.GetComponentsInChildren<RangeTarget>(true));
                if (_loop == null) _loop = root.GetComponentInChildren<RangeTestLoop>(true);
                foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == "FiringPad") _pad = t;
            }
        }

        [TearDown]
        public void TearDown()
        {
            // Leave the Hierarchy as it was found: a scene that was listed but unloaded goes back to
            // unloaded, not removed.
            if (_opened) EditorSceneManager.CloseScene(_scene, !_listed);
        }

        [Test]
        public void FourLanes_OfThree_AtTheirRanges_FacingThePad()
        {
            Assert.IsNotNull(_pad, "a FiringPad");
            Assert.AreEqual(12, _targets.Count);
            var perLane = new Dictionary<int, int>();
            float[] ranges = { 25f, 50f, 75f, 100f };
            foreach (var t in _targets)
            {
                Assert.That(t.Lane, Is.InRange(0, 3), t.name);
                perLane[t.Lane] = perLane.TryGetValue(t.Lane, out int n) ? n + 1 : 1;
                Assert.AreEqual(ranges[t.Lane], t.Range, 1e-3f, t.name + " lane range");
                Vector3 flat = t.transform.position - _pad.position;
                flat.y = 0f;
                Assert.AreEqual(t.Range, flat.magnitude, 0.5f, t.name + " distance from the pad");
                Assert.Greater(Vector3.Dot(t.transform.forward, -flat.normalized), 0.99f, t.name + " faces the pad");
            }

            for (int lane = 0; lane < 4; lane++) Assert.AreEqual(3, perLane[lane], "lane " + lane);
        }

        [Test]
        public void EveryPlate_IsInPlainViewOfThePad_WithAllUp()
        {
            var hinges = new List<(Transform, Quaternion)>();
            try
            {
                foreach (var t in _targets)
                {
                    var hinge = (Transform)new SerializedObject(t).FindProperty("hinge").objectReferenceValue;
                    hinges.Add((hinge, hinge.localRotation));
                    hinge.localRotation = Quaternion.identity;   // upright
                }

                Physics.SyncTransforms();
                Vector3 eye = _pad.position + Vector3.up * EyeHeight;
                int mask = LayerMask.GetMask("Default", "Target");
                foreach (var t in _targets)
                {
                    var plate = (GameObject)new SerializedObject(t).FindProperty("plate").objectReferenceValue;
                    Vector3 to = plate.transform.position - eye;
                    Assert.IsTrue(Physics.Raycast(eye, to, out RaycastHit hit, to.magnitude + 1f, mask, QueryTriggerInteraction.Ignore), t.name);
                    Assert.AreSame(plate, hit.collider.gameObject, $"{t.name}: the pad sees {hit.collider.name} first");
                }
            }
            finally
            {
                foreach (var (h, r) in hinges) h.localRotation = r;
                Physics.SyncTransforms();
            }
        }

        [Test]
        public void TestLoop_HoldsAllTwelve()
        {
            Assert.IsNotNull(_loop, "a RangeTestLoop");
            var list = new SerializedObject(_loop).FindProperty("targets");
            var held = new HashSet<Object>();
            for (int i = 0; i < list.arraySize; i++) held.Add(list.GetArrayElementAtIndex(i).objectReferenceValue);
            Assert.AreEqual(12, list.arraySize);
            foreach (var t in _targets) Assert.IsTrue(held.Contains(t), t.name);
            Assert.IsNotNull(new SerializedObject(_loop).FindProperty("haptics").objectReferenceValue, "haptics");
        }

        [Test]
        public void TaskEightDummyPlates_AreGone()
        {
            foreach (var root in _scene.GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    Assert.AreNotEqual("LockPlates", t.name);
        }
    }
}
