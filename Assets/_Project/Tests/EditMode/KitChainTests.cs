using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// K9 T-handle and K10 chain pull (plan 2026-11-29 control kit, Task 9): the chain as a component
    /// through its Tick seam (the handle's held state and travel each frame): the links come down with
    /// the pull; let go with speed, the chain and handle swing about where they leave the bracket. Then
    /// the two prefabs.
    /// </summary>
    public class KitChainTests
    {
        const float Dt = 1f / 72f;
        const float Pitch = 0.012f;

        GameObject _root;
        Transform[] _links;
        Transform _handle;
        ChainPull _chain;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("ChainTest");
            _root.transform.localPosition = new Vector3(0.3f, 1.8f, 0.2f);
            _root.transform.localRotation = Quaternion.Euler(0f, 30f, 0f);
            var model = new GameObject("Model").transform;
            model.SetParent(_root.transform, false);
            _links = new Transform[6];
            for (int i = 0; i < 6; i++)
            {
                _links[i] = new GameObject("Link_" + i).transform;
                _links[i].SetParent(model, false);
                _links[i].localPosition = new Vector3(0f, 0.030f - Pitch * i, 0f);   // the top two inside the guide
                _links[i].localRotation = Quaternion.Euler(0f, i % 2 == 0 ? 0f : 90f, 0f);
            }

            _handle = new GameObject("Handle").transform;
            _handle.SetParent(model, false);
            _handle.localPosition = new Vector3(0f, 0.030f - Pitch * 6, 0f);
            _chain = _root.AddComponent<ChainPull>();
            _chain.Bind(null, _links, _handle, Vector3.zero);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_root);

        void PullAndLetGo(float speedMetresPerSecond)
        {
            _chain.Tick(Dt, true, 0f);
            _chain.Tick(Dt, true, speedMetresPerSecond * Dt);
            _chain.Tick(Dt, false, speedMetresPerSecond * Dt);
        }

        [Test]
        public void Chain_LinksFollowThePull()
        {
            _chain.Tick(Dt, true, 0.02f);
            for (int i = 0; i < 6; i++)
                Assert.That(Vector3.Distance(_links[i].localPosition, new Vector3(0f, 0.010f - Pitch * i, 0f)), Is.LessThan(1e-5f), "link " + i + " 2 cm down");
            Assert.That(Vector3.Distance(_handle.localPosition, new Vector3(0f, 0.010f - Pitch * 6, 0f)), Is.LessThan(1e-5f), "the handle with them");
            Assert.AreEqual(90f, _links[1].localEulerAngles.y, 1e-3f, "each link keeps its turn");
        }

        // Each link aims at the next one's top joint, and (both out of the guide) sits a pitch above it.
        void AssertJoined(string when)
        {
            for (int i = 0; i < 6; i++)
            {
                Vector3 here = _links[i].localPosition;
                Vector3 next = i < 5 ? _links[i + 1].localPosition : _handle.localPosition;
                Quaternion rest = Quaternion.Euler(0f, i % 2 == 0 ? 0f : 90f, 0f);
                Vector3 aim = _links[i].localRotation * Quaternion.Inverse(rest) * Vector3.down;
                Assert.That(Vector3.Angle(aim, next - here), Is.LessThan(2f), when + ": link " + i + " hangs toward the next");
                if (here.y < 0f && next.y < 0f)
                    Assert.AreEqual(Pitch, Vector3.Distance(here, next), Pitch * 0.05f, when + ": link " + i + " joined to the next");
            }
        }

        static float Bend(Transform a, Transform b, int i)
        {
            Quaternion ra = Quaternion.Euler(0f, i % 2 == 0 ? 0f : 90f, 0f), rb = Quaternion.Euler(0f, (i + 1) % 2 == 0 ? 0f : 90f, 0f);
            return Quaternion.Angle(a.localRotation * Quaternion.Inverse(ra), b.localRotation * Quaternion.Inverse(rb));
        }

        [Test]
        public void Chain_Smacked_BendsAtEveryJoint_AndStaysJoined()
        {
            Sweep(new Vector3(-0.06f, -0.025f, 0f), new Vector3(0.06f, -0.025f, 0f), 4);
            float most = 0f;
            for (int t = 0; t < 30; t++)
            {
                _chain.Tick(Dt, false, 0f);
                AssertJoined("tick " + t);
                for (int i = 2; i < 5; i++) most = Mathf.Max(most, Bend(_links[i], _links[i + 1], i));
            }

            Assert.That(most, Is.GreaterThan(3f), "links turn on each other as it swings: a chain, not a rod");
        }

        [Test]
        public void Chain_HeldAtTheHandAndPulled_StaysJoined()
        {
            _chain.Tick(Dt, true, 0.012f, W(new Vector3(0.05f, -0.06f, 0f)));
            AssertJoined("pulled aslant");
            _chain.Tick(Dt, true, 0.012f, W(new Vector3(0.01f, -0.02f, 0f)));   // the hand comes in: the chain goes slack
            for (int t = 0; t < 10; t++) _chain.Tick(Dt, true, 0.012f, W(new Vector3(0.01f, -0.02f, 0f)));
            AssertJoined("slack in the hand");
            Assert.That(Vector3.Distance(_handle.position, W(new Vector3(0.01f, -0.02f, 0f))), Is.LessThan(0.001f), "the handle stays in the hand");
        }

        // The owner, 2026-12-04: held slack, the chain spasmed. The hand holding the handle was also
        // fed in as a free hand, so its ball kept shoving the links beside the handle out while their
        // lengths pulled them back. Held slack and still, at the showcase's 2x, it settles.
        [Test]
        public void Chain_HeldSlack_ItsOwnHandDoesNotKnockIt()
        {
            _root.transform.localScale = Vector3.one * 2f;
            _chain.Bind(null, _links, _handle, Vector3.zero);
            Vector3 hand = W(new Vector3(0.01f, -0.02f, 0f));
            var last = new Vector3[7];
            float most = 0f;
            for (int t = 0; t < 150; t++)
            {
                _chain.HandAt(1, hand);                 // the rig feeds every hand, the holding one too
                _chain.Tick(Dt, true, 0f, hand);
                for (int i = 0; i < 7; i++)
                {
                    Vector3 p = i < 6 ? _links[i].position : _handle.position;
                    if (t >= 120) most = Mathf.Max(most, (p - last[i]).magnitude);
                    last[i] = p;
                }
            }

            Assert.That(most, Is.LessThan(0.0005f), "held slack and still, the chain hangs still in the hand");
            Assert.That(Vector3.Distance(_handle.position, hand), Is.LessThan(0.001f), "the handle in the hand");
        }

        // The owner, 2026-12-04, third pass: a free hand lifted up into the chain made it spasm. Resting
        // under it, tracking jitter moved the hand away from a link now and then, which the knock took
        // for the hand having gone past it and threw the link round the hand's side. At the showcase's
        // 2x, a hand pushed up under the handle and held there jittering 1 mm: the chain rests on it.
        [Test]
        public void Chain_HandRestingUnderIt_Jittering_HangsCalm()
        {
            _root.transform.localScale = Vector3.one * 2f;
            _chain.Bind(null, _links, _handle, Vector3.zero);
            var rnd = new System.Random(5);
            var last = new Vector3[7];
            float most = 0f;
            for (int t = 0; t < 360; t++)
            {
                Vector3 hand = t < 36
                    ? W(Vector3.Lerp(new Vector3(0.002f, -0.092f, 0f), new Vector3(0.002f, -0.0445f, 0f), t / 36f))
                    : W(new Vector3(0.002f, -0.0445f, 0f)) + new Vector3((float)rnd.NextDouble() - 0.5f, (float)rnd.NextDouble() - 0.5f, (float)rnd.NextDouble() - 0.5f) * 0.002f;
                _chain.HandAt(0, hand);
                _chain.Tick(Dt, false, 0f);
                for (int i = 0; i < 7; i++)
                {
                    Vector3 p = i < 6 ? _links[i].position : _handle.position;
                    if (t >= 144) most = Mathf.Max(most, (p - last[i]).magnitude);
                    last[i] = p;
                }
            }

            Assert.That(most, Is.LessThan(0.005f), "resting on a jittering hand, no link jumps");
        }

        // ... and pulled taut and let go, the handle jiggled: the pull springing back yanked the chain up
        // by its first link, and the handle at the end of it flopped about. It's reeled in along its line.
        [Test]
        public void Chain_PulledTautAndLetGo_HandleStaysInLineAsItSpringsBack()
        {
            _root.transform.localScale = Vector3.one * 2f;
            _chain.Bind(null, _links, _handle, Vector3.zero);
            Vector3 dir = Quaternion.AngleAxis(20f, Vector3.forward) * Vector3.down;
            float travel = 0.015f;
            for (int t = 0; t < 36; t++) _chain.Tick(Dt, true, travel, W(dir * (0.042f + travel)));
            float most = 0f;
            for (int t = 0; t < 216; t++)
            {
                travel = Mathf.Max(0f, travel - 0.25f * Dt);   // the showcase chain's spring-back
                _chain.Tick(Dt, false, travel);
                most = Mathf.Max(most, Bend(_links[5], _handle, 5));
            }

            Assert.That(most, Is.LessThan(40f), "the handle swings in line with the chain, not flopping on it");
        }

        // Phase C review finding 1: held taut, the chain's last move was a whole frame's; the first
        // free frame repeated it every sub-step, flinging it several times faster than the hand moved it.
        [TestCase(1f / 72f)]
        [TestCase(1f / 120f)]
        public void Chain_SwungTautAndLetGo_LeavesAtTheHandsSpeed(float dt)
        {
            _root.transform.localScale = Vector3.one * 2f;
            _chain.Bind(null, _links, _handle, Vector3.zero);
            float rate = 1.5f;   // radians a second, swung sideways
            Vector3 At(float angle) => W(Quaternion.AngleAxis(angle * Mathf.Rad2Deg, Vector3.forward) * Vector3.down * 0.042f);
            int n = Mathf.RoundToInt(0.2f / dt);
            Vector3 before = Vector3.zero;
            for (int t = 0; t <= n; t++)
            {
                before = _handle.position;
                _chain.Tick(dt, true, 0f, At(rate * dt * t));
            }

            float held = (_handle.position - before).magnitude;
            Vector3 last = _handle.position;
            _chain.Tick(dt, false, 0f);
            float free = (_handle.position - last).magnitude;
            Assert.That(free / held, Is.InRange(0.6f, 1.4f), "let go, it carries on at the hand's speed, not flung");
        }

        // Phase C review finding 2: the hand that let go was fed in as a knocking ball again at once,
        // still round the handle, and popped it aside. Let go slack, the hand drifting off slowly: the
        // chain falls as if the hand weren't there.
        [Test]
        public void Chain_LetGo_TheReleasingHandDoesNotKnockIt()
        {
            _root.transform.localScale = Vector3.one * 2f;
            Vector3[] Release(bool feed)
            {
                _chain.Bind(null, _links, _handle, Vector3.zero);
                Vector3 hand = W(new Vector3(0.01f, -0.02f, 0f));
                for (int t = 0; t < 60; t++)
                {
                    if (feed) _chain.HandAt(1, hand);
                    _chain.Tick(Dt, true, 0f, hand);
                }

                var path = new Vector3[40];
                for (int t = 0; t < 40; t++)
                {
                    hand += new Vector3(0.02f, 0f, 0f) * Dt;   // drifting off at 2 cm/s
                    if (feed) _chain.HandAt(1, hand);
                    _chain.Tick(Dt, false, 0f);
                    path[t] = _handle.position;
                }

                return path;
            }

            Vector3[] clear = Release(false), fed = Release(true);
            float most = 0f;
            for (int t = 0; t < 40; t++) most = Mathf.Max(most, Vector3.Distance(clear[t], fed[t]));
            Assert.That(most, Is.LessThan(0.003f), "the hand that let go doesn't knock the chain");
        }

        // Phase C review finding 5: one frame with no hand position (lost tracking) took the demo's
        // straight-down branch and snapped a chain held aslant.
        [Test]
        public void Chain_HeldAslant_ALostHandFrame_ChangesNothing()
        {
            Vector3 hand = W(new Vector3(0.03f, -0.035f, 0f));
            for (int t = 0; t < 5; t++) _chain.Tick(Dt, true, 0.004f, hand);
            Vector3 was = _handle.position;
            _chain.Tick(Dt, true, 0.004f, new Vector3(float.NaN, 0f, 0f));
            Assert.That(Vector3.Distance(_handle.position, was), Is.LessThan(0.001f), "a lost frame leaves the chain where it was");
        }

        [Test]
        public void Chain_SteadyLetGo_NoSwing()
        {
            _chain.Tick(Dt, true, 0.02f);
            _chain.Tick(Dt, true, 0.02f);
            _chain.Tick(Dt, false, 0.02f);
            for (int i = 0; i < 8; i++) _chain.Tick(Dt, false, 0.015f);
            Assert.AreEqual(0f, _chain.Swing, 1e-6f, "let go still: no swing");
            Assert.AreEqual(0f, _handle.localPosition.z, 1e-6f);
        }

        [Test]
        public void Chain_ZeroDt_ChangesNothing()
        {
            PullAndLetGo(1.5f);
            _chain.Tick(Dt, false, 0.015f);
            Vector3 pos = _handle.localPosition;
            Quaternion rot = _handle.localRotation;
            float swing = _chain.Swing;
            _chain.Tick(0f, false, 0.015f);
            _chain.Tick(0f, true, 0.015f);
            Assert.AreEqual(swing, _chain.Swing, "a paused frame moves nothing");
            Assert.AreEqual(pos, _handle.localPosition);
            Assert.AreEqual(rot, _handle.localRotation);
            Assert.IsFalse(float.IsNaN(_chain.Swing));
        }

        // ---- a chain that hangs, gets knocked, and follows the hand (owner headset pass 2026-12-04) --

        Vector3 W(Vector3 local) => _links[0].parent.TransformPoint(local);

        /// <summary>A free hand moving along the part's local <paramref name="from"/> to <paramref name="to"/>
        /// over <paramref name="ticks"/> frames, the chain let go.</summary>
        void Sweep(Vector3 from, Vector3 to, int ticks)
        {
            for (int i = 0; i <= ticks; i++)
            {
                _chain.HandAt(0, W(Vector3.Lerp(from, to, i / (float)ticks)));
                _chain.Tick(Dt, false, 0f);
            }
        }

        [Test]
        public void Chain_SmackedByAHand_SwingsThatWay()
        {
            // 2 m/s along +X through the chain, 2.5 cm below where it leaves the guide.
            Sweep(new Vector3(-0.06f, -0.025f, 0f), new Vector3(0.06f, -0.025f, 0f), 4);
            Assert.That(_chain.Swing, Is.GreaterThan(0.1f), "smacked: it swings");
            Assert.That(_handle.localPosition.x, Is.GreaterThan(0.003f), "away from the hand, the way it moved");
            Assert.AreEqual(0f, _handle.localPosition.z, 0.002f, "not sideways");
        }

        [Test]
        public void Chain_HandPassingClear_NoSwing()
        {
            Sweep(new Vector3(-0.06f, -0.025f, 0.10f), new Vector3(0.06f, -0.025f, 0.10f), 4);
            Assert.AreEqual(0f, _chain.Swing, 1e-6f, "10 cm clear of the chain: untouched");
        }

        [Test]
        public void Chain_HandTrackingJump_NoSwing()
        {
            _chain.HandAt(0, W(new Vector3(-0.135f, -0.025f, 0f)));
            _chain.Tick(Dt, false, 0f);
            _chain.HandAt(0, W(new Vector3(0.045f, -0.025f, 0f)));   // 18 cm through the chain in one frame (13 m/s): a lost hand found again
            _chain.Tick(Dt, false, 0f);
            _chain.HandAt(0, W(new Vector3(0.045f, -0.025f, 0f)));
            _chain.Tick(Dt, false, 0f);
            Assert.AreEqual(0f, _chain.Swing, 1e-6f);
        }

        // The mount walking (2.5 m/s, a 3 cm bob at the step rate) at the headset's 72 fps: the handle, seen from the mount,
        // rides smoothly (owner, headset 2026-12-11: the PURGE chain shook aggressively in the walking mech).
        static float Jerk(ChainPull chain, Transform root, Transform handle, out float max)
        {
            const float Dt = 1f / 72f;
            Vector3 start = root.position, a = Vector3.zero, b = Vector3.zero;
            float sum = 0f;
            int n = 0;
            max = 0f;
            for (int f = 0; f < 216; f++)
            {
                float t = f * Dt;
                root.position = start + root.forward * (2.5f * t) + Vector3.up * (0.03f * Mathf.Sin(t * 2f * Mathf.PI * 1.6f));
                chain.Tick(Dt, false, 0f);
                Vector3 p = root.InverseTransformPoint(handle.position);
                if (f >= 38)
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
        public void Chain_MountWalking_HandleRidesSmoothly()
        {
            _chain.Tick(1f / 72f, false, 0f);
            float mean = Jerk(_chain, _root.transform, _handle, out float max);
            Assert.Less(mean, 0.0005f, $"mean jerk {mean * 1000f:F2} mm, max {max * 1000f:F2} mm");
            Assert.Less(max, 0.002f, $"max jerk {max * 1000f:F2} mm");
        }

        [Test]
        public void Chain_MountShoved_StillSwings()
        {
            const float Dt = 1f / 72f;
            for (int f = 0; f < 72; f++) _chain.Tick(Dt, false, 0f);
            Vector3 rest = _root.transform.InverseTransformPoint(_handle.position);
            _root.transform.position += _root.transform.right * 0.04f;   // a jolt's sideways kick
            _chain.Tick(Dt, false, 0f);
            float most = 0f;
            for (int f = 0; f < 36; f++)
            {
                _root.transform.position -= _root.transform.right * (0.04f / 36f);
                _chain.Tick(Dt, false, 0f);
                most = Mathf.Max(most, (_root.transform.InverseTransformPoint(_handle.position) - rest).magnitude);
            }
            Assert.Greater(most, 0.002f, $"the kick still swings the chain a little against its mount ({most * 1000f:F1} mm)");
        }

        [Test]
        public void Chain_SwingSettlesUnderGravity()
        {
            Sweep(new Vector3(-0.06f, -0.025f, 0f), new Vector3(0.06f, -0.025f, 0f), 4);
            for (int i = 0; i < 1500; i++) _chain.Tick(Dt, false, 0f);
            Assert.That(_chain.Swing, Is.LessThan(0.01f), "20 s on: hanging still");
        }

        [Test]
        public void Chain_SwingDiesAwayInAFewSeconds()
        {
            for (int i = 0; i < 3; i++) _chain.Tick(Dt, true, 0f, W(new Vector3(0.05f, -0.05f, 0f)));
            float late = 0f;
            for (int t = 1; t <= 288; t++)
            {
                _chain.Tick(Dt, false, 0f);
                if (t >= 216) late = Mathf.Max(late, _chain.Swing);
            }

            Assert.That(late, Is.LessThan(0.04f), "let go from 45 degrees: under 2 degrees of swing left 3 s on");
        }

        [Test]
        public void Chain_TippedMount_HangsStraightDown()
        {
            _root.transform.rotation = Quaternion.Euler(30f, 0f, 0f);
            for (int i = 0; i < 1500; i++) _chain.Tick(Dt, false, 0f);
            Vector3 hang = _handle.position - W(Vector3.zero);
            Assert.That(Vector3.Angle(Vector3.down, hang), Is.LessThan(2f), "the chain hangs along the world's down, not the mount's");
            Assert.That(_chain.Swing, Is.LessThan(0.01f), "and that is at rest");
        }

        // Held out at 45 degrees and let go: frames until the handle crosses under the guide.
        int HalfSwingTicks()
        {
            for (int i = 0; i < 3; i++) _chain.Tick(Dt, true, 0f, W(new Vector3(0.05f, -0.05f, 0f)));
            for (int i = 1; i < 200; i++)
            {
                _chain.Tick(Dt, false, 0f);
                if (_handle.localPosition.x < 0f) return i;
            }

            return 999;
        }

        [Test]
        public void Chain_SwingTime_FollowsItsLengthInTheWorld()
        {
            int one = HalfSwingTicks();
            _root.transform.localScale = Vector3.one * 2f;
            _chain.Bind(null, _links, _handle, Vector3.zero);
            int two = HalfSwingTicks();
            Assert.That(one, Is.InRange(5, 20), "a 4 cm chain swings down from 45 degrees in about a tenth of a second");
            Assert.AreEqual(Mathf.Sqrt(2f), two / (float)one, 0.25f, "twice the size: root 2 slower, as a real chain twice as long");
        }

        [Test]
        public void Chain_Held_PointsAtTheHand()
        {
            Vector3 hand = new Vector3(0.03f, -0.05f, 0.01f);
            _chain.Tick(Dt, true, 0f, W(hand));
            Assert.That(Vector3.Angle(hand, _handle.localPosition), Is.LessThan(0.5f), "the handle on the line from the guide to the hand");
            Assert.That(Vector3.Angle(hand, _links[4].localPosition), Is.LessThan(0.5f), "and the chain with it");
            Assert.AreEqual(new Vector3(0f, 0.030f, 0f), _links[0].localPosition, "links in the guide stay put");
        }

        [Test]
        public void Chain_Held_TiltStopsShortOfLevel()
        {
            _chain.Tick(Dt, true, 0f, W(new Vector3(0.10f, 0f, 0f)));
            float tilt = Vector3.Angle(Vector3.down, _handle.localPosition);
            Assert.That(tilt, Is.InRange(60f, 70f), "pulled out level: it leans well out, but not up into the bracket");
        }

        [Test]
        public void Chain_SwungByTheHandAndLetGo_SwingsOn()
        {
            for (int i = 0; i <= 5; i++) _chain.Tick(Dt, true, 0f, W(new Vector3(0.01f * i, -0.06f, 0f)));
            float atLetGo = Vector3.Angle(Vector3.down, _handle.localPosition) * Mathf.Deg2Rad;
            _chain.Tick(Dt, false, 0f);
            float most = 0f;
            for (int i = 0; i < 30; i++)
            {
                _chain.Tick(Dt, false, 0f);
                most = Mathf.Max(most, _chain.Swing);
            }

            Assert.That(most, Is.GreaterThan(atLetGo + 0.08f), "let go mid-swing, it carries on past where the hand left it");
        }

        [Test]
        public void Chain_Bound_PullMeasuredAlongTheChain()
        {
            var pull = _root.AddComponent<PullHandle>();
            _chain.Bind(pull, _links, _handle, Vector3.zero);
            float down = pull.DepthOf(W(new Vector3(0f, -0.10f, 0f)));
            float aslant = pull.DepthOf(W(new Vector3(0.0707107f, -0.0707107f, 0f)));
            Assert.AreEqual(down, aslant, 1e-4f, "10 cm from the guide at 45 degrees is as far pulled as 10 cm straight down");
            Assert.AreEqual(0.05f, down - pull.DepthOf(W(new Vector3(0f, -0.05f, 0f))), 1e-4f, "straight down: as before");
        }

        // ---- the prefabs ------------------------------------------------------------------------

        static Object Ref(Object o, string prop) => new UnityEditor.SerializedObject(o).FindProperty(prop).objectReferenceValue;

        [Test]
        public void Kit_THandle_Latches_AndPullsOutOfThePanel()
        {
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/ControlKit/Kit_THandle.prefab");
            Assert.IsNotNull(prefab, "Kit_THandle.prefab exists");
            var pull = prefab.GetComponentInChildren<PullHandle>();
            Assert.IsNotNull(pull);
            var so = new UnityEditor.SerializedObject(pull);
            Assert.IsTrue(so.FindProperty("latching").boolValue, "the T-handle latches out");
            var handle = (Transform)Ref(pull, "handle");
            Assert.AreEqual("Handle", handle.name);
            // The pull runs along the mount's -Y: out of the panel (the part's +Y).
            Assert.That(Vector3.Dot(-pull.transform.up, prefab.transform.up), Is.GreaterThan(0.999f), "pulled straight out of the panel");
            var cols = so.FindProperty("m_Colliders");
            Assert.AreEqual(1, cols.arraySize);
            Assert.IsTrue(((Collider)cols.GetArrayElementAtIndex(0).objectReferenceValue).transform.IsChildOf(handle), "grabbed by its bar");
            var filters = so.FindProperty("m_StartingSelectFilters");
            Assert.AreEqual(1, filters.arraySize);
            Assert.IsInstanceOf<CockpitGrabFilter>(filters.GetArrayElementAtIndex(0).objectReferenceValue);
        }

        [Test]
        public void Kit_ChainPull_HangsFromItsBracket()
        {
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/ControlKit/Kit_ChainPull.prefab");
            Assert.IsNotNull(prefab, "Kit_ChainPull.prefab exists");
            var chain = prefab.GetComponent<ChainPull>();
            var pull = prefab.GetComponent<PullHandle>();
            Assert.IsNotNull(chain);
            Assert.IsNotNull(pull);
            Assert.AreEqual(pull, Ref(chain, "pull"));
            var so = new UnityEditor.SerializedObject(chain);
            var links = so.FindProperty("links");
            Assert.AreEqual(6, links.arraySize);
            for (int i = 0; i < 6; i++) Assert.AreEqual("Link_" + i, links.GetArrayElementAtIndex(i).objectReferenceValue.name);
            var handle = (Transform)Ref(chain, "handle");
            Assert.AreEqual(handle, Ref(pull, "handle"), "one handle");
            Assert.AreEqual("Handle", handle.name);
            Assert.That(Vector3.Dot(-pull.transform.up, prefab.transform.up), Is.LessThan(-0.999f), "pulled straight down");
            Assert.IsFalse(new UnityEditor.SerializedObject(pull).FindProperty("latching").boolValue, "springs back up");
            var cols = new UnityEditor.SerializedObject(pull).FindProperty("m_Colliders");
            Assert.AreEqual(1, cols.arraySize);
            Assert.IsTrue(((Collider)cols.GetArrayElementAtIndex(0).objectReferenceValue).transform.IsChildOf(handle));
        }
    }
}
