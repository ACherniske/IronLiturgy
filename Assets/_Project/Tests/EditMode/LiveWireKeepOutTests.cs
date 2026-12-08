using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// Settings-screen plan Task 18d: a LiveWire given a ceiling (a transform whose up is out of the cabin)
    /// keeps its rope a radius under it, and given parts to keep out of (their meshes' boxes, scale and all)
    /// keeps it a radius out of them. The rig is the hatch's thin wire with the screen down: from the
    /// tube's back (3.501, up and out) to its roof port 8 mm under the 3.60 ceiling; the jolt is the fitting
    /// test's (4 cm out and down for three frames, then back), which throws a ceilingless wire through.
    /// </summary>
    public class LiveWireKeepOutTests
    {
        const float Dt = 1f / 72f;
        const float Radius = 0.0022f;
        GameObject _rig;

        [TearDown]
        public void TearDown()
        {
            if (_rig != null)
            {
                foreach (var w in _rig.GetComponentsInChildren<LiveWire>(true)) w.Release();
                Object.DestroyImmediate(_rig);
            }
        }

        // The highest free rope point over the second after the jolt, above the ceiling's plane.
        float Jolted(bool withCeiling)
        {
            _rig = new GameObject("Rig") { hideFlags = HideFlags.DontSave };
            var ceiling = new GameObject("Ceiling").transform;
            ceiling.SetParent(_rig.transform, false);
            ceiling.localPosition = new Vector3(0f, 3.60f, 0f);
            var back = new GameObject("Back").transform;
            back.SetParent(_rig.transform, false);
            back.SetPositionAndRotation(new Vector3(0f, 3.501f, 0.037f), Quaternion.LookRotation(new Vector3(0f, 0.62f, 0.78f)));
            var roof = new GameObject("Roof").transform;
            roof.SetParent(_rig.transform, false);
            roof.SetPositionAndRotation(new Vector3(0f, 3.592f, 0.16f), Quaternion.LookRotation(Vector3.down, Vector3.forward));
            var go = new GameObject("Wire", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(_rig.transform, false);
            var wire = go.AddComponent<LiveWire>();
            var so = new SerializedObject(wire);
            so.FindProperty("plateEnd").objectReferenceValue = back;
            so.FindProperty("chairEnd").objectReferenceValue = roof;
            so.FindProperty("hangLength").floatValue = 0.256f;
            so.FindProperty("bend").floatValue = 0.012f;
            so.FindProperty("chairBend").floatValue = 0.012f;
            so.FindProperty("radius").floatValue = Radius;
            so.FindProperty("segments").intValue = 14;
            so.FindProperty("ceiling").objectReferenceValue = withCeiling ? ceiling : null;
            so.ApplyModifiedPropertiesWithoutUndo();

            wire.Init();
            for (int k = 0; k < 144; k++) wire.Tick(Dt);
            for (int k = 0; k < 3; k++)
            {
                _rig.transform.position = new Vector3(0.04f, -0.04f, 0f);
                wire.Tick(Dt);
            }

            _rig.transform.position = Vector3.zero;
            float high = float.MinValue;
            for (int k = 0; k < 72; k++)
            {
                wire.Tick(Dt);
                for (int j = 0; j < wire.Rope.Count; j++)
                    if (wire.Rope.InvMass(j) > 0f) high = Mathf.Max(high, wire.Rope[j].y - ceiling.position.y);
            }

            wire.Release();
            Object.DestroyImmediate(_rig);
            _rig = null;
            return high;
        }

        // A wire between two ports over a tilted, scaled cube (the tube's back cover, about), settled: the deepest
        // a free point gets into the cube's box grown by the radius (positive is in).
        float Draped(bool keepOut)
        {
            _rig = new GameObject("Rig") { hideFlags = HideFlags.DontSave };
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(cube.GetComponent<Collider>());
            cube.transform.SetParent(_rig.transform, false);
            cube.transform.SetPositionAndRotation(new Vector3(0f, 2.62f, 0.04f), Quaternion.Euler(30f, 0f, 0f));
            cube.transform.localScale = new Vector3(0.20f, 0.04f, 0.16f);
            var a = new GameObject("A").transform;
            a.SetParent(_rig.transform, false);
            a.SetPositionAndRotation(new Vector3(-0.06f, 2.70f, 0f), Quaternion.LookRotation(Vector3.down, Vector3.forward));
            var b = new GameObject("B").transform;
            b.SetParent(_rig.transform, false);
            b.SetPositionAndRotation(new Vector3(0.06f, 2.70f, 0.06f), Quaternion.LookRotation(Vector3.down, Vector3.forward));
            var go = new GameObject("Wire", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(_rig.transform, false);
            var wire = go.AddComponent<LiveWire>();
            var so = new SerializedObject(wire);
            so.FindProperty("plateEnd").objectReferenceValue = a;
            so.FindProperty("chairEnd").objectReferenceValue = b;
            so.FindProperty("hangLength").floatValue = 0.30f;
            so.FindProperty("bend").floatValue = 0.01f;
            so.FindProperty("chairBend").floatValue = 0.01f;
            so.FindProperty("radius").floatValue = Radius;
            so.FindProperty("segments").intValue = 14;
            var list = so.FindProperty("keepOut");
            list.arraySize = keepOut ? 1 : 0;
            if (keepOut) list.GetArrayElementAtIndex(0).objectReferenceValue = cube.transform;
            so.ApplyModifiedPropertiesWithoutUndo();

            wire.Init();
            for (int k = 0; k < 216; k++) wire.Tick(Dt);
            Vector3 half = cube.transform.localScale * 0.5f + Vector3.one * Radius;
            float deepest = float.MinValue;
            for (int j = 0; j < wire.Rope.Count; j++)
            {
                if (wire.Rope.InvMass(j) <= 0f) continue;
                Vector3 q = Quaternion.Inverse(cube.transform.rotation) * (wire.Rope[j] - cube.transform.position);
                deepest = Mathf.Max(deepest, Mathf.Min(half.x - Mathf.Abs(q.x), Mathf.Min(half.y - Mathf.Abs(q.y), half.z - Mathf.Abs(q.z))));
            }

            wire.Release();
            Object.DestroyImmediate(_rig);
            _rig = null;
            return deepest;
        }

        [Test]
        public void KeepOut_TheWireRestsOnThePart_NotInIt()
        {
            float without = Draped(false), with = Draped(true);
            TestContext.WriteLine($"deepest into the part: {without * 1000f:F1} mm without, {with * 1000f:F1} mm with");
            Assert.Greater(without, 0.005f, "control: with nothing to keep out of, the slack falls into it");
            Assert.LessOrEqual(with, 1e-4f, "kept out of it, a radius clear");
        }

        [Test]
        public void Ceiling_KeepsTheWireARadiusUnder_ThroughAJolt()
        {
            float without = Jolted(false), with = Jolted(true);
            TestContext.WriteLine($"highest above the ceiling: {without * 1000f:F1} mm without, {with * 1000f:F1} mm with");
            Assert.Greater(without, 0f, "control: with no ceiling the jolt throws the wire through");
            Assert.LessOrEqual(with, -Radius + 1e-4f, "with one, the tube stays under it");
        }
    }
}
