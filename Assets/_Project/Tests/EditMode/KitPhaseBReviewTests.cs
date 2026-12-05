using System.Reflection;
using IronLiturgy.Core;
using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The Phase B review of the control kit (Tasks 8-10): one test per finding fixed, and the
    /// mutation gaps it found closed.
    /// </summary>
    public class KitPhaseBReviewTests
    {
        const BindingFlags F = BindingFlags.NonPublic | BindingFlags.Instance;
        const float Dt = 1f / 72f;

        // ---- the pulls: one hand, slide axis, latch fires (findings 1, 3, 6) --------------------

        GameObject _root;
        PullHandle _pull;
        Transform _handle;
        NearFarInteractor _a, _b;

        void MakePull(bool oneHand, bool latching)
        {
            _root = new GameObject("PullTest");
            _root.transform.position = new Vector3(0.2f, 1.2f, 0.3f);
            Transform mount = new GameObject("Mount").transform;
            mount.SetParent(_root.transform, false);
            mount.localRotation = Quaternion.Euler(0f, 0f, 180f);   // as the T-handle: the model upside down
            _handle = new GameObject("Handle").transform;
            _handle.SetParent(mount, false);
            _pull = _root.AddComponent<PullHandle>();
            void Field(string n, object v) => typeof(PullHandle).GetField(n, F).SetValue(_pull, v);
            Field("handle", _handle);
            Field("maxTravel", 0.035f);
            Field("returnSpeed", 0.3f);
            Field("fireAt", 0.85f);
            Field("latching", latching);
            Field("latchAt", 0.8f);
            Field("oneHand", oneHand);
            _pull.ResetPull();
            _a = new GameObject("HandA").AddComponent<NearFarInteractor>();
            _b = new GameObject("HandB").AddComponent<NearFarInteractor>();
            _a.transform.position = _b.transform.position = _root.transform.position;
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null) Object.DestroyImmediate(_root);
            if (_a != null) Object.DestroyImmediate(_a.gameObject);
            if (_b != null) Object.DestroyImmediate(_b.gameObject);
        }

        void Grab(NearFarInteractor hand)
        {
            var args = new SelectEnterEventArgs { interactorObject = hand, interactableObject = _pull };
            ((IXRSelectInteractable)_pull).OnSelectEntering(args);
            ((IXRSelectInteractable)_pull).OnSelectEntered(args);
        }

        void LetGo(NearFarInteractor hand)
        {
            var args = new SelectExitEventArgs { interactorObject = hand, interactableObject = _pull };
            ((IXRSelectInteractable)_pull).OnSelectExiting(args);
            ((IXRSelectInteractable)_pull).OnSelectExited(args);
        }

        [Test]
        public void PullHandle_OneHand_NotSelectableByTheOtherHand()
        {
            MakePull(oneHand: true, latching: false);
            Grab(_a);
            Assert.IsTrue(_pull.IsSelectableBy((IXRSelectInteractor)_a), "the holder keeps it");
            Assert.IsFalse(_pull.IsSelectableBy((IXRSelectInteractor)_b), "the other hand can't take it over");
        }

        [Test]
        public void PullHandle_NotOneHand_HandsOver()
        {
            MakePull(oneHand: false, latching: false);
            Grab(_a);
            Assert.IsTrue(_pull.IsSelectableBy((IXRSelectInteractor)_b), "the cockpit's pulls still pass hand to hand");
        }

        [Test]
        public void PullHandle_UnderATurnedMount_SlidesDownItsOwnAxis()
        {
            MakePull(oneHand: true, latching: false);
            Vector3 rest = _handle.position;
            Grab(_a);
            _a.transform.position += Vector3.down * 0.02f;
            _pull.Step(Dt);
            Assert.AreEqual(0.02f, _pull.Travel, 1e-4f);
            Assert.That(Vector3.Distance(_handle.position, rest + Vector3.down * 0.02f), Is.LessThan(1e-4f),
                "the handle comes 2 cm down the pull's own -Y, not the turned mount's");
        }

        [Test]
        public void PullHandle_LatchedShortOfFire_StillFires()
        {
            MakePull(oneHand: true, latching: true);
            int fired = 0;
            _pull.onPulled.AddListener(() => fired++);
            Grab(_a);
            _a.transform.position += Vector3.down * (0.82f * 0.035f);   // past the latch (0.8), short of fire (0.85)
            _pull.Step(Dt);
            Assert.AreEqual(0, fired, "not yet at fire");
            LetGo(_a);
            for (int i = 0; i < 30; i++) _pull.Step(Dt);
            Assert.IsTrue(_pull.IsLatched, "it latched out");
            Assert.AreEqual(1, fired, "a latched handle has been pulled: it fires once");
        }

        // ---- the chain: paused, re-grabbed (findings 2, 6) --------------------------------------

        ChainPull MakeChain(out Transform handle)
        {
            _root = new GameObject("ChainTest");
            var links = new Transform[3];
            for (int i = 0; i < 3; i++)
            {
                links[i] = new GameObject("Link_" + i).transform;
                links[i].SetParent(_root.transform, false);
                links[i].localPosition = new Vector3(0f, -0.012f * i, 0f);
            }

            handle = new GameObject("Handle").transform;
            handle.SetParent(_root.transform, false);
            handle.localPosition = new Vector3(0f, -0.036f, 0f);
            var chain = _root.AddComponent<ChainPull>();
            chain.Bind(null, links, handle, new Vector3(0f, 0.005f, 0f));
            return chain;
        }

        // A hand knocks it at 2 m/s.
        void Swing(ChainPull chain)
        {
            for (int i = 0; i <= 4; i++)
            {
                chain.HandAt(0, _root.transform.TransformPoint(new Vector3(-0.06f + 0.03f * i, -0.02f, 0f)));
                chain.Tick(Dt, false, 0.015f);
            }

            for (int i = 0; i < 8; i++) chain.Tick(Dt, false, 0.015f);
            Assert.That(Mathf.Abs(chain.Swing), Is.GreaterThan(0.05f), "swinging");
        }

        [Test]
        public void Chain_Paused_KeepsTheHandleOnTheChain()
        {
            ChainPull chain = MakeChain(out Transform handle);
            Swing(chain);
            Vector3 swung = handle.localPosition;
            handle.localPosition = new Vector3(0f, -0.036f, 0f);   // the pull handle poses it each frame, paused or not
            chain.Tick(0f, false, 0.015f);
            Assert.That(Vector3.Distance(handle.localPosition, swung), Is.LessThan(1e-6f), "paused: the handle stays where the swing has it");
        }

        [Test]
        public void Chain_GrabMidSwing_LetGoStill_NoSwing()
        {
            ChainPull chain = MakeChain(out _);
            Swing(chain);
            for (int i = 0; i < 5; i++) chain.Tick(Dt, true, 0.015f);   // caught, held still
            for (int i = 0; i < 20; i++) chain.Tick(Dt, false, 0.015f);
            Assert.AreEqual(0f, chain.Swing, 1e-5f, "a still let-go starts no swing, and the old one is gone");
        }

        // ---- the lever: return hysteresis, a bad hand position (findings 5, 6) ------------------

        [Test]
        public void Gated_IdleJustUnderItsEdge_StaysIdle()
        {
            var rule = new GatedDetents(new[] { 0f, 0.3f });
            rule.Update(0.6f, true);
            Assert.AreEqual(1, rule.Current);
            rule.Update(0.28f, false);
            Assert.AreEqual(1, rule.Current, "0.28 is inside the hysteresis below IDLE: still IDLE");
            rule.Update(0.26f, false);
            Assert.AreEqual(0, rule.Current, "past it: CUTOFF");
        }

        [Test]
        public void KitLever_NaNHand_Ignored()
        {
            _root = new GameObject("LeverTest");
            Transform lever = new GameObject("Lever").transform;
            lever.SetParent(_root.transform, false);
            lever.localPosition = new Vector3(0f, 0.005f, 0f);
            var kit = _root.AddComponent<KitLever>();
            kit.Bind(lever, 30f, 0f);
            Vector3 knob = _root.transform.TransformPoint(new Vector3(0f, 0.005f, 0f) + Quaternion.Euler(30f, 0f, 0f) * new Vector3(0f, 0.065f, 0f));
            Assert.IsTrue(kit.BeginGrab(Hand.Right, knob));
            kit.Drag(Hand.Right, new Vector3(float.NaN, 0f, 0f));
            kit.EndGrab(Hand.Right);
            for (int i = 0; i < 10; i++) kit.Tick(Dt);
            Assert.IsFalse(float.IsNaN(kit.Normalized), "a lost hand position doesn't poison the lever");
            Assert.AreEqual(0f, kit.Normalized, 1e-4f);
            Assert.IsTrue(kit.BeginGrab(Hand.Right, knob), "and it can be taken again");
        }

        [Test]
        public void PullSlide_NaNHand_Ignored()
        {
            var slide = new PullSlide(0.1f, 0.5f);
            slide.BeginGrab(0f);
            slide.Drag(-0.02f);
            slide.Drag(float.NaN);
            Assert.AreEqual(0.02f, slide.Travel, 1e-6f);
        }

        // ---- the gauge (minor) ------------------------------------------------------------------

        [Test]
        public void Gauge_TargetSetBeforeItStarts_Kept()
        {
            _root = new GameObject("GaugeTest");
            var gauge = _root.AddComponent<NeedleGauge>();
            gauge.Target = 0.7f;
            var needle = new GameObject("Needle").transform;
            needle.SetParent(_root.transform, false);
            gauge.Bind(needle, null, 240f, 0.8f);
            Assert.AreEqual(0.7f, gauge.Target, 1e-6f, "a reading set before Awake isn't reset to the start reading");
        }
    }
}
