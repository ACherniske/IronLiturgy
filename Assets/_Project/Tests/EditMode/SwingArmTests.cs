using IronLiturgy.Core;
using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The settings screen's swing arm on one designed path (settings screen plan, Task 16; design 13) through its
    /// grab seam. A rig with the model's joints (KitSwingScreen.fbx after Task 9: the lift bar's pin 18 mm under
    /// the shoulder, the elbow block 22 cm out, the forearm 20 cm, the screen's hinge 5 cm over the yoke, the
    /// parallelogram's tie and the gas spring's two halves) on a tilted, moved mech, the pilot's eye where the
    /// cockpit has it. What the tests check is read off the posed transforms, not the arm's own maths.
    /// </summary>
    public class SwingArmTests
    {
        const float Dt = 1f / 60f;
        static readonly Vector3 Grip = new Vector3(0.152f, 0.113f, -0.019f);    // in the screen's frame
        static readonly Vector3 GripL = new Vector3(-0.152f, 0.113f, -0.019f);
        static readonly Vector3 Face = new Vector3(0f, 0.113f, -0.0195f);

        GameObject _root;
        Transform _bracket, _upper, _lift, _tie, _mount, _fore, _yoke, _screen, _body, _rod, _eye;
        SwingArm _arm;
        int _stowed, _latched;

        [SetUp]
        public void SetUp() => Build(Quaternion.Euler(4f, 90f, -3f));   // on a cabin wall, the mech leaning

        void Build(Quaternion turn)
        {
            if (_root != null) Object.DestroyImmediate(_root);
            _root = new GameObject("SwingArmTest");
            _root.transform.SetPositionAndRotation(new Vector3(-0.6f, 1.2f, 0.4f), turn);
            _bracket = Child("Bracket", _root.transform, Vector3.zero);
            _upper = Child("Upper", _bracket, Vector3.zero);
            _lift = Child("Lift", _upper, new Vector3(0f, -0.018f, 0f));
            _tie = Child("Tie", _upper, new Vector3(0f, 0.006f, -0.016f));
            _body = Child("SpringBody", _upper, new Vector3(-0.0215f, -0.018f, 0f));
            _mount = Child("ForeMount", _lift, new Vector3(0f, 0f, 0.22f));
            _rod = Child("SpringRod", _mount, new Vector3(-0.0215f, 0.024f, -0.016f));
            _fore = Child("Fore", _mount, new Vector3(0f, 0.018f, 0f));
            _yoke = Child("Yoke", _fore, new Vector3(0f, 0f, 0.20f));
            _screen = Child("Screen", _yoke, new Vector3(0f, 0.05f, 0f));
            _eye = Child("Eye", _bracket, new Vector3(0.532f, 0.507f, -0.292f));
            _arm = _root.AddComponent<SwingArm>();
            _arm.Bind(_upper, _fore, _yoke, _screen, Grip);
            _arm.Value = 0f;
            _stowed = 0;
            _latched = 0;
            _arm.Stowed += () => _stowed++;
            _arm.Latched += () => _latched++;
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_root);

        static Transform Child(string name, Transform parent, Vector3 at)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = at;
            return t;
        }

        Vector3 Dir(float x, float y, float z) => _bracket.TransformDirection(new Vector3(x, y, z));
        Vector3 GripNow => _screen.TransformPoint(Grip);

        void Hold(Hand hand, Vector3 at, float seconds)
        {
            for (float t = 0f; t < seconds; t += Dt)
            {
                _arm.Drag(hand, at);
                _arm.Tick(Dt);
            }
        }

        // The right hand takes the right handle where it is and carries it to where value puts it.
        void PullTo(float value, float seconds = 1f)
        {
            Assert.IsTrue(_arm.BeginGrab(Hand.Right, GripNow));
            Hold(Hand.Right, _arm.GripWorld(value), seconds);
        }

        MechHaptics WireHaptics()
        {
            var haptics = _root.AddComponent<MechHaptics>();
            var so = new UnityEditor.SerializedObject(_arm);
            so.FindProperty("haptics").objectReferenceValue = haptics;
            so.ApplyModifiedPropertiesWithoutUndo();
            return haptics;
        }

        // Every joint's turn, to see that nothing moved.
        Quaternion[] Pose() => new[]
        {
            _upper.localRotation, _lift.localRotation, _tie.localRotation, _mount.localRotation,
            _fore.localRotation, _yoke.localRotation, _screen.localRotation, _body.localRotation, _rod.localRotation,
        };

        static void AssertSamePose(Quaternion[] a, Quaternion[] b, string what)
        {
            for (int i = 0; i < a.Length; i++) Assert.Less(Quaternion.Angle(a[i], b[i]), 0.05f, what + ": joint " + i);
        }

        static void AssertTurn(Quaternion expected, Transform joint, string what) =>
            Assert.Less(Quaternion.Angle(expected, joint.localRotation), 0.05f, what);

        // ---- along the path under a hand -------------------------------------------------------------

        [Test]
        public void Held_FollowsTheHandAlongThePath_CappedSpeed()
        {
            _arm.Value = 0.3f;
            Assert.IsTrue(_arm.BeginGrab(Hand.Right, GripNow));
            Vector3 to = _arm.GripWorld(0.8f);
            for (int k = 0; k < 90; k++)
            {
                float was = _arm.Value;
                _arm.Drag(Hand.Right, to);
                _arm.Tick(Dt);
                Assert.LessOrEqual(_arm.Value - was, _arm.MaxSpeed * Dt + 1e-5f, $"frame {k}: no faster than its speed (it has weight)");
                if (k == 0) Assert.IsTrue(_arm.IsMoving, "it moves at once");
            }

            Assert.AreEqual(0.8f, _arm.Value, 0.01f, "it stops where the hand is on the path");
            Assert.LessOrEqual(Vector3.Distance(to, GripNow), 0.003f, "the grip under the hand");
        }

        [Test]
        public void HandOffThePath_MovesItOnlyAlongIt()
        {
            _arm.Value = 0.5f;
            Vector3 h = GripNow;
            Assert.IsTrue(_arm.BeginGrab(Hand.Right, h));
            Vector3 along = _arm.GripWorld(0.6f) - h;
            // The hand wanders square to the path: the arm stays on its path, nearest the hand.
            Vector3 across = Vector3.ProjectOnPlane(Dir(1f, 0.3f, 0.5f), along.normalized).normalized * 0.1f;
            Hold(Hand.Right, h + across, 0.5f);
            Assert.AreEqual(0.5f, _arm.Value, 0.03f, "a hand off to the side barely moves it");
            Hold(Hand.Right, _arm.GripWorld(0.7f) + across, 0.5f);
            Assert.AreEqual(0.7f, _arm.Value, 0.05f, "it follows the hand's motion along the path");
        }

        [Test]
        public void EitherHandle_DrivesThePath_OneHandAtATime()
        {
            _arm.Value = 0.5f;
            Vector3 left = _screen.TransformPoint(GripL);
            Vector3 shift = _arm.GripWorld(0.9f) - _arm.GripWorld(0.5f);
            Assert.IsTrue(_arm.BeginGrab(Hand.Left, left), "the left handle");
            Assert.IsFalse(_arm.BeginGrab(Hand.Right, GripNow), "one hand at a time");
            var pose = Pose();
            Hold(Hand.Right, _arm.GripWorld(0.2f), 0.5f);
            AssertSamePose(pose, Pose(), "the other hand moves nothing");
            _arm.EndGrab(Hand.Right);
            Assert.IsTrue(_arm.IsHeld, "nor lets it go");

            Hold(Hand.Left, left + shift, 1f);
            Assert.AreEqual(0.9f, _arm.Value, 0.01f, "the left handle carries it along the path as the right does");
        }

        [Test]
        public void LetGo_PastHomeAt_Stays()
        {
            PullTo(0.5f);
            _arm.EndGrab(Hand.Right);
            var pose = Pose();
            for (int k = 0; k < 120; k++) _arm.Tick(Dt);
            AssertSamePose(pose, Pose(), "let go, it stays");
            Assert.AreEqual(0.5f, _arm.Value, 0.01f);
            Assert.IsTrue(_arm.IsOut);
            Assert.IsFalse(_arm.IsHomeBound);
            Assert.IsFalse(_arm.IsMoving);
            Assert.AreEqual(0, _stowed);
        }

        [Test]
        public void LetGo_UnderHomeAt_GoesHome_StowedOnce()
        {
            Assert.IsTrue(_arm.IsStowed, "starts stowed");
            var home = Pose();
            PullTo(0.12f, 0.6f);
            Assert.IsFalse(_arm.IsStowed, "pulled out");
            Assert.AreEqual(0.12f, _arm.Value, 0.01f, "but under HomeAt");

            _arm.EndGrab(Hand.Right);
            _arm.Tick(Dt);
            Assert.IsTrue(_arm.IsHomeBound, "near home: it goes home by itself");
            Assert.IsFalse(_arm.IsOut, "going home isn't out");
            for (int k = 0; k < 60; k++) _arm.Tick(Dt);
            Assert.IsTrue(_arm.IsStowed, "home");
            AssertSamePose(home, Pose(), "lying flat where it started");
            Assert.AreEqual(1, _stowed, "Stowed raised once");
            for (int k = 0; k < 60; k++) _arm.Tick(Dt);
            Assert.AreEqual(1, _stowed, "and only once");
        }

        [Test]
        public void Stowed_NeedsBreakOut()
        {
            var home = Pose();
            PullTo(0.05f, 0.5f);
            Assert.IsTrue(_arm.IsStowed, "a small pull (a jolt) doesn't shake it loose");
            AssertSamePose(home, Pose(), "nothing moved");
            Hold(Hand.Right, _arm.GripWorld(0.3f), 0.5f);
            Assert.IsFalse(_arm.IsStowed, "a real pull brings it out");
            Assert.AreEqual(0.3f, _arm.Value, 0.01f);
        }

        [Test]
        public void PulledOut_Latches_OnceWithAKick()
        {
            var haptics = WireHaptics();
            int kicks = 0;
            Hand kicked = Hand.Left;
            haptics.Pulsed += (h, a, d) => { kicks++; kicked = h; };
            PullTo(0.5f, 0.5f);
            Hold(Hand.Right, _arm.GripWorld(1f), 1f);
            Assert.IsTrue(_arm.IsLatched, "latched out");
            Assert.AreEqual(1f, _arm.Value);
            Assert.AreEqual(1, _latched, "Latched raised once");
            Assert.AreEqual(1, kicks, "one kick");
            Assert.AreEqual(Hand.Right, kicked, "to the hand that pulled it");

            // A jolt doesn't shake it off the latch; a real pull does.
            Hold(Hand.Right, _arm.GripWorld(0.95f), 0.3f);
            Assert.IsTrue(_arm.IsLatched, "a jolt keeps it latched");
            Hold(Hand.Right, _arm.GripWorld(0.7f), 0.5f);
            Assert.IsFalse(_arm.IsLatched, "pulled off the latch");
            Assert.AreEqual(1, _latched);
        }

        [Test]
        public void TorsoMoves_StillHand_NoCreep()
        {
            _arm.Value = 0.5f;
            Vector3 hand = GripNow;
            Assert.IsTrue(_arm.BeginGrab(Hand.Left, hand));
            Hold(Hand.Left, hand, 0.5f);   // the aim settles under a still hand
            var pose = Pose();
            Vector3 handOnMech = _root.transform.InverseTransformPoint(hand);
            Vector3 start = _root.transform.position;
            Quaternion turn = _root.transform.rotation;
            for (int k = 1; k <= 60; k++)
            {
                // The hip sways the mech 5 cm and a few degrees; the hand rides with it.
                float s = Mathf.Sin(k / 60f * Mathf.PI);
                _root.transform.SetPositionAndRotation(start + new Vector3(0.05f, 0.02f, -0.03f) * s, turn * Quaternion.Euler(2f * s, -3f * s, 1f * s));
                _arm.Drag(Hand.Left, _root.transform.TransformPoint(handOnMech));
                _arm.Tick(Dt);
            }

            AssertSamePose(pose, Pose(), "the mech's sway moves nothing");
        }

        [Test]
        public void Dt0_MovesNothing()
        {
            _arm.Value = 0.6f;
            Assert.IsTrue(_arm.BeginGrab(Hand.Left, GripNow));
            var pose = Pose();
            _arm.Drag(Hand.Left, _arm.GripWorld(0.2f));
            _arm.Tick(0f);
            _arm.Tick(-Dt);
            _arm.Tick(float.NaN);
            _arm.Tick(float.PositiveInfinity);
            AssertSamePose(pose, Pose(), "a paused frame moves nothing");
            Assert.IsFalse(_arm.IsMoving);
        }

        // ---- going home by itself ---------------------------------------------------------------------

        [Test]
        public void SendHome_OneSecondEndToEnd_ThenStowed()
        {
            _arm.Value = 1f;
            var haptics = WireHaptics();
            int kicks = 0;
            haptics.Pulsed += (h, a, d) => kicks++;
            _arm.SendHome();
            Assert.IsTrue(_arm.IsHomeBound, "on its way home");
            Assert.IsFalse(_arm.IsOut);
            for (int k = 0; k < 30; k++) _arm.Tick(Dt);
            Assert.AreEqual(0.5f, _arm.Value, 0.02f, "halfway in half a second");
            for (int k = 30; k < 54; k++) _arm.Tick(Dt);
            Assert.IsFalse(_arm.IsStowed, "not home at 0.9 s");
            for (int k = 54; k < 61; k++) _arm.Tick(Dt);
            Assert.IsTrue(_arm.IsStowed, "home in about a second");
            Assert.AreEqual(1, _stowed, "Stowed raised once");
            Assert.AreEqual(0, kicks, "no hand to kick");
        }

        [Test]
        public void SendHome_WhileHeld_Ignored()
        {
            _arm.Value = 1f;
            Vector3 hand = GripNow;
            Assert.IsTrue(_arm.BeginGrab(Hand.Right, hand));
            _arm.SendHome();
            Hold(Hand.Right, hand, 1f);
            Assert.AreEqual(1f, _arm.Value, "the hand keeps it");
            Assert.IsFalse(_arm.IsHomeBound);
            Hold(Hand.Right, _arm.GripWorld(0.3f), 0.2f);
            Assert.AreEqual(1f - _arm.MaxSpeed * 0.2f, _arm.Value, 0.05f, "the hand still moves it at its own speed, not the trip home's");
            _arm.EndGrab(Hand.Right);
            float at = _arm.Value;
            for (int k = 0; k < 60; k++) _arm.Tick(Dt);
            Assert.AreEqual(at, _arm.Value, "and the send was not kept for later");
        }

        [Test]
        public void Stop_MidTrip_StaysWhereItIs()
        {
            _arm.Value = 1f;
            _arm.SendHome();
            for (int k = 0; k < 18; k++) _arm.Tick(Dt);
            _arm.Stop();
            float at = _arm.Value;
            Assert.Greater(at, 0.5f, "the rig: stopped partway");
            Assert.Less(at, 0.9f);
            Assert.IsFalse(_arm.IsHomeBound, "stopped");
            Assert.IsTrue(_arm.IsOut);
            var pose = Pose();
            for (int k = 0; k < 60; k++) _arm.Tick(Dt);
            AssertSamePose(pose, Pose(), "it stays where it stopped");
            Assert.AreEqual(0, _stowed);
        }

        [Test]
        public void GrabbedOnTheWayHome_FollowsTheHand()
        {
            _arm.Value = 1f;
            _arm.SendHome();
            for (int k = 0; k < 18; k++) _arm.Tick(Dt);
            Vector3 caught = GripNow;
            Assert.IsTrue(_arm.BeginGrab(Hand.Right, caught), "a hand catches it");
            Assert.IsFalse(_arm.IsHomeBound, "caught: it stops going home");
            Hold(Hand.Right, caught, 0.3f);
            Assert.AreEqual(Vector3.zero, caught - GripNow, "held where it was caught");
            Hold(Hand.Right, _arm.GripWorld(0.9f), 1f);
            Assert.AreEqual(0.9f, _arm.Value, 0.01f, "and follows the hand");
            Assert.AreEqual(0, _stowed);
        }

        // ---- Task 18a (overhead design 7): the hatch mount's drop, the trip out and the toggle -------------

        Transform _rodMid;
        static readonly Vector3 HatchGrip = new Vector3(0f, -0.12f, -0.03f);   // the pull bar, in the screen's frame

        // The hatch mount: a ceiling frame (the bracket), the slide (Upper) straight under it, empty Fore and Yoke,
        // the screen on its side pivots; RodMid beside the slide. Drops 0.125 m, tilts 90 to -37 (design 7).
        void BuildHatch()
        {
            if (_root != null) Object.DestroyImmediate(_root);
            _root = new GameObject("HatchArmTest");
            _root.transform.SetPositionAndRotation(new Vector3(0.1f, 3.6f, 0.06f), Quaternion.Euler(3f, 10f, -2f));
            _bracket = Child("Bracket", _root.transform, Vector3.zero);
            _rodMid = Child("RodMid", _bracket, new Vector3(0.138f, -0.04f, 0f));
            _upper = Child("Upper", _bracket, new Vector3(0f, -0.045f, 0f));
            _fore = Child("Fore", _upper, Vector3.zero);
            _yoke = Child("Yoke", _fore, Vector3.zero);
            _screen = Child("Screen", _yoke, Vector3.zero);
            _arm = _root.AddComponent<SwingArm>();
            _arm.Bind(_upper, _fore, _yoke, _screen, HatchGrip);
            _arm.SetPath(new Vector4(0f, 0f, 0f, 90f), new Vector4(0f, 0f, 0f, -37f), 0f,
                new[] { 0.30f, 0.55f }, new[] { new Vector4(0f, 0f, 0f, 90f), new Vector4(0f, 0f, 0f, 45f) }, new[] { 0f, 0f },
                new[] { 0.075f, 0.125f }, 0.125f);
            _arm.Value = 0f;
            _stowed = 0;
            _latched = 0;
            _arm.Stowed += () => _stowed++;
            _arm.Latched += () => _latched++;
        }

        [Test]
        public void Drop_GripWorld_MatchesThePosedHandle()
        {
            BuildHatch();
            Vector3 stowedPivot = _screen.position;
            foreach (float v in new[] { 0f, 0.3f, 0.55f, 1f })
            {
                Vector3 predicted = _arm.GripWorld(v);
                _arm.Value = v;
                Assert.LessOrEqual(Vector3.Distance(predicted, _screen.TransformPoint(HatchGrip)), 1e-3f, "at " + v);
            }
            Assert.AreEqual(0.125f, Vector3.Distance(stowedPivot, _screen.position), 1e-4f, "the pivot dropped all the way");
            Assert.AreEqual(0.125f, Vector3.Dot(stowedPivot - _screen.position, _bracket.up), 1e-4f, "straight down the frame");
        }

        [Test]
        public void Drop_RodMid_MovesHalfway()
        {
            BuildHatch();
            Vector3 rest = _rodMid.position;
            _arm.Value = 0.3f;
            Assert.AreEqual(0.0375f, Vector3.Dot(rest - _rodMid.position, _bracket.up), 1e-4f, "half of 0.075");
            Assert.Less(Vector3.ProjectOnPlane(rest - _rodMid.position, _bracket.up).magnitude, 1e-5f, "only down");
            _arm.Value = 1f;
            Assert.AreEqual(0.0625f, Vector3.Dot(rest - _rodMid.position, _bracket.up), 1e-4f, "half of 0.125");
            _arm.Value = 0f;
            Assert.Less(Vector3.Distance(rest, _rodMid.position), 1e-5f, "back home");
        }

        [Test]
        public void Toggle_Stowed_SendsOut_Out_SendsHome()
        {
            BuildHatch();
            _arm.Toggle();
            _arm.Tick(Dt);
            Assert.IsTrue(_arm.IsOut, "stowed: it goes out");
            for (int k = 1; k < 66; k++) _arm.Tick(Dt);
            Assert.IsTrue(_arm.IsLatched, "out in about a second");
            _arm.Toggle();
            Assert.IsTrue(_arm.IsHomeBound, "out: it goes home");
            for (int k = 0; k < 66; k++) _arm.Tick(Dt);
            Assert.IsTrue(_arm.IsStowed);
            Assert.AreEqual(1, _latched);
            Assert.AreEqual(1, _stowed);
        }

        [Test]
        public void Toggle_MidTripOut_TurnsHome()
        {
            BuildHatch();
            _arm.Toggle();
            for (int k = 0; k < 24; k++) _arm.Tick(Dt);
            Assert.Greater(_arm.Value, 0.2f, "the rig: part way out");
            _arm.Toggle();
            Assert.IsTrue(_arm.IsHomeBound, "a second press turns it home");
            for (int k = 0; k < 66; k++) _arm.Tick(Dt);
            Assert.IsTrue(_arm.IsStowed);
            Assert.AreEqual(1, _stowed, "one clunk home");
            Assert.AreEqual(0, _latched, "and never latched");
        }

        [Test]
        public void Toggle_WhileHeld_Ignored()
        {
            BuildHatch();
            Assert.IsTrue(_arm.BeginGrab(Hand.Right, _screen.TransformPoint(HatchGrip)));
            _arm.Toggle();
            _arm.SendOut();
            Hold(Hand.Right, _screen.TransformPoint(HatchGrip), 1f);
            Assert.AreEqual(0f, _arm.Value, "the hand keeps it");
            Assert.IsFalse(_arm.IsOut);
        }

        [Test]
        public void SendOut_LatchedFiresOnce()
        {
            BuildHatch();
            var haptics = WireHaptics();
            int kicks = 0;
            haptics.Pulsed += (h, a, d) => kicks++;
            _arm.SendOut();
            for (int k = 0; k < 120; k++) _arm.Tick(Dt);
            Assert.IsTrue(_arm.IsLatched);
            Assert.AreEqual(1, _latched, "Latched raised once");
            Assert.AreEqual(0, kicks, "no hand to kick");
            _arm.SendOut();
            for (int k = 0; k < 30; k++) _arm.Tick(Dt);
            Assert.AreEqual(1, _latched, "sent out again when out: nothing");
        }

        [Test]
        public void GoneHome_KicksTheHandThatLetGo()
        {
            var haptics = WireHaptics();
            int kicks = 0;
            Hand kicked = Hand.Left;
            haptics.Pulsed += (h, a, d) => { kicks++; kicked = h; };
            PullTo(0.12f, 0.6f);
            _arm.EndGrab(Hand.Right);
            for (int k = 0; k < 60; k++) _arm.Tick(Dt);
            Assert.AreEqual(1, kicks, "one kick, as it lands home");
            Assert.AreEqual(Hand.Right, kicked);
        }

        [Test]
        public void Tick_NoGarbage()
        {
            // Warm every path once, then count: held and moving, let go near home, sent home, stopped.
            void Run()
            {
                _arm.Value = 0.4f;
                Assert.IsTrue(_arm.BeginGrab(Hand.Left, GripNow));
                Vector3 a = _arm.GripWorld(0.9f), b = _arm.GripWorld(0.1f);
                for (int k = 0; k < 60; k++) { _arm.Drag(Hand.Left, Vector3.Lerp(a, b, k / 59f)); _arm.Tick(Dt); }
                _arm.EndGrab(Hand.Left);
                for (int k = 0; k < 30; k++) _arm.Tick(Dt);
                _arm.Value = 1f;
                _arm.SendHome();
                for (int k = 0; k < 20; k++) _arm.Tick(Dt);
                _arm.Stop();
                _arm.SendHome();
                for (int k = 0; k < 60; k++) _arm.Tick(Dt);
            }

            Run();
            int stowed = _stowed;
            long before = System.GC.GetAllocatedBytesForCurrentThread();
            Run();
            long after = System.GC.GetAllocatedBytesForCurrentThread();
            Assert.AreEqual(stowed + 2, _stowed, "the rig: it went home twice");
            Assert.AreEqual(0, after - before, "held, moving, going home, sent home: no garbage");
        }

        // ---- the pose ------------------------------------------------------------------------------

        [Test]
        public void Lift_PosesTheParallelogram_SpringInLine()
        {
            // Task 9 plan fix: the arm lifts the lift bar and the tie together, turns the elbow block back as
            // much (the forearm stays level), and the gas spring's two halves stay aimed at each other.
            Vector3 bodyToRod = _body.InverseTransformPoint(_rod.position).normalized;
            Vector3 rodToBody = _rod.InverseTransformPoint(_body.position).normalized;
            foreach (float v in new[] { 0.5f, 1f })
            {
                _arm.Value = v;
                Assert.Less(Quaternion.Angle(_lift.localRotation, _tie.localRotation), 0.01f, "the tie turns with the lift bar");
                float up = Vector3.Dot(_mount.position - _lift.position, _upper.up);
                Assert.Greater(up, 0.05f, $"value {v}: the elbow is lifted");
                Assert.Less(Vector3.Angle(_fore.up, _upper.up), 0.05f, "the forearm stays level");
                Assert.Less(Vector3.Angle(bodyToRod, _body.InverseTransformPoint(_rod.position)), 0.1f, $"value {v}: the body points at the rod");
                Assert.Less(Vector3.Angle(rodToBody, _rod.InverseTransformPoint(_body.position)), 0.1f, $"value {v}: the rod points at the body");
            }

            Assert.AreEqual(0.22f * Mathf.Sin(60f * Mathf.Deg2Rad), Vector3.Dot(_mount.position - _lift.position, _upper.up), 0.002f, "deployed: lifted 60 deg");
        }

        [Test]
        public void Value_PlacesItOnTheWayOut()
        {
            _arm.Value = 1f;
            Assert.IsTrue(_arm.IsOut, "out");
            Assert.IsTrue(_arm.IsLatched, "set at the end: latched");
            Assert.IsFalse(_arm.IsStowed);
            Assert.IsFalse(_arm.IsStill, "put there: a move");
            Assert.AreEqual(0, _latched, "a placed arm raises nothing");
            // Spot A (owner, Task 9 look gate): shoulder 180, lift 60, elbow -170, screen yaw -60, tilt 10.
            AssertTurn(Quaternion.Euler(0f, 180f, 0f), _upper, "shoulder");
            AssertTurn(Quaternion.Euler(-60f, 0f, 0f), _lift, "lift");
            AssertTurn(Quaternion.Euler(0f, -170f, 0f), _fore, "elbow");
            AssertTurn(Quaternion.Euler(0f, -60f, 0f), _yoke, "screen yaw");
            AssertTurn(Quaternion.Euler(10f, 0f, 0f), _screen, "tilt");
            Vector3 centre = _screen.TransformPoint(Face);
            Assert.LessOrEqual(Vector3.Angle(-_screen.forward, _eye.position - centre), 6f, "spot A faces the eye");
            for (int k = 0; k < 15; k++) _arm.Tick(Dt);
            Assert.IsTrue(_arm.IsStill, "still 0.2 s later");

            _arm.Value = 0f;
            Assert.IsTrue(_arm.IsStowed, "set home: stowed");
            Assert.AreEqual(0, _stowed, "a placed arm raises nothing");
            Assert.IsFalse(_arm.IsStill, "put home from still: a move again (the keys wait for it to settle)");
            for (int k = 0; k < 15; k++) _arm.Tick(Dt);
            _arm.Value = 0f;
            Assert.IsTrue(_arm.IsStill, "set where it already is: no move");
        }

        [Test]
        public void SetPath_MidStop_PosesEachJointThere()
        {
            // A path with a middle stop (Task 17 places the arm with one): at the stop every joint is at its pose,
            // halfway to the stop every joint is halfway.
            _arm.SetPath(new Vector4(180f, -180f, -90f, 0f), new Vector4(150f, -150f, -40f, 12f), 50f,
                new[] { 0.4f }, new[] { new Vector4(165f, -175f, -70f, 4f) }, new[] { 30f });
            _arm.Value = 0.4f;
            AssertTurn(Quaternion.Euler(0f, 165f, 0f), _upper, "shoulder at the stop");
            AssertTurn(Quaternion.Euler(-30f, 0f, 0f), _lift, "lift at the stop");
            AssertTurn(Quaternion.Euler(0f, -175f, 0f), _fore, "elbow at the stop");
            AssertTurn(Quaternion.Euler(0f, -70f, 0f), _yoke, "screen yaw at the stop");
            AssertTurn(Quaternion.Euler(4f, 0f, 0f), _screen, "tilt at the stop");
            _arm.Value = 0.7f;
            AssertTurn(Quaternion.Euler(0f, 157.5f, 0f), _upper, "halfway on: shoulder");
            AssertTurn(Quaternion.Euler(-40f, 0f, 0f), _lift, "halfway on: lift");
            AssertTurn(Quaternion.Euler(8f, 0f, 0f), _screen, "halfway on: tilt");
        }

        [Test]
        public void GripWorld_IsWhereValuePutsTheHandle()
        {
            // With the lift and a middle stop, so the path's handle maths must match the posed parallelogram and
            // the screen's raised hinge.
            _arm.SetPath(new Vector4(180f, -180f, -90f, 0f), new Vector4(150f, -150f, -40f, 12f), 50f,
                new[] { 0.4f }, new[] { new Vector4(165f, -175f, -70f, 4f) }, new[] { 30f });
            _arm.Value = 0.6f;
            var pose = Pose();
            float[] values = { 0f, 0.2f, 0.4f, 0.6f, 0.8f, 1f };
            var at = new Vector3[values.Length];
            for (int i = 0; i < values.Length; i++) at[i] = _arm.GripWorld(values[i]);
            AssertSamePose(pose, Pose(), "it moves nothing");
            for (int i = 0; i < values.Length; i++)
            {
                _arm.Value = values[i];
                Assert.LessOrEqual(Vector3.Distance(at[i], GripNow), 1e-4f, "at " + values[i]);
            }
        }

        [Test]
        public void Prefab_TwoHandles_LiftJoint()
        {
            var root = UnityEditor.PrefabUtility.LoadPrefabContents("Assets/_Project/Prefabs/ControlKit/Kit_SwingScreen.prefab");
            try
            {
                var arm = root.GetComponent<SwingArm>();
                Transform upper = root.transform.Find("Bracket/Upper");
                Transform lift = upper.Find("Lift"), tie = upper.Find("Tie");
                Assert.IsNotNull(lift, "Bracket/Upper/Lift: the lift bar");
                Assert.IsNotNull(tie, "Bracket/Upper/Tie: the parallel bar over it");
                Transform mount = lift.Find("ForeMount");
                Assert.IsNotNull(mount, "Lift/ForeMount: the elbow block");
                Transform fore = mount.Find("Fore");
                Transform screen = root.transform.Find("Bracket/Upper/Lift/ForeMount/Fore/Yoke/Screen");
                Assert.IsNotNull(screen, "the chain on to the screen");

                // Two grab volumes, one on each edge of the screen, mirrored.
                Assert.AreEqual(2, arm.colliders.Count, "two grab volumes");
                Collider right = null, left = null;
                foreach (var c in arm.colliders)
                {
                    Assert.IsTrue(c.transform.IsChildOf(screen), c.name + " rides the screen");
                    if (c.name == "Grip") right = c;
                    if (c.name == "GripL") left = c;
                }

                Assert.IsNotNull(right, "Grip");
                Assert.IsNotNull(left, "GripL");
                Vector3 r = screen.InverseTransformPoint(right.bounds.center), l = screen.InverseTransformPoint(left.bounds.center);
                Assert.Greater(r.x, 0.13f, "Grip on the +X edge");
                Assert.AreEqual(-r.x, l.x, 0.002f, "GripL on the -X edge, mirrored");
                Assert.AreEqual(r.y, l.y, 0.002f);
                Assert.AreEqual(r.z, l.z, 0.002f);

                // The tie pivots above the lift bar, in its plane (set back a little: the elbow block's
                // bridge for the outer link's pin sits over the lift's pin).
                Vector3 offset = tie.localPosition - lift.localPosition;
                Assert.AreEqual(0f, offset.x, 1e-4f, "in the lift bar's plane");
                Assert.Greater(offset.y, 0.02f, "the tie pivots above the lift bar");

                // The gas spring across the parallelogram (owner, look gate): the body pinned on the lift's
                // shoulder pin, the rod on the tie's elbow pin, both beside the bars (off the bars' plane).
                Transform body = upper.Find("SpringBody"), rod = mount.Find("SpringRod");
                Assert.IsNotNull(body, "Upper/SpringBody");
                Assert.IsNotNull(rod, "ForeMount/SpringRod");
                Assert.AreEqual(lift.localPosition.y, body.localPosition.y, 1e-4f, "the body on the lift's pin");
                Assert.AreEqual(lift.localPosition.z, body.localPosition.z, 1e-4f, "the body on the lift's pin");
                Assert.Greater(Mathf.Abs(body.localPosition.x), 0.015f, "beside the cheeks");
                Assert.AreEqual(offset.y, rod.localPosition.y, 1e-4f, "the rod on the tie's elbow pin");
                Assert.AreEqual(offset.z, rod.localPosition.z, 1e-4f, "the rod on the tie's elbow pin");
                Assert.AreEqual(body.localPosition.x, rod.localPosition.x, 1e-4f, "body and rod in one line");

                // Lift 60 deg up (about the bars' +X), the elbow block turned back as much: Fore rises ~0.19 m, level.
                Vector3 before = fore.position;
                Quaternion turn = fore.rotation;
                lift.localRotation *= Quaternion.Euler(-60f, 0f, 0f);
                tie.localRotation *= Quaternion.Euler(-60f, 0f, 0f);
                mount.localRotation *= Quaternion.Euler(60f, 0f, 0f);
                float rise = Vector3.Dot(fore.position - before, upper.up);
                Assert.AreEqual(0.19f, rise, 0.02f, "the elbow rises");
                Assert.LessOrEqual(Quaternion.Angle(turn, fore.rotation), 0.5f, "the outer link stays level");
            }
            finally
            {
                UnityEditor.PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // ---- carried over from Task 5's own review -------------------------------------------------

        [Test]
        public void LostHandAtTheGrab_TakesHoldAtTheFirstGoodPoint()
        {
            _arm.Value = 0.5f;
            Assert.IsTrue(_arm.BeginGrab(Hand.Left, new Vector3(float.NaN, 0f, 0f)), "the hand has it");
            Assert.IsTrue(_arm.IsHeld);
            Vector3 start = GripNow;
            Hold(Hand.Left, start, 0.2f);   // the first good point takes hold where the grip is: no jump
            Assert.LessOrEqual(Vector3.Distance(start, GripNow), 0.003f);
            Hold(Hand.Left, _arm.GripWorld(0.8f), 1f);
            Assert.AreEqual(0.8f, _arm.Value, 0.01f, "then it follows the hand");
        }

        [Test]
        public void LostHandMidPull_NoJump()
        {
            _arm.Value = 0.5f;
            Assert.IsTrue(_arm.BeginGrab(Hand.Left, GripNow));
            Hold(Hand.Left, GripNow, 0.3f);
            var pose = Pose();
            _arm.Drag(Hand.Left, new Vector3(float.NaN, float.NaN, float.NaN));
            _arm.Tick(Dt);
            AssertSamePose(pose, Pose(), "a lost frame moves nothing");
        }

        [Test]
        public void ValueSetWhileHeld_StaysWhereSet()
        {
            _arm.Value = 0.5f;
            Vector3 hand = GripNow;
            Assert.IsTrue(_arm.BeginGrab(Hand.Left, hand));
            Hold(Hand.Left, hand, 0.3f);
            _arm.Value = 1f;   // a pose set under a holding hand
            var pose = Pose();
            Hold(Hand.Left, hand, 0.5f);
            AssertSamePose(pose, Pose(), "the still hand doesn't pull it back");
            Assert.AreEqual(0, _stowed, "and nothing is raised");
        }

        [Test]
        public void BoundAgainPosed_KeepsItsRests()
        {
            _arm.Value = 1f;
            _arm.Bind(_upper, _fore, _yoke, _screen, Grip);   // a builder binding a placed (posed) arm again
            _arm.Value = 1f;
            AssertTurn(Quaternion.Euler(0f, 180f, 0f), _upper, "shoulder");
            AssertTurn(Quaternion.Euler(-60f, 0f, 0f), _lift, "lift");
            AssertTurn(Quaternion.Euler(10f, 0f, 0f), _screen, "screen tilt");
        }

        [Test]
        public void Demo_CarriesItLikeAHand_AHandTakesItAway()
        {
            // Task 13: the showcase demo carries the screen by its handle, through the same follow as a hand.
            Assert.IsTrue(_arm.DemoGrab(), "the demo takes it");
            Assert.IsTrue(_arm.IsHeld, "held: the screen isn't live under it");
            Assert.IsFalse(_arm.IsHandHeld, "but not by a hand");
            Vector3 to = _arm.GripWorld(0.8f);
            for (int k = 0; k < 90; k++)
            {
                float was = _arm.Value;
                _arm.DemoDrag(to);
                _arm.Tick(Dt);
                Assert.LessOrEqual(_arm.Value - was, _arm.MaxSpeed * Dt + 1e-5f, $"frame {k}: no faster than a hand moves it");
            }

            Assert.AreEqual(0.8f, _arm.Value, 0.01f, "the handle where the demo's hand is");

            // A hand reaches for it: the demo gives it up at once.
            Assert.IsTrue(_arm.BeginGrab(Hand.Left, _screen.TransformPoint(GripL)), "a hand takes it from the demo");
            Assert.IsTrue(_arm.IsHandHeld);
            Assert.IsFalse(_arm.DemoGrab(), "the demo can't take it back");
            var pose = Pose();
            for (int k = 0; k < 30; k++)
            {
                _arm.DemoDrag(_arm.GripWorld(0.3f));
                _arm.Tick(Dt);
            }

            AssertSamePose(pose, Pose(), "the demo moves nothing under a hand");
            _arm.DemoRelease();
            Assert.IsTrue(_arm.IsHandHeld, "nor lets it go");
        }

        [Test]
        public void Demo_LetGoNearHome_GoesHome_NoKick()
        {
            var haptics = WireHaptics();
            int kicks = 0;
            haptics.Pulsed += (h, a, d) => kicks++;

            // A hand pulled it out and let it go there: it stays, and the hand is still the last one on it.
            PullTo(0.8f);
            _arm.EndGrab(Hand.Right);

            Vector3 from = _arm.GripWorld(0.8f), near = _arm.GripWorld(0.1f);
            Assert.IsTrue(_arm.DemoGrab());
            for (int k = 0; k < 90; k++)
            {
                _arm.DemoDrag(Vector3.Lerp(from, near, Mathf.Min(1f, k / 60f)));
                _arm.Tick(Dt);
            }

            _arm.DemoRelease();
            Assert.IsFalse(_arm.IsHeld, "let go");
            Assert.IsTrue(_arm.IsHomeBound, "near home: it goes home");
            for (int k = 0; k < 60; k++) _arm.Tick(Dt);
            Assert.IsTrue(_arm.IsStowed);
            Assert.AreEqual(1, _stowed, "stowed once");
            Assert.AreEqual(0, kicks, "no buzz for the demo, nor for the hand that let go long before");
        }
    }
}
