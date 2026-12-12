using System.Linq;
using IronLiturgy.Core;
using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// Cockpit finish plan, Task 7, in the fitting: the three-way switches start where the layout says, ANN LT's TEST
    /// reaches every needle in the mech, LEGS' cutoff gates sit into the console, and the key: let go, its ring and
    /// tag go where it goes; seated, its blade points into the lock. Runs on a copy of the fitting (never saved).
    /// </summary>
    public class KeyGroupTests
    {
        const string ScenePath = "Assets/_Project/Scenes/Cockpit_Fitting.unity";
        const string MechPath = "Assets/_Project/Prefabs/Mech.prefab";
        const float Dt = 1f / 72f;
        Scene _scene;
        bool _opened;
        Transform _rig;

        [SetUp]
        public void SetUp()
        {
            _scene = SceneManager.GetSceneByPath(ScenePath);
            _opened = !_scene.isLoaded;
            if (_opened) _scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            GameObject fitting = _scene.GetRootGameObjects().First(g => g.name == "Fitting");
            _rig = Object.Instantiate(fitting).transform;
        }

        [TearDown]
        public void TearDown()
        {
            if (_rig != null) Object.DestroyImmediate(_rig.gameObject);
            if (_opened) EditorSceneManager.CloseScene(_scene, true);
        }

        [Test]
        public void Toggle3s_StartWhereTheLayoutSays()
        {
            foreach (PanelZone z in CockpitLayout.Zones)
                foreach (PanelControl c in z.Controls.Where(c => c.Kit == KitKind.Toggle3))
                {
                    var sw = _rig.Find("Panels/Panel_" + z.Id + "/" + c.Id)?.GetComponentInChildren<ThreeWaySwitch>(true);
                    Assert.IsNotNull(sw, c.Id + " in the fitting");
                    var start = new SerializedObject(sw).FindProperty("start");
                    Assert.AreEqual(c.Start, start.enumValueIndex, $"{c.Id} starts at {c.Positions[c.Start]}");
                }
        }

        [Test]
        public void AnnLt_Test_SweepsEveryNeedleInTheMech()
        {
            // It may pass already (overhead panels look gate 2): pinned here in the built mech.
            GameObject mech = PrefabUtility.LoadPrefabContents(MechPath);
            try
            {
                var tests = mech.GetComponentsInChildren<LampTest>(true);
                Assert.AreEqual(1, tests.Length, "one lamp test in the mech");
                var scope = new SerializedObject(tests[0]).FindProperty("scope").objectReferenceValue as Transform;
                Assert.IsNotNull(scope, "it covers a part of the mech");
                var everyNeedle = mech.GetComponentsInChildren<NeedleGauge>(true);
                Assert.IsNotEmpty(everyNeedle, "needles in the mech");
                foreach (NeedleGauge g in everyNeedle)
                    Assert.IsTrue(g.transform.IsChildOf(scope), g.name + " swept by TEST");
            }
            finally { PrefabUtility.UnloadPrefabContents(mech); }
        }

        [Test]
        public void CutoffGates_BelowConsoleSurface()
        {
            Transform legs = _rig.Find("Panels/Panel_Legs");
            float face = PlateFace(legs);
            foreach (string id in new[] { "CUTOFF_IDLE_L", "CUTOFF_IDLE_R" })
            {
                Transform gate = legs.Find(id).GetComponentsInChildren<MeshFilter>(true).First(f => f.name == "Base").transform;
                float top = gate.GetComponent<MeshFilter>().sharedMesh.vertices.Max(v => legs.InverseTransformPoint(gate.TransformPoint(v)).y);
                Assert.LessOrEqual(top, face + 0.002f, $"{id}'s gate {1000f * (top - face):F1} mm above the console");
            }
        }

        // The plate's face: the height most of its top vertices share (its screws stand above it).
        static float PlateFace(Transform panel)
        {
            var ys = panel.Find("Plate").GetComponentsInChildren<MeshFilter>(true)
                .SelectMany(f => f.sharedMesh.vertices.Select(v => panel.InverseTransformPoint(f.transform.TransformPoint(v)).y)).ToArray();
            float top = ys.Max();
            return ys.Where(y => y > top - 0.010f).GroupBy(y => Mathf.Round(y * 2000f)).OrderByDescending(g => g.Count()).First().Key / 2000f;
        }

        [Test]
        public void KeyReleased_RingAndTagFollow()
        {
            var hook = _rig.Find("Panels/Panel_Breakers/KEY_CLIP").GetComponent<HangingKey>();
            var key = hook.transform.Find("KitKeyHook/Key").GetComponent<XRGrabInteractable>();
            Transform ring = hook.transform.Find("KitKeyHook/Ring"), tag = hook.transform.Find("KitKeyHook/Tag");
            var hand = new GameObject("Hand").AddComponent<NearFarInteractor>();
            try
            {
                key.GetComponent<LooseItem>().Init();
                for (float t = 0f; t < 0.1f; t += Dt) hook.Tick(Dt);
                key.selectEntered.Invoke(new SelectEnterEventArgs { interactorObject = hand, interactableObject = key });
                key.transform.position = hook.transform.position + new Vector3(0.15f, -0.25f, 0.10f);   // away from its hook
                for (float t = 0f; t < 0.1f; t += Dt) hook.Tick(Dt);
                key.selectExited.Invoke(new SelectExitEventArgs { interactorObject = hand, interactableObject = key });
                Assert.IsFalse(hook.KeyOnHook, "let go away from its hook: loose");

                Vector3 from = key.transform.position, to = from + new Vector3(0.3f, 0f, 0f);   // it slides 0.3 m
                for (int f = 1; f <= 30; f++)
                {
                    key.transform.position = Vector3.Lerp(from, to, f / 30f);
                    hook.Tick(Dt);
                }
                for (float t = 0f; t < 1f; t += Dt) hook.Tick(Dt);
                var so = new SerializedObject(hook);
                float ringReach = so.FindProperty("ringReach").floatValue;
                Assert.Less(Vector3.Distance(ring.position, key.transform.position), ringReach + 0.005f, "the ring stays on the key");
                Assert.Less(Vector3.Distance(tag.position, key.transform.position), 2f * ringReach + 0.005f, "the tag stays on the ring");
            }
            finally { Object.DestroyImmediate(hand.gameObject); }
        }

        [Test]
        public void KeySeated_TeethIntoTheLock()
        {
            var sw = _rig.Find("Panels/Panel_Power/MASTER_KEY").GetComponent<KeySwitch>();
            var seat = (Transform)new SerializedObject(sw).FindProperty("seat").objectReferenceValue;
            Transform panel = _rig.Find("Panels/Panel_Power");
            // The key's +Y runs from its bow down its blade (HangingKey): seated, the seat's pose is the key's.
            Assert.Less(Vector3.Angle(seat.up, -panel.up), 5f, "the blade points into the panel");
        }
    }
}
