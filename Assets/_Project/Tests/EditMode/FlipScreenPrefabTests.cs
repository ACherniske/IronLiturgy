using IronLiturgy.Mech;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The settings screen's overhead flip-down part (settings screen plan Task 17, design 13.1): Kit_FlipScreen.prefab.
    /// The same SwingArm drives it with zero-length links, so only the screen's tilt moves: stowed flat under the
    /// overhead plate, face up against the roof; down, turned DownTilt about the hinge line and facing the pilot (-Z).
    /// The bracket frame is the prefab's: the hinge line along +X through the origin, +Y up to the roof, -Z toward
    /// the pilot. What the tests check is read off the posed transforms and meshes, not the arm's own maths.
    /// </summary>
    public class FlipScreenPrefabTests
    {
        const string PrefabPath = "Assets/_Project/Prefabs/ControlKit/Kit_FlipScreen.prefab";
        const float Dt = 1f / 60f;
        const float DownTilt = 105f;        // stowed to down, degrees (Task 18 may retune it)
        const float PlateTop = 0.020f;      // the overhead plate's top, flush with the roof, above the hinge line
        const float PlateUnder = 0.014f;    // its underside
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

        [Test]
        public void Flip_OnlyTheTiltMoves()
        {
            _arm.Value = 0f;
            Vector2 bracketAt = OwnHeights(_bracket);
            Bounds bracketBox = _bracket.GetComponent<MeshRenderer>().bounds;
            Vector3 a0 = _screen.TransformPoint(new Vector3(-0.1f, 0f, 0f)), b0 = _screen.TransformPoint(new Vector3(0.1f, 0f, 0f));
            Vector3 face0 = -_screen.forward;
            for (int i = 0; i <= 20; i++)
            {
                _arm.Value = i / 20f;
                Assert.AreEqual(bracketBox.center, _bracket.GetComponent<MeshRenderer>().bounds.center, "the bracket stays put at " + _arm.Value);
                Assert.Less(Vector3.Distance(a0, _screen.TransformPoint(new Vector3(-0.1f, 0f, 0f))), 0.001f, "the hinge line's left end stays at " + _arm.Value);
                Assert.Less(Vector3.Distance(b0, _screen.TransformPoint(new Vector3(0.1f, 0f, 0f))), 0.001f, "the hinge line's right end stays at " + _arm.Value);
                Assert.Less(Vector3.Angle(_screen.right, _bracket.right), 0.5f, "the screen turns about the hinge line only, at " + _arm.Value);
            }
            Assert.Greater(Vector3.Angle(face0, -_screen.forward), 90f, "and it does turn");
            Assert.AreEqual(bracketAt, OwnHeights(_bracket), "the plate's mesh unmoved");
        }

        [Test]
        public void Flip_Stowed_FlatUnderThePlate()
        {
            _arm.Value = 0f;
            Assert.Greater(Vector3.Dot(-_screen.forward, Vector3.up), 0.996f, "stowed, the face looks up at the roof");
            Vector2 plate = OwnHeights(_bracket);
            Assert.AreEqual(PlateTop, plate.y, 0.001f, "the plate's top flush with the roof");
            float top = float.NegativeInfinity;
            foreach (Transform c in _screen)
                top = Mathf.Max(top, Heights(c).y);
            top = Mathf.Max(top, _screen.GetComponent<MeshRenderer>().bounds.max.y);
            Assert.LessOrEqual(top, PlateUnder, "nothing on the screen pokes up past the plate's underside");
            Assert.Greater(top, PlateUnder - 0.006f, "the screen sits up close under the plate");
        }

        [Test]
        public void Flip_Down_TurnedDownTilt()
        {
            _arm.Value = 0f;
            Quaternion stowed = _screen.rotation;
            _arm.Value = 1f;
            Assert.IsTrue(_arm.IsOut, "at 1 it is out");
            Assert.AreEqual(DownTilt, Quaternion.Angle(stowed, _screen.rotation), 0.5f, "stowed to down");
            Assert.Less(Vector3.Dot(-_screen.forward, Vector3.forward), -0.9f, "down, the face looks back at the pilot");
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

            // In the screen's frame the tube's lower face slopes from the housing's back (y -0.178, z 0.0225) to
            // the tube's back (y -0.148, z 0.068), 0.220 wide at the first and 0.150 at the second.
            var front = new Vector3(0f, -0.178f, 0.0225f);
            var back = new Vector3(0f, -0.148f, 0.068f);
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
    }
}
