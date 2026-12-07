using System.Reflection;
using IronLiturgy.Core;
using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// PilotChair.prefab (pilot chair plan 2026-12-06, Task 4): a stick standing on each plate's pad,
    /// the gear lever on the left arm, and ChairFold turning both plates in with the battery and out
    /// without it (flipped up about +Z, left +90, right -90, from the FBX's in pose). A held stick keeps
    /// the plates in until it is let go; each stick's StickGate refuses a new grab unless the plates are
    /// locked in, and never drops one already held.
    /// </summary>
    public class PilotChairTests
    {
        const string PrefabPath = "Assets/_Project/Prefabs/Cockpit/PilotChair.prefab";
        const string Fbx = "Assets/_Project/Models/Cockpit/CockpitChair.fbx";
        const float Dt = 1f / 72f;
        const float PivotH = 0.013f;   // the stick's pivot over its base's bottom (stick.py PIVOT_H)
        const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic;

        GameObject _chair;
        GameObject _scratch;
        ChairFold _fold;
        Transform _plateL, _plateR;
        Quaternion _inL, _inR;

        [SetUp]
        public void SetUp()
        {
            _chair = PrefabUtility.LoadPrefabContents(PrefabPath);
            _scratch = new GameObject("PilotChairTestScratch");
            _fold = _chair.GetComponent<ChairFold>();
            _plateL = _chair.transform.Find("Model/Plate_L");
            _plateR = _chair.transform.Find("Model/Plate_R");
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx).transform;
            _inL = fbx.Find("Plate_L").localRotation;
            _inR = fbx.Find("Plate_R").localRotation;
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_scratch);
            PrefabUtility.UnloadPrefabContents(_chair);
        }

        Quaternion OutL => _inL * Quaternion.AngleAxis(90f, Vector3.forward);
        Quaternion OutR => _inR * Quaternion.AngleAxis(-90f, Vector3.forward);

        void Run(float seconds)
        {
            int n = Mathf.RoundToInt(seconds * 72f);
            for (int i = 0; i < n; i++) _fold.Tick(Dt);
        }

        void AssertPlates(Quaternion l, Quaternion r, string when)
        {
            Assert.Less(Quaternion.Angle(_plateL.localRotation, l), 0.5f, "Plate_L " + when);
            Assert.Less(Quaternion.Angle(_plateR.localRotation, r), 0.5f, "Plate_R " + when);
        }

        AimStick Stick(string name) => _chair.transform.Find("Model/Plate_" + name[5] + "/Pad_" + name[5] + "/" + name)
            .GetComponentInChildren<AimStick>();

        // A guarded toggle as the kit builds one (KitGuardedTests): the battery master.
        GuardedToggle Battery(out PokeSwitch toggle)
        {
            PokeSwitch Switch(string name, Transform parent)
            {
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                var lever = new GameObject(name + "Lever").transform;
                lever.SetParent(go.transform, false);
                var s = go.AddComponent<PokeSwitch>();
                typeof(PokeSwitch).GetField("lever", F).SetValue(s, lever);
                s.Set(false, false);
                return s;
            }

            var part = new GameObject("Battery");
            part.transform.SetParent(_scratch.transform, false);
            var cover = Switch("Cover", part.transform);
            toggle = Switch("Toggle", part.transform);
            var g = part.AddComponent<GuardedToggle>();
            typeof(GuardedToggle).GetField("cover", F).SetValue(g, cover);
            typeof(GuardedToggle).GetField("toggle", F).SetValue(g, toggle);
            g.Init();
            typeof(ChairFold).GetField("battery", F).SetValue(_fold, g);
            return g;
        }

        // Battery on and the plates locked in.
        PokeSwitch FoldedIn()
        {
            Battery(out PokeSwitch toggle);
            _fold.Init();
            toggle.Set(true, false);
            Run(1.6f);
            Assert.IsTrue(_fold.SticksFree, "setup: locked in");
            return toggle;
        }

        [Test]
        public void Prefab_HasTwoSticksOnThePads_AndTheLever()
        {
            Assert.IsNotNull(_fold, "ChairFold on the root");
            foreach (var (name, prefab, hands) in new[]
                     {
                         ("StickL", "Kit_Stick_L", GrabHand.LeftOnly),
                         ("StickR", "Kit_Stick_R", GrabHand.RightOnly),
                     })
            {
                char side = name[5];
                Transform pad = _chair.transform.Find("Model/Plate_" + side + "/Pad_" + side);
                Assert.IsNotNull(pad, "Pad_" + side);
                Transform stick = pad.Find(name);
                Assert.IsNotNull(stick, name + " under Pad_" + side);
                Assert.AreEqual(prefab, PrefabUtility.GetCorrespondingObjectFromSource(stick.gameObject)?.name, name + " source");
                Assert.Less(Vector3.Distance(stick.localPosition, new Vector3(0f, PivotH, 0f)), 1e-4f,
                    name + " stands on the pad (pivot PIVOT_H over the pad top)");
                Assert.Less(Quaternion.Angle(stick.localRotation, Quaternion.identity), 0.01f, name + " rotation");
                Assert.AreEqual(Vector3.one, stick.localScale, name + " scale");

                var aim = stick.GetComponentInChildren<AimStick>();
                Assert.IsNotNull(aim, name + " AimStick");
                var filter = aim.GetComponent<CockpitGrabFilter>();
                Assert.IsNotNull(filter, name + " CockpitGrabFilter");
                Assert.AreEqual(hands, (GrabHand)typeof(CockpitGrabFilter).GetField("hands", F).GetValue(filter), name + " hands");
                var gate = aim.GetComponent<StickGate>();
                Assert.IsNotNull(gate, name + " StickGate");
                Assert.AreSame(_fold, gate.Fold, name + " gate's fold");
                CollectionAssert.Contains(aim.startingSelectFilters, filter, name + " filters");
                CollectionAssert.Contains(aim.startingSelectFilters, gate, name + " filters");
                // The stick's own filters (Kit_Stick's), in order, then the gate: none of them replaced.
                var source = (AimStick)PrefabUtility.GetCorrespondingObjectFromSource(aim);
                int own = source.startingSelectFilters.Count;
                Assert.AreEqual(own + 1, aim.startingSelectFilters.Count, name + " filters: the stick's own plus the gate");
                for (int k = 0; k < own; k++)
                    Assert.AreSame(source.startingSelectFilters[k],
                        PrefabUtility.GetCorrespondingObjectFromSource(aim.startingSelectFilters[k]), name + " filter " + k);
                Assert.AreSame(gate, aim.startingSelectFilters[own], name + " the gate last");
            }

            // The in pose is the FBX's, written by the builder (not taken from the plates at run time).
            var so = new SerializedObject(_fold);
            Assert.IsTrue(so.FindProperty("hasInPose").boolValue, "hasInPose");
            Assert.Less(Quaternion.Angle(so.FindProperty("inPoseL").quaternionValue, _inL), 0.01f, "inPoseL");
            Assert.Less(Quaternion.Angle(so.FindProperty("inPoseR").quaternionValue, _inR), 0.01f, "inPoseR");

            Assert.AreSame(Stick("StickL"), _fold.StickL, "fold's left stick");
            Assert.AreSame(Stick("StickR"), _fold.StickR, "fold's right stick");

            Transform lever = _chair.transform.Find("GearLever");
            Assert.IsNotNull(lever, "GearLever under the root");
            Assert.IsNotNull(lever.GetComponentInChildren<KitLever>(), "GearLever KitLever");
            Assert.AreEqual("Kit_Lever", PrefabUtility.GetCorrespondingObjectFromSource(lever.gameObject)?.name);
            Assert.AreEqual(Vector3.one * 2f, lever.localScale, "the kit's lever scale");
            Assert.That(lever.localPosition.x, Is.InRange(-0.28f, -0.22f), "on the left arm");
            Assert.Less(lever.localPosition.z, -0.05f, "behind the hinge");
        }

        [Test]
        public void NoBattery_StaysOut()
        {
            _fold.Init();
            Run(3f);
            AssertPlates(OutL, OutR, "out");
            Assert.IsFalse(_fold.SticksFree);
            // Out is flipped up, clear of the thighs: each pad stands above its hinge.
            foreach (var side in new[] { "L", "R" })
            {
                Transform plate = side == "L" ? _plateL : _plateR;
                Assert.Greater(plate.Find("Pad_" + side).position.y, plate.position.y + 0.1f, "Pad_" + side + " up");
            }
        }

        [Test]
        public void Sounds_AreWired()
        {
            _fold.Init();
            Assert.IsNotNull(_fold.Whir, "whir source");
            Assert.IsNotNull(_fold.Clack, "clack source");
            Assert.IsNotNull(_fold.Whir.clip, "whir clip");
            Assert.IsNotNull(_fold.Clack.clip, "clack clip");
            Assert.IsTrue(_fold.Whir.loop, "whir loops while moving");
        }

        [Test]
        public void BatteryOn_FoldsIn_AndFreesTheSticks()
        {
            FoldedIn();
            AssertPlates(_inL, _inR, "in");
            Assert.IsTrue(_fold.SticksFree);
        }

        [Test]
        public void MidSwing_PlateAngleFollowsEased()
        {
            Battery(out PokeSwitch toggle);
            _fold.Init();
            toggle.Set(true, false);
            _fold.Tick(0.375f);   // Position 0.25
            Assert.AreEqual(0.25f, _fold.Rule.Position, 1e-4f);
            float eased = _fold.Rule.Eased;
            AssertPlates(_inL * Quaternion.AngleAxis((1f - eased) * 90f, Vector3.forward),
                         _inR * Quaternion.AngleAxis((1f - eased) * -90f, Vector3.forward), "mid-swing");
        }

        [Test]
        public void HeldStick_KeepsThePlatesIn()
        {
            PokeSwitch toggle = FoldedIn();
            AimStick stickR = Stick("StickR");
            toggle.Set(false, false);
            stickR.DebugHold(Vector2.zero);
            Run(2f);
            AssertPlates(_inL, _inR, "held");
            Assert.IsFalse(_fold.SticksFree, "the battery is off: no new grabs while it waits");
            stickR.DebugRelease();
            Run(1.6f);
            AssertPlates(OutL, OutR, "released");
            Assert.IsFalse(_fold.SticksFree);
        }

        [Test]
        public void StickGate_RefusesUnlessLockedIn_KeepsAHeldGrab()
        {
            StickGate gate = Stick("StickR").GetComponent<StickGate>();
            Grabs(out var holding, out var reaching, out var grabbed);

            Battery(out PokeSwitch toggle);
            _fold.Init();
            Assert.IsFalse(gate.Process(reaching, grabbed), "out");
            Assert.IsTrue(gate.Process(holding, grabbed), "a held grab is kept while out");
            toggle.Set(true, false);
            Run(0.75f);
            Assert.IsFalse(gate.Process(reaching, grabbed), "mid-swing");
            Assert.IsTrue(gate.Process(holding, grabbed), "a held grab is kept mid-swing");
            Run(0.9f);
            Assert.IsTrue(gate.Process(reaching, grabbed), "locked in");
        }

        // A hand already holding an interactable (the gate only reads interactorsSelecting) and one reaching.
        // Edit mode skips AimStick.Awake, so a real select on the stick would throw: a simple interactable stands in.
        void Grabs(out XRDirectInteractor holding, out XRDirectInteractor reaching, out XRSimpleInteractable grabbed)
        {
            var manager = _scratch.AddComponent<XRInteractionManager>();
            holding = new GameObject("Holding").AddComponent<XRDirectInteractor>();
            reaching = new GameObject("Reaching").AddComponent<XRDirectInteractor>();
            grabbed = new GameObject("Grabbed").AddComponent<XRSimpleInteractable>();
            foreach (var c in new Component[] { holding, reaching, grabbed }) c.transform.SetParent(_scratch.transform, false);
            manager.RegisterInteractor((IXRInteractor)holding);
            manager.RegisterInteractor((IXRInteractor)reaching);
            manager.RegisterInteractable((IXRInteractable)grabbed);
            manager.SelectEnter((IXRSelectInteractor)holding, (IXRSelectInteractable)grabbed);
            Assume.That(grabbed.interactorsSelecting.Contains(holding), "setup: a grab is held");
        }

        [Test]
        public void StickGate_RefusesNewGrabs_WithTheBatteryOff()
        {
            StickGate gate = Stick("StickL").GetComponent<StickGate>();
            Grabs(out var holding, out var reaching, out var grabbed);
            PokeSwitch toggle = FoldedIn();
            Assert.IsTrue(gate.Process(reaching, grabbed), "locked in, battery on");
            toggle.Set(false, false);
            Stick("StickR").DebugHold(Vector2.zero);
            Run(1f);
            Assert.IsTrue(_fold.Rule.LockedIn, "the held right stick keeps the plates in");
            Assert.IsFalse(gate.Process(reaching, grabbed), "no new grab with the battery off");
            Assert.IsTrue(gate.Process(holding, grabbed), "a held grab is kept");
            toggle.Set(true, false);
            _fold.Tick(Dt);
            Assert.IsTrue(gate.Process(reaching, grabbed), "battery back on");
        }

        [Test]
        public void BothSticksHeld_PlatesStayIn_UntilTheSecondIsReleased()
        {
            PokeSwitch toggle = FoldedIn();
            AimStick stickL = Stick("StickL"), stickR = Stick("StickR");
            toggle.Set(false, false);
            stickL.DebugHold(Vector2.zero);
            stickR.DebugHold(Vector2.zero);
            Run(1f);
            stickR.DebugRelease();
            Run(2f);
            AssertPlates(_inL, _inR, "left still held");
            stickL.DebugRelease();
            Run(1.6f);
            AssertPlates(OutL, OutR, "both released");
        }

        [Test]
        public void Sounds_WhirWhileMoving_ClackOnEachLock()
        {
            Battery(out PokeSwitch toggle);
            _fold.Init();
            Assert.IsFalse(_fold.Whirring, "cold: quiet");
            toggle.Set(true, false);
            _fold.Tick(Dt);
            Assert.IsTrue(_fold.Whirring, "a start whirs");
            Assert.AreEqual(1, _fold.WhirStarts);
            Run(0.5f);
            toggle.Set(false, false);
            _fold.Tick(Dt);
            Assert.IsTrue(_fold.Whirring, "turning back mid-swing keeps whirring");
            Assert.AreEqual(1, _fold.WhirStarts, "no restart on a turn-back");
            Assert.AreEqual(0, _fold.Clacks);
            Run(1.6f);
            Assert.IsFalse(_fold.Whirring, "a lock stops the whir");
            Assert.AreEqual(1, _fold.Clacks, "a lock clacks");
            toggle.Set(true, false);
            Run(1.6f);
            Assert.IsFalse(_fold.Whirring);
            Assert.AreEqual(2, _fold.WhirStarts);
            Assert.AreEqual(2, _fold.Clacks);
        }

        [Test]
        public void RotatedPlate_StillFoldsToTheFbxInPose()
        {
            // A plate turned in the scene (a preview, say) and saved must not become the in pose.
            _plateL.localRotation = Quaternion.Euler(0f, 0f, 30f);
            _plateR.localRotation = Quaternion.Euler(0f, 0f, -30f);
            FoldedIn();
            AssertPlates(_inL, _inR, "in");
        }
    }
}
