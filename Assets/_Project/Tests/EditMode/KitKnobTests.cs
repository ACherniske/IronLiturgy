using System.Collections.Generic;
using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The rotary knob as a component (plan 2026-11-29 control kit, Task 6), through its grab seam
    /// (what the XRI select calls): the twist of the holding hand about the knob's axis turns it; a
    /// second hand can't take a held knob; each detent raises Changed once.
    /// </summary>
    public class KitKnobTests
    {
        GameObject _root;
        Transform _knob;
        RotaryKnob _rotary;
        int _changes;
        int _last;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("KnobTest");
            _root.transform.localPosition = new Vector3(0.2f, 1f, 0.3f);
            _root.transform.localRotation = Quaternion.Euler(-30f, 180f, 0f);   // on a tilted panel
            _knob = new GameObject("Knob").transform;
            _knob.SetParent(_root.transform, false);
            _rotary = _root.AddComponent<RotaryKnob>();
            _rotary.Bind(_knob, 5, 30f, start: 0, springFrom: -1);
            _changes = 0;
            _rotary.Changed += i => { _changes++; _last = i; };
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_root);

        // A hand pose turned by degrees about the knob's axis (its parent's up, in the world).
        Quaternion Turned(Quaternion grip, float degrees) => Quaternion.AngleAxis(degrees, _knob.parent.up) * grip;

        // The knob's signed turn about its axis, degrees.
        float KnobAngle() => Mathf.DeltaAngle(0f, _knob.localEulerAngles.y);

        [Test]
        public void RotaryKnob_CockpitTurning_DoesNotTurnIt()
        {
            // The hand holds still relative to the cockpit while the cockpit yaws and pitches under it.
            Quaternion grip = Quaternion.Euler(10f, 40f, -20f);
            _rotary.BeginGrab(Hand.Right, grip);
            Quaternion before = _root.transform.rotation;
            for (int d = 1; d <= 25; d++)
            {
                Quaternion turn = Quaternion.Euler(d * 0.4f, d * 1.2f, 0f);   // to 30 deg of yaw, 10 of pitch
                _root.transform.rotation = turn * before;
                _rotary.Drag(Hand.Right, turn * grip);
            }

            Assert.AreEqual(0f, KnobAngle(), 0.5f, "the mech's motion isn't a twist");
            Assert.AreEqual(0, _changes);
        }

        [Test]
        public void RotaryKnob_WristCircle_NoNetTwist()
        {
            // The wrist circles in a 30 degree cone round the knob's axis and comes back: no twist overall.
            _rotary.Bind(_knob, 5, 30f, start: 2, springFrom: -1);   // mid-travel, clear of the end stops
            Quaternion grip = Quaternion.Euler(0f, 90f, 0f);
            _rotary.BeginGrab(Hand.Right, grip);
            Transform p = _knob.parent;
            for (int s = 0; s <= 72; s++)
            {
                float t = s * Mathf.PI * 2f / 72f;
                Vector3 tilt = Mathf.Cos(t) * p.right + Mathf.Sin(t) * p.forward;
                _rotary.Drag(Hand.Right, Quaternion.AngleAxis(30f * Mathf.Min(1f, s / 6f), tilt) * grip);
            }

            _rotary.Drag(Hand.Right, grip);
            Assert.AreEqual(60f, KnobAngle(), 1f, "back where it started");
            Assert.AreEqual(0, _changes);
        }

        [Test]
        public void RotaryKnob_BigTwistInOneFrame_ChangedPerDetent()
        {
            var seen = new List<int>();
            _rotary.Changed += i => seen.Add(i);
            Quaternion grip = Quaternion.identity;
            _rotary.BeginGrab(Hand.Right, grip);
            _rotary.Drag(Hand.Right, Turned(grip, 100f));   // a tracking pop
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, seen, "a click and an event for each detent crossed");
        }

        [Test]
        public void RotaryKnob_SpringLetGoShortOfStart_NoStart()
        {
            var root = new GameObject("SpringKnob");
            var knob = new GameObject("Knob").transform;
            knob.SetParent(root.transform, false);
            var r = root.AddComponent<RotaryKnob>();
            r.Bind(knob, 3, 30f, start: 1, springFrom: 2);
            var seen = new List<int>();
            r.Changed += i => seen.Add(i);
            r.BeginGrab(Hand.Left, Quaternion.identity);
            r.Drag(Hand.Left, Quaternion.AngleAxis(18f, Vector3.up));   // to 48
            r.EndGrab(Hand.Left);
            for (int i = 0; i < 60; i++) r.Tick(1f / 72f);
            CollectionAssert.IsEmpty(seen, "never START, so no START and no spring-back");
            Assert.AreEqual(1, r.Index);
            Object.DestroyImmediate(root);
        }

        [Test]
        public void RotaryKnob_BindAgain_KeepsTheAuthoredRest()
        {
            Quaternion grip = Quaternion.identity;
            _rotary.BeginGrab(Hand.Right, grip);
            _rotary.Drag(Hand.Right, Turned(grip, 35f));
            _rotary.EndGrab(Hand.Right);
            for (int i = 0; i < 60; i++) _rotary.Tick(1f / 72f);
            _rotary.Bind(_knob, 5, 30f, start: 0, springFrom: -1);
            Assert.AreEqual(0f, KnobAngle(), 0.1f, "re-bound at 0: the pointer is back on the first position");
        }

        [Test]
        public void RotaryKnob_Held_NotSelectableByTheOtherHand()
        {
            // XRI asks IsSelectableBy before it hands a select over; in Single mode the other hand would steal it.
            var right = new GameObject("Right").AddComponent<NearFarInteractor>();
            right.handedness = InteractorHandedness.Right;
            var left = new GameObject("Left").AddComponent<NearFarInteractor>();
            left.handedness = InteractorHandedness.Left;
            try
            {
                Assert.IsTrue(_rotary.IsSelectableBy((IXRSelectInteractor)left), "free: either hand");
                ((IXRSelectInteractable)_rotary).OnSelectEntering(new SelectEnterEventArgs { interactorObject = right, interactableObject = _rotary });
                Assert.IsFalse(_rotary.IsSelectableBy((IXRSelectInteractor)left), "held by the right: the left can't take it");
                Assert.IsTrue(_rotary.IsSelectableBy((IXRSelectInteractor)right), "the holder keeps it");
            }
            finally
            {
                Object.DestroyImmediate(right.gameObject);
                Object.DestroyImmediate(left.gameObject);
            }
        }

        [Test]
        public void RotaryKnob_TwistOfHand_TurnsKnob()
        {
            Quaternion grip = Quaternion.Euler(10f, 40f, -20f);   // any hand pose
            Assert.IsTrue(_rotary.BeginGrab(Hand.Right, grip));
            for (int d = 0; d <= 35; d += 5) _rotary.Drag(Hand.Right, Turned(grip, d));
            Assert.AreEqual(1, _rotary.Index, "35 degrees of twist: one detent");
            Assert.AreEqual(1, _changes, "Changed once");
            Assert.AreEqual(1, _last);
            Assert.AreEqual(35f, KnobAngle(), 0.5f, "the knob turns with the hand, the same way");

            // A swing of the hand off the axis (a tilt, not a twist) doesn't turn it.
            Quaternion swung = Quaternion.AngleAxis(25f, _knob.parent.right) * Turned(grip, 35f);
            _rotary.Drag(Hand.Right, swung);
            Assert.AreEqual(1, _rotary.Index, "tilting the wrist isn't a twist");

            _rotary.EndGrab(Hand.Right);
            for (int i = 0; i < 60; i++) _rotary.Tick(1f / 72f);
            Assert.AreEqual(30f, KnobAngle(), 0.5f, "settles on the detent");
        }

        [Test]
        public void RotaryKnob_ZeroAngle_PosesFromTheAuthoredRest()
        {
            // OFF / ON / START with ON straight up the panel: OFF points 30 degrees left of up.
            var root = new GameObject("SpringKnob");
            var knob = new GameObject("Knob").transform;
            knob.SetParent(root.transform, false);
            var r = root.AddComponent<RotaryKnob>();
            r.Bind(knob, 3, 30f, start: 0, springFrom: 2, zero: -30f);
            Assert.AreEqual(-30f, Mathf.DeltaAngle(0f, knob.localEulerAngles.y), 0.1f, "OFF: 30 degrees from the authored pointer");

            // The runtime copy (a prefab instance) keeps the pose, rather than taking it as the new rest.
            var copy = Object.Instantiate(root);
            var copyKnob = copy.transform.Find("Knob");
            Assert.AreEqual(0, copy.GetComponent<RotaryKnob>().Index);
            Assert.AreEqual(-30f, Mathf.DeltaAngle(0f, copyKnob.localEulerAngles.y), 0.1f, "still OFF after the copy wakes");
            Object.DestroyImmediate(copy);
            Object.DestroyImmediate(root);
        }

        [TestCase("Assets/_Project/Prefabs/ControlKit/Kit_Rotary.prefab", -1, -60f, "RANGE", "25 50 75 100 150")]
        [TestCase("Assets/_Project/Prefabs/ControlKit/Kit_RotarySpring.prefab", 2, -30f, "APU", "OFF ON START")]
        public void Kit_Rotary_PointerPointsAtEachLabel(string path, int springFrom, float zero, string title, string names)
        {
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.IsNotNull(prefab, path + " exists");
            var rotary = prefab.GetComponent<RotaryKnob>();
            Assert.IsNotNull(rotary, "a RotaryKnob on the root");
            var so = new UnityEditor.SerializedObject(rotary);
            var knob = (Transform)so.FindProperty("knob").objectReferenceValue;
            Assert.AreEqual("Knob", knob.name);
            string[] labels = names.Split(' ');
            Assert.AreEqual(labels.Length, so.FindProperty("positions").intValue);
            Assert.AreEqual(springFrom, so.FindProperty("springFrom").intValue);
            Assert.AreEqual(0, so.FindProperty("start").intValue);
            Assert.AreEqual(zero, so.FindProperty("zeroAngle").floatValue, 1e-3f);
            Quaternion rest = so.FindProperty("knobRest").quaternionValue;
            Assert.That(Quaternion.Angle(rest, Quaternion.identity), Is.LessThan(0.01f), "authored rest: the FBX's own");
            Assert.AreEqual(zero, Mathf.DeltaAngle(0f, knob.localEulerAngles.y), 0.1f, "saved at the first position");

            // The pointer (authored up the panel: the model's -Z) points at each position's label.
            Transform model = knob.parent;
            for (int i = 0; i < labels.Length; i++)
            {
                Transform label = prefab.transform.Find("Pos" + i);
                Assert.IsNotNull(label, "label Pos" + i);
                Assert.AreEqual(labels[i], label.GetComponent<TMPro.TextMeshPro>().text);
                Vector3 pointer = model.TransformDirection(rest * Quaternion.Euler(0f, zero + i * 30f, 0f) * Vector3.back);
                Vector3 toLabel = label.position - knob.position;
                toLabel.y = 0f;
                Assert.AreEqual(0.0175f, toLabel.magnitude, 0.001f, "Pos" + i + " on the label circle");
                Assert.That(Vector3.Dot(pointer.normalized, toLabel.normalized), Is.GreaterThan(0.995f), "pointer at Pos" + i);
            }

            Assert.AreEqual(title, prefab.transform.Find("Title").GetComponent<TMPro.TextMeshPro>().text);
            var colliders = prefab.GetComponentsInChildren<Collider>(true);
            Assert.AreEqual(1, colliders.Length, "one grab collider");
            Assert.AreEqual(knob, colliders[0].transform, "on the knob, turning with it");
            Assert.IsNotNull(prefab.GetComponent<KitPart>(), "seeded wear");
            var filter = prefab.GetComponent<CockpitGrabFilter>();
            Assert.IsNotNull(filter, "a cockpit grab filter: the hand, not the ray");
            var filters = new UnityEditor.SerializedObject(rotary).FindProperty("m_StartingSelectFilters");
            Assert.AreEqual(1, filters.arraySize);
            Assert.AreEqual(filter, filters.GetArrayElementAtIndex(0).objectReferenceValue);
        }

        [Test]
        public void RotaryKnob_SecondGrab_Ignored()
        {
            Quaternion grip = Quaternion.Euler(0f, 90f, 0f);
            Assert.IsTrue(_rotary.BeginGrab(Hand.Right, grip));
            Assert.IsFalse(_rotary.BeginGrab(Hand.Left, grip), "held: the other hand can't take it");
            for (int d = 0; d <= 70; d += 5) _rotary.Drag(Hand.Left, Turned(grip, d));
            Assert.AreEqual(0, _rotary.Index, "the other hand's twist does nothing");
            _rotary.EndGrab(Hand.Left);
            Assert.IsTrue(_rotary.IsHeld, "and its letting go doesn't release it");
            for (int d = 0; d <= 35; d += 5) _rotary.Drag(Hand.Right, Turned(grip, d));
            Assert.AreEqual(1, _rotary.Index, "the holding hand still turns it");
            Assert.AreEqual(1, _changes, "one change, no double");
            _rotary.EndGrab(Hand.Right);
            Assert.IsTrue(_rotary.BeginGrab(Hand.Left, grip), "free again: the other hand can take it");
        }
    }
}
