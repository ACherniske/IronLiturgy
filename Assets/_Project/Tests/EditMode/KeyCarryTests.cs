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
    /// is grabbed off it (the ring and the tag keep hanging), pushed into POWER's keyhole (which takes only it), turned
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
        public void Key_GrabbedOffTheHook_RingStaysHanging()
        {
            Hang(0.1f);
            Grabbed();
            Assert.IsFalse(_hook.KeyOnHook, "grabbed: off the hook");
            Vector3 carried = _hook.transform.position + _hook.transform.right * 0.3f;
            _key.transform.position = carried;
            Hang(1f);
            Assert.Less(Vector3.Distance(_key.transform.position, carried), 1e-5f, "the hook no longer moves the key");
            Assert.AreEqual(_hook.transform.Find("KitKeyHook"), Ring.parent, "the ring stays on the hook");
            Assert.Less(Vector3.Angle(Tag.up, Physics.gravity), 15f, "the tag still hangs");
            Assert.Less(Vector3.Angle(Ring.up, Physics.gravity), 25f, "and the ring");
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
