using IronLiturgy.Mech;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The settings screen in a ceiling hatch (settings screen plan Task 18b; overhead design 2026-12-08 section 7,
    /// replacing Task 17's hinge): Kit_FlipScreen.prefab. The same SwingArm drives it: the slide (Upper) drops
    /// Drop straight down on telescoping rods, then the screen turns about its side pivots: stowed glass up just
    /// under the ceiling, its back and label toward the pilot; down, turned DownTilt and facing the pilot (-Z).
    /// The bracket frame is the prefab's: the hatch opening's centre on the ceiling plane at the origin, +Y up into
    /// the roof, -Z toward the pilot. What the tests check is read off the posed transforms and meshes.
    /// </summary>
    public class FlipScreenPrefabTests
    {
        const string PrefabPath = "Assets/_Project/Prefabs/ControlKit/Kit_FlipScreen.prefab";
        const float Dt = 1f / 60f;
        const float DownTilt = 127f;        // stowed (+90) to down (-37), degrees (Task 18d retunes it in place)
        const float Drop = 0.125f;          // the slide's drop, metres
        const float Ceiling = 0f;           // the ceiling plane, in the bracket's frame
        static readonly Vector2 OpeningHalf = new Vector2(0.150f, 0.140f);   // the hatch opening: x, z
        const int MaxTris = 2000;

        GameObject _root;
        Transform _bracket;
        Transform _screen;
        SwingArm _arm;

        [SetUp]
        public void SetUp()
        {
            _root = PrefabUtility.LoadPrefabContents(PrefabPath);
            _bracket = _root.transform.Find("Bracket");
            _arm = _root.GetComponent<SwingArm>();
            _screen = Find(_root.transform, "Screen");
            Assert.IsNotNull(_bracket, "a Bracket under the root");
            Assert.IsNotNull(_arm, "a SwingArm on the root");
            Assert.IsNotNull(_screen, "a Screen in the chain");
            Assert.AreEqual(Vector3.zero, _bracket.position, "the bracket at the prefab's origin");
            Assert.AreEqual(Quaternion.identity, _bracket.rotation, "the bracket square to the prefab");
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null) PrefabUtility.UnloadPrefabContents(_root);
        }

        static Transform Find(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t)
            {
                var hit = Find(c, name);
                if (hit != null) return hit;
            }
            return null;
        }

        // The highest and lowest mesh vertex (world y) of the renderers under t, TextMeshPro left out.
        static Vector2 Heights(Transform t)
        {
            float lo = float.PositiveInfinity, hi = float.NegativeInfinity;
            foreach (var f in t.GetComponentsInChildren<MeshFilter>(true))
            {
                if (f.GetComponent<TMP_Text>() != null || f.sharedMesh == null) continue;
                foreach (var v in f.sharedMesh.vertices)
                {
                    float y = f.transform.TransformPoint(v).y;
                    lo = Mathf.Min(lo, y);
                    hi = Mathf.Max(hi, y);
                }
            }
            return new Vector2(lo, hi);
        }

        // The same, for t's own mesh only (the bracket's children include the whole joint chain).
        static Vector2 OwnHeights(Transform t)
        {
            var f = t.GetComponent<MeshFilter>();
            Assert.IsNotNull(f, t.name + " has a mesh");
            float lo = float.PositiveInfinity, hi = float.NegativeInfinity;
            foreach (var v in f.sharedMesh.vertices)
            {
                float y = t.TransformPoint(v).y;
                lo = Mathf.Min(lo, y);
                hi = Mathf.Max(hi, y);
            }
            return new Vector2(lo, hi);
        }

        Vector3 Grip => _screen.Find("Grip").GetComponent<BoxCollider>().bounds.center;

        // The pivot axis's middle: the screen's origin.
        Vector3 Pivot => _screen.position;

        // A part's mesh bounds in the bracket's frame (only for parts that never turn against it).
        Bounds Local(string name)
        {
            Transform t = Find(_root.transform, name);
            Assert.IsNotNull(t, name);
            Bounds m = t.GetComponent<MeshFilter>().sharedMesh.bounds;
            return new Bounds(_bracket.InverseTransformPoint(t.TransformPoint(m.center)), m.size);
        }

        static float Overlap(Bounds a, Bounds b) => Mathf.Min(a.max.y, b.max.y) - Mathf.Max(a.min.y, b.min.y);

        [Test]
        public void Flip_DropsThenTurns()
        {
            _arm.Value = 0f;
            Vector3 stowedPivot = Pivot;
            Quaternion stowedTurn = _screen.rotation;
            Bounds frame = _bracket.GetComponent<MeshRenderer>().bounds;
            for (int i = 0; i <= 30; i++)
            {
                _arm.Value = 0.30f * i / 30f;
                Assert.Less(Quaternion.Angle(stowedTurn, _screen.rotation), 0.5f, "no turn before 0.30, at " + _arm.Value);
                Assert.Less(Vector3.ProjectOnPlane(Pivot - stowedPivot, Vector3.up).magnitude, 0.001f, "straight down, at " + _arm.Value);
            }
            Assert.Greater(stowedPivot.y - Pivot.y, 0.05f, "it dropped before turning");
            _arm.Value = 0.55f;
            Vector3 dropped = Pivot;
            for (int i = 0; i <= 30; i++)
            {
                _arm.Value = 0.55f + 0.45f * i / 30f;
                Assert.Less(Vector3.Distance(dropped, Pivot), 0.001f, "no drop after 0.55, at " + _arm.Value);
                Assert.Less(Vector3.Angle(_screen.right, _bracket.right), 0.5f, "it turns about the side pivots only, at " + _arm.Value);
            }
            Assert.AreEqual(Drop, stowedPivot.y - Pivot.y, 0.002f, "the whole drop");
            Assert.AreEqual(frame.center, _bracket.GetComponent<MeshRenderer>().bounds.center, "the frame stays put");
        }

        [Test]
        public void Flip_Stowed_GlassUp_BackShowing()
        {
            _arm.Value = 0f;
            Assert.Greater(Vector3.Dot(-_screen.forward, Vector3.up), 0.99f, "stowed, the glass looks up at the ceiling");
            Transform label = Find(_screen, "HazardLabel");
            Assert.Greater(Vector3.Dot(-label.forward, Vector3.down), 0.5f, "the label looks down at the pilot");
            float top = float.NegativeInfinity;
            foreach (Transform c in _screen)
                if (c.name != "CablePorts") top = Mathf.Max(top, Heights(c).y);
            top = Mathf.Max(top, Heights(_screen).y);
            Assert.LessOrEqual(top, Ceiling, "nothing on it pokes into the roof");
            Assert.Greater(top, Ceiling - 0.008f, "it stows up close under the ceiling");
        }

        [Test]
        public void Flip_StowedInsideTheFrame()
        {
            _arm.Value = 0f;
            foreach (var r in _screen.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.GetComponent<TMP_Text>() != null) continue;
                foreach (var v in r.GetComponent<MeshFilter>().sharedMesh.vertices)
                {
                    Vector3 q = _bracket.InverseTransformPoint(r.transform.TransformPoint(v));
                    Assert.LessOrEqual(Mathf.Abs(q.x), OpeningHalf.x, r.name + " inside the opening across: " + q.ToString("F3"));
                    Assert.LessOrEqual(Mathf.Abs(q.z), OpeningHalf.y, r.name + " inside the opening fore and aft: " + q.ToString("F3"));
                }
            }
        }

        [Test]
        public void Flip_StaysUnderTheCeiling()
        {
            for (int i = 0; i <= 20; i++)
            {
                _arm.Value = i / 20f;
                foreach (var r in _root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (r.GetComponent<TMP_Text>() != null) continue;
                    Assert.LessOrEqual(_bracket.InverseTransformPoint(r.bounds.max).y, Ceiling + 0.002f, r.name + " under the ceiling at " + _arm.Value);
                }
            }
        }

        [Test]
        public void Flip_RodsStayNested()
        {
            for (int i = 0; i <= 20; i++)
            {
                _arm.Value = i / 20f;
                Bounds sleeve = Local("Sleeves"), mid = Local("RodMid"), slide = Local("Slide");
                Assert.GreaterOrEqual(Overlap(sleeve, mid), 0.010f, "the sleeve holds the middle tube at " + _arm.Value);
                Assert.GreaterOrEqual(Overlap(mid, slide), 0.010f, "the middle tube holds the rod at " + _arm.Value);
            }
        }

        [Test]
        public void Flip_Down_TurnedDownTilt()
        {
            _arm.Value = 0f;
            Quaternion stowed = _screen.rotation;
            _arm.Value = 1f;
            Assert.IsTrue(_arm.IsOut, "at 1 it is out");
            Assert.AreEqual(DownTilt, Quaternion.Angle(stowed, _screen.rotation), 0.5f, "stowed to down");
            Assert.Greater(Vector3.Dot(-_screen.forward, Vector3.back), 0.7f, "down, the face looks back at the pilot");
            Assert.Greater(Vector3.Dot(-_screen.forward, Vector3.down), 0.4f, "and down to the seat");
            Vector3 glass = Find(_screen, "Display").GetComponent<MeshRenderer>().bounds.center;
            Assert.Less(Vector3.Distance(_arm.FaceCentreWorld, glass), 0.01f, "the arm's face centre is the tube's face (fitting tests aim with it)");
        }

        [TestCase(0.25f)]
        [TestCase(0.5f)]
        [TestCase(0.75f)]
        public void Flip_HandleFollowsTheHand(float target)
        {
            _arm.Value = 0f;
            Assert.Less(Vector3.Distance(Grip, _arm.GripWorld(0f)), 0.005f, "the grab box is where the arm thinks the handle is");
            Assert.IsTrue(_arm.BeginGrab(Hand.Right, Grip));
            const int Steps = 60;
            for (int k = 1; k <= Steps; k++)
            {
                _arm.Drag(Hand.Right, _arm.GripWorld(target * k / Steps));
                _arm.Tick(Dt);
            }
            for (int k = 0; k < 30; k++)
            {
                _arm.Drag(Hand.Right, _arm.GripWorld(target));
                _arm.Tick(Dt);
            }
            Assert.AreEqual(target, _arm.Value, 0.03f, "the hand pulled it there");
            Assert.Less(Vector3.Distance(Grip, _arm.GripWorld(target)), 0.005f, "the handle is under the hand");
            _arm.EndGrab(Hand.Right);
            for (int k = 0; k < 60; k++) _arm.Tick(Dt);
            Assert.AreEqual(target, _arm.Value, 0.03f, "let go there, it stays");
        }

        [Test]
        public void Flip_Parts_KitRules()
        {
            Assert.IsEmpty(_root.GetComponentsInChildren<MeshCollider>(true), "no mesh colliders");
            var boxes = _root.GetComponentsInChildren<Collider>(true);
            Assert.AreEqual(1, boxes.Length, "one grab volume");
            Assert.AreEqual("Grip", boxes[0].name);
            Assert.IsInstanceOf<BoxCollider>(boxes[0]);
            foreach (var f in _root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (f.GetComponent<TMP_Text>() != null || f.sharedMesh == null) continue;
                Assert.Less(f.sharedMesh.triangles.Length / 3, MaxTris, f.name + " under the triangle limit");
                foreach (var m in f.GetComponent<MeshRenderer>().sharedMaterials)
                {
                    Assert.IsNotNull(m, f.name + " has no empty slot");
                    Assert.That(m.name, Does.StartWith("Kit_"), f.name + " uses kit materials");
                }
            }
        }

        // The tube's glow is drawn where the material's _Rect says the face is in the Display mesh: each screen's own.
        static void AssertGlowOnItsGlass(Transform display, string who)
        {
            Mesh face = display.GetComponent<MeshFilter>().sharedMesh;
            foreach (var r in display.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.GetComponent<TMP_Text>() != null || !r.sharedMaterial.HasProperty("_Rect")) continue;
                Vector4 rect = r.sharedMaterial.GetVector("_Rect");
                Assert.AreEqual(face.bounds.center.x, rect.x, 0.001f, who + " " + r.name + ": glow centred across its glass");
                Assert.AreEqual(face.bounds.center.y, rect.y, 0.001f, who + " " + r.name + ": glow centred up its glass");
            }
        }

        [Test]
        public void Flip_AndSwing_GlowOnTheirOwnGlass()
        {
            AssertGlowOnItsGlass(Find(_screen, "Display"), "flip");
            var swing = PrefabUtility.LoadPrefabContents("Assets/_Project/Prefabs/ControlKit/Kit_SwingScreen.prefab");
            try
            {
                AssertGlowOnItsGlass(Find(swing.transform, "Display"), "swing");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(swing);
            }
        }

        [Test]
        public void Flip_HazardLabel_WhiteOnTheTubesAngledFace_NoPlate()
        {
            // Design 13.2 (owner, 2026-12-08): a chipped hazard label instead of the brass plate; moved by the
            // owner onto the tube's angled face on the handle side (facing the pilot, tipped down, when stowed),
            // painted white with black lettering.
            Assert.IsNull(Find(_screen, "NamePlate"), "the brass plate is gone");
            Transform label = Find(_screen, "HazardLabel");
            Assert.IsNotNull(label, "Screen/HazardLabel: it swings with the screen");
            var r = label.GetComponent<MeshRenderer>();
            Assert.IsNotNull(r, "a part you can see");
            Material m = r.sharedMaterial;
            Assert.AreEqual("IronLiturgy/KitLabel", m.shader.name, "chipping paint");
            Texture map = m.GetTexture("_LabelMap");
            Assert.IsNotNull(map, "its lettering");
            Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.Off, r.shadowCastingMode, "paint casts no shadow");
            Assert.IsNull(label.GetComponent<Collider>(), "nothing to catch a hand");
            Color paint = m.GetColor("_PaintColor"), ink = m.GetColor("_InkColor");
            Assert.Greater(Mathf.Min(paint.r, Mathf.Min(paint.g, paint.b)), 0.75f, "white paint");
            Assert.Less(Mathf.Max(ink.r, Mathf.Max(ink.g, ink.b)), 0.1f, "black lettering");

            // In the screen's frame (Task 18b: origin on the pivot axis) the tube's lower face slopes from the
            // housing's back (y -0.065, z -0.0095) to the tube's back (y -0.035, z 0.036), 0.220 wide at the first
            // and 0.150 at the second.
            var front = new Vector3(0f, -0.065f, -0.0095f);
            var back = new Vector3(0f, -0.035f, 0.036f);
            Vector3 up = (front - back).normalized;                    // toward the housing: up from the seat when stowed
            float slope = Vector3.Distance(front, back);
            Vector3 outward = Vector3.Cross(up, Vector3.right);        // away from the tube: (0, -0.835, 0.550)
            float minX = float.MaxValue, maxX = float.MinValue, minS = float.MaxValue, maxS = float.MinValue;
            foreach (var v in label.GetComponent<MeshFilter>().sharedMesh.vertices)
            {
                Vector3 q = _screen.InverseTransformPoint(label.TransformPoint(v));
                float proud = Vector3.Dot(q - front, outward);
                Assert.That(proud, Is.InRange(0.0001f, 0.0008f), "laid just proud of the angled face: " + q.ToString("F4"));
                float s = Vector3.Dot(q - back, up);                   // 0 at the tube's back edge, slope at the housing
                Assert.That(s, Is.InRange(0.002f, slope - 0.002f), "between the face's edges: " + q.ToString("F4"));
                float halfWidth = 0.075f + 0.035f * s / slope;
                Assert.LessOrEqual(Mathf.Abs(q.x), halfWidth - 0.003f, "inside the face's width: " + q.ToString("F4"));
                minX = Mathf.Min(minX, q.x); maxX = Mathf.Max(maxX, q.x);
                minS = Mathf.Min(minS, s); maxS = Mathf.Max(maxS, s);
            }
            Assert.Greater(maxX - minX, 0.13f, "big: most of the face's narrow end");
            Assert.Greater(Vector3.Dot(_screen.InverseTransformDirection(-label.forward), outward), 0.99f, "facing out of the face");
            Assert.Greater(Vector3.Dot(_screen.InverseTransformDirection(label.up), up), 0.99f, "its top toward the housing: upright from the seat when stowed");
            Assert.Greater(Vector3.Dot(_screen.InverseTransformDirection(label.right), Vector3.right), 0.99f, "not mirrored");
            Vector4 size = m.GetVector("_LabelSize");
            Assert.AreEqual(maxX - minX, size.x, 0.001f, "the shader's metres are the label's width");
            Assert.AreEqual(maxS - minS, size.y, 0.001f, "and its height");
            Assert.AreEqual(size.x / size.y, (float)map.width / map.height, 0.03f, "the lettering baked for this label's shape");
        }

        [Test]
        public void Flip_CablePorts_Present()
        {
            for (int i = 0; i < 3; i++)
            {
                Transform back = Find(_screen, "Back" + i), roof = Find(_bracket, "Roof" + i);
                Assert.IsNotNull(back, "Back" + i + " on the screen");
                Assert.IsNotNull(roof, "Roof" + i + " on the plate");
                Assert.Greater(Vector3.Dot(back.forward, _screen.forward), 0.5f, "Back" + i + " leaves out of the screen's back");
                Assert.Less(Vector3.Dot(roof.forward, _bracket.up), -0.7f, "Roof" + i + " leaves down out of the plate");
            }
        }

        [Test]
        public void Flip_Screen_Wired()
        {
            var settings = _root.GetComponent<SettingsScreen>();
            Assert.IsNotNull(settings, "a SettingsScreen on the root");
            var so = new SerializedObject(settings);
            Assert.AreSame(_arm, so.FindProperty("arm").objectReferenceValue, "the screen reads the arm");
            var keys = so.FindProperty("keys");
            Assert.AreEqual(10, keys.arraySize, "ten keys");
            for (int i = 0; i < keys.arraySize; i++)
                Assert.IsNotNull(keys.GetArrayElementAtIndex(i).objectReferenceValue, "key " + i + " wired");
            Assert.IsNotNull(so.FindProperty("title").objectReferenceValue, "the title line");
            Assert.IsNotNull(so.FindProperty("cursor").objectReferenceValue, "the cursor");
        }

        // Headset check (owner, 2026-12-08): "There is z fighting on the bottom surfaces of screen connectors and
        // pistons". No two triangles anywhere in the unit lie in one plane facing the same way and overlap, stowed
        // or down: each pair would flicker (the back glands flush in the tube's back, a collar's bottom on its tube's).
        [Test]
        public void Flip_NoTwoFacesInOnePlane()
        {
            var found = new System.Collections.Generic.List<string>();
            foreach (float value in new[] { 0f, 1f })
            {
                _arm.Value = value;
                var tris = new System.Collections.Generic.List<(string who, Vector3 a, Vector3 b, Vector3 c, Vector3 n, float d)>();
                foreach (var f in _root.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (f.sharedMesh == null || f.GetComponent<TMP_Text>() != null) continue;
                    var vs = f.sharedMesh.vertices;
                    var ix = f.sharedMesh.triangles;
                    for (int i = 0; i < ix.Length; i += 3)
                    {
                        Vector3 a = f.transform.TransformPoint(vs[ix[i]]), b = f.transform.TransformPoint(vs[ix[i + 1]]), c = f.transform.TransformPoint(vs[ix[i + 2]]);
                        Vector3 n = Vector3.Cross(b - a, c - a);
                        if (n.sqrMagnitude < 1e-14f) continue;
                        n.Normalize();
                        tris.Add((f.name, a, b, c, n, Vector3.Dot(n, a)));
                    }
                }

                tris.Sort((p, q) => p.d.CompareTo(q.d));
                for (int i = 0; i < tris.Count; i++)
                for (int j = i + 1; j < tris.Count && tris[j].d - tris[i].d <= 5e-5f; j++)
                {
                    var p = tris[i];
                    var q = tris[j];
                    if (Vector3.Dot(p.n, q.n) < 0.9995f) continue;
                    Vector3 cp = (p.a + p.b + p.c) / 3f, cq = (q.a + q.b + q.c) / 3f;
                    if (!Inside(cq, p.a, p.b, p.c, p.n) && !Inside(cp, q.a, q.b, q.c, q.n)) continue;
                    string hit = $"value {value}: {p.who} / {q.who} facing {p.n:F2} at {cp:F3}";
                    if (found.Count < 8 && !found.Exists(s => s.StartsWith($"value {value}: {p.who} / {q.who} facing {p.n:F2}")))
                        found.Add(hit);
                }
            }
            Assert.IsEmpty(found, "faces in one plane:\n" + string.Join("\n", found));
        }

        static bool Inside(Vector3 x, Vector3 a, Vector3 b, Vector3 c, Vector3 n) =>
            Vector3.Dot(Vector3.Cross(b - a, x - a), n) > 0f && Vector3.Dot(Vector3.Cross(c - b, x - b), n) > 0f &&
            Vector3.Dot(Vector3.Cross(a - c, x - c), n) > 0f;
    }
}
