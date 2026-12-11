using System.Linq;
using IronLiturgy.Core;
using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The master key, carried (cockpit move design 5, Phase 2, owner ruling "Carry"): it starts on its hook on BREAKERS,
    /// is grabbed off it (the ring and the tag come with it, hanging from the key), pushed into POWER's keyhole (which takes only it), turned
    /// ON, and pulled out only at OFF. Dropped below the floor it comes back to its hook; Cold Start hangs it back too.
    /// Each test runs on a copy of the fitting (in the test runner's own scene), so the fitting itself is never changed.
    /// </summary>
    public class KeyCarryTests
    {
        const string ScenePath = "Assets/_Project/Scenes/Cockpit_Fitting.unity";
        const float Dt = 1f / 72f;

        Scene _scene;
        bool _opened;
        Transform _rig;
        KeySwitch _switch;
        HangingKey _hook;
        XRGrabInteractable _key;
        XRSocketInteractor _keyhole;
        NearFarInteractor _hand;
        GameObject _mug;

        [SetUp]
        public void SetUp()
        {
            Assert.IsTrue(System.IO.File.Exists(ScenePath), "no " + ScenePath);
            _scene = SceneManager.GetSceneByPath(ScenePath);
            _opened = !_scene.isLoaded;
            if (_opened) _scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            GameObject fitting = _scene.GetRootGameObjects().FirstOrDefault(g => g.name == "Fitting");
            Assert.IsNotNull(fitting, "a root Fitting");

            Assert.AreNotEqual(_scene, SceneManager.GetActiveScene(), "the copy goes in the runner's scene, not the fitting");
            _rig = Object.Instantiate(fitting).transform;
            _hand = new GameObject("Hand").AddComponent<NearFarInteractor>();

            _switch = _rig.Find("Panels/Panel_Power/MASTER_KEY").GetComponent<KeySwitch>();
            _hook = _rig.Find("Panels/Panel_Breakers/KEY_CLIP").GetComponent<HangingKey>();
            _key = _hook.transform.Find("KitKeyHook/Key").GetComponent<XRGrabInteractable>();
            Assert.IsNotNull(_key, "the key on the hook is a grab item");
            _keyhole = (XRSocketInteractor)new SerializedObject(_switch).FindProperty("socket").objectReferenceValue;
            Assert.IsNotNull(_keyhole, "POWER's keyhole");
        }

        [TearDown]
        public void TearDown()
        {
            if (_rig != null) Object.DestroyImmediate(_rig.gameObject);
            if (_hand != null) Object.DestroyImmediate(_hand.gameObject);
            if (_mug != null) Object.DestroyImmediate(_mug);
            if (_opened) EditorSceneManager.CloseScene(_scene, true);
        }

        Transform Ring => _hook.transform.Find("KitKeyHook/Ring");
        Transform Tag => _hook.transform.Find("KitKeyHook/Tag");
        Vector3 RingPoint => Ring.TransformPoint(new SerializedObject(_hook).FindProperty("keyOnRing").vector3Value);
        // The ring's point opposite the key's (through its middle): its lowest when it hangs from the key.
        Vector3 LowPoint()
        {
            var so = new SerializedObject(_hook);
            Vector3 keyOn = so.FindProperty("keyOnRing").vector3Value;
            float middle = so.FindProperty("ringLength").floatValue;
            return Ring.TransformPoint(new Vector3(-keyOn.x, 2f * middle - keyOn.y, -keyOn.z));
        }

        float TipY => _key.GetComponent<MeshFilter>().sharedMesh.bounds.max.y;

        void Hang(float seconds)
        {
            for (float t = 0f; t < seconds; t += Dt) _hook.Tick(Dt);
        }

        void Turn(float angle)
        {
            _switch.Barrel.Drive(angle);
            _switch.Barrel.EndDrive();
        }

        void Grabbed() => _key.selectEntered.Invoke(new SelectEnterEventArgs { interactorObject = _hand, interactableObject = _key });
        void LetGo() => _key.selectExited.Invoke(new SelectExitEventArgs { interactorObject = _hand, interactableObject = _key });

        void AssertOnItsHook(string why)
        {
            Assert.IsTrue(_hook.KeyOnHook, why + ": hanging again");
            Assert.AreEqual(_hook.transform.Find("KitKeyHook"), _key.transform.parent, why + ": back under the hook");
            Assert.Less(Vector3.Distance(_key.transform.position, RingPoint), 0.0005f, why + ": on its ring");
            Assert.IsTrue(_key.GetComponent<Rigidbody>().isKinematic, why + ": still on the hook, not falling");
            Assert.AreEqual(KeyState.Out, _switch.State, why + ": not in the keyhole");
        }

        [Test]
        public void Key_StartsOnItsHook_NotInTheKeyhole()
        {
            var keys = _rig.GetComponentsInChildren<XRGrabInteractable>(true).Where(g => g.name == "Key").ToArray();
            Assert.AreEqual(1, keys.Length, "one key in the cockpit (the keyhole's fixed key gone)");
            Assert.AreSame(_key, new SerializedObject(_switch).FindProperty("key").objectReferenceValue, "POWER's keyhole takes the hook's key");
            var loose = _key.GetComponent<LooseItem>();
            Assert.IsNotNull(loose, "a loose item when dropped");
            Assert.AreEqual(_key.transform.parent, loose.Home, "its home is its hook");
            var cabin = new SerializedObject(loose).FindProperty("cockpit").objectReferenceValue as CockpitVolume;
            Assert.IsNotNull(cabin, "it knows the cabin");
            Assert.IsTrue(cabin.Contains(_key.transform.position), "the hook is inside the cabin");
            var filters = new SerializedObject(_key).FindProperty("m_StartingSelectFilters");
            var refs = Enumerable.Range(0, filters.arraySize).Select(i => filters.GetArrayElementAtIndex(i).objectReferenceValue).ToArray();
            Assert.Contains(_switch, refs, "the keyhole's rules filter the key");
            Assert.IsTrue(refs.Any(r => r is CockpitGrabFilter), "grabbed by hand, as every cockpit part");
            Hang(0.5f);
            AssertOnItsHook("at start");
            Assert.AreEqual(0, _switch.Barrel.Index, "the barrel at OFF");
        }

        [Test]
        public void Key_GrabbedOffTheHook_RingAndTagComeWithIt()
        {
            Hang(0.1f);
            Grabbed();
            Assert.IsFalse(_hook.KeyOnHook, "grabbed: off the hook");
            foreach (var carried in new[] { _hook.transform.position + _hook.transform.right * 0.3f, _hook.transform.position + Vector3.down * 0.4f })
            {
                Vector3 from = _key.transform.position;
                for (int f = 1; f <= 60; f++)   // carried at a hand's pace (a jump would start it again at rest)
                {
                    _key.transform.position = Vector3.Lerp(from, carried, f / 60f);
                    _hook.Tick(Dt);
                }

                Hang(1.5f);
                Assert.Less(Vector3.Distance(_key.transform.position, carried), 1e-5f, "the hand has the key, not the hook");
                Assert.Less(Vector3.Distance(RingPoint, _key.transform.position), 0.0005f, "the ring runs through the key's bow (owner, 2026-12-09: one group)");
                Assert.Less(Vector3.Distance(Tag.position, LowPoint()), 0.0005f, "the tag hangs on the ring, at its lowest point (opposite the key)");
                Assert.Less(Tag.position.y, _key.transform.position.y - 0.012f, "below the key by most of the ring's width, not up beside the bow");
                Assert.Less(Vector3.Angle(Tag.up, Physics.gravity), 15f, "the tag hangs down from it");
                Assert.Less(Vector3.Angle(-Ring.up, Physics.gravity), 25f, "the ring hangs down from the key");
            }
        }

        [Test]
        public void Key_SweptSideways_TheTagTrailsInTheStillCabin()
        {
            // Review 2026-12-11: the hand's own move went in as the cabin's air, so the tag was dragged along with it.
            Hang(0.1f);
            Grabbed();
            Hang(1.5f);
            Vector3 side = _hook.transform.right;
            Vector3 from = _key.transform.position;
            Vector3 centre = new SerializedObject(_hook).FindProperty("tagCentre").vector3Value;
            float trail = 0f;
            for (int f = 1; f <= 72; f++)   // a steady carry: half a metre in a second
            {
                _key.transform.position = from + side * (0.5f * f / 72f);
                _hook.Tick(Dt);
                if (f > 54) trail += Vector3.Dot(_key.transform.position - Tag.TransformPoint(centre), side) / 18f;
            }

            Assert.Greater(trail, 0.01f, "still leaning back behind the hand at the end, the air still (it hangs straight once the hand stops)");
        }

        [Test]
        public void Key_MovedAgainBeforeRender_RingAndTagStillOnIt()
        {
            // Review 2026-12-11: XRI moves a held key once more just before render, after the ring was posed.
            Hang(0.1f);
            Grabbed();
            Hang(1.5f);
            _key.transform.position += new Vector3(0.02f, -0.01f, 0.015f);
            _hook.FollowKey();
            Assert.Less(Vector3.Distance(RingPoint, _key.transform.position), 0.0005f, "the ring through the bow where it is now");
            Assert.Less(Vector3.Distance(Tag.position, LowPoint()), 0.0005f, "the tag on the ring");
        }

        // The tag's frame-to-frame jerk in the cockpit, at 72 fps, the cockpit walking (as the PURGE chain's test), the key
        // on its hook or carried in a still hand (owner, headset 2026-12-11: the tag jitters like the chain did).
        float TagJerk(bool carried, out float max)
        {
            Vector3 centre = new SerializedObject(_hook).FindProperty("tagCentre").vector3Value;
            Hang(0.1f);
            Vector3 held = _rig.InverseTransformPoint(_key.transform.position + Vector3.down * 0.1f);
            Quaternion heldTurn = Quaternion.Inverse(_rig.rotation) * _key.transform.rotation;
            if (carried) Grabbed();
            Vector3 start = _rig.position, a = Vector3.zero, b = Vector3.zero;
            float sum = 0f;
            int n = 0;
            max = 0f;
            for (int f = 0; f < 216 + 144; f++)
            {
                float t = f * Dt;
                _rig.position = start + _rig.forward * (2.5f * t) + Vector3.up * (0.03f * Mathf.Sin(t * 2f * Mathf.PI * 1.6f));
                if (carried) _key.transform.SetPositionAndRotation(_rig.TransformPoint(held), _rig.rotation * heldTurn);
                _hook.Tick(Dt);
                Vector3 p = _rig.InverseTransformPoint(Tag.TransformPoint(centre));
                if (f >= 144)
                {
                    float j = (p - 2f * a + b).magnitude;
                    sum += j;
                    max = Mathf.Max(max, j);
                    n++;
                }
                b = a;
                a = p;
            }

            return sum / n;
        }

        [Test]
        public void Tag_OnTheHook_CockpitWalking_RidesSmoothly()
        {
            float mean = TagJerk(false, out float max);
            Assert.Less(mean, 0.0005f, $"mean jerk {mean * 1000f:F2} mm, max {max * 1000f:F2} mm");
            Assert.Less(max, 0.002f, $"max jerk {max * 1000f:F2} mm");
        }

        [Test]
        public void Tag_Carried_CockpitWalking_RidesSmoothly()
        {
            float mean = TagJerk(true, out float max);
            Assert.Less(mean, 0.0005f, $"mean jerk {mean * 1000f:F2} mm, max {max * 1000f:F2} mm");
            Assert.Less(max, 0.002f, $"max jerk {max * 1000f:F2} mm");
        }

        // As the game runs it: the cockpit walks and jolts on each footfall late in the frame (MechGait), while the hand
        // (or the keyhole) puts the key where it holds it only just before render; so when the ring ticks, the key is
        // still where the cockpit was a frame ago (stale), unless fresh. The tag's jerk as drawn, in the cockpit.
        float CarriedJerk(bool stale, out float max)
        {
            Vector3 centre = new SerializedObject(_hook).FindProperty("tagCentre").vector3Value;
            Hang(0.1f);
            Vector3 held = _rig.InverseTransformPoint(_key.transform.position + Vector3.down * 0.1f);
            Quaternion heldTurn = Quaternion.Inverse(_rig.rotation) * _key.transform.rotation;
            Grabbed();
            Vector3 start = _rig.position, a = Vector3.zero, b = Vector3.zero;
            float sum = 0f;
            int n = 0;
            max = 0f;
            for (int f = 0; f < 360; f++)
            {
                float t = f * Dt, sinceStep = t % 0.6f;
                float jolt = 0.02f * Mathf.Exp(-sinceStep / 0.05f) * Mathf.Sin(sinceStep * 2f * Mathf.PI * 9f);   // a footfall's kick
                _rig.position = start + _rig.forward * (2.5f * t) + Vector3.up * (0.03f * Mathf.Sin(t * 2f * Mathf.PI * 1.6f) - jolt);
                if (!stale) _key.transform.SetPositionAndRotation(_rig.TransformPoint(held), _rig.rotation * heldTurn);
                _hook.Tick(Dt);
                _key.transform.SetPositionAndRotation(_rig.TransformPoint(held), _rig.rotation * heldTurn);   // XRI, before render
                _hook.FollowKey();
                Vector3 p = _rig.InverseTransformPoint(Tag.TransformPoint(centre));
                if (f >= 144)
                {
                    float j = (p - 2f * a + b).magnitude;
                    sum += j;
                    max = Mathf.Max(max, j);
                    n++;
                }
                b = a;
                a = p;
            }

            return sum / n;
        }

        [Test]
        public void Tag_Carried_KeyAFrameBehindTheCockpit_SwingsAsIfFresh()
        {
            // Owner, headset 2026-12-11: the tag jitters like the chain did.
            float fresh = CarriedJerk(false, out float freshMax);
            TearDown();
            SetUp();
            float stale = CarriedJerk(true, out float staleMax);
            Assert.Less(stale, fresh * 1.2f + 0.0001f, $"mean jerk {stale * 1000f:F2} mm a frame behind, {fresh * 1000f:F2} mm fresh");
            Assert.Less(staleMax, freshMax * 1.2f + 0.0003f, $"max jerk {staleMax * 1000f:F2} mm a frame behind, {freshMax * 1000f:F2} mm fresh");
        }

        [Test]
        public void Key_LetGoAtItsHook_HangsBackUp()
        {
            // Owner, headset 2026-12-11: "I can't hang the key back up."
            _key.GetComponent<LooseItem>().Init();   // its Awake (edit mode runs none)
            Hang(0.1f);
            Vector3 hook = _hook.transform.Find("KitKeyHook/Ring").position;
            Grabbed();
            _key.transform.position = hook + new Vector3(0.02f, -0.03f, 0.01f);
            Hang(0.1f);
            LetGo();
            Assert.IsTrue(_key.GetComponent<LooseItem>().IsLoose, "let go: loose, for a moment");
            Hang(0.1f);
            AssertOnItsHook("let go at its hook");
        }

        [Test]
        public void Key_LetGoAwayFromItsHook_StaysLoose()
        {
            _key.GetComponent<LooseItem>().Init();   // its Awake (edit mode runs none)
            Hang(0.1f);
            Grabbed();
            _key.transform.position = _hook.transform.position + new Vector3(0.2f, -0.3f, 0.1f);
            Hang(0.1f);
            LetGo();
            Hang(0.1f);
            Assert.IsFalse(_hook.KeyOnHook, "dropped away from the hook: loose (it goes home on its own later)");
        }

        [Test]
        public void Key_Dropped_RingAndTagLieOnTheFloor()
        {
            // Owner, headset 2026-12-11: dropped, it looked to sit on the tag (the tag hung down through the floor).
            _key.GetComponent<LooseItem>().Init();   // its Awake (edit mode runs none)
            Hang(0.1f);
            Grabbed();
            Vector3 at = _hook.transform.position + new Vector3(0.2f, -0.5f, 0.1f);
            _mug = GameObject.CreatePrimitive(PrimitiveType.Cube);   // the floor
            _mug.transform.localScale = new Vector3(1f, 0.02f, 1f);
            _mug.transform.position = at + Vector3.down * (0.008f + 0.01f);
            Physics.SyncTransforms();
            _key.transform.position = at;
            LetGo();
            _key.GetComponent<Rigidbody>().isKinematic = true;   // it lies where it fell (no physics steps here)
            Hang(1.5f);
            float floor = at.y - 0.008f;
            Vector3 centre = new SerializedObject(_hook).FindProperty("tagCentre").vector3Value;
            Assert.Greater(Tag.TransformPoint(centre).y, floor, "the tag on the floor, not through it");
            Assert.Greater(Ring.position.y + 0.001f, floor, "the ring too");
        }

        [Test]
        public void Key_CantStandOnItsEdge()
        {
            // Owner, headset 2026-12-11: dropped, it stood on its thin edge (a box rests on any face).
            var hull = _key.GetComponent<MeshCollider>();
            Assert.IsNotNull(hull, "a hull, not a box");
            Assert.IsTrue(hull.convex, "convex (a moving body)");
            Assert.IsNull(_key.GetComponent<BoxCollider>(), "the box gone");
            CollectionAssert.Contains(_key.colliders, hull, "the hands and the keyhole take it by its hull");
            var v = hull.sharedMesh.vertices;
            float wide = v.Max(p => Mathf.Abs(p.z)), thick = v.Max(p => Mathf.Abs(p.x));
            float edge = v.Where(p => Mathf.Abs(p.z) > wide - 0.0005f).Max(p => Mathf.Abs(p.x));
            Assert.Less(edge, 0.0003f, "its edges come to a ridge: on one it topples flat");
            Assert.Greater(thick, 0.002f, "flat faces to lie on");
        }

        [Test]
        public void Key_HeldByItsBow_BladeForward_SeatedAsBefore()
        {
            Transform grip = _key.attachTransform;
            Assert.IsNotNull(grip, "a grip point (owner, headset 2026-12-09: the key faced the wrong way in the hand)");
            Assert.AreEqual(_key.transform, grip.parent, "on the key");
            Assert.IsFalse(_key.useDynamicAttach, "the hand takes it by the grip, not as it hung");
            Assert.Less(Vector3.Angle(grip.forward, _key.transform.up), 1f, "the blade points along the hand's forward");
            Assert.Less(Vector3.Angle(grip.up, _key.transform.right), 1f, "its flat faces up, pinched between thumb and finger");
            Assert.Less(grip.localPosition.y, 0.008f, "held by the bow");
            var socket = (XRSocketInteractor)new SerializedObject(_switch).FindProperty("socket").objectReferenceValue;
            var seat = (Transform)new SerializedObject(_switch).FindProperty("seat").objectReferenceValue;
            Transform at = socket.attachTransform;
            Assert.AreEqual(seat, at.parent, "the socket's attach on the seat");
            // The socket puts the key's grip on its attach: the key's own pose is then the seat's, as KeySwitch holds it.
            Quaternion keyRot = at.rotation * Quaternion.Inverse(grip.localRotation);
            Vector3 keyPos = at.position - keyRot * Vector3.Scale(grip.localPosition, _key.transform.lossyScale);
            Assert.Less(Vector3.Distance(keyPos, seat.position), 0.0005f, "seated where it was");
            Assert.Less(Quaternion.Angle(keyRot, seat.rotation), 1f, "turned as it was");
        }

        [Test]
        public void Key_SeatedInTheKeyhole_TurnsOn()
        {
            IXRSelectFilter rules = _switch;
            var mug = new GameObject("Mug").AddComponent<XRGrabInteractable>();
            _mug = mug.gameObject;
            var filters = new SerializedObject(_keyhole).FindProperty("m_StartingSelectFilters");
            Assert.IsTrue(Enumerable.Range(0, filters.arraySize).Any(i => filters.GetArrayElementAtIndex(i).objectReferenceValue == _switch),
                "the keyhole runs the key's rules");
            Assert.IsTrue(rules.Process(_keyhole, _key), "the keyhole takes the key");
            Assert.IsFalse(rules.Process(_keyhole, mug), "and only the key");

            _hook.Release();
            Assert.IsTrue(_switch.Seat(), "in");
            _switch.Tick();
            Vector3 tip = _key.transform.TransformPoint(new Vector3(0f, TipY, 0f));
            Assert.Less(Vector3.Distance(tip, _keyhole.transform.position), 0.001f, "its tip in the keyhole");
            Vector3 outward = _switch.transform.up;
            Assert.Greater(Vector3.Dot(_key.transform.position - _keyhole.transform.position, outward), 0.02f, "its head out of the panel");
            Turn(90f);
            Assert.AreEqual(KeyState.On, _switch.State, "turned ON");
            _switch.Tick();
            Assert.Less(Vector3.Distance(_key.transform.TransformPoint(new Vector3(0f, TipY, 0f)), _keyhole.transform.position), 0.001f, "turning with the barrel");
        }

        [Test]
        public void Key_PulledOnlyAtOff()
        {
            _hook.Release();
            _switch.Seat();
            Turn(90f);
            Vector3 at = _switch.Barrel.transform.position, outward = _switch.transform.up * 0.05f;
            _switch.TrackPull(at, true);
            Assert.IsFalse(_switch.TrackPull(at + outward, false), "ON: locked in");
            Assert.AreEqual(KeyState.On, _switch.State);
            Turn(0f);
            _switch.TrackPull(at, true);
            Assert.IsTrue(_switch.TrackPull(at + outward, false), "OFF: it comes out");
            Assert.AreEqual(KeyState.Out, _switch.State);
        }

        [Test]
        public void Key_DroppedBelowTheFloor_ComesBackToItsHook()
        {
            var loose = _key.GetComponent<LooseItem>();
            loose.Init();
            Hang(0.1f);
            Grabbed();
            _key.transform.position = _rig.TransformPoint(new Vector3(0f, 2.5f, 0f));
            LetGo();
            Assert.IsTrue(loose.IsLoose, "dropped in the cabin: loose");
            Assert.IsFalse(_key.GetComponent<Rigidbody>().isKinematic, "falling");
            Assert.IsFalse(Physics.GetIgnoreLayerCollision(_key.gameObject.layer, LayerMask.NameToLayer("MechParts")), "the shell's floor stops it");
            loose.Tick(Dt);
            Assert.IsTrue(loose.IsLoose, "still in the cabin: it stays where it fell");

            _key.transform.position = _rig.TransformPoint(new Vector3(0f, 1.9f, 0f));   // below the floor (2.045)
            loose.Tick(Dt);
            AssertOnItsHook("through the floor");
        }

        [Test]
        public void ColdStart_KeyBackOnItsHook()
        {
            Hang(0.1f);
            Grabbed();
            _switch.Seat();
            Turn(90f);
            Assert.AreEqual(KeyState.On, _switch.State);
            _switch.ColdStart();
            Assert.AreEqual(0, _switch.Barrel.Index, "the barrel back at OFF");
            AssertOnItsHook("Cold Start");
        }
    }
}
