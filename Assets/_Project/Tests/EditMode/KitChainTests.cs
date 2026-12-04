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

        [Test]
        public void Chain_Release_KicksTheSwing()
        {
            PullAndLetGo(1.5f);
            for (int i = 0; i < 8; i++) _chain.Tick(Dt, false, 0.015f);
            Assert.That(Mathf.Abs(_chain.Swing), Is.GreaterThan(0.05f), "let go at 1.5 m/s: it swings");
            Assert.That(Mathf.Abs(_handle.localPosition.z), Is.GreaterThan(0.002f), "the handle swings out of line");
            Vector3 fromPivot = _handle.localPosition;
            Vector3 linkFromPivot = _links[3].localPosition;
            Assert.AreEqual(Vector3.Angle(Vector3.down, fromPivot), Vector3.Angle(Vector3.down, linkFromPivot), 0.1f, "the chain swings as one, about where it leaves the bracket");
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
            _chain.HandAt(0, W(new Vector3(-0.5f, -0.025f, 0f)));
            _chain.Tick(Dt, false, 0f);
            _chain.HandAt(0, W(new Vector3(0f, -0.025f, 0f)));   // half a metre in one frame: a lost hand found again
            _chain.Tick(Dt, false, 0f);
            _chain.HandAt(0, W(new Vector3(0f, -0.025f, 0f)));
            _chain.Tick(Dt, false, 0f);
            Assert.AreEqual(0f, _chain.Swing, 1e-6f);
        }

        [Test]
        public void Chain_SwingSettlesUnderGravity()
        {
            Sweep(new Vector3(-0.06f, -0.025f, 0f), new Vector3(0.06f, -0.025f, 0f), 4);
            for (int i = 0; i < 1500; i++) _chain.Tick(Dt, false, 0f);
            Assert.That(_chain.Swing, Is.LessThan(0.01f), "20 s on: hanging still");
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

        static int HalfSwingTicks(ChainPull chain, Transform handle)
        {
            chain.Tick(Dt, true, 0f);
            chain.Tick(Dt, true, 1.5f * Dt);
            chain.Tick(Dt, false, 1.5f * Dt);
            float first = 0f;
            for (int i = 1; i < 200; i++)
            {
                chain.Tick(Dt, false, 0f);
                float z = handle.localPosition.z;
                if (first == 0f && Mathf.Abs(z) > 1e-4f) first = Mathf.Sign(z);
                else if (first != 0f && Mathf.Sign(z) != first) return i;
            }

            return 999;
        }

        [Test]
        public void Chain_SwingTime_FollowsItsLengthInTheWorld()
        {
            int one = HalfSwingTicks(_chain, _handle);
            _root.transform.localScale = Vector3.one * 2f;
            _chain.Bind(null, _links, _handle, Vector3.zero);
            int two = HalfSwingTicks(_chain, _handle);
            Assert.That(one, Is.InRange(10, 20), "a 4 cm chain swings across in about 0.2 s");
            Assert.AreEqual(Mathf.Sqrt(2f), two / (float)one, 0.2f, "twice the size: root 2 slower, as a real chain twice as long");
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
