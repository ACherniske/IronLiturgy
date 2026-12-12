using IronLiturgy.Core;
using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// K4, the lit push button as a component (plan 2026-11-29 control kit, Task 5): the fingertip's
    /// depth below the cap's rest top drives the press; two fingertips in the zone make one click; a
    /// paused frame (dt 0) changes nothing; the lamp follows the button.
    /// </summary>
    public class KitButtonTests
    {
        GameObject _root;
        Transform _left, _right, _away, _cap;
        PushButton _button;
        int _presses;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("ButtonTest");
            _left = new GameObject("Left").transform;
            _right = new GameObject("Right").transform;
            _away = new GameObject("Away").transform;
            foreach (var t in new[] { _left, _right, _away }) t.SetParent(_root.transform, false);
            _away.localPosition = new Vector3(0f, 5f, 0f);
            _left.position = _right.position = _away.position;
            var tips = _root.AddComponent<Fingertips>();
            tips.Bind(_left, _right, _ => false);

            var part = new GameObject("Button");
            part.transform.SetParent(_root.transform, false);
            part.transform.localPosition = new Vector3(0.2f, 1f, 0.3f);
            part.transform.localRotation = Quaternion.Euler(-30f, 180f, 0f);   // on a tilted panel
            _cap = new GameObject("Cap").transform;
            _cap.SetParent(part.transform, false);
            _cap.localPosition = new Vector3(0f, 0.0105f, 0.004f);
            _button = part.AddComponent<PushButton>();
            _button.Bind(_cap, tips, latching: false);
            _presses = 0;
            _button.onPressed.AddListener(() => _presses++);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_root);

        // A point over the cap's centre, depth below its rest top (negative = above it).
        Vector3 At(float depth) => _cap.parent.TransformPoint(new Vector3(0f, 0.0105f - depth, 0.004f));

        [Test]
        public void PushButton_HandLetsGoBelowTheTop_NoClickUntilLifted()
        {
            // A hand holding something (the swing screen's grip beside its keys) has no fingertip; let go
            // with the tip already down over a cap, it must come up over the top before it can press.
            bool holding = true;
            _root.GetComponent<Fingertips>().Bind(_left, _right, h => h == Hand.Left && holding);
            _left.position = At(0.008f);
            _button.Tick(1f / 72f);
            holding = false;
            _button.Tick(1f / 72f);
            _button.Tick(1f / 72f);
            Assert.AreEqual(0, _presses, "no click on letting go");
            _left.position = At(-0.01f);
            _button.Tick(1f / 72f);
            _left.position = At(0.004f);
            _button.Tick(1f / 72f);
            Assert.AreEqual(1, _presses, "lifted and pressed: a click");
        }

        [Test]
        public void PushButton_TwoFingertips_OneOwner_OneClick()
        {
            _left.position = At(-0.01f);
            _right.position = At(-0.01f);
            _button.Tick(1f / 72f);
            _left.position = At(0.004f);
            _right.position = At(0.0035f);
            _button.Tick(1f / 72f);
            Assert.AreEqual(1, _presses, "both in: one click");
            Assert.IsTrue(_button.IsDown);
            _left.position = _away.position;            // one lifts away, the other holds it down
            _button.Tick(1f / 72f);
            _button.Tick(1f / 72f);
            Assert.AreEqual(1, _presses, "no second click from the hand still on it");
            Assert.IsTrue(_button.IsDown);
            Assert.AreEqual(0.0105f - 0.0035f, _cap.localPosition.y, 1e-5f, "the cap under the remaining finger");
            _right.position = At(-0.01f);
            _button.Tick(1f / 72f);
            Assert.IsFalse(_button.IsDown, "released");
            Assert.AreEqual(0.0105f, _cap.localPosition.y, 1e-5f, "cap back up");
            _right.position = At(0.004f);
            _button.Tick(1f / 72f);
            Assert.AreEqual(2, _presses, "a new press clicks");
        }

        // The owner, 2026-12-04: a finger can go through the panel, so a button clicked once going
        // in and again coming back out. A hand presses only after it's been above the cap since it
        // last went through; under the panel, it can't press from beside or below either.
        [Test]
        public void PushButton_ThroughThePanelAndBack_OneClick()
        {
            float[] path = { -0.01f, 0.004f, 0.02f, 0.04f, 0.02f, 0.004f, 0.001f, -0.01f };
            foreach (float d in path)
            {
                _right.position = At(d);
                _button.Tick(1f / 72f);
            }

            Assert.AreEqual(1, _presses, "in and back out through the panel: one click");
            Assert.IsFalse(_button.IsDown, "and up again");
            _right.position = At(0.004f);
            _button.Tick(1f / 72f);
            Assert.AreEqual(2, _presses, "back over it, a new press clicks");

            _right.position = At(0.06f);                // through the panel again
            _button.Tick(1f / 72f);
            _right.position = _cap.parent.TransformPoint(new Vector3(0.02f, 0.0105f - 0.008f, 0.004f));   // beside the cap, in the panel
            _button.Tick(1f / 72f);
            _right.position = At(0.004f);               // slid across under it
            _button.Tick(1f / 72f);
            Assert.AreEqual(2, _presses, "no click from under the panel");
            Assert.IsFalse(_button.Touched, "and it isn't touching it");
        }

        [Test]
        public void PushButton_IntoThePanelBesideIt_SlidUnder_NoClick()
        {
            Vector3 Beside(float depth) => _cap.parent.TransformPoint(new Vector3(0.02f, 0.0105f - depth, 0.004f));
            _right.position = Beside(-0.01f);           // above, off to the side
            _button.Tick(1f / 72f);
            _right.position = Beside(0.008f);           // down into the panel beside the cap
            _button.Tick(1f / 72f);
            _right.position = At(0.004f);               // slid across under it
            _button.Tick(1f / 72f);
            Assert.AreEqual(0, _presses, "no click from inside the panel");
        }

        // The cap stands proud of the panel: a finger coming in from the side just under its top is in
        // the air beside it, and still presses.
        [Test]
        public void PushButton_FromTheSide_BesideTheCapTop_StillPresses()
        {
            _right.position = _cap.parent.TransformPoint(new Vector3(0.02f, 0.0105f - 0.002f, 0.004f));
            _button.Tick(1f / 72f);
            _right.position = At(0.004f);
            _button.Tick(1f / 72f);
            Assert.AreEqual(1, _presses, "slid on from the side and pressed: a click");
        }

        [Test]
        public void PushButton_ZeroDt_ChangesNothing()
        {
            _right.position = At(-0.01f);
            _button.Tick(1f / 72f);
            _right.position = At(0.004f);
            _button.Tick(0f);
            Assert.AreEqual(0, _presses, "paused: no click");
            Assert.AreEqual(0.0105f, _cap.localPosition.y, 1e-6f, "paused: the cap stays");
            Assert.IsFalse(float.IsNaN(_cap.localPosition.y));
            _button.Tick(1f / 72f);
            Assert.AreEqual(1, _presses, "next real frame: clicks");
        }

        [TestCase("Assets/_Project/Prefabs/ControlKit/Kit_Button.prefab", false, "TEST")]
        [TestCase("Assets/_Project/Prefabs/ControlKit/Kit_ButtonLatch.prefab", true, "LIGHTS")]
        public void Kit_Button_CapAtItsRestTop_LensLit(string path, bool latching, string text)
        {
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.IsNotNull(prefab, path + " exists");
            var button = prefab.GetComponent<PushButton>();
            Assert.IsNotNull(button, "a PushButton on the root");
            var so = new UnityEditor.SerializedObject(button);
            var cap = (Transform)so.FindProperty("cap").objectReferenceValue;
            Assert.AreEqual("Cap", cap.name);
            Assert.AreEqual(latching, so.FindProperty("latching").boolValue, "latching");
            // The cap's origin is its rest top face: the mesh's top within 0.2 mm of it.
            Bounds b = cap.GetComponent<MeshFilter>().sharedMesh.bounds;
            Assert.That(b.max.y, Is.InRange(-0.0002f, 0.0002f), "origin at the cap's top face");
            Assert.That(b.min.y, Is.LessThan(-0.004f), "deep enough to travel 4 mm inside its bezel");

            var lamp = (KitLamp)so.FindProperty("lamp").objectReferenceValue;
            Assert.IsNotNull(lamp, "lit");
            var lso = new UnityEditor.SerializedObject(lamp);
            Assert.AreSame(cap.GetComponent<Renderer>(), lso.FindProperty("target").objectReferenceValue, "lights the cap");
            int index = lso.FindProperty("materialIndex").intValue;
            Assert.AreEqual("Kit_Lens", cap.GetComponent<Renderer>().sharedMaterials[index].name, "only its lens");
            Assert.IsNotNull(prefab.GetComponent<KitPart>(), "seeded wear");
            Assert.AreEqual(text, prefab.GetComponentInChildren<TMPro.TextMeshPro>(true).text);
            Assert.IsEmpty(prefab.GetComponentsInChildren<Collider>(true), "no colliders");
        }

        [Test]
        public void PushButton_LampFollows_LatchingState()
        {
            var lampGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            lampGo.transform.SetParent(_root.transform, false);
            var lamp = lampGo.AddComponent<KitLamp>();
            lamp.Bind(lampGo.GetComponent<MeshRenderer>(), -1, Color.green, 1f);
            var tips = _root.GetComponent<Fingertips>();
            _button.Bind(_cap, tips, latching: true, lamp);
            bool latched = false;
            _button.onLatched.AddListener(v => latched = v);

            _right.position = At(0.004f);
            _button.Tick(1f / 72f);
            Assert.IsTrue(latched, "onLatched(true)");
            Assert.AreEqual(LampMode.On, lamp.Mode, "lit while latched");
            _right.position = _away.position;
            _button.Tick(1f / 72f);
            Assert.AreEqual(LampMode.On, lamp.Mode, "stays lit");
            Assert.AreEqual(0.0105f - 0.0015f, _cap.localPosition.y, 1e-5f, "cap rests latched");
            _right.position = At(0.004f);
            _button.Tick(1f / 72f);
            Assert.IsFalse(latched, "onLatched(false)");
            Assert.AreEqual(LampMode.Off, lamp.Mode, "dark when unlatched");
        }
    }
}
