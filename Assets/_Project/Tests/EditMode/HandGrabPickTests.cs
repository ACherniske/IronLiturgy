using System.Collections.Generic;
using System.Linq;
using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// Deferred clean-up (owner 2026-12-09): breakers weren't precise enough to pick one, and the hand's pointer
    /// dot didn't match what got grabbed. XRI's near grab sorted by attach point (the controller's grip to each
    /// cap) and offered only the first, even one its own reach refused. <see cref="HandGrabPick"/> is each hand's
    /// target filter: what the hand can't grab goes, the rest by their nearest surface; and its dot sits on the
    /// one the hand would take (the ray, and its dot, are hidden while anything is that near).
    /// </summary>
    public class HandGrabPickTests
    {
        const string ScenePath = "Assets/_Project/Scenes/Cockpit_Fitting.unity";
        Scene _scene;
        bool _opened;
        Transform _rig;
        XRDirectInteractor _hand;
        HandGrabPick _pick;
        readonly List<GameObject> _made = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            _scene = SceneManager.GetSceneByPath(ScenePath);
            _opened = !_scene.isLoaded;
            if (_opened) _scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            GameObject fitting = _scene.GetRootGameObjects().First(g => g.name == "Fitting");
            _rig = Object.Instantiate(fitting).transform;
            _hand = new GameObject("Hand").AddComponent<XRDirectInteractor>();
            _pick = _hand.gameObject.AddComponent<HandGrabPick>();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var g in _made) if (g != null) Object.DestroyImmediate(g);
            if (_rig != null) Object.DestroyImmediate(_rig.gameObject);
            if (_hand != null) Object.DestroyImmediate(_hand.gameObject);
            if (_opened) EditorSceneManager.CloseScene(_scene, true);
        }

        static float Surface(Vector3 at, IXRInteractable target) =>
            target.colliders.Where(c => c != null && c.enabled).Min(c => Vector3.Distance(at, c.ClosestPoint(at)));

        List<IXRInteractable> Pick(params IXRInteractable[] targets)
        {
            var results = new List<IXRInteractable>();
            _pick.Process(_hand, targets.ToList(), results);
            return results;
        }

        (CircuitBreaker a, CircuitBreaker b) Neighbours()
        {
            var breakers = _rig.Find("Panels/Panel_Breakers").GetComponentsInChildren<CircuitBreaker>(true);
            Assert.Greater(breakers.Length, 4, "BREAKERS' rows");
            var a = breakers[breakers.Length / 2];
            var b = breakers.Where(x => x != a).OrderBy(x => Vector3.Distance(x.transform.position, a.transform.position)).First();
            return (a, b);
        }

        [Test]
        public void Breakers_TheNearestSurfaceFirst_WhateverOrderXriGaveThem()
        {
            var (a, b) = Neighbours();
            Vector3 between = Vector3.Lerp(a.transform.position, b.transform.position, 0.45f) + a.transform.up * 0.01f;
            _hand.transform.position = between;
            Assert.Less(Surface(between, a), Surface(between, b), "set-up: nearer A's surface");
            Assert.AreSame(a, Pick(b, a)[0], "A first");
            Assert.AreSame(a, Pick(a, b)[0], "A first either way");
            _hand.transform.position = Vector3.Lerp(a.transform.position, b.transform.position, 0.55f) + a.transform.up * 0.01f;
            Assert.AreSame(b, Pick(a, b)[0], "past halfway, B");
        }

        [Test]
        public void WhatTheHandCantGrab_IsNotOffered()
        {
            var near = Item("Near", new Vector3(0f, 0f, 0.05f), 0.01f);    // a control whose reach is 1 cm, 5 cm off
            var loose = Item("Loose", new Vector3(0f, 0f, 0.06f), -1f);   // no cockpit filter: a loose item
            var results = Pick(near, loose);
            Assert.IsFalse(results.Contains(near), "out of its reach: not offered (XRI offered it, then refused the grab)");
            Assert.AreSame(loose, results[0], "the next one is");
            _hand.transform.position = new Vector3(0f, 0f, 0.045f);
            Assert.AreSame(near, Pick(loose, near)[0], "in reach: offered first");
        }

        [Test]
        public void AnyFilterThatRefuses_KeepsItOut()
        {
            // Review 2026-12-11: the chair's StickGate (BATT off) refused a stick the pick still put first.
            var gated = Item("Gated", new Vector3(0f, 0f, 0.02f), -1f);
            gated.gameObject.AddComponent<RefuseAll>();
            gated.startingSelectFilters.Add(gated.GetComponent<RefuseAll>());
            var next = Item("Next", new Vector3(0f, 0f, 0.04f), -1f);
            var results = Pick(gated, next);
            Assert.IsFalse(results.Contains(gated), "refused by its own gate: not offered");
            Assert.AreSame(next, results[0], "the next one is");
        }

        [Test]
        public void FarPass_OnlyTheRaysFirstHit_NeverWhatsBehindIt()
        {
            // Review 2026-12-11: with a target filter XRI no longer stops the ray at its first hit.
            var first = Item("First", new Vector3(0f, 0f, 0.3f), -1f);
            var behind = Item("Behind", new Vector3(0f, 0f, 0.5f), -1f);
            var results = Pick(first, behind);
            Assert.AreEqual(1, results.Count, "one: the ray's first hit");
            Assert.AreSame(first, results[0]);
            var control = Item("Control", new Vector3(0f, 0f, 0.3f), 0f);   // a cockpit control, out of the hand's reach
            Assert.IsEmpty(Pick(control, behind), "a refused first hit stops the ray: nothing through it");
        }

        sealed class RefuseAll : MonoBehaviour, UnityEngine.XR.Interaction.Toolkit.Filtering.IXRSelectFilter
        {
            public bool canProcess => true;
            public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable) => false;
        }

        [Test]
        public void TheDot_OnWhatTheHandWouldTake_OnlyWhileItsThatNear()
        {
            var (a, b) = Neighbours();
            Vector3 at = Vector3.Lerp(a.transform.position, b.transform.position, 0.3f) + a.transform.up * 0.012f;
            _hand.transform.position = at;
            Pick(b, a);
            _pick.Refresh();
            Transform dot = _pick.Dot;
            Assert.IsNotNull(dot, "a dot");
            Assert.IsTrue(dot.gameObject.activeSelf, "shown");
            Vector3 onA = a.colliders.Where(c => c.enabled).Select(c => c.ClosestPoint(at)).OrderBy(p => Vector3.Distance(p, at)).First();
            Assert.Less(Vector3.Distance(dot.position, onA), 0.0005f, "on A where the hand is nearest it");
            Assert.Less(dot.lossyScale.x, 0.008f, "a dot, not a ball");
            Assert.IsNull(dot.GetComponent<Collider>(), "nothing to bump");
            _hand.transform.position += Vector3.right * 0.01f;   // XRI's last pose update, just before render (review 2026-12-11)
            _pick.Hold();
            Assert.Less(Vector3.Distance(dot.position, onA), 0.0005f, "still on the control, not carried off it by the hand");
            _pick.Refresh();
            Assert.IsFalse(dot.gameObject.activeSelf, "nothing near this frame: gone (the ray shows again)");
        }

        [Test]
        public void TheDot_OnlyOnABreaker()
        {
            // Owner, headset 2026-12-11: the dot sometimes sat on the wrong spot and misled; it only helps on the BREAKERS
            // panel, where the caps stand close together.
            var near = Item("Toggle", new Vector3(0f, 0f, 0.02f), -1f);
            _hand.transform.position = Vector3.zero;
            Pick(near);
            _pick.Refresh();
            Assert.IsTrue(_pick.Dot == null || !_pick.Dot.gameObject.activeSelf, "no dot on anything but a breaker");
        }

        [Test]
        public void TheCockpit_GivesEveryHandItsPick()
        {
            var hands = _rig.GetComponent<CockpitHands>();
            Assert.IsNotNull(hands, "on the cockpit's root (so the mech carries it)");
            Assert.IsNotNull(new SerializedObject(hands).FindProperty("dotMaterial").objectReferenceValue, "the dot's material");
            var nearFar = new GameObject("NearFar").AddComponent<NearFarInteractor>();
            _made.Add(nearFar.gameObject);
            hands.Install(nearFar);
            hands.Install(nearFar);
            Assert.AreEqual(1, nearFar.GetComponents<HandGrabPick>().Length, "once");
            Assert.AreSame(nearFar.GetComponent<HandGrabPick>(), nearFar.targetFilter as HandGrabPick, "its target filter");
        }

        XRSimpleInteractable Item(string name, Vector3 at, float reach)
        {
            var go = new GameObject(name);
            _made.Add(go);
            go.transform.position = at;
            var box = go.AddComponent<BoxCollider>();
            box.size = Vector3.one * 0.01f;
            var item = go.AddComponent<XRSimpleInteractable>();
            item.colliders.Add(box);   // as its Awake would
            if (reach >= 0f)
            {
                var filter = go.AddComponent<CockpitGrabFilter>();
                var so = new SerializedObject(filter);
                so.FindProperty("reach").floatValue = reach;
                so.ApplyModifiedPropertiesWithoutUndo();
                item.startingSelectFilters.Add(filter);
            }

            return item;
        }
    }
}
