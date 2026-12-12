using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The hatch locking handle (overhead panels plan, Task 7): a KitLever whose rest leans 45 degrees
    /// forward, swinging 45 either side: 0 stands it upright (OPEN, up and back), 1 lays it down forward
    /// along the plate (SHUT). SHUT is the last tenth of the travel [0.9, 1]; its gate is turned round (gateBack) at 0.88, just behind SHUT's edge: shut, it is
    /// latched; it comes back only with the handle pulled out along its length (the lift).
    /// Driven through the prefab, as the scene will have it.
    /// </summary>
    public class KitHatchHandleTests
    {
        const string Path = "Assets/_Project/Prefabs/ControlKit/Kit_HatchHandle.prefab";
        const float Dt = 1f / 72f;
        const float GripAt = 0.13f;   // along the handle from the pivot
        GameObject _go;

        [TearDown]
        public void TearDown()
        {
            if (_go != null) Object.DestroyImmediate(_go);
        }

        KitLever Handle(out Transform handle)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Path);
            Assert.IsNotNull(prefab, Path + " exists");
            _go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            handle = _go.transform.Find("KitHatchHandle/Handle");
            Assert.IsNotNull(handle, "the handle");
            return _go.GetComponent<KitLever>();
        }

        /// <summary>A point on the handle's swing, `forward` degrees from upright toward up the panel (-Z), `along` from the pivot.</summary>
        Vector3 At(Transform handle, float forward, float along)
        {
            float a = forward * Mathf.Deg2Rad;
            Vector3 pivot = handle.position;   // the handle's origin is on the axle (when not lifted)
            return pivot + _go.transform.TransformDirection(new Vector3(0f, Mathf.Cos(a), -Mathf.Sin(a))) * along;
        }

        static void Sweep(KitLever lever, System.Func<float, Vector3> at, float from, float to)
        {
            for (int k = 1; k <= 40; k++)
            {
                lever.Drag(Hand.Right, at(Mathf.Lerp(from, to, k / 40f)));
                lever.Tick(Dt);
            }
        }

        /// <summary>The handle's lean from upright, degrees, forward (toward -Z) +.</summary>
        float Lean(Transform handle)
        {
            Vector3 up = _go.transform.InverseTransformDirection(handle.up);
            return Mathf.Atan2(-up.z, up.y) * Mathf.Rad2Deg;
        }

        [Test]
        public void Starts_OPEN()
        {
            var lever = Handle(out Transform handle);
            Assert.AreEqual(0, lever.Band, "OPEN");
            Assert.AreEqual(0f, lever.Normalized, 1e-4f);
            Assert.AreEqual(0f, Lean(handle), 0.5f, "standing upright");
            lever.Tick(Dt);
            Assert.AreEqual(0f, Lean(handle), 0.5f, "and stays there");
        }

        [Test]
        public void Handle_PulledDownAndForward_Latches_SHUT()
        {
            var lever = Handle(out Transform handle);
            int changes = 0, last = -1;
            lever.BandChanged += b => { changes++; last = b; };

            Assert.IsTrue(lever.BeginGrab(Hand.Right, At(handle, 0f, GripAt)));
            Vector3 pivot = handle.position;
            Vector3 Swing(float deg, float along) =>
                pivot + _go.transform.TransformDirection(new Vector3(0f, Mathf.Cos(deg * Mathf.Deg2Rad), -Mathf.Sin(deg * Mathf.Deg2Rad))) * along;
            Sweep(lever, d => Swing(d, GripAt), 0f, 90f);
            Assert.AreEqual(1, lever.Band, "pulled down and forward: SHUT");
            Assert.AreEqual(1, changes, "one click");
            Assert.AreEqual(1, last);
            Assert.AreEqual(90f, Lean(handle), 1f, "lying down forward");
            lever.EndGrab(Hand.Right);
            for (int k = 0; k < 72; k++) lever.Tick(Dt);
            Assert.AreEqual(1, lever.Band, "let go: stays SHUT");

            // Shoved back without pulling it out: the latch holds it.
            Assert.IsTrue(lever.BeginGrab(Hand.Right, Swing(90f, GripAt)));
            Sweep(lever, d => Swing(d, GripAt), 90f, 0f);
            Assert.AreEqual(1, lever.Band, "latched: still SHUT");
            Assert.That(lever.Normalized, Is.GreaterThanOrEqualTo(0.87f), "held at the latch");
            Assert.That(Lean(handle), Is.GreaterThan(78f), "it barely moves");
            lever.EndGrab(Hand.Right);
            for (int k = 0; k < 72; k++) lever.Tick(Dt);
            Assert.AreEqual(1, lever.Band, "let go at the latch: SHUT");

            // Pulled out 20 mm along the handle, it clears the latch and comes up to OPEN.
            Assert.IsTrue(lever.BeginGrab(Hand.Right, Swing(Lean(handle), GripAt)));
            float from = Lean(handle);
            for (int k = 1; k <= 10; k++) { lever.Drag(Hand.Right, Swing(from, GripAt + 0.002f * k)); lever.Tick(Dt); }
            Sweep(lever, d => Swing(d, GripAt + 0.02f), from, 0f);
            Assert.AreEqual(0, lever.Band, "pulled out and up: OPEN");
            Assert.AreEqual(0f, Lean(handle), 1f, "upright");
            lever.EndGrab(Hand.Right);
            Assert.AreEqual(2, changes, "SHUT, OPEN: no click at the latch");
        }

        [Test]
        public void Parts_KitRules()
        {
            const float Tile = 1f / 8f;
            const int TileIndex = 25;
            var lever = Handle(out Transform handle);
            Assert.IsNotNull(_go.GetComponent<KitPart>(), "a KitPart");
            Assert.IsNotNull(_go.GetComponent<PanelMount>(), "a PanelMount");
            var so = new SerializedObject(lever);
            Assert.AreEqual(handle, so.FindProperty("lever").objectReferenceValue, "bound to its handle");
            Assert.IsTrue(so.FindProperty("gateBack").boolValue, "the gate turned round: SHUT latches");
            Assert.AreEqual(45f, so.FindProperty("maxAngle").floatValue, 1e-4f);
            Assert.IsNotNull(_go.transform.Find("KitHatchHandle/Block"), "the pivot block, apart from the Base (panels hide the Base)");
            Assert.AreEqual(1, lever.colliders.Count, "one grab volume");
            Assert.IsTrue(lever.colliders[0].transform.IsChildOf(handle), "on the handle: it moves with it");
            Assert.AreEqual(0, _go.GetComponentsInChildren<MeshCollider>(true).Length, "no mesh collider");

            Bounds plate = _go.transform.Find("KitHatchHandle/Base").GetComponent<MeshFilter>().sharedMesh.bounds;
            Assert.AreEqual(0.060f, plate.size.x, 0.0005f, "60 mm wide");
            Assert.AreEqual(0.180f, plate.size.z, 0.0005f, "180 mm long");
            int tris = 0;
            float x0 = (TileIndex % 8) * Tile, y0 = (TileIndex / 8) * Tile;
            foreach (MeshFilter mf in _go.GetComponentsInChildren<MeshFilter>(true))
            {
                Mesh m = mf.sharedMesh;
                tris += m.triangles.Length / 3;
                foreach (Vector2 p in m.uv)
                {
                    Assert.That(p.x, Is.InRange(x0 - 1e-4f, x0 + Tile + 1e-4f), mf.name + " UV in tile 25");
                    Assert.That(p.y, Is.InRange(y0 - 1e-4f, y0 + Tile + 1e-4f), mf.name + " UV in tile 25");
                }
            }

            Assert.That(tris, Is.LessThan(2000), "under 2,000 triangles");
        }
    }
}
