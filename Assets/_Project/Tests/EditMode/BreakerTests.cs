using IronLiturgy.Core;
using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The push-pull circuit breaker (overhead panels plan, Task 5): its cap pushed in by a fingertip,
    /// pulled out by a grab; out, it stands 5 mm proud and shows the white band. In at full push, out at
    /// full pull, a 1 mm dead band at each end. The rule, then the part, then its prefab.
    /// </summary>
    public class BreakerTests
    {
        const float Travel = BreakerRule.Travel;
        const float Dt = 1f / 72f;

        // ---- the rule --------------------------------------------------------------------------

        [Test]
        public void Rule_InAtFullPush_OutAtFullPull_DeadBandEachEnd()
        {
            var r = new BreakerRule();
            Assert.IsTrue(r.IsIn, "starts in");
            Assert.AreEqual(0f, r.CapOut, 1e-6f);
            r.Pull(0.0035f);
            Assert.IsTrue(r.IsIn, "3.5 mm out: still in (the dead band)");
            r.Pull(0.0042f);
            Assert.IsFalse(r.IsIn, "within 1 mm of full pull: out");
            r.Pull(0.02f);
            Assert.AreEqual(Travel, r.CapOut, 1e-6f, "no further than the travel");
            r.Push(0.0015f);
            Assert.AreEqual(Travel - 0.0015f, r.CapOut, 1e-6f, "pushed 1.5 mm from full out");
            Assert.IsFalse(r.IsIn);
            r.Push(0.0042f);
            Assert.IsTrue(r.IsIn, "within 1 mm of full push: in");
            r.Release();
            Assert.AreEqual(0f, r.CapOut, 1e-6f, "let go in: it latches flush");
        }

        // ---- the part --------------------------------------------------------------------------

        GameObject _root;
        Transform _cap, _left, _right;
        CircuitBreaker _part;
        int _changes;
        bool _last;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("BreakerTest");
            _root.transform.localPosition = new Vector3(-0.2f, 1.45f, 0.25f);
            _root.transform.localRotation = Quaternion.Euler(160f, 20f, 0f);   // overhead, face down
            _left = new GameObject("Left").transform;
            _right = new GameObject("Right").transform;
            _left.SetParent(_root.transform, false);
            _right.SetParent(_root.transform, false);
            _left.localPosition = _right.localPosition = new Vector3(0.3f, 0.3f, 0.3f);   // away
            var tips = _root.AddComponent<Fingertips>();
            tips.Bind(_left, _right, _ => false);
            _cap = new GameObject("Cap").transform;
            _cap.SetParent(_root.transform, false);
            _cap.localPosition = new Vector3(0f, 0.008f, 0f);   // its top face, in
            _part = _root.AddComponent<CircuitBreaker>();
            _part.Bind(_cap, tips);
            _changes = 0;
            _part.onChanged.AddListener(v => { _changes++; _last = v; });
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_root);

        // A point over the cap's centre, y above its top face when in, in the world.
        Vector3 At(float y) => _root.transform.TransformPoint(new Vector3(0f, 0.008f + y, 0f));

        float CapOut() => _cap.localPosition.y - 0.008f;

        void Poke(Transform tip, float y)
        {
            tip.position = At(Travel + 0.01f);   // from above, as a finger comes to it
            _part.Tick(Dt);
            tip.position = At(y);
            _part.Tick(Dt);
        }

        void Away(Transform tip)
        {
            tip.localPosition = new Vector3(0.3f, 0.3f, 0.3f);
            _part.Tick(Dt);
        }

        [Test]
        public void Starts_In()
        {
            Assert.IsTrue(_part.IsIn);
            _part.Tick(Dt);
            Assert.AreEqual(0f, CapOut(), 1e-6f, "flush");
        }

        [Test]
        public void Pushed_GoesIn_PulledOut_ShowsTheBand()
        {
            Assert.IsTrue(_part.BeginGrab(Hand.Right, At(0.002f)));
            _part.Drag(Hand.Right, At(0.002f + 0.0045f));
            Assert.IsFalse(_part.IsIn, "pulled 4.5 mm: out");
            Assert.AreEqual(1, _changes);
            Assert.IsFalse(_last);
            _part.Drag(Hand.Right, At(0.002f + 0.009f));
            _part.EndGrab(Hand.Right);
            _part.Tick(Dt);
            Assert.AreEqual(Travel, CapOut(), 1e-6f, "out the full 5 mm: the band shows");

            Poke(_left, 0.0005f);
            Assert.IsTrue(_part.IsIn, "pushed in");
            Assert.AreEqual(2, _changes);
            Assert.IsTrue(_last);
            Away(_left);
            Assert.AreEqual(0f, CapOut(), 1e-6f, "latched flush");
            Assert.AreEqual(2, _changes);
        }

        [Test]
        public void HalfPush_StaysOut()
        {
            _part.Set(false, false);
            Assert.AreEqual(0, _changes, "set quietly");
            _part.Tick(Dt);
            Assert.AreEqual(Travel, CapOut(), 1e-6f);
            Poke(_right, 0.0024f);
            Assert.AreEqual(0.0024f, CapOut(), 1e-5f, "the finger holds it past half way");
            Assert.IsFalse(_part.IsIn, "not pushed home: still out");
            Away(_right);
            Assert.AreEqual(Travel, CapOut(), 1e-6f, "it springs back out");

            _part.Set(true, false);
            Assert.IsTrue(_part.BeginGrab(Hand.Left, At(0f)));
            _part.Drag(Hand.Left, At(0.0026f));
            Assert.IsTrue(_part.IsIn, "half a pull: still in");
            _part.EndGrab(Hand.Left);
            _part.Tick(Dt);
            Assert.AreEqual(0f, CapOut(), 1e-6f, "back in its latch");
            Assert.AreEqual(0, _changes);
        }

        [Test]
        public void TwoHands_OneChange()
        {
            Assert.IsTrue(_part.BeginGrab(Hand.Right, At(0f)));
            Assert.IsFalse(_part.BeginGrab(Hand.Left, At(0f)), "one holder");
            _part.Drag(Hand.Right, At(0.006f));
            Assert.AreEqual(1, _changes, "pulled out");
            Poke(_left, 0f);
            Assert.IsFalse(_part.IsIn, "a poke while the other hand pulls does nothing");
            Assert.AreEqual(Travel, CapOut(), 1e-6f);
            _part.EndGrab(Hand.Left);
            _part.EndGrab(Hand.Right);
            Away(_left);
            Assert.IsFalse(_part.IsIn);
            Assert.AreEqual(1, _changes, "one change");
        }

        [Test]
        public void Tick_NoGarbage()
        {
            void Run()
            {
                _part.BeginGrab(Hand.Right, At(0f));
                for (int k = 0; k < 20; k++) { _part.Drag(Hand.Right, At(k * 0.0004f)); _part.Tick(Dt); }
                _part.EndGrab(Hand.Right);
                _part.Tick(Dt);
                Poke(_left, 0.0025f);
                for (int k = 0; k < 10; k++) { _left.position = At(0.0025f - k * 0.0003f); _part.Tick(Dt); }
                Away(_left);
            }

            Run();
            Run();
            int changes = _changes;
            long before = System.GC.GetAllocatedBytesForCurrentThread();
            Run();
            long after = System.GC.GetAllocatedBytesForCurrentThread();
            Assert.AreEqual(changes + 2, _changes, "the rig: out and back in");
            Assert.AreEqual(0, after - before, "pulled, let go, pushed home: no garbage");
        }

        // ---- the prefab ------------------------------------------------------------------------

        [Test]
        public void Parts_KitRules()
        {
            const string Path = "Assets/_Project/Prefabs/ControlKit/Kit_Breaker.prefab";
            const float Tile = 1f / 8f;
            const int TileIndex = 20;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Path);
            Assert.IsNotNull(prefab, Path + " exists");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            try
            {
                Assert.IsNotNull(go.GetComponent<KitPart>(), "a KitPart");
                Assert.IsNotNull(go.GetComponent<PanelMount>(), "a PanelMount");
                var part = go.GetComponent<CircuitBreaker>();
                Assert.IsNotNull(part, "a CircuitBreaker");
                Transform cap = go.transform.Find("KitBreaker/Cap");
                Assert.IsNotNull(cap, "the cap");
                Assert.AreEqual(cap, new SerializedObject(part).FindProperty("cap").objectReferenceValue, "bound to its cap");
                Assert.IsTrue(part.IsIn, "starts in");
                Assert.AreEqual(1, part.colliders.Count, "one grab volume");
                Assert.IsTrue(part.colliders[0].transform.IsChildOf(cap), "on the cap: it moves with it");
                Assert.AreEqual(0, go.GetComponentsInChildren<MeshCollider>(true).Length, "no mesh collider");

                Bounds plate = go.transform.Find("KitBreaker/Base").GetComponent<MeshFilter>().sharedMesh.bounds;
                Assert.AreEqual(0.018f, plate.size.x, 0.0005f, "18 mm wide");
                Assert.AreEqual(0.018f, plate.size.z, 0.0005f, "18 mm long");
                int tris = 0;
                float x0 = (TileIndex % 8) * Tile, y0 = (TileIndex / 8) * Tile;
                foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>(true))
                {
                    Mesh m = mf.sharedMesh;
                    tris += m.triangles.Length / 3;
                    foreach (Vector2 p in m.uv)
                    {
                        Assert.That(p.x, Is.InRange(x0 - 1e-4f, x0 + Tile + 1e-4f), mf.name + " UV in tile 20");
                        Assert.That(p.y, Is.InRange(y0 - 1e-4f, y0 + Tile + 1e-4f), mf.name + " UV in tile 20");
                    }
                }
                Assert.That(tris, Is.LessThan(2000), "under 2,000 triangles");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
