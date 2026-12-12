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
    /// The lever-lock toggle (overhead panels plan, Task 4): the bat sits in a slot of its collar at
    /// either end of its throw (OFF toward the pilot, ON up the panel) and swings only while pulled
    /// out of the lock. The rule, then the part through its grab seam.
    /// </summary>
    public class LeverLockTests
    {
        const float Throw = LeverLockRule.Throw;

        // ---- the rule --------------------------------------------------------------------------

        [Test]
        public void Rule_PushedWithoutLift_DoesNotMove()
        {
            var r = new LeverLockRule(false);
            Assert.AreEqual(-Throw, r.Angle, 1e-4f, "starts OFF, in the lock toward the pilot");
            r.Step(LeverLockRule.LiftToClear * 0.75f, Throw);
            Assert.IsFalse(r.Lifted, "not out of the lock");
            Assert.AreEqual(-Throw, r.Angle, 1e-4f, "the lock holds it");
            Assert.IsFalse(r.IsOn);
            r.Release();
            Assert.IsFalse(r.IsOn);
        }

        [Test]
        public void Rule_LiftedAndSwung_Flips_DropsIntoTheLock()
        {
            var r = new LeverLockRule(false);
            r.Step(LeverLockRule.LiftToClear, -10f);
            Assert.IsTrue(r.Lifted);
            Assert.AreEqual(-10f, r.Angle, 1e-4f, "lifted, it follows");
            Assert.IsFalse(r.IsOn, "not past the middle yet");
            r.Step(0.005f, 10f);
            Assert.IsTrue(r.IsOn, "past the middle: ON");
            r.Step(0.005f, 60f);
            Assert.AreEqual(Throw, r.Angle, 1e-4f, "no further than the throw");
            r.Step(0.005f, 5f);
            r.Release();
            Assert.IsFalse(r.Lifted);
            Assert.AreEqual(Throw, r.Angle, 1e-4f, "let go, it drops into the ON lock");
            Assert.IsTrue(r.IsOn);
            r.Step(0f, -Throw);
            Assert.AreEqual(Throw, r.Angle, 1e-4f, "and the lock holds it there");
        }

        [Test]
        public void Rule_LiftedNotPastMiddle_GoesBack()
        {
            var r = new LeverLockRule(true);
            Assert.AreEqual(Throw, r.Angle, 1e-4f);
            r.Step(0.005f, 3f);
            Assert.IsTrue(r.IsOn, "short of the middle");
            r.Release();
            Assert.AreEqual(Throw, r.Angle, 1e-4f, "back into the ON lock");
            Assert.IsTrue(r.IsOn);
        }

        // ---- the part --------------------------------------------------------------------------

        GameObject _root;
        Transform _bat;
        LeverLockToggle _part;
        int _changes;
        bool _last;
        const float Reach = 0.03f;   // pivot to where the fingers hold the bat
        static readonly Vector3 Pivot = new Vector3(0f, 0.004f, 0f);

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("LeverLockTest");
            _root.transform.localPosition = new Vector3(0.1f, 1.4f, 0.2f);
            _root.transform.localRotation = Quaternion.Euler(150f, 0f, 0f);   // overhead, face down
            _bat = new GameObject("Bat").transform;
            _bat.SetParent(_root.transform, false);
            _bat.localPosition = Pivot;
            _part = _root.AddComponent<LeverLockToggle>();
            _part.Bind(_bat, false);
            _changes = 0;
            _part.onChanged.AddListener(on => { _changes++; _last = on; });
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_root);

        // A hand at angle a (ON is +, up the panel: the bat's rest -Z), radius r from the pivot, in the world.
        Vector3 At(float a, float r = Reach)
        {
            float rad = a * Mathf.Deg2Rad;
            return _root.transform.TransformPoint(Pivot + new Vector3(0f, Mathf.Cos(rad), -Mathf.Sin(rad)) * r);
        }

        float BatAngle()
        {
            Vector3 up = _root.transform.InverseTransformDirection(_bat.up);
            return Mathf.Atan2(-up.z, up.y) * Mathf.Rad2Deg;
        }

        float BatRise() => Vector3.Distance(_bat.localPosition, Pivot);

        [Test]
        public void Part_GrabLiftSwing_FlipsOnce()
        {
            Assert.AreEqual(-Throw, BatAngle(), 0.01f, "posed OFF");
            Assert.IsTrue(_part.BeginGrab(Hand.Right, At(-Throw)));
            _part.Drag(Hand.Right, At(Throw));
            Assert.AreEqual(-Throw, BatAngle(), 0.01f, "not pulled out: the lock holds it");
            Assert.AreEqual(0, _changes);

            _part.Drag(Hand.Right, At(-Throw, Reach + 0.005f));
            Assert.Greater(BatRise(), 0.0045f, "the bat slides out of the lock with the hand");
            _part.Drag(Hand.Right, At(10f, Reach + 0.005f));
            Assert.AreEqual(10f, BatAngle(), 0.05f, "out, it follows the hand");
            Assert.AreEqual(1, _changes, "past the middle: ON");
            Assert.IsTrue(_last);
            _part.Drag(Hand.Right, At(20f, Reach + 0.005f));
            Assert.AreEqual(1, _changes, "once");

            _part.EndGrab(Hand.Right);
            for (int k = 0; k < 30; k++) _part.Tick(0.02f);
            Assert.AreEqual(Throw, BatAngle(), 0.01f, "dropped into the ON lock");
            Assert.AreEqual(0f, BatRise(), 1e-5f, "seated");
            Assert.IsTrue(_part.IsOn);
            Assert.AreEqual(1, _changes);
        }

        [Test]
        public void TwoHands_OneChange()
        {
            Assert.IsTrue(_part.BeginGrab(Hand.Right, At(-Throw)));
            Assert.IsFalse(_part.BeginGrab(Hand.Left, At(-Throw)), "one holder: the other hand is refused");
            _part.Drag(Hand.Left, At(Throw, Reach + 0.006f));
            Assert.AreEqual(0, _changes, "the other hand moves nothing");
            _part.Drag(Hand.Right, At(Throw, Reach + 0.006f));
            _part.EndGrab(Hand.Left);
            _part.Drag(Hand.Right, At(15f, Reach + 0.006f));
            _part.EndGrab(Hand.Right);
            Assert.AreEqual(1, _changes, "one change");
            Assert.IsTrue(_part.IsOn);

            var a = new GameObject("HandA").AddComponent<NearFarInteractor>();
            var b = new GameObject("HandB").AddComponent<NearFarInteractor>();
            try
            {
                ((IXRSelectInteractable)_part).OnSelectEntering(new SelectEnterEventArgs { interactorObject = a, interactableObject = _part });
                Assert.IsTrue(_part.IsSelectableBy((IXRSelectInteractor)a), "the holder keeps it");
                Assert.IsFalse(_part.IsSelectableBy((IXRSelectInteractor)b), "the other hand can't take it");
            }
            finally
            {
                Object.DestroyImmediate(a.gameObject);
                Object.DestroyImmediate(b.gameObject);
            }
        }

        [Test]
        public void Tick_NoGarbage()
        {
            void Run()
            {
                _part.BeginGrab(Hand.Left, At(BatAngle()));
                float from = BatAngle(), to = -from;
                for (int k = 0; k < 40; k++) { _part.Drag(Hand.Left, At(Mathf.Lerp(from, to, k / 39f), Reach + 0.006f)); _part.Tick(0.02f); }
                _part.EndGrab(Hand.Left);
                for (int k = 0; k < 30; k++) _part.Tick(0.02f);
            }

            Run();
            Run();
            int changes = _changes;
            long before = System.GC.GetAllocatedBytesForCurrentThread();
            Run();
            long after = System.GC.GetAllocatedBytesForCurrentThread();
            Assert.AreEqual(changes + 1, _changes, "the rig: it flipped");
            Assert.AreEqual(0, after - before, "grab, lift, swing, flip, drop: no garbage");
        }
        // ---- the prefab ------------------------------------------------------------------------

        [Test]
        public void Prefab_KitRules()
        {
            const string Path = "Assets/_Project/Prefabs/ControlKit/Kit_LeverLock.prefab";
            const float Tile = 1f / 8f;
            const int TileIndex = 19;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Path);
            Assert.IsNotNull(prefab, Path + " exists");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            try
            {
                Assert.IsNotNull(go.GetComponent<KitPart>(), "a KitPart");
                Assert.IsNotNull(go.GetComponent<PanelMount>(), "a PanelMount");
                var part = go.GetComponent<LeverLockToggle>();
                Assert.IsNotNull(part, "a LeverLockToggle");
                Transform bat = go.transform.Find("KitLeverLock/Bat");
                Assert.IsNotNull(bat, "the bat");
                Assert.AreEqual(bat, new SerializedObject(part).FindProperty("bat").objectReferenceValue, "bound to its bat");
                Assert.IsFalse(part.IsOn, "starts OFF");
                Assert.AreEqual(1, part.colliders.Count, "one grab volume");
                Assert.IsTrue(part.colliders[0].transform.IsChildOf(bat), "on the bat: it swings with it");
                Assert.AreEqual(0, go.GetComponentsInChildren<MeshCollider>(true).Length, "no mesh collider");

                Bounds plate = go.transform.Find("KitLeverLock/Base").GetComponent<MeshFilter>().sharedMesh.bounds;
                Assert.AreEqual(0.030f, plate.size.x, 0.0005f, "30 mm wide");
                Assert.AreEqual(0.046f, plate.size.z, 0.0005f, "46 mm long");
                int tris = 0;
                float x0 = (TileIndex % 8) * Tile, y0 = (TileIndex / 8) * Tile;
                foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>(true))
                {
                    Mesh m = mf.sharedMesh;
                    tris += m.triangles.Length / 3;
                    foreach (Vector2 p in m.uv)
                    {
                        Assert.That(p.x, Is.InRange(x0 - 1e-4f, x0 + Tile + 1e-4f), mf.name + " UV in tile 19");
                        Assert.That(p.y, Is.InRange(y0 - 1e-4f, y0 + Tile + 1e-4f), mf.name + " UV in tile 19");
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
