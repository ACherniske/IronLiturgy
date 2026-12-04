using System.Collections.Generic;
using IronLiturgy.Core;
using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// K7 key and keyhole (plan 2026-11-29 control kit, Task 7): the key turns only when seated, can't
    /// come out while ON, comes out at OFF; seated, it turns with the barrel (a two-position
    /// RotaryKnob), raising onTurned once per change; pulling the held barrel out at OFF takes the key
    /// out; the barrel can't be grabbed with no key in, nor the seated key itself.
    /// </summary>
    public class KitKeyTests
    {
        // ---- the rule --------------------------------------------------------------------------

        [Test]
        public void Key_TurnsOnlyWhenSeated()
        {
            var k = new KeyRule();
            Assert.AreEqual(KeyState.Out, k.State);
            Assert.IsFalse(k.Turn(true), "no key: nothing to turn");
            Assert.AreEqual(KeyState.Out, k.State);
            Assert.IsTrue(k.Seat());
            Assert.IsFalse(k.Seat(), "already in");
            Assert.AreEqual(KeyState.Seated, k.State);
            Assert.IsTrue(k.Turn(true));
            Assert.AreEqual(KeyState.On, k.State);
            Assert.IsFalse(k.Turn(true), "already on");
            Assert.IsTrue(k.Turn(false));
            Assert.AreEqual(KeyState.Seated, k.State);
            Assert.IsFalse(k.Turn(false), "already off");
        }

        [Test]
        public void Key_CannotRemove_WhileOn()
        {
            var k = new KeyRule();
            k.Seat();
            k.Turn(true);
            Assert.IsFalse(k.TryRemove());
            Assert.AreEqual(KeyState.On, k.State);
            Assert.IsFalse(k.Seat(), "and it isn't out to seat again");
        }

        [Test]
        public void Key_RemoveAtOff_IsOut()
        {
            var k = new KeyRule();
            k.Seat();
            Assert.IsTrue(k.TryRemove());
            Assert.AreEqual(KeyState.Out, k.State);
            Assert.IsFalse(k.TryRemove(), "nothing in to take out");
            Assert.IsFalse(k.Turn(true), "out: can't turn");
        }

        // ---- the prefab ------------------------------------------------------------------------

        static Object Ref(Object o, string prop) => new UnityEditor.SerializedObject(o).FindProperty(prop).objectReferenceValue;

        static Object[] Filters(Object o, string prop = "m_StartingSelectFilters")
        {
            var p = new UnityEditor.SerializedObject(o).FindProperty(prop);
            var list = new Object[p.arraySize];
            for (int i = 0; i < list.Length; i++) list[i] = p.GetArrayElementAtIndex(i).objectReferenceValue;
            return list;
        }

        [Test]
        public void Kit_Key_SeatedInItsTurningBarrel()
        {
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/ControlKit/Kit_Key.prefab");
            Assert.IsNotNull(prefab, "Kit_Key.prefab exists");
            var sw = prefab.GetComponent<KeySwitch>();
            var turn = prefab.GetComponent<RotaryKnob>();
            var cockpit = prefab.GetComponent<CockpitGrabFilter>();
            Assert.IsNotNull(sw);
            Assert.IsNotNull(turn);
            Assert.IsNotNull(cockpit);

            var so = new UnityEditor.SerializedObject(turn);
            var barrel = (Transform)so.FindProperty("knob").objectReferenceValue;
            Assert.AreEqual("Barrel", barrel.name);
            Assert.AreEqual(2, so.FindProperty("positions").intValue, "OFF and ON");
            Assert.AreEqual(90f, so.FindProperty("stepDegrees").floatValue, 1e-3f, "a quarter turn");
            Assert.AreEqual(turn, Ref(sw, "turn"));

            var key = (XRGrabInteractable)Ref(sw, "key");
            Assert.AreEqual("Key", key.name);
            var seat = (Transform)Ref(sw, "seat");
            Assert.AreEqual(barrel, seat.parent, "the keyhole turns with the barrel");
            Assert.That(Vector3.Distance(seat.position, key.transform.position), Is.LessThan(1e-4f), "the key authored seated at the keyhole");
            Assert.That(Quaternion.Angle(seat.rotation, key.transform.rotation), Is.LessThan(0.1f));
            var socket = (XRSocketInteractor)Ref(sw, "socket");
            Assert.AreEqual(seat, socket.transform, "the socket holds the key's tip at the keyhole");
            Assert.IsFalse(key.GetComponent<Rigidbody>().isKinematic, "a loose item when out");

            CollectionAssert.AreEquivalent(new Object[] { cockpit, sw }, Filters(turn), "barrel: hand-only, and only with a key in");
            CollectionAssert.AreEquivalent(new Object[] { cockpit, sw }, Filters(key), "key: hand-only, and not while seated");
            CollectionAssert.AreEquivalent(new Object[] { sw }, Filters(socket), "keyhole: only its key");
            CollectionAssert.AreEquivalent(new Object[] { sw }, Filters(turn, "m_StartingHoverFilters"), "the barrel highlights only when it can be taken");
            CollectionAssert.AreEquivalent(new Object[] { sw }, Filters(key, "m_StartingHoverFilters"), "the key highlights only when it can be taken");
            Assert.IsFalse(key.unparentTransformOnGrab, "the key stays under the prefab");
            Assert.AreEqual(RigidbodyInterpolation.None, key.GetComponent<Rigidbody>().interpolation, "posed every frame while seated: no lag");
            var cols = new UnityEditor.SerializedObject(turn).FindProperty("m_Colliders");
            Assert.AreEqual(1, cols.arraySize, "the barrel's own grab volume, not the key's or the keyhole's");
            Assert.AreEqual(barrel, ((Collider)cols.GetArrayElementAtIndex(0).objectReferenceValue).transform.parent);

            // OFF straight up the panel, ON a quarter turn clockwise: the labels sit where the bow points.
            Transform model = barrel.parent;
            string[] names = { "OFF", "ON" };
            for (int i = 0; i < 2; i++)
            {
                Transform label = prefab.transform.Find("Pos" + i);
                Assert.AreEqual(names[i], label.GetComponent<TMPro.TextMeshPro>().text);
                Vector3 pointer = model.TransformDirection(Quaternion.Euler(0f, i * 90f, 0f) * Vector3.back);
                Vector3 toLabel = label.position - barrel.position;
                toLabel.y = 0f;
                Assert.That(Vector3.Dot(pointer.normalized, toLabel.normalized), Is.GreaterThan(0.995f), "bow at " + names[i]);
            }

            Assert.AreEqual("MASTER", prefab.transform.Find("Title").GetComponent<TMPro.TextMeshPro>().text);
            Assert.IsNotNull(prefab.GetComponent<KitPart>());
        }

        // ---- the component ---------------------------------------------------------------------

        GameObject _root;
        Transform _barrel;
        Transform _seat;
        RotaryKnob _turn;
        XRGrabInteractable _key;
        KeySwitch _switch;
        List<bool> _turned;
        NearFarInteractor _hand;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("KeyTest");
            _root.transform.SetPositionAndRotation(new Vector3(-0.2f, 1.1f, 0.4f), Quaternion.Euler(-30f, 180f, 0f));
            _barrel = new GameObject("Barrel").transform;
            _barrel.SetParent(_root.transform, false);
            _seat = new GameObject("Keyhole").transform;
            _seat.SetParent(_barrel, false);
            _seat.localPosition = new Vector3(0f, -0.010f, 0f);
            _key = new GameObject("Key").AddComponent<XRGrabInteractable>();
            _key.transform.SetParent(_root.transform, false);
            _turn = _root.AddComponent<RotaryKnob>();
            _turn.Bind(_barrel, 2, 90f);
            _switch = _root.AddComponent<KeySwitch>();
            _switch.Bind(_turn, _key, _seat);
            _turned = new List<bool>();
            _switch.onTurned.AddListener(on => _turned.Add(on));
            _hand = new GameObject("Hand").AddComponent<NearFarInteractor>();
            _hand.handedness = InteractorHandedness.Right;
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_root);
            Object.DestroyImmediate(_hand.gameObject);
        }

        Quaternion Turned(Quaternion grip, float degrees) => Quaternion.AngleAxis(degrees, _barrel.parent.up) * grip;

        void TwistTo(float from, float to)
        {
            Quaternion grip = Quaternion.identity;
            _turn.BeginGrab(Hand.Right, Turned(grip, 0f));
            float step = to > from ? 5f : -5f;
            for (float d = 0f; Mathf.Abs(d) <= Mathf.Abs(to - from) + 0.01f; d += step) _turn.Drag(Hand.Right, Turned(grip, d));
            _turn.EndGrab(Hand.Right);
            for (int i = 0; i < 40; i++) _turn.Tick(1f / 72f);
        }

        [Test]
        public void KeySwitch_SeatedKey_TurnsWithTheKnob()
        {
            Assert.IsTrue(_switch.Seat());
            _switch.Tick();
            Quaternion before = _key.transform.rotation;
            Assert.That(Vector3.Distance(_key.transform.position, _seat.position), Is.LessThan(1e-5f), "seated at the keyhole");
            TwistTo(0f, 90f);
            _switch.Tick();
            Assert.AreEqual(1, _turn.Index);
            Assert.AreEqual(KeyState.On, _switch.State);
            Assert.That(Quaternion.Angle(_key.transform.rotation, _seat.rotation), Is.LessThan(0.1f), "the key turns with the barrel");
            Assert.AreEqual(90f, Quaternion.Angle(before, _key.transform.rotation), 0.5f, "a quarter turn");
        }

        [Test]
        public void KeySwitch_OnTurned_RaisedOncePerChange()
        {
            _switch.Seat();
            TwistTo(0f, 90f);
            CollectionAssert.AreEqual(new[] { true }, _turned);
            TwistTo(90f, 0f);
            CollectionAssert.AreEqual(new[] { true, false }, _turned);
            for (int i = 0; i < 40; i++) _turn.Tick(1f / 72f);
            Assert.AreEqual(2, _turned.Count, "no repeats while it rests");
        }

        [Test]
        public void KeySwitch_PullAtOff_TakesItOut_NotAtOn()
        {
            // One grab throughout: turn to ON, pull (locked), turn back with the hand still out, pull further.
            _switch.Seat();
            Quaternion grip = Quaternion.identity;
            Vector3 up = _barrel.parent.up;
            Vector3 grab = _barrel.position + up * 0.02f;
            Vector3 pulled = grab + up * 0.04f;
            _turn.BeginGrab(Hand.Right, grip);
            _switch.TrackPull(grab, true);
            for (int d = 0; d <= 90; d += 5)
            {
                _turn.Drag(Hand.Right, Turned(grip, d));
                Assert.IsFalse(_switch.TrackPull(grab, false));
            }

            Assert.AreEqual(KeyState.On, _switch.State);
            Assert.IsFalse(_switch.TrackPull(pulled, false), "ON: it won't come out");
            Assert.AreEqual(KeyState.On, _switch.State);
            for (int d = 90; d >= 0; d -= 5)
            {
                _turn.Drag(Hand.Right, Turned(grip, d));
                Assert.IsFalse(_switch.TrackPull(pulled, false), "turning back with the hand already out isn't a pull (at " + d + ")");
            }

            Assert.AreEqual(KeyState.Seated, _switch.State);
            Assert.IsFalse(_switch.TrackPull(pulled + up * 0.02f, false), "a little give isn't a pull");
            Assert.IsTrue(_switch.TrackPull(pulled + up * 0.035f, false), "OFF: pulled out");
            Assert.AreEqual(KeyState.Out, _switch.State);
            CollectionAssert.AreEqual(new[] { true, false }, _turned, "taking it out isn't a turn");
        }

        [Test]
        public void KeySwitch_PullPartWayToOn_StaysIn()
        {
            // 47 degrees is still OFF (ON needs 50), but the barrel isn't at the OFF stop: no pull.
            _switch.Seat();
            Quaternion grip = Quaternion.identity;
            Vector3 up = _barrel.parent.up;
            Vector3 grab = _barrel.position + up * 0.02f;
            _turn.BeginGrab(Hand.Right, grip);
            _switch.TrackPull(grab, true);
            for (int d = 0; d <= 47; d++) _turn.Drag(Hand.Right, Turned(grip, d));
            Assert.AreEqual(0, _turn.Index);
            Assert.IsFalse(_switch.TrackPull(grab + up * 0.05f, false), "part-way round: no pull");
            Assert.AreEqual(KeyState.Seated, _switch.State);
        }

        [Test]
        public void KeySwitch_SeatWithTheBarrelAtOn_IsOn()
        {
            // The barrel left at ON with no key (turned by anything): a key seated there is ON.
            Quaternion grip = Quaternion.identity;
            _turn.BeginGrab(Hand.Right, grip);
            for (int d = 0; d <= 90; d += 5) _turn.Drag(Hand.Right, Turned(grip, d));
            _turn.EndGrab(Hand.Right);
            Assert.AreEqual(1, _turn.Index);
            Assert.AreEqual(KeyState.Out, _switch.State, "no key: the turn did nothing");
            Assert.IsTrue(_switch.Seat());
            Assert.AreEqual(KeyState.On, _switch.State);
            CollectionAssert.AreEqual(new[] { true }, _turned, "and says so");
        }

        [Test]
        public void KeySwitch_Socket_TakesOnlyItsKey_AndKeepsIt()
        {
            var socket = new GameObject("Keyhole").AddComponent<XRSocketInteractor>();
            var other = new GameObject("Mug").AddComponent<XRGrabInteractable>();
            try
            {
                _switch.Bind(_turn, _key, _seat, socket);
                IXRSelectFilter f = _switch;
                Assert.IsTrue(f.Process(socket, _key), "out: the keyhole takes the key");
                Assert.IsFalse(f.Process(socket, other), "and nothing else");
                Assert.IsFalse(f.Process(socket, _turn), "nor the barrel");
                _switch.Seat();
                Assert.IsFalse(f.Process(socket, _key), "seated: no new select of it");

                // A grab already made is kept: XRI re-checks the filters every frame, and the seated key
                // stays in its keyhole only by this. (Shown on the barrel: XRGrabInteractable can't be
                // selected in EditMode.) The key out, the barrel is refused, except to the hand holding it.
                ((IXRSelectInteractable)_turn).OnSelectEntering(new UnityEngine.XR.Interaction.Toolkit.SelectEnterEventArgs { interactorObject = _hand, interactableObject = _turn });
                _switch.TrackPull(_barrel.position, true);
                Assert.IsTrue(_switch.TrackPull(_barrel.position + _barrel.parent.up * 0.05f, false), "out");
                Assert.IsTrue(f.Process(_hand, _turn), "the hand holding the barrel keeps it");
            }
            finally
            {
                Object.DestroyImmediate(socket.gameObject);
                Object.DestroyImmediate(other.gameObject);
            }
        }

        // The key selected by `by`. XRGrabInteractable.Grab throws in EditMode (no Awake: no rigidbody),
        // after XRI has already listed the selecting interactor, which is all these tests read.
        void SelectKey(IXRSelectInteractor by)
        {
            try { ((IXRSelectInteractable)_key).OnSelectEntering(new UnityEngine.XR.Interaction.Toolkit.SelectEnterEventArgs { interactorObject = by, interactableObject = _key }); }
            catch (System.NullReferenceException) { }
        }

        [Test]
        public void KeySwitch_KeyHeldByItsKeyhole_NotTouched()
        {
            // Task 11 play smoke: the seated key is selected (and hovered) by its keyhole socket, which
            // read as a hand on it, so the demo skipped both keys for ever.
            var socket = new GameObject("Keyhole").AddComponent<XRSocketInteractor>();
            try
            {
                _switch.Bind(_turn, _key, _seat, socket);
                _switch.Seat();
                ((IXRHoverInteractable)_key).OnHoverEntering(new UnityEngine.XR.Interaction.Toolkit.HoverEnterEventArgs { interactorObject = socket, interactableObject = _key });
                SelectKey(socket);
                Assert.IsTrue(_key.isSelected && _key.isHovered, "the keyhole holds it");
                Assert.IsFalse(_switch.Touched, "the keyhole holding the key isn't a hand on it");
                ((IXRHoverInteractable)_key).OnHoverEntering(new UnityEngine.XR.Interaction.Toolkit.HoverEnterEventArgs { interactorObject = _hand, interactableObject = _key });
                Assert.IsTrue(_switch.Touched, "a hand reaching for it is");
            }
            finally
            {
                Object.DestroyImmediate(socket.gameObject);
            }
        }

        [Test]
        public void KeySwitch_KeySelectedByAHand_Touched()
        {
            SelectKey(_hand);
            Assert.IsTrue(_switch.Touched, "a hand holding the key is on the part");
        }

        [Test]
        public void KeySwitch_Hover_FollowsTheSameRules()
        {
            IXRHoverFilter h = _switch;
            Assert.IsFalse(h.Process(_hand, _turn), "out: no hover on the barrel (it would win the nearest-target pick)");
            Assert.IsTrue(h.Process(_hand, _key));
            _switch.Seat();
            Assert.IsTrue(h.Process(_hand, _turn));
            Assert.IsFalse(h.Process(_hand, _key));
        }

        [Test]
        public void KeySwitch_Filters_KeyOrBarrel_ByState()
        {
            IXRSelectFilter f = _switch;
            Assert.IsFalse(f.Process(_hand, _turn), "no key in: the barrel can't be grabbed");
            Assert.IsTrue(f.Process(_hand, _key), "the key out: a hand can take it");
            _switch.Seat();
            Assert.IsTrue(f.Process(_hand, _turn), "seated: the hand takes the barrel");
            Assert.IsFalse(f.Process(_hand, _key), "and not the seated key");
        }
    }
}
