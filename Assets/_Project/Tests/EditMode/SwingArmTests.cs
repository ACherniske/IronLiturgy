using System.Collections.Generic;
using IronLiturgy.Core;
using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The settings screen's free swing arm (settings screen plan, Task 10) through its grab seam. A rig with
    /// the model's joints (KitSwingScreen.fbx after Task 9: the lift bar's pin 18 mm under the shoulder, the
    /// elbow block 22 cm out, the forearm 20 cm, the screen's hinge 5 cm over the yoke, the parallelogram's
    /// tie and the gas spring's two halves) on a tilted, moved mech, the pilot's eye where the cockpit has it.
    /// What the tests check is read off the posed transforms, not the arm's own maths.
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
        int _stowed;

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
            _arm.BindSurroundings(_eye, null, null);
            _arm.Value = 0f;
            _stowed = 0;
            _arm.Stowed += () => _stowed++;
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

        Vector3 B(float x, float y, float z) => _bracket.TransformPoint(new Vector3(x, y, z));
        Vector3 Dir(float x, float y, float z) => _bracket.TransformDirection(new Vector3(x, y, z));
        Vector3 GripNow => _screen.TransformPoint(Grip);

        // The arm out where the cockpit wants it, and a nearby spot it can reach facing the eye.
        Vector3 OutThere => B(0.12f, 0.33f, 0.18f);

        void Hold(Hand hand, Vector3 at, float seconds)
        {
            for (float t = 0f; t < seconds; t += Dt)
            {
                _arm.Drag(hand, at);
                _arm.Tick(Dt);
            }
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

        [Test]
        public void Held_FollowsTheHand_CappedSpeed()
        {
            _arm.Value = 1f;
            Vector3 start = GripNow;
            Assert.IsTrue(_arm.BeginGrab(Hand.Right, start));
            _arm.Drag(Hand.Right, OutThere);
            _arm.Tick(Dt);
            float moved = Vector3.Distance(start, GripNow);
            Assert.Greater(moved, 0.002f, "it moves toward the hand (deployed sits near the fold: the joint cap holds the first frame back)");
            Assert.LessOrEqual(moved, _arm.MaxSpeed * Dt + 1e-4f, "no faster than its speed: it has weight");
            Assert.IsTrue(_arm.IsMoving);

            // Every frame of the pull, not just the first (near the fold the joints' cap is what holds the first
            // frames back; out in the open, the speed is).
            for (int k = 0; k < 90; k++)
            {
                Vector3 was = GripNow;
                _arm.Drag(Hand.Right, OutThere);
                _arm.Tick(Dt);
                Assert.LessOrEqual(Vector3.Distance(was, GripNow), _arm.MaxSpeed * Dt + 1e-4f, $"frame {k}: no faster than its speed");
            }

            Assert.LessOrEqual(Vector3.Distance(OutThere, GripNow), 0.003f, "the grip under the hand");
            Vector3 centre = _screen.TransformPoint(Face);
            Assert.LessOrEqual(Vector3.Angle(-_screen.forward, _eye.position - centre), 2f, "the face toward the eye");
        }

        [Test]
        public void LetGo_StaysPut()
        {
            _arm.Value = 1f;
            Assert.IsTrue(_arm.BeginGrab(Hand.Left, GripNow));
            Hold(Hand.Left, OutThere, 1.5f);
            _arm.EndGrab(Hand.Left);
            var pose = Pose();
            for (int k = 0; k < 120; k++) _arm.Tick(Dt);
            AssertSamePose(pose, Pose(), "let go, it stays");
            Assert.IsTrue(_arm.IsOut);
            Assert.IsFalse(_arm.IsHomeBound);
            Assert.IsFalse(_arm.IsMoving);
            Assert.AreEqual(0, _stowed);
        }

        [Test]
        public void LetGo_NearHome_GoesHome_StowedOnce()
        {
            Assert.IsTrue(_arm.IsStowed, "starts stowed");
            var home = Pose();
            Vector3 h = GripNow;
            Assert.IsTrue(_arm.BeginGrab(Hand.Left, h));
            Hold(Hand.Left, h + Dir(0.08f, 0.02f, 0f), 0.6f);
            Assert.IsFalse(_arm.IsStowed, "pulled out");
            float off = Vector3.Distance(h, GripNow);
            Assert.Greater(off, 0.05f);
            Assert.Less(off, 0.12f, "but near home");

            _arm.EndGrab(Hand.Left);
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
        public void LetGo_FarFromHome_Stays()
        {
            Vector3 h = GripNow;
            Assert.IsTrue(_arm.BeginGrab(Hand.Left, h));
            Hold(Hand.Left, h + Dir(0.10f, 0.12f, 0.08f), 1f);
            Assert.Greater(Vector3.Distance(h, GripNow), 0.13f, "well out");
            _arm.EndGrab(Hand.Left);
            for (int k = 0; k < 60; k++) _arm.Tick(Dt);
            Assert.IsFalse(_arm.IsHomeBound);
            Assert.IsFalse(_arm.IsStowed);
            Assert.AreEqual(0, _stowed);
        }

        [Test]
        public void Stowed_NeedsBreakOut()
        {
            var home = Pose();
            Vector3 h = GripNow;
            Assert.IsTrue(_arm.BeginGrab(Hand.Left, h));
            Hold(Hand.Left, h + Dir(0.02f, 0f, 0f), 0.5f);
            Assert.IsTrue(_arm.IsStowed, "a small pull (a jolt) doesn't shake it loose");
            AssertSamePose(home, Pose(), "nothing moved");
            Hold(Hand.Left, h + Dir(0.07f, 0f, 0f), 0.5f);
            Assert.IsFalse(_arm.IsStowed, "a real pull brings it out");
            Assert.Greater(Vector3.Distance(h, GripNow), 0.04f);
        }

        [Test]
        public void TorsoMoves_StillHand_NoCreep()
        {
            _arm.Value = 1f;
            Vector3 hand = GripNow;
            Assert.IsTrue(_arm.BeginGrab(Hand.Left, hand));
            Hold(Hand.Left, hand, 0.5f);   // the aim settles under a still hand
            var pose = Pose();
            Vector3 handOnMech = _root.transform.InverseTransformPoint(hand);
            Vector3 start = _root.transform.position;
            Quaternion turn = _root.transform.rotation;
            for (int k = 1; k <= 60; k++)
            {
                // The hip sways the mech 5 cm and a few degrees; the hand (and the eye) ride with it.
                float s = Mathf.Sin(k / 60f * Mathf.PI);
                _root.transform.SetPositionAndRotation(start + new Vector3(0.05f, 0.02f, -0.03f) * s, turn * Quaternion.Euler(2f * s, -3f * s, 1f * s));
                _arm.Drag(Hand.Left, _root.transform.TransformPoint(handOnMech));
                _arm.Tick(Dt);
            }

            AssertSamePose(pose, Pose(), "the mech's sway moves nothing");
        }

        [Test]
        public void EitherHandle_Grabs_OneHandAtATime()
        {
            _arm.Value = 1f;
            Vector3 left = _screen.TransformPoint(GripL);
            Assert.IsTrue(_arm.BeginGrab(Hand.Left, left), "the left handle");
            Assert.IsFalse(_arm.BeginGrab(Hand.Right, GripNow), "one hand at a time");
            var pose = Pose();
            Hold(Hand.Right, GripNow + Dir(0.1f, 0f, 0f), 0.5f);
            AssertSamePose(pose, Pose(), "the other hand moves nothing");
            _arm.EndGrab(Hand.Right);
            Assert.IsTrue(_arm.IsHeld, "nor lets it go");

            Vector3 to = OutThere + Dir(-0.2f, 0f, 0f);
            Hold(Hand.Left, to, 1.5f);
            Assert.LessOrEqual(Vector3.Distance(to, _screen.TransformPoint(GripL)), 0.003f, "the left handle under the left hand");
        }

        [Test]
        public void Dt0_MovesNothing()
        {
            _arm.Value = 1f;
            Assert.IsTrue(_arm.BeginGrab(Hand.Left, GripNow));
            var pose = Pose();
            _arm.Drag(Hand.Left, OutThere);
            _arm.Tick(0f);
            _arm.Tick(-Dt);
            _arm.Tick(float.NaN);
            _arm.Tick(float.PositiveInfinity);
            AssertSamePose(pose, Pose(), "a paused frame moves nothing");
            Assert.IsFalse(_arm.IsMoving);
        }

        [Test]
        public void Tick_NoGarbage()
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                Object.DestroyImmediate(box.GetComponent<Collider>());
                Vector3 home = GripNow;
                Vector3 c = OutThere;
                box.transform.SetParent(_root.transform, false);
                box.transform.position = c + Dir(0.05f, 0f, 0f);   // on the hand's circle: the grip runs into it
                box.transform.localScale = Vector3.one * 0.04f;
                var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(part.GetComponent<Collider>());
                part.transform.SetParent(_screen, false);
                part.transform.localPosition = Grip;
                part.transform.localScale = Vector3.one * 0.1f;
                _arm.Bind(_upper, _fore, _yoke, _screen, Grip);
                _arm.BindSurroundings(_eye, new[] { box.transform }, null);
                _arm.Value = 1f;
                Assert.IsTrue(_arm.BeginGrab(Hand.Left, GripNow));
                for (int k = 0; k < 30; k++) { _arm.Drag(Hand.Left, c + Dir(0.05f * Mathf.Sin(k * 0.2f), 0f, 0.05f * Mathf.Cos(k * 0.2f))); _arm.Tick(Dt); }

                int refused = _arm.Refused;
                long before = System.GC.GetAllocatedBytesForCurrentThread();
                for (int k = 30; k < 150; k++) { _arm.Drag(Hand.Left, c + Dir(0.05f * Mathf.Sin(k * 0.2f), 0f, 0.05f * Mathf.Cos(k * 0.2f))); _arm.Tick(Dt); }
                box.transform.position += Dir(0f, -1f, 0f);   // out of the way home
                for (int k = 0; k < 60; k++) { _arm.Drag(Hand.Left, home + Dir(0.06f, 0f, 0f)); _arm.Tick(Dt); }
                _arm.EndGrab(Hand.Left);
                for (int k = 0; k < 60; k++) _arm.Tick(Dt);
                long after = System.GC.GetAllocatedBytesForCurrentThread();
                Assert.Greater(_arm.Refused, refused, "the rig: the box was in the way (the blocked-step paths ran)");
                Assert.IsTrue(_arm.IsStowed, "the rig: and it went home");
                Assert.AreEqual(0, after - before, "held, moving, blocked, sliding, going home: no garbage");
            }
            finally
            {
                Object.DestroyImmediate(box);
            }
        }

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
            Assert.IsFalse(_arm.IsStowed);
            Assert.IsFalse(_arm.IsStill, "put there: a move");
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

        static void AssertTurn(Quaternion expected, Transform joint, string what) =>
            Assert.Less(Quaternion.Angle(expected, joint.localRotation), 0.05f, what);

        // The most any joint turned between two poses, degrees.
        static float Turn(ArmJoints a, ArmJoints b) =>
            Mathf.Max(Mathf.Max(Mathf.Abs(Mathf.DeltaAngle(a.Shoulder, b.Shoulder)), Mathf.Abs(a.Lift - b.Lift)),
                Mathf.Max(Mathf.Max(Mathf.Abs(Mathf.DeltaAngle(a.Elbow, b.Elbow)), Mathf.Abs(Mathf.DeltaAngle(a.ScreenYaw, b.ScreenYaw))),
                    Mathf.Abs(a.Tilt - b.Tilt)));

        // ---- Task 10 own review ----------------------------------------------------------------------

        [Test]
        public void NearTheFold_NoJointJumps()
        {
            // Stowed, the wrist sits 2 cm off the shoulder's axis: a small move of the grip swings the links far.
            // Pulled every way from there, no joint turns faster than its cap in any frame.
            Vector3 h = GripNow;
            foreach (var dir in new[] { Dir(0.08f, 0f, 0.10f), Dir(0.08f, 0f, -0.10f), Dir(0.06f, 0.10f, 0.05f), Dir(0.10f, 0f, 0f) })
            {
                _arm.Value = 0f;
                Assert.IsTrue(_arm.BeginGrab(Hand.Left, h));
                for (int k = 1; k <= 90; k++)
                {
                    var was = _arm.Joints;
                    _arm.Drag(Hand.Left, h + dir * Mathf.Min(1f, k / 10f));
                    _arm.Tick(Dt);
                    float turn = Turn(was, _arm.Joints);
                    Assert.LessOrEqual(turn, _arm.MaxJointSpeed * Dt + 0.01f, $"toward {dir:F2}, frame {k}: {was} -> {_arm.Joints}");
                }

                Assert.IsFalse(_arm.IsStowed, "it did come out");
                _arm.EndGrab(Hand.Left);
            }
        }

        [Test]
        public void Hitch_MovesNoFurtherThanAShortFrame()
        {
            _arm.Value = 1f;
            Vector3 start = GripNow;
            Assert.IsTrue(_arm.BeginGrab(Hand.Right, start));
            var was = _arm.Joints;
            _arm.Drag(Hand.Right, OutThere);
            _arm.Tick(0.3f);   // the headset hitched (or the app came back into focus)
            Assert.LessOrEqual(Vector3.Distance(start, GripNow), _arm.MaxSpeed * _arm.MaxStepSeconds + 1e-4f, "no further than a short frame's worth");
            Assert.LessOrEqual(Turn(was, _arm.Joints), _arm.MaxJointSpeed * _arm.MaxStepSeconds + 0.01f, "and no joint jumps");
        }

        // A small cube at the grip (the arm's part) and a cube where the grip lies stowed
        // (in the way home), kept away till it's wanted.
        (GameObject part, GameObject block) BlockHome()
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(part.GetComponent<Collider>());
            part.transform.SetParent(_screen, false);
            part.transform.localPosition = Grip;
            part.transform.localScale = Vector3.one * 0.04f;
            var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(block.GetComponent<Collider>());
            block.transform.SetParent(_bracket, false);
            block.transform.position = _screen.TransformPoint(Grip) + Dir(0f, -1f, 0f);
            block.transform.localScale = Vector3.one * 0.04f;
            _arm.Bind(_upper, _fore, _yoke, _screen, Grip);
            _arm.BindSurroundings(_eye, new[] { block.transform }, null);
            return (part, block);
        }

        [Test]
        public void GoingHome_Blocked_WaitsThenGoesOn()
        {
            // The cabin jolts a wall or the console into the way for a moment: it waits, then goes home.
            var (part, block) = BlockHome();
            try
            {
                Vector3 h = GripNow;
                var r = part.GetComponent<Renderer>();
                Bounds home = r.bounds;
                Assert.IsTrue(_arm.BeginGrab(Hand.Left, h));
                Hold(Hand.Left, h + Dir(0.08f, 0.02f, 0f), 0.6f);
                Bounds outB = r.bounds;
                Vector3 inTheWay = home.center;   // where the grip lies stowed: on the way home, a fresh hit
                Assert.IsFalse(new Bounds(inTheWay, Vector3.one * 0.04f).Intersects(outB), $"the rig: clear of the pulled-out screen ({home.center:F3} vs {outB.center:F3})");
                _arm.EndGrab(Hand.Left);
                block.transform.position = inTheWay;                     // the jolt
                for (int k = 0; k < 30; k++) _arm.Tick(Dt);
                Assert.IsTrue(_arm.IsHomeBound, "blocked: it waits, still on its way home");
                Assert.IsFalse(_arm.IsStowed);
                block.transform.position = inTheWay + Dir(0f, -1f, 0f);   // the jolt passes
                for (int k = 0; k < 60; k++) _arm.Tick(Dt);
                Assert.IsTrue(_arm.IsStowed, "and goes on home");
                Assert.AreEqual(1, _stowed);

                // Blocked for good: after a second it gives up and stays out.
                Assert.IsTrue(_arm.BeginGrab(Hand.Left, GripNow));
                Hold(Hand.Left, h + Dir(0.08f, 0.02f, 0f), 0.6f);
                _arm.EndGrab(Hand.Left);
                block.transform.position = inTheWay;
                for (int k = 0; k < 90; k++) _arm.Tick(Dt);
                Assert.IsFalse(_arm.IsHomeBound, "given up");
                Assert.IsTrue(_arm.IsOut, "it stays out");
            }
            finally
            {
                Object.DestroyImmediate(part);
                Object.DestroyImmediate(block);
            }
        }

        [Test]
        public void GrabbedOnTheWayHome_FollowsTheHand()
        {
            Vector3 h = GripNow;
            Assert.IsTrue(_arm.BeginGrab(Hand.Left, h));
            Hold(Hand.Left, h + Dir(0.08f, 0.02f, 0f), 0.6f);
            _arm.EndGrab(Hand.Left);
            _arm.Tick(Dt);
            Assert.IsTrue(_arm.IsHomeBound);
            Vector3 caught = GripNow;
            Assert.IsTrue(_arm.BeginGrab(Hand.Right, caught), "the other hand catches it");
            Assert.IsFalse(_arm.IsHomeBound, "caught: it stops going home");
            Vector3 to = caught + Dir(0.06f, 0.06f, 0.04f);
            Hold(Hand.Right, to, 1f);
            Assert.LessOrEqual(Vector3.Distance(to, GripNow), 0.003f, "and follows the hand");
            Assert.AreEqual(0, _stowed);
        }

        [Test]
        public void KeepOutVolume_KeptOut()
        {
            // A control's whole travel, as a box with nothing to render: kept out as a part's own bounds are.
            Build(Quaternion.Euler(0f, 90f, 0f));
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(part.GetComponent<Collider>());
            part.transform.SetParent(_screen, false);
            part.transform.localPosition = new Vector3(0f, 0.11f, 0f);
            part.transform.localScale = new Vector3(0.3f, 0.2f, 0.03f);
            var stick = new GameObject("Stick").transform;
            stick.SetParent(_bracket, false);
            stick.localPosition = new Vector3(0.2f, 0.25f, 0.2f);
            stick.gameObject.AddComponent<KeepOutVolume>().Set(new Bounds(Vector3.zero, new Vector3(0.08f, 0.3f, 0.08f)));
            _arm.Bind(_upper, _fore, _yoke, _screen, Grip);
            _arm.BindSurroundings(_eye, new[] { stick }, null);
            var box = new Bounds(stick.position, new Vector3(0.08f, 0.3f, 0.08f));   // square on the world: the same box
            var r = part.GetComponent<Renderer>();
            Vector3 h = GripNow;
            Assert.IsTrue(_arm.BeginGrab(Hand.Left, h));
            bool slack(Bounds a) =>
                a.min.x < box.max.x - 0.002f && a.max.x > box.min.x + 0.002f && a.min.y < box.max.y - 0.002f &&
                a.max.y > box.min.y + 0.002f && a.min.z < box.max.z - 0.002f && a.max.z > box.min.z + 0.002f;
            for (int k = 1; k <= 240; k++)
            {
                // The hand sweeps right through the volume and out the far side.
                _arm.Drag(Hand.Left, B(Mathf.Lerp(0.02f, 0.45f, (k % 120) / 120f), 0.28f, Mathf.Lerp(-0.1f, 0.45f, (k % 120) / 120f)));
                _arm.Tick(Dt);
                Assert.IsFalse(slack(r.bounds), $"frame {k}: the screen went into the volume");
            }

            Assert.Greater(_arm.Refused, 0, "the volume was in the way");
        }

        [Test]
        public void KeepOut_DenseGrid_NeverOverlaps()
        {
            // Square on the world (a 90 deg turn): the test's world boxes are then the arm's own boxes.
            Build(Quaternion.Euler(0f, 90f, 0f));
            var made = new List<GameObject>();
            GameObject Box(Transform parent, Vector3 at, Vector3 size)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(g.GetComponent<Collider>());
                g.transform.SetParent(parent, false);
                g.transform.localPosition = at;
                g.transform.localScale = size;
                made.Add(g);
                return g;
            }

            // The arm's parts: the bars, the elbow block, the forearm, the yoke and the screen's housing.
            Box(_lift, new Vector3(0f, 0f, 0.11f), new Vector3(0.016f, 0.016f, 0.24f));
            Box(_tie, new Vector3(0f, 0f, 0.11f), new Vector3(0.012f, 0.012f, 0.24f));
            Box(_mount, new Vector3(0f, 0.01f, 0f), new Vector3(0.04f, 0.05f, 0.04f));
            Box(_fore, new Vector3(0f, 0f, 0.10f), new Vector3(0.03f, 0.02f, 0.22f));
            Box(_yoke, new Vector3(0f, 0.025f, 0f), new Vector3(0.03f, 0.05f, 0.03f));
            Box(_screen, new Vector3(0f, 0.113f, 0.01f), new Vector3(0.34f, 0.26f, 0.07f));

            // A stick and a panel in the arm's reach, and a seat whose knees are too.
            var stick = Box(_bracket, new Vector3(0.30f, -0.05f, 0.25f), new Vector3(0.10f, 0.30f, 0.10f));
            var panel = Box(_bracket, new Vector3(0.15f, 0.10f, 0.50f), new Vector3(0.40f, 0.30f, 0.06f));
            var cabin = Child("Cabin", _bracket, Vector3.zero);
            var seat = Box(cabin, new Vector3(0.45f, -0.30f, -0.30f), new Vector3(0.45f, 0.10f, 0.45f));
            _arm.Bind(_upper, _fore, _yoke, _screen, Grip);
            _arm.BindSurroundings(_eye, new[] { stick.transform, panel.transform }, seat.transform);
            _arm.Value = 1f;

            var parts = new List<Renderer>();
            foreach (var r in _upper.GetComponentsInChildren<MeshRenderer>()) parts.Add(r);
            float seatTop = seat.GetComponent<Renderer>().bounds.max.y;
            Vector3 seatAt = seat.transform.position, knee = new Vector3(0.35f, 0.25f, 0.35f);
            var boxes = new[]
            {
                ("stick", stick.GetComponent<Renderer>().bounds), ("panel", panel.GetComponent<Renderer>().bounds),
                ("left knee", new Bounds(seatAt + Dir(-0.15f, 0f, 0.45f) + Vector3.up * (seatTop - 0.1f - seatAt.y), knee)),
                ("right knee", new Bounds(seatAt + Dir(0.15f, 0f, 0.45f) + Vector3.up * (seatTop - 0.1f - seatAt.y), knee)),
            };

            const float slack = 0.002f;
            bool Overlap(Bounds a, Bounds b) =>
                a.min.x < b.max.x - slack && a.max.x > b.min.x + slack &&
                a.min.y < b.max.y - slack && a.max.y > b.min.y + slack &&
                a.min.z < b.max.z - slack && a.max.z > b.min.z + slack;

            foreach (var r in parts)
            foreach (var (name, b) in boxes)
                Assert.IsFalse(Overlap(r.bounds, b), $"the rig: {r.transform.parent.name} starts clear of the {name}");

            try
            {
                Assert.IsTrue(_arm.BeginGrab(Hand.Right, GripNow));
                int ticks = 0, near = 0;
                float travelled = 0f;
                Vector3 last = GripNow;
                bool flipY = false, flipZ = false;
                // The hand sweeps the reach every 3 cm, row by row (back and forth, so each point is next to the last).
                for (float x = -0.05f; x <= 0.56f; x += 0.03f)
                {
                    flipY = !flipY;
                    for (int iy = 0; iy <= 16; iy++)
                    {
                        float y = flipY ? -0.10f + iy * 0.03f : 0.38f - iy * 0.03f;
                        flipZ = !flipZ;
                        for (int iz = 0; iz <= 32; iz++)
                        {
                            float z = flipZ ? -0.46f + iz * 0.03f : 0.50f - iz * 0.03f;
                            Vector3 hand = B(x, y, z);
                            var was = _arm.Joints;
                            _arm.Drag(Hand.Right, hand);
                            _arm.Tick(Dt);
                            ticks++;
                            float turn = Turn(was, _arm.Joints);
                            if (turn > _arm.MaxJointSpeed * Dt + 0.01f)
                                Assert.Fail($"tick {ticks}, hand ({x:F2}, {y:F2}, {z:F2}): a joint jumped {turn:F1} deg ({was} -> {_arm.Joints})");
                            foreach (var r in parts)
                            foreach (var (name, b) in boxes)
                                if (Overlap(r.bounds, b))
                                    Assert.Fail($"tick {ticks}, hand ({x:F2}, {y:F2}, {z:F2}): {r.transform.parent.name} runs into the {name}");
                            if (Vector3.Distance(hand, GripNow) < 0.03f) near++;
                            travelled += Vector3.Distance(last, GripNow);
                            last = GripNow;
                        }
                    }
                }

                Assert.Greater(ticks, 10000, "a dense sweep");
                Assert.Greater(travelled, 50f, "the arm went all over");
                Assert.Greater(near, 250, "and kept up with the hand where it could (the sweep's 1.8 m/s outruns its 1.5, and near the shoulder's axis the joint cap holds it back)");
                Assert.Greater(_arm.Refused, 100, "the boxes were in its way");
            }
            finally
            {
                foreach (var g in made) Object.DestroyImmediate(g);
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
            _arm.Value = 1f;
            Assert.IsTrue(_arm.BeginGrab(Hand.Left, new Vector3(float.NaN, 0f, 0f)), "the hand has it");
            Assert.IsTrue(_arm.IsHeld);
            Vector3 start = GripNow;
            Hold(Hand.Left, start, 0.2f);   // the first good point takes hold where the grip is: no jump
            Assert.LessOrEqual(Vector3.Distance(start, GripNow), 0.003f);
            Hold(Hand.Left, OutThere, 1.5f);
            Assert.LessOrEqual(Vector3.Distance(OutThere, GripNow), 0.003f, "then it follows the hand");
        }

        [Test]
        public void LostHandMidPull_NoJump()
        {
            _arm.Value = 1f;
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
        public void GoneHome_KicksTheHandThatLetGo()
        {
            var haptics = _root.AddComponent<MechHaptics>();
            var so = new UnityEditor.SerializedObject(_arm);
            so.FindProperty("haptics").objectReferenceValue = haptics;
            so.ApplyModifiedPropertiesWithoutUndo();
            int kicks = 0;
            Hand kicked = Hand.Left;
            haptics.Pulsed += (h, a, d) => { kicks++; kicked = h; };
            Vector3 h0 = GripNow;
            Assert.IsTrue(_arm.BeginGrab(Hand.Right, h0));
            Hold(Hand.Right, h0 + Dir(0.08f, 0.02f, 0f), 0.6f);
            _arm.EndGrab(Hand.Right);
            for (int k = 0; k < 60; k++) _arm.Tick(Dt);
            Assert.AreEqual(1, kicks, "one kick, as it lands home");
            Assert.AreEqual(Hand.Right, kicked);
        }

        [Test]
        public void Demo_CarriesItLikeAHand_AHandTakesItAway()
        {
            // Task 13: the showcase demo carries the screen by its handle, through the same follow as a hand.
            Assert.IsTrue(_arm.DemoGrab(), "the demo takes it");
            Assert.IsTrue(_arm.IsHeld, "held: the screen isn't live under it");
            Assert.IsFalse(_arm.IsHandHeld, "but not by a hand");
            for (int k = 0; k < 120; k++)
            {
                Vector3 was = GripNow;
                _arm.DemoDrag(OutThere);
                _arm.Tick(Dt);
                Assert.LessOrEqual(Vector3.Distance(was, GripNow), _arm.MaxSpeed * Dt + 1e-4f, $"frame {k}: no faster than a hand moves it");
            }

            Assert.LessOrEqual(Vector3.Distance(OutThere, GripNow), 0.003f, "the handle where the demo's hand is");

            // A hand reaches for it: the demo gives it up at once.
            Assert.IsTrue(_arm.BeginGrab(Hand.Left, _screen.TransformPoint(GripL)), "a hand takes it from the demo");
            Assert.IsTrue(_arm.IsHandHeld);
            Assert.IsFalse(_arm.DemoGrab(), "the demo can't take it back");
            var pose = Pose();
            for (int k = 0; k < 30; k++)
            {
                _arm.DemoDrag(OutThere + Dir(-0.15f, 0f, 0f));
                _arm.Tick(Dt);
            }

            AssertSamePose(pose, Pose(), "the demo moves nothing under a hand");
            _arm.DemoRelease();
            Assert.IsTrue(_arm.IsHandHeld, "nor lets it go");
        }

        [Test]
        public void Demo_LetGoNearHome_GoesHome_NoKick()
        {
            var haptics = _root.AddComponent<MechHaptics>();
            var so = new UnityEditor.SerializedObject(_arm);
            so.FindProperty("haptics").objectReferenceValue = haptics;
            so.ApplyModifiedPropertiesWithoutUndo();
            int kicks = 0;
            haptics.Pulsed += (h, a, d) => kicks++;

            // A hand pulled it out and let it go there: it stays, and the hand is still the last one on it.
            Assert.IsTrue(_arm.BeginGrab(Hand.Right, GripNow));
            Hold(Hand.Right, OutThere, 1.5f);
            _arm.EndGrab(Hand.Right);

            Vector3 home = _arm.GripWorld(0f);
            Assert.IsTrue(_arm.DemoGrab());
            for (int k = 0; k < 90; k++)
            {
                _arm.DemoDrag(Vector3.Lerp(OutThere, home, Mathf.Min(1f, k / 60f)));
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

        [Test]
        public void GripWorld_IsWhereValuePutsTheHandle()
        {
            // Held by the left handle first, so a grab's held point can't leak into it.
            _arm.Value = 1f;
            Assert.IsTrue(_arm.BeginGrab(Hand.Left, _screen.TransformPoint(GripL)));
            Hold(Hand.Left, OutThere + Dir(-0.2f, 0f, 0f), 1f);
            _arm.EndGrab(Hand.Left);
            var pose = Pose();
            Vector3[] at = { _arm.GripWorld(0f), _arm.GripWorld(0.5f), _arm.GripWorld(1f) };
            AssertSamePose(pose, Pose(), "it moves nothing");
            float[] values = { 0f, 0.5f, 1f };
            for (int i = 0; i < 3; i++)
            {
                _arm.Value = values[i];
                Assert.LessOrEqual(Vector3.Distance(at[i], GripNow), 1e-4f, "at " + values[i]);
            }
        }
    }
}
