using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The settings screen's swing arm (plan 2026-12-05 settings screen, Task 5) through its grab seam.
    /// A rig with the model's joints (KitSwingScreen.fbx: links 22 and 20 cm, the tilt hinge 5 cm over
    /// the wrist, the grip at the screen's edge) on a tilted, moved mech. The handle's path is sampled
    /// from where the posed joints actually put the grip, so the tests don't lean on the arm's own maths.
    /// </summary>
    public class SwingArmTests
    {
        const int Samples = 100;
        const float Dt = 1f / 60f;
        static readonly Vector3 Grip = new Vector3(0.152f, 0.113f, -0.019f);   // in the screen's frame

        GameObject _root;
        Transform _bracket, _upper, _fore, _yoke, _screen;
        SwingArm _arm;
        Vector3[] _path;   // the grip's world point at path number i / Samples (root where it starts)
        int _latched, _unlatched, _stowed;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("SwingArmTest");
            _root.transform.localPosition = new Vector3(-0.6f, 1.2f, 0.4f);
            _root.transform.localRotation = Quaternion.Euler(4f, 90f, -3f);   // on a cabin wall, the mech leaning
            _bracket = Child("Bracket", _root.transform, Vector3.zero);
            _upper = Child("Upper", _bracket, Vector3.zero);
            _fore = Child("Fore", _upper, new Vector3(0f, 0f, 0.22f));
            _yoke = Child("Yoke", _fore, new Vector3(0f, 0f, 0.20f));
            _screen = Child("Screen", _yoke, new Vector3(0f, 0.05f, 0f));
            _arm = _root.AddComponent<SwingArm>();
            _arm.Bind(_upper, _fore, _yoke, _screen, Grip);

            _path = new Vector3[Samples + 1];
            for (int i = 0; i <= Samples; i++)
            {
                _arm.Value = i / (float)Samples;
                _path[i] = _screen.TransformPoint(Grip);
            }

            _arm.Value = 0f;
            _latched = _unlatched = _stowed = 0;
            _arm.Latched += () => _latched++;
            _arm.Unlatched += () => _unlatched++;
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

        // The grip's world point at path number t (between samples, a straight line).
        Vector3 HandleAt(float t)
        {
            float f = Mathf.Clamp01(t) * Samples;
            int i = Mathf.Min((int)f, Samples - 1);
            return Vector3.Lerp(_path[i], _path[i + 1], f - i);
        }

        // Moves a hand from path number a to b over `frames`, then holds it there for `hold` more frames.
        void Sweep(Hand hand, float a, float b, int frames, int hold = 30)
        {
            for (int k = 1; k <= frames + hold; k++)
            {
                _arm.Drag(hand, HandleAt(Mathf.Lerp(a, b, Mathf.Min(1f, k / (float)frames))));
                _arm.Tick(Dt);
            }
        }

        [Test]
        public void SwingArm_PullOut_Latches()
        {
            Assert.IsTrue(_arm.IsStowed, "starts stowed");
            Assert.IsTrue(_arm.BeginGrab(Hand.Left, HandleAt(0f)));
            _arm.Drag(Hand.Left, HandleAt(0.3f));
            _arm.Tick(Dt);
            Assert.IsTrue(_arm.IsMoving, "moving while it follows the hand");
            Sweep(Hand.Left, 0.3f, 1f, 45);
            Assert.IsTrue(_arm.IsLatched, "latched out");
            Assert.AreEqual(1f, _arm.Value, 1e-5f);
            Assert.IsFalse(_arm.IsMoving, "still once latched");
            Assert.AreEqual(1, _latched, "Latched raised once");
            Assert.AreEqual(0, _stowed);
            _arm.EndGrab(Hand.Left);
            Assert.IsFalse(_arm.IsHeld);
            Assert.AreEqual(1f, _arm.Value, 1e-5f, "let go, it stays");
        }

        [Test]
        public void SwingArm_PushHome_Stows()
        {
            _arm.Value = 1f;
            Assert.IsTrue(_arm.IsLatched, "set out: latched");
            Assert.IsTrue(_arm.BeginGrab(Hand.Right, HandleAt(1f)));
            Sweep(Hand.Right, 1f, 0f, 45);
            Assert.IsTrue(_arm.IsStowed, "stowed home");
            Assert.AreEqual(0f, _arm.Value, 1e-5f);
            Assert.AreEqual(1, _unlatched, "Unlatched raised once, leaving the latch");
            Assert.AreEqual(1, _stowed, "Stowed raised once");
            Assert.AreEqual(0, _latched);
        }

        [Test]
        public void SwingArm_SecondHand_Ignored()
        {
            Assert.IsTrue(_arm.BeginGrab(Hand.Left, HandleAt(0f)));
            Assert.IsFalse(_arm.BeginGrab(Hand.Right, HandleAt(0f)), "one holder");
            Sweep(Hand.Right, 0f, 1f, 45);
            Assert.AreEqual(0f, _arm.Value, 1e-5f, "the other hand moves nothing");
            _arm.EndGrab(Hand.Right);
            Assert.IsTrue(_arm.IsHeld, "nor lets it go");
            Sweep(Hand.Left, 0f, 1f, 45);
            Assert.IsTrue(_arm.IsLatched, "the holder still can");
        }

        [Test]
        public void SwingArm_TorsoMoves_StillHand_NoCreep()
        {
            _arm.Value = 0.5f;
            Vector3 hand = HandleAt(0.5f);
            Assert.IsTrue(_arm.BeginGrab(Hand.Left, hand));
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
                Assert.AreEqual(0.5f, _arm.Value, 1e-3f, "frame " + k);
            }
        }

        [Test]
        public void SwingArm_PosesJoints()
        {
            // Half-way between the stowed (180, -180, -90, 0) and deployed (54, -36, -52, 15) poses.
            _arm.Value = 0.5f;
            AssertTurn(Quaternion.Euler(0f, 117f, 0f), _upper, "shoulder");
            AssertTurn(Quaternion.Euler(0f, -108f, 0f), _fore, "elbow");
            AssertTurn(Quaternion.Euler(0f, -71f, 0f), _yoke, "screen yaw");
            AssertTurn(Quaternion.Euler(7.5f, 0f, 0f), _screen, "screen tilt");
            _arm.Value = 1f;
            AssertTurn(Quaternion.Euler(0f, 54f, 0f), _upper, "shoulder, deployed");
            AssertTurn(Quaternion.Euler(15f, 0f, 0f), _screen, "screen tilt, deployed");
            Assert.AreEqual(new Vector3(0f, 0f, 0.22f), _fore.localPosition, "the joints turn, they don't move");
        }

        // ---- Task 9: the lift joint and the left handle ---------------------------------------------

        [Test]
        public void SwingArm_ForeOnAnElbowBlock_StillFollowsTheHand()
        {
            // The model's outer link now hangs off an elbow block on the lift bar (Upper/Lift/ForeMount/Fore):
            // Fore's own local position is zero, so the arm must measure its links in the bracket's frame.
            var root = new GameObject("ElbowBlockRig");
            try
            {
                root.transform.SetPositionAndRotation(_root.transform.position, _root.transform.rotation);
                var upper = Child("Upper", Child("Bracket", root.transform, Vector3.zero), Vector3.zero);
                var mount = Child("ForeMount", Child("Lift", upper, Vector3.zero), new Vector3(0f, 0f, 0.22f));
                var fore = Child("Fore", mount, Vector3.zero);
                var yoke = Child("Yoke", fore, new Vector3(0f, 0f, 0.20f));
                var screen = Child("Screen", yoke, new Vector3(0f, 0.05f, 0f));
                var arm = root.AddComponent<SwingArm>();
                arm.Bind(upper, fore, yoke, screen, Grip);

                var path = new Vector3[Samples + 1];
                for (int i = 0; i <= Samples; i++)
                {
                    arm.Value = i / (float)Samples;
                    path[i] = screen.TransformPoint(Grip);
                }

                // The hand pulls to each point of the path and holds there: the arm stops under the hand.
                foreach (int stop in new[] { 25, 50, 75 })
                {
                    arm.Value = 0f;
                    Assert.IsTrue(arm.BeginGrab(Hand.Left, path[0]));
                    for (int k = 1; k <= 90; k++)
                    {
                        arm.Drag(Hand.Left, path[Mathf.Min(stop, k * stop / 45)]);
                        arm.Tick(Dt);
                    }

                    Assert.AreEqual(stop / (float)Samples, arm.Value, 0.02f, "held at path point " + stop);
                    arm.EndGrab(Hand.Left);
                }
            }
            finally
            {
                Object.DestroyImmediate(root);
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

        // ---- review fixes (Task 5 own review) ----------------------------------------------------

        [Test]
        public void SwingArm_LostHandAtTheGrab_TakesHoldAtTheFirstGoodPoint()
        {
            var lost = new Vector3(float.NaN, 0f, 0f);
            Assert.IsTrue(_arm.BeginGrab(Hand.Left, lost), "the hand has it");
            Assert.IsTrue(_arm.IsHeld);
            Sweep(Hand.Left, 0f, 1f, 45);
            Assert.IsTrue(_arm.IsLatched, "the next good point takes it, and it follows the hand");
        }

        [Test]
        public void SwingArm_LostHandMidPull_NoJump()
        {
            _arm.Value = 0.5f;
            Assert.IsTrue(_arm.BeginGrab(Hand.Left, HandleAt(0.5f)));
            _arm.Drag(Hand.Left, new Vector3(float.NaN, float.NaN, float.NaN));
            _arm.Tick(Dt);
            Assert.AreEqual(0.5f, _arm.Value, 1e-5f, "a lost frame moves nothing");
            _arm.Drag(Hand.Left, HandleAt(0.5f));
            _arm.Tick(Dt);
            Assert.AreEqual(0.5f, _arm.Value, 1e-3f, "and the hand back where it was holds it");
        }

        [Test]
        public void SwingArm_ValueSetWhileHeld_StaysWhereSet()
        {
            _arm.Value = 0.5f;
            Vector3 hand = HandleAt(0.5f);
            Assert.IsTrue(_arm.BeginGrab(Hand.Left, hand));
            _arm.Drag(Hand.Left, hand);
            _arm.Tick(Dt);
            _arm.Value = 1f;   // a saved pose restored under a holding hand
            for (int k = 0; k < 30; k++)
            {
                _arm.Drag(Hand.Left, hand);
                _arm.Tick(Dt);
            }

            Assert.AreEqual(1f, _arm.Value, 1e-5f, "the still hand doesn't pull it back");
            Assert.AreEqual(0, _unlatched + _latched + _stowed, "and nothing is raised");
        }

        [Test]
        public void SwingArm_OffTheLatchAndBack_CountsEachTime()
        {
            Assert.IsTrue(_arm.BeginGrab(Hand.Left, HandleAt(0f)));
            Sweep(Hand.Left, 0f, 1f, 45);
            Sweep(Hand.Left, 1f, 0.5f, 30);
            Assert.IsFalse(_arm.IsLatched, "pulled off the latch");
            Sweep(Hand.Left, 0.5f, 1f, 30);
            Assert.IsTrue(_arm.IsLatched);
            Assert.AreEqual(2, _latched, "Latched each time");
            Assert.AreEqual(1, _unlatched, "Unlatched once");
            Assert.AreEqual(0, _stowed, "Stowed never raised");
        }

        [Test]
        public void SwingArm_Latch_KicksTheHoldingHand()
        {
            var haptics = _root.AddComponent<MechHaptics>();
            var so = new UnityEditor.SerializedObject(_arm);
            so.FindProperty("haptics").objectReferenceValue = haptics;
            so.ApplyModifiedPropertiesWithoutUndo();
            int kicks = 0;
            Hand kicked = Hand.Left;
            haptics.Pulsed += (h, a, d) => { kicks++; kicked = h; };
            Assert.IsTrue(_arm.BeginGrab(Hand.Right, HandleAt(0f)));
            Sweep(Hand.Right, 0f, 1f, 45);
            Assert.AreEqual(1, kicks, "one kick, at the latch");
            Assert.AreEqual(Hand.Right, kicked);
        }

        [Test]
        public void SwingArm_BoundAgainPosed_KeepsItsRests()
        {
            _arm.Value = 1f;
            _arm.Bind(_upper, _fore, _yoke, _screen, Grip);   // a builder binding a placed (posed) arm again
            _arm.Value = 0.5f;
            AssertTurn(Quaternion.Euler(0f, 117f, 0f), _upper, "shoulder");
            AssertTurn(Quaternion.Euler(7.5f, 0f, 0f), _screen, "screen tilt");
        }

        static void AssertTurn(Quaternion expected, Transform joint, string what) =>
            Assert.Less(Quaternion.Angle(expected, joint.localRotation), 0.01f, what);

        [Test]
        public void SwingArm_ZeroDt_ChangesNothing()
        {
            Assert.IsTrue(_arm.BeginGrab(Hand.Left, HandleAt(0f)));
            Quaternion before = _upper.localRotation;
            _arm.Drag(Hand.Left, HandleAt(0.5f));
            _arm.Tick(0f);
            _arm.Tick(-Dt);
            _arm.Tick(float.NaN);
            Assert.AreEqual(0f, _arm.Value, 1e-6f, "a paused frame moves nothing");
            Assert.IsFalse(_arm.IsMoving);
            Assert.AreEqual(before, _upper.localRotation);
            Assert.AreEqual(0, _unlatched + _latched + _stowed, "and raises nothing");
        }
    }
}
