using System.Collections.Generic;
using System.Linq;
using IronLiturgy.Core;
using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The cockpit fan (deferred clean-up, owner 2026-12-09: "a mounted round fan, like a bus driver's", spun by
    /// FAN; owner 2026-12-11: hung from the top like a bus's): under the overhead over the windscreen's right corner
    /// (the FAN switch's side), aimed at the pilot, on the cockpit's electrics; FAN OFF / LO / HI.
    /// </summary>
    public class CockpitFanTests
    {
        const string ScenePath = "Assets/_Project/Scenes/Cockpit_Fitting.unity";
        const float Dt = 1f / 72f;
        Scene _scene;
        bool _opened;
        Transform _rig;
        CockpitFan _fan;
        ThreeWaySwitch _switch;
        CockpitStartup _startup;

        [SetUp]
        public void SetUp()
        {
            _scene = SceneManager.GetSceneByPath(ScenePath);
            _opened = !_scene.isLoaded;
            if (_opened) _scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            GameObject fitting = _scene.GetRootGameObjects().First(g => g.name == "Fitting");
            _rig = Object.Instantiate(fitting).transform;
            _fan = _rig.GetComponentInChildren<CockpitFan>(true);
            Assert.IsNotNull(_fan, "a cockpit fan");
            _switch = _rig.Find("Panels/Panel_Environment/FAN").GetComponent<ThreeWaySwitch>();
            _startup = _rig.GetComponentInChildren<CockpitStartup>(true);
        }

        [TearDown]
        public void TearDown()
        {
            if (_rig != null) Object.DestroyImmediate(_rig.gameObject);
            if (_opened) EditorSceneManager.CloseScene(_scene, true);
        }

        Transform Blades => (Transform)new SerializedObject(_fan).FindProperty("blades").objectReferenceValue;

        void Run(float seconds)
        {
            for (float t = 0f; t < seconds; t += Dt) _fan.Tick(Dt);
        }

        void SetFan(string printed)
        {
            ThreeWay off = (ThreeWay)new SerializedObject(_switch).FindProperty("start").intValue;   // FAN starts at OFF
            ThreeWay hi = off == ThreeWay.Down ? ThreeWay.Up : ThreeWay.Down;
            _switch.Set(printed == "OFF" ? off : printed == "HI" ? hi : ThreeWay.Centre, false);
        }

        [Test]
        public void Wired_ToFanAndTheCockpitsPower()
        {
            var so = new SerializedObject(_fan);
            Assert.AreSame(_switch, so.FindProperty("fanSwitch").objectReferenceValue, "FAN runs it");
            Assert.AreSame(_startup, so.FindProperty("startup").objectReferenceValue, "on the cockpit's electrics");
            Assert.IsNotNull(Blades, "its blades");
        }

        [Test]
        public void Dead_NothingTurns_PoweredFanLoThenHi()
        {
            _startup.ColdStart();
            SetFan("HI");
            Run(3f);
            Assert.AreEqual(0f, _fan.Revs, 1e-6f, "the key OFF: no power, no fan");
            _startup.PowerUp();
            SetFan("OFF");
            Run(3f);
            Assert.AreEqual(0f, _fan.Revs, 1e-6f, "FAN OFF");
            SetFan("LO");
            Run(3f);
            Assert.AreEqual(CockpitFan.LoRevs, _fan.Revs, 1e-3f, "LO");
            SetFan("HI");
            Run(3f);
            Assert.AreEqual(CockpitFan.HiRevs, _fan.Revs, 1e-3f, "HI");
            SetFan("OFF");
            _fan.Tick(Dt);
            Assert.Greater(_fan.Revs, CockpitFan.HiRevs * 0.9f, "OFF: it coasts, never stops dead");
            Run(CockpitFan.CoastSeconds + 0.2f);
            Assert.AreEqual(0f, _fan.Revs, 1e-6f, "then stops");
        }

        [Test]
        public void Blades_TurnAboutTheHub_ReadableAt72Hz()
        {
            _startup.PowerUp();
            SetFan("HI");
            Run(3f);
            Transform blades = Blades;
            Vector3 hub = blades.position;
            Quaternion was = blades.rotation;
            _fan.Tick(Dt);
            float step = Quaternion.Angle(was, blades.rotation);
            Assert.Greater(step, 5f, "turning");
            Assert.Less(step, 45f, "under 45 deg a frame: four blades never seem to stand or run backwards");
            Assert.Less(Vector3.Distance(hub, blades.position), 1e-5f, "about its hub");
            Quaternion d = blades.rotation * Quaternion.Inverse(was);
            d.ToAngleAxis(out _, out Vector3 spin);
            Vector3 eye = _rig.Find("EyePoint").position;
            Assert.Greater(Mathf.Abs(Vector3.Dot(spin.normalized, (eye - hub).normalized)), 0.97f, "its axis at the pilot");
        }

        [Test]
        public void Hung_UnderTheOverhead_OverTheRightCorner_ClearOfTheShell()
        {
            // Owner 2026-12-11: hung from the top, like a bus's.
            Transform root = _fan.transform;
            var overhead = _rig.Find("Shell/Overhead");
            var probe = overhead.gameObject.AddComponent<MeshCollider>();   // its own surface (the shell's colliders are boxes)
            probe.sharedMesh = overhead.GetComponent<MeshFilter>().sharedMesh;
            Physics.SyncTransforms();
            bool hit = probe.Raycast(new Ray(root.position - root.up * 0.01f, root.up), out RaycastHit under, 0.03f);
            Object.DestroyImmediate(probe);
            Assert.IsTrue(hit, "the overhead above its plate");
            Assert.Less(Mathf.Abs(under.distance - 0.01f), 0.001f, "the plate flush on it, bolted");
            Assert.Greater(Vector3.Dot(root.up, -under.normal), 0.999f, "square to it");
            Vector3 local = _rig.InverseTransformPoint(root.position);
            Assert.Greater(local.x, 0.25f, "over the right corner (FAN's side)");
            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                Vector3 min = _rig.InverseTransformPoint(r.bounds.min), max = _rig.InverseTransformPoint(r.bounds.max);
                Assert.Less(Mathf.Max(min.x, max.x), 0.475f, r.name + " clear of the right wall");
                Assert.Less(Mathf.Max(min.z, max.z), 0.665f, r.name + " clear of the glass");
                foreach (var v in r.GetComponent<MeshFilter>().sharedMesh.vertices)
                {
                    float above = Vector3.Dot(r.transform.TransformPoint(v) - root.position, root.up);
                    if (above > 0.0005f) Assert.Fail(r.name + " above its plate's face by " + above.ToString("F4"));
                }

                Assert.Greater(Mathf.Min(min.y, max.y), 3.05f, r.name + " well up, over the window's top");
            }

            Assert.IsNull(root.GetComponentInChildren<Collider>(), "nothing for a hand or the gaze to catch");
        }

        [Test]
        public void Guard_PaintedBlack_NoChippedSteel()
        {
            // Owner 2026-12-11: the guard black like the bus fan's; its thin wires baked as all edge, so all bare steel.
            Transform guard = _fan.transform.Find("Base/Yoke/Head/Guard");
            Assert.IsNotNull(guard, "the guard its own piece on the head (tilts with it, doesn't spin)");
            var r = guard.GetComponent<Renderer>();
            Color c = r.sharedMaterial.GetColor("_BaseColor");
            Assert.Less(c.maxColorComponent, 0.15f, r.sharedMaterial.name + ": black (Kit_Paint's grey read silver against the window)");
            Assert.Less(r.sharedMaterial.GetFloat("_Metallic"), 0.05f, "a matte black finish, no sheen to catch the window");
            var atlas = new Texture2D(2, 2);
            atlas.LoadImage(System.IO.File.ReadAllBytes("Assets/_Project/Textures/ControlKit/KitMasks.png"));
            float most = 0f;
            foreach (var uv in guard.GetComponent<MeshFilter>().sharedMesh.uv)
                most = Mathf.Max(most, atlas.GetPixelBilinear(uv.x, uv.y).r);
            Object.DestroyImmediate(atlas);
            Assert.Less(most, 0.05f, "no edge wear on it: black all over");
        }

        [Test]
        public void Cord_TwinBlackWires_DownTheStemIntoTheCansBack()
        {
            // Owner, headset 2026-12-11: "I don't see wires going to it. 2 thin black ones with a zip tie would be fine."
            Transform root = _fan.transform, yoke = root.Find("Base/Yoke"), cord = root.Find("Base/Cord");
            Assert.IsNotNull(cord, "a cord on the plate's piece");
            var r = cord.GetComponent<MeshRenderer>();
            Assert.Less(r.sharedMaterial.GetColor("_BaseColor").maxColorComponent, 0.1f, r.sharedMaterial.name + ": black");
            Assert.Less(r.sharedMaterial.GetFloat("_Metallic"), 0.05f, "plastic");
            Mesh mesh = cord.GetComponent<MeshFilter>().sharedMesh;
            Assert.AreEqual(2, Pieces(mesh), "two wires side by side");

            Vector3 top = root.Find("Base").position, down = (yoke.position - top).normalized;
            Vector3 eye = _rig.Find("EyePoint").position, hub = Blades.position, axis = (eye - hub).normalized;
            Vector3 back = hub - axis * 0.084f;   // the back cap's face: hub 52 mm ahead of the can's centre, back 26 + 6 behind
            float plate = 0.004f, collarTop = Vector3.Dot(yoke.position - top, down) - 0.006f;
            float highest = float.MaxValue;
            bool inTheBack = false;
            foreach (var p in mesh.vertices.Select(cord.TransformPoint))
            {
                float along = Vector3.Dot(p - top, down);
                float fromStem = Vector3.ProjectOnPlane(p - top, down).magnitude;
                highest = Mathf.Min(highest, along);
                if (along > plate + 0.0005f && along < collarTop) Assert.Greater(fromStem, 0.0065f - 0.0003f, "outside the stem");
                if (along >= collarTop && along <= collarTop + 0.006f) Assert.Greater(fromStem, 0.010f - 0.0003f, "over the collar, not through it");
                float a = Vector3.Dot(p - back, axis), fromAxis = Vector3.ProjectOnPlane(p - back, axis).magnitude;
                if (a > 0.002f && a < 0.006f) Assert.Greater(fromAxis, 0.026f - 0.0005f, "not through the back cap (26 mm, 6 mm deep)");
                if (a >= 0.006f && a < 0.056f) Assert.Greater(fromAxis, 0.032f - 0.0005f, $"not through the can ({a * 1000f:F1} mm up it)");
                if (Mathf.Abs(a) < 0.002f && fromAxis < 0.024f) inTheBack = true;
            }
            Assert.That(highest, Is.InRange(0f, plate + 0.0005f), "up into the plate's underside, not through the ceiling");
            Assert.IsTrue(inTheBack, "into the motor can's back cap");

            Transform tie = cord.Find("ZipTie");
            Assert.IsNotNull(tie, "a zip tie");
            Assert.Less(tie.GetComponent<MeshRenderer>().sharedMaterial.GetColor("_BaseColor").maxColorComponent, 0.1f, "a black tie");
            Bounds b = tie.GetComponent<MeshRenderer>().bounds;
            float tieAt = Vector3.Dot(b.center - top, down);
            Assert.That(tieAt, Is.InRange(plate + 0.003f, collarTop - 0.003f), "round the stem, between plate and collar");
            Assert.Less(Vector3.ProjectOnPlane(b.center - top, down).magnitude, 0.004f, "round the stem (and the wires), not beside it");
        }

        // Separate pieces in a mesh: triangles joined through shared corners (by position, as tubes split at seams).
        static int Pieces(Mesh mesh)
        {
            var v = mesh.vertices;
            var key = new Dictionary<Vector3Int, int>();
            var id = new int[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                var k = Vector3Int.RoundToInt(v[i] * 1e5f);
                if (!key.TryGetValue(k, out id[i])) key[k] = id[i] = key.Count;
            }
            var parent = Enumerable.Range(0, key.Count).ToArray();
            int Find(int x) { while (parent[x] != x) x = parent[x] = parent[parent[x]]; return x; }
            var t = mesh.triangles;
            for (int i = 0; i < t.Length; i += 3)
            {
                parent[Find(id[t[i + 1]])] = Find(id[t[i]]);
                parent[Find(id[t[i + 2]])] = Find(id[t[i]]);
            }
            return Enumerable.Range(0, key.Count).Select(Find).Distinct().Count();
        }
    }
}
