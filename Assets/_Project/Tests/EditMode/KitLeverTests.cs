using IronLiturgy.Core;
using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// K8, the throttle-style lever with a lift-over gate (plan 2026-11-29 control kit, Task 8): the
    /// gate rule, then the lever component through its grab seam. Bands CUTOFF [0, 0.3) and IDLE
    /// [0.3, 1]; the gate at 0.15, between the CUTOFF rest (0) and IDLE (0.3).
    /// </summary>
    public class KitLeverTests
    {
        static GatedDetents Gate() => new GatedDetents(new[] { 0f, 0.3f });

        // ---- the rule --------------------------------------------------------------------------

        [Test]
        public void Gated_CannotLeaveCutoff_WithoutLift()
        {
            var g = Gate();
            Assert.AreEqual(0, g.Current, "starts at CUTOFF");
            Assert.AreEqual(0.15f, g.Clamp(0.6f, false), 1e-5f, "stopped at the gate");
            Assert.AreEqual(0.10f, g.Clamp(0.10f, false), 1e-5f, "free short of it");
            Assert.IsFalse(g.Update(0.6f, false));
            Assert.AreEqual(0, g.Current, "still CUTOFF");
            Assert.IsFalse(g.Update(1f, false));
            Assert.AreEqual(0, g.Current);
        }

        [Test]
        public void Gated_LiftAndPush_GoesToIdle()
        {
            var g = Gate();
            Assert.AreEqual(0.6f, g.Clamp(0.6f, true), 1e-5f, "lifted: over the gate");
            Assert.IsFalse(g.Update(0.31f, true), "not past the edge by the hysteresis yet");
            Assert.IsTrue(g.Update(0.6f, true));
            Assert.AreEqual(1, g.Current, "IDLE");
            Assert.IsFalse(g.Update(0.6f, true), "once");
        }

        [Test]
        public void Gated_PastTheGate_TheLiftCanDrop()
        {
            // Lifted over the gate and let the lift drop on the far side: the gate is behind it.
            var g = Gate();
            g.Update(0.2f, true);
            Assert.AreEqual(0, g.Current, "past the gate, still in CUTOFF's band");
            Assert.AreEqual(0.5f, g.Clamp(0.5f, false), 1e-5f);
            Assert.IsTrue(g.Update(0.5f, false));
            Assert.AreEqual(1, g.Current);
        }

        [Test]
        public void Gated_BackToCutoff_NeedsNoLift()
        {
            var g = Gate();
            g.Update(0.6f, true);
            Assert.AreEqual(0.05f, g.Clamp(0.05f, false), 1e-5f, "nothing stops it coming back");
            Assert.IsTrue(g.Update(0.05f, false));
            Assert.AreEqual(0, g.Current, "CUTOFF");
            Assert.AreEqual(0.15f, g.Clamp(0.6f, false), 1e-5f, "and the gate is shut again behind it");
        }

        [Test]
        public void Gated_ReleaseBetween_SettlesNearest()
        {
            var g = Gate();
            Assert.AreEqual(0f, g.Release(0.1f), 1e-5f, "short of the gate: back to the CUTOFF rest");
            Assert.AreEqual(0, g.Current);

            g.Update(0.22f, true);
            Assert.AreEqual(0, g.Current, "over the gate, not yet IDLE");
            Assert.AreEqual(0.3f, g.Release(0.22f), 1e-5f, "over the gate: on into IDLE");
            Assert.AreEqual(1, g.Current, "and reports IDLE at once");

            Assert.AreEqual(0.7f, g.Release(0.7f), 1e-5f, "in IDLE's travel it stays where it is");
            Assert.AreEqual(1, g.Current);
            Assert.AreEqual(0.6f, g.Clamp(0.6f, false), 1e-5f, "settled in IDLE, the gate is behind it");
        }

        [Test]
        public void Gated_BadSettings_Throw()
        {
            Assert.Throws<System.ArgumentException>(() => new GatedDetents(new[] { 0f }));
            Assert.Throws<System.ArgumentException>(() => new GatedDetents(new[] { 0.1f, 0.3f }));
            Assert.Throws<System.ArgumentException>(() => new GatedDetents(new[] { 0f, 0.3f, 0.2f }));
            Assert.Throws<System.ArgumentException>(() => new GatedDetents(new[] { 0f, 0.3f }, gatedBand: 2));
            Assert.Throws<System.ArgumentException>(() => new GatedDetents(new[] { 0f, 0.3f }, gateEdge: 0.35f));
            Assert.Throws<System.ArgumentException>(() => new GatedDetents(new[] { 0f, 0.3f }, hysteresis: 0.2f));
        }

        // ---- the lever -------------------------------------------------------------------------

        GameObject _root;
        Transform _lever;
        KitLever _kit;
        int _changes;
        int _last;
        const float Reach = 0.065f;   // pivot to knob
        static readonly Vector3 Pivot = new Vector3(0f, 0.005f, 0f);

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("LeverTest");
            _root.transform.localPosition = new Vector3(0.2f, 1f, 0.3f);
            _root.transform.localRotation = Quaternion.Euler(-30f, 180f, 0f);   // on a tilted panel
            _lever = new GameObject("Lever").transform;
            _lever.SetParent(_root.transform, false);
            _lever.localPosition = Pivot;
            _kit = _root.AddComponent<KitLever>();
            _kit.Bind(_lever, 30f, 0f);
            _changes = 0;
            _kit.BandChanged += b => { _changes++; _last = b; };
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_root);

        // A hand point at normalized position n of the swing, radius r from the pivot, in the world.
        // Forward (n = 1) is up the panel: the lever's rest -Z.
        Vector3 At(float n, float r = Reach)
        {
            float a = Mathf.Lerp(-30f, 30f, n) * Mathf.Deg2Rad;
            Vector3 local = new Vector3(0f, Mathf.Cos(a), -Mathf.Sin(a)) * r;
            return _lever.parent.TransformPoint(Pivot + local);   // from the pivot (the lever itself rises with a lift)
        }

        // Where the lever's top points, as a normalized position.
        float TopAt()
        {
            Vector3 up = _lever.parent.InverseTransformDirection(_lever.up);
            float a = Mathf.Atan2(-up.z, up.y) * Mathf.Rad2Deg;
            return Mathf.InverseLerp(-30f, 30f, a);
        }

        [Test]
        public void KitLever_HandLift_OpensTheGate()
        {
            Assert.AreEqual(0, _kit.Band, "CUTOFF");
            Assert.AreEqual(0f, TopAt(), 1e-3f, "posed at the CUTOFF rest, toward the pilot");
            Assert.IsTrue(_kit.BeginGrab(Hand.Right, At(0f)));
            _kit.Drag(Hand.Right, At(0.6f));
            Assert.AreEqual(0, _kit.Band, "not lifted: the gate holds it");
            Assert.AreEqual(0.15f, _kit.Normalized, 1e-3f);
            Assert.AreEqual(0.15f, TopAt(), 1e-3f, "the lever stands at the gate");
            _kit.Drag(Hand.Right, At(0.6f, Reach + 0.010f));
            Assert.AreEqual(0, _kit.Band, "a 1 cm lift isn't enough");
            _kit.Drag(Hand.Right, At(0.6f, Reach + 0.016f));
            Assert.AreEqual(1, _kit.Band, "lifted 1.6 cm: over the gate into IDLE");
            Assert.AreEqual(0.6f, _kit.Normalized, 1e-3f, "and up to the hand");
            Assert.AreEqual(0.004f, Vector3.Distance(_lever.localPosition, Pivot), 1e-4f, "the lever rises with the lift (its pawl clears the gate tooth)");
            Assert.AreEqual(1, _changes);
            Assert.AreEqual(1, _last);
        }

        [Test]
        public void KitLever_ScaledUp_LiftIsInWorldMetres()
        {
            // The showcase's levers are kit parts at 2x (owner, headset 2026-12-04: the lever felt small).
            // liftToOpen is the hand's lift in world metres, whatever the part's scale; liftShown is the
            // model's own (its pawl must clear its gate tooth at any size).
            _root.transform.localScale = Vector3.one * 2f;
            Assert.IsTrue(_kit.BeginGrab(Hand.Right, At(0f)));
            _kit.Drag(Hand.Right, At(0.6f, Reach + 0.010f / 2f));
            Assert.AreEqual(0, _kit.Band, "a 1 cm lift isn't enough, at any size");
            _kit.Drag(Hand.Right, At(0.6f, Reach + 0.016f / 2f));
            Assert.AreEqual(1, _kit.Band, "lifted 1.6 cm in the world: over the gate");
            Assert.AreEqual(0.004f, Vector3.Distance(_lever.localPosition, Pivot), 1e-4f, "and it rises the model's 4 mm (8 in the world): its pawl clears the tooth");
        }

        [Test]
        public void KitLever_BackToCutoffUnlifted_ThePawlRidesOverTheTooth()
        {
            // Owner, headset 2026-12-04: pulled back unlifted, the lever went through the gate tooth. Back
            // to CUTOFF needs no lift (the rule), so the pawl rides up over the tooth (between the gate and
            // IDLE) and drops behind it.
            _kit.BeginGrab(Hand.Right, At(0f));
            _kit.Drag(Hand.Right, At(0.6f, Reach + 0.02f));
            _kit.Drag(Hand.Right, At(0.6f));                    // past the gate, the lift let go
            Assert.AreEqual(0f, Vector3.Distance(_lever.localPosition, Pivot), 1e-5f, "past the tooth: down");
            _kit.Drag(Hand.Right, At(0.30f));
            Assert.AreEqual(0f, Vector3.Distance(_lever.localPosition, Pivot), 1e-5f, "at IDLE, just past the tooth's front: down");
            _kit.Drag(Hand.Right, At(0.225f));
            Assert.AreEqual(0.004f, Vector3.Distance(_lever.localPosition, Pivot), 1e-4f, "on the tooth: up over it");
            _kit.Drag(Hand.Right, At(0.15f));
            Assert.AreEqual(0f, Vector3.Distance(_lever.localPosition, Pivot), 1e-5f, "at the gate, behind it: down again");
            _kit.Drag(Hand.Right, At(0f));
            Assert.AreEqual(0, _kit.Band, "and back in CUTOFF");
        }

        [Test]
        public void KitLever_HeldAtTheGateFromCutoff_StaysDown()
        {
            _kit.BeginGrab(Hand.Right, At(0f));
            _kit.Drag(Hand.Right, At(0.6f));                    // unlifted: stopped at the gate by the tooth's back
            Assert.AreEqual(0.15f, _kit.Normalized, 1e-3f);
            Assert.AreEqual(0f, Vector3.Distance(_lever.localPosition, Pivot), 1e-5f, "the pawl against the tooth, not over it");
        }

        [Test]
        public void KitLever_BackToCutoff_NeedsNoLift_AndTheGateShutsBehindIt()
        {
            _kit.BeginGrab(Hand.Right, At(0f));
            _kit.Drag(Hand.Right, At(0.6f, Reach + 0.02f));
            _kit.Drag(Hand.Right, At(0.6f));
            _kit.Drag(Hand.Right, At(0.02f));
            Assert.AreEqual(0, _kit.Band, "back in CUTOFF with no lift");
            Assert.AreEqual(0.02f, _kit.Normalized, 1e-3f, "right back with the hand, past the gate");
            _kit.Drag(Hand.Right, At(0.6f));
            Assert.AreEqual(0.15f, _kit.Normalized, 1e-3f, "and the gate holds it again");
            Assert.AreEqual(2, _changes);
        }

        [Test]
        public void KitLever_CockpitTurning_DoesNotMoveIt()
        {
            _kit.BeginGrab(Hand.Right, At(0.05f));
            Vector3 local = _root.transform.InverseTransformPoint(At(0.05f));
            for (int d = 1; d <= 20; d++)
            {
                _root.transform.rotation = Quaternion.Euler(-30f + d, 180f + 2f * d, 0f);
                _kit.Drag(Hand.Right, _root.transform.TransformPoint(local));
            }

            Assert.AreEqual(0f, _kit.Normalized, 1e-3f, "the hand still relative to the panel: the lever still");
        }

        [Test]
        public void KitLever_LetGoPastTheGate_SettlesIntoIdle()
        {
            _kit.BeginGrab(Hand.Right, At(0f));
            _kit.Drag(Hand.Right, At(0.22f, Reach + 0.02f));
            Assert.AreEqual(0, _kit.Band);
            _kit.EndGrab(Hand.Right);
            Assert.AreEqual(1, _kit.Band, "reports IDLE at once");
            Assert.AreEqual(0.004f, Vector3.Distance(_lever.localPosition, Pivot), 1e-4f, "let go on the tooth: still up over it");
            Assert.AreEqual(1, _changes);
            for (int i = 0; i < 30; i++) _kit.Tick(1f / 72f);
            Assert.AreEqual(0.3f, _kit.Normalized, 1e-3f, "dropped on to the IDLE stop");
            Assert.AreEqual(0.3f, TopAt(), 1e-3f);
            Assert.AreEqual(0f, Vector3.Distance(_lever.localPosition, Pivot), 1e-5f, "off the tooth: back down on its pivot");
            Assert.AreEqual(1, _changes, "once");
        }

        [Test]
        public void KitLever_ZeroDt_ChangesNothing()
        {
            _kit.BeginGrab(Hand.Right, At(0f));
            _kit.Drag(Hand.Right, At(0.1f));
            _kit.EndGrab(Hand.Right);
            float before = _kit.Normalized;
            _kit.Tick(0f);
            Assert.AreEqual(before, _kit.Normalized, "a paused frame moves nothing");
            Assert.IsFalse(float.IsNaN(_kit.Normalized));
            for (int i = 0; i < 30; i++) _kit.Tick(1f / 72f);
            Assert.AreEqual(0f, _kit.Normalized, 1e-3f, "short of the gate: back to CUTOFF");
        }

        [Test]
        public void KitLever_SecondHand_Ignored()
        {
            Assert.IsTrue(_kit.BeginGrab(Hand.Right, At(0f)));
            Assert.IsFalse(_kit.BeginGrab(Hand.Left, At(0.5f, Reach + 0.03f)), "held: the other hand can't take it");
            _kit.Drag(Hand.Left, At(0.6f, Reach + 0.03f));
            Assert.AreEqual(0f, _kit.Normalized, 1e-3f, "and can't move it");
            _kit.EndGrab(Hand.Left);
            Assert.IsTrue(_kit.IsHeld, "nor let it go");
        }

        [Test]
        public void KitLever_Held_NotSelectableByTheOtherHand()
        {
            var a = new GameObject("HandA").AddComponent<NearFarInteractor>();
            var b = new GameObject("HandB").AddComponent<NearFarInteractor>();
            try
            {
                ((IXRSelectInteractable)_kit).OnSelectEntering(new UnityEngine.XR.Interaction.Toolkit.SelectEnterEventArgs { interactorObject = a, interactableObject = _kit });
                Assert.IsTrue(_kit.IsSelectableBy((IXRSelectInteractor)a), "the holder keeps it");
                Assert.IsFalse(_kit.IsSelectableBy((IXRSelectInteractor)b), "the other hand can't take it");
            }
            finally
            {
                Object.DestroyImmediate(a.gameObject);
                Object.DestroyImmediate(b.gameObject);
            }
        }

        // ---- the prefab ------------------------------------------------------------------------

        [Test]
        public void Kit_Lever_AtCutoff_LabelsWhereTheLeverPoints()
        {
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/ControlKit/Kit_Lever.prefab");
            Assert.IsNotNull(prefab, "Kit_Lever.prefab exists");
            var kit = prefab.GetComponent<KitLever>();
            var cockpit = prefab.GetComponent<CockpitGrabFilter>();
            Assert.IsNotNull(kit);
            Assert.IsNotNull(cockpit);
            var so = new UnityEditor.SerializedObject(kit);
            var lever = (Transform)so.FindProperty("lever").objectReferenceValue;
            Assert.AreEqual("Lever", lever.name);
            Assert.AreEqual(30f, so.FindProperty("maxAngle").floatValue, 1e-3f);
            var filters = so.FindProperty("m_StartingSelectFilters");
            Assert.AreEqual(1, filters.arraySize);
            Assert.AreEqual(cockpit, filters.GetArrayElementAtIndex(0).objectReferenceValue, "hand-only, no ray grabs");
            var cols = so.FindProperty("m_Colliders");
            Assert.AreEqual(1, cols.arraySize, "the knob's grab volume only");
            Assert.IsTrue(((Collider)cols.GetArrayElementAtIndex(0).objectReferenceValue).transform.IsChildOf(lever), "it swings with the lever");

            // Each label sits on the side the lever's top points at that position (forward is up the panel).
            Transform model = lever.parent;
            string[] names = { "CUTOFF", "IDLE" };
            float[] at = { 0f, 0.3f };
            for (int i = 0; i < 2; i++)
            {
                Transform label = prefab.transform.Find("Pos" + i);
                Assert.IsNotNull(label, "Pos" + i);
                Assert.AreEqual(names[i], label.GetComponent<TMPro.TextMeshPro>().text);
                float a = Mathf.Lerp(-30f, 30f, at[i]) * Mathf.Deg2Rad;
                float along = model.InverseTransformPoint(label.position).z - lever.localPosition.z;
                Assert.AreEqual(-Mathf.Sin(a) * Reach, along, 0.006f, names[i] + " beside where the knob is at that position");
            }

            // The prefab is posed at CUTOFF: its knob stands over the CUTOFF label (the swing's sign in the FBX's axes).
            float knobZ = model.InverseTransformPoint(lever.TransformPoint(new Vector3(0f, Reach, 0f))).z;
            Assert.AreEqual(model.InverseTransformPoint(prefab.transform.Find("Pos0").position).z, knobZ, 0.006f, "the knob over CUTOFF");
        }
    }
}
