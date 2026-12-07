using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// K14, the pilot's sticks (pilot chair plan 2026-12-06, Task 3): Kit_Stick_R.prefab and
    /// Kit_Stick_L.prefab, a grip sculpted for the right hand and its mirror. Each root is the pivot;
    /// its AimStick, set to its hand, tilts the model's Grip (whose 10 degree forward lean is in the
    /// mesh, since the AimStick sets the handle's rotation to identity at centre), its grab box holds
    /// the grip, and the thumb's controls are on the thumb side. The numbers match chair_space.py,
    /// which places the pivot so the grip centre meets the hand.
    /// </summary>
    [TestFixture(Hand.Right)]
    [TestFixture(Hand.Left)]
    public class KitStickTests
    {
        const float PivotToGrip = 0.085f;
        const float GripLean = 10f;

        readonly Hand _hand;
        GameObject _stick;

        public KitStickTests(Hand hand) => _hand = hand;

        string PrefabPath => "Assets/_Project/Prefabs/ControlKit/Kit_Stick_" + (_hand == Hand.Right ? "R" : "L") + ".prefab";

        [SetUp]
        public void SetUp()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.IsNotNull(prefab, PrefabPath + " exists");
            _stick = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        }

        [TearDown]
        public void TearDown()
        {
            if (_stick != null) Object.DestroyImmediate(_stick);
        }

        SerializedObject Aim()
        {
            var aim = _stick.GetComponent<AimStick>();
            Assert.IsNotNull(aim, "an AimStick on the root");
            return new SerializedObject(aim);
        }

        Transform Grip()
        {
            Transform grip = _stick.transform.Find("Model/Grip");
            Assert.IsNotNull(grip, "Model/Grip");
            return grip;
        }

        static Bounds GripBounds(Transform grip)
        {
            var r = grip.GetComponent<MeshRenderer>();
            Assert.IsNotNull(r, "the Grip has its own renderer");
            return r.bounds;
        }

        [Test]
        public void Prefab_HasAStickWhoseHandleIsTheGrip()
        {
            var handle = (Transform)Aim().FindProperty("handle").objectReferenceValue;
            Assert.IsNotNull(handle, "handle set");
            Assert.AreSame(Grip(), handle, "the handle is Model/Grip");
            Assert.That(Vector3.Distance(handle.position, _stick.transform.position), Is.LessThan(0.001f),
                "the Grip's origin is the root: the pivot");
        }

        [Test]
        public void Stick_IsWorkedByItsHand()
        {
            Assert.AreEqual((int)_hand, Aim().FindProperty("hand").enumValueIndex,
                "the AimStick buzzes the " + _hand + " controller");
        }

        [Test]
        public void GripCentre_IsPivotToGripAlongTheLean()
        {
            float a = GripLean * Mathf.Deg2Rad;
            Vector3 want = _stick.transform.TransformPoint(PivotToGrip * new Vector3(0f, Mathf.Cos(a), Mathf.Sin(a)));
            Vector3 have = GripBounds(Grip()).center;
            Assert.That(Vector3.Distance(have, want), Is.LessThan(0.015f),
                "grip centre " + have.ToString("F4") + " vs pivot + 85 mm along the lean " + want.ToString("F4"));
        }

        [Test]
        public void ThumbControls_AreOnTheThumbSide()
        {
            // A right hand's thumb lies on the grip's left (-X); a left hand's on its right.
            float thumb = _hand == Hand.Right ? -1f : 1f;
            foreach (string name in new[] { "Castle", "Side" })
            {
                Transform t = Grip().Find(name);
                Assert.IsNotNull(t, "Model/Grip/" + name);
                float x = _stick.transform.InverseTransformPoint(t.position).x;
                Assert.That(x * thumb, Is.GreaterThan(0.005f), name + " at x " + x.ToString("F4") + ": the thumb side for the " + _hand + " hand");
            }
        }

        [Test]
        public void Collider_CoversTheGrip()
        {
            Transform grip = Grip();
            var box = _stick.GetComponentInChildren<BoxCollider>();
            Assert.IsNotNull(box, "a box collider");
            Assert.IsTrue(box.transform.IsChildOf(grip), "the grab box tilts with the grip");
            Vector3 c = box.transform.InverseTransformPoint(GripBounds(grip).center) - box.center;
            Vector3 half = box.size / 2f;
            Assert.IsTrue(Mathf.Abs(c.x) <= half.x && Mathf.Abs(c.y) <= half.y && Mathf.Abs(c.z) <= half.z,
                "the grip centre inside the box (offset " + c.ToString("F4") + ", half size " + half.ToString("F4") + ")");
            Vector3 world = Vector3.Scale(box.size, box.transform.lossyScale);
            Assert.That(Mathf.Min(world.x, Mathf.Min(world.y, world.z)), Is.GreaterThanOrEqualTo(0.04f),
                "at least 4 cm across: " + world.ToString("F3"));
            var colliders = Aim().FindProperty("m_Colliders");
            Assert.AreEqual(1, colliders.arraySize, "the AimStick grabs by one collider");
            Assert.AreSame(box, colliders.GetArrayElementAtIndex(0).objectReferenceValue, "the AimStick grabs by the grab box");
        }
    }
}
