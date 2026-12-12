using System.Linq;
using IronLiturgy.Core;
using IronLiturgy.Mech;
using NUnit.Framework;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// Cockpit shell blockout, Task 2: the fitting scene. The empty shell from Blender at today's eye
    /// point, a seated rig, a cabin light inside and scenery outside; no controls of any kind. Reads the
    /// scene as saved (opened additively if it is not the open scene); nothing saved.
    /// </summary>
    public class CockpitFittingTests
    {
        const string ScenePath = "Assets/_Project/Scenes/Cockpit_Fitting.unity";
        const string ProvingGround = "Assets/_Project/Scenes/ProvingGround.unity";
        const string MaterialsDir = "Assets/_Project/Materials/Cockpit/";
        const string GlassPath = MaterialsDir + "Finish/Finish_Glass.mat";   // cockpit finish Task 2: the shell on Finish materials
        const string ChairPrefab = "Assets/_Project/Prefabs/Cockpit/PilotChair.prefab";
        const float FloorY = 2.05f;
        static readonly Vector3 Eye = new Vector3(0f, 3.20f, -0.25f);
        static readonly string[] Pieces =
            { "Body", "Footwell", "FrontPanel", "Console_L", "Console_R", "WindowFrame", "Glass", "Overhead" };   // move plan Task 3: the wiper gone (the shutter closes over the glass)

        Scene _scene;
        bool _opened;
        bool _listed;
        Transform _fitting;

        [SetUp]
        public void SetUp()
        {
            Assert.IsTrue(System.IO.File.Exists(ScenePath), "no " + ScenePath);
            _scene = SceneManager.GetSceneByPath(ScenePath);
            _listed = _scene.IsValid();
            _opened = !_scene.isLoaded;
            if (_opened) _scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            _fitting = _scene.GetRootGameObjects().FirstOrDefault(g => g.name == "Fitting")?.transform;
            Assert.IsNotNull(_fitting, "a root Fitting");
        }

        [TearDown]
        public void TearDown()
        {
            if (_opened && _scene.IsValid()) EditorSceneManager.CloseScene(_scene, !_listed);
        }

        T[] All<T>() where T : Component =>
            _scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true)).ToArray();

        Transform Piece(string name)
        {
            Transform shell = _fitting.Find("Shell");
            Assert.IsNotNull(shell, "Fitting/Shell");
            Transform t = shell.Find(name);
            Assert.IsNotNull(t, "Shell/" + name);
            return t;
        }

        // Headset check (owner, 2026-12-08): the throttle's AUX toggles couldn't be flicked: the fitting
        // scene's rig had no fingertips. One Fingertips on the rig, on both poke points and grab hands.
        [Test]
        public void Rig_HasFingertips_OnBothPokePoints()
        {
            var tips = All<Fingertips>();
            Assert.AreEqual(1, tips.Length, "one Fingertips in the fitting scene");
            var so = new SerializedObject(tips[0]);
            foreach (string side in new[] { "left", "right" })
            {
                var tip = so.FindProperty(side).objectReferenceValue as Transform;
                Assert.IsNotNull(tip, side + " tip");
                Assert.AreEqual("Poke Point", tip.name, side + " tip is a poke point");
                Assert.IsNotNull(so.FindProperty(side + "Hand").objectReferenceValue, side + " grab hand");
            }
        }

        [Test]
        public void Shell_HasTheEightPieces()
        {
            var shellMats = new[] { "Finish_Paint", "Finish_Steel", "Finish_Glass", "Finish_Rubber", "Finish_GlassOuter" }
                .Select(n => AssetDatabase.LoadAssetAtPath<Material>(MaterialsDir + "Finish/" + n + ".mat")).ToArray();
            foreach (Material m in shellMats) Assert.IsNotNull(m, "a Finish_ material is missing");
            foreach (string p in Pieces)
            {
                var r = Piece(p).GetComponent<MeshRenderer>();
                Assert.IsNotNull(r, p + " renders");
                foreach (Material m in r.sharedMaterials)
                    Assert.Contains(m, shellMats, p + " uses " + (m == null ? "no material" : m.name) + ", not a Finish_ material");
            }
            Transform shell = _fitting.Find("Shell");
            Assert.AreEqual(Pieces.Length, shell.childCount, "only the shell's pieces (the chair is its own model)");
        }

        [Test]
        public void Windows_SeeOutFrom45LeftTo45Right()
        {
            // Move plan Task 0 (owner 2026-12-09, option C, corners 2): at eye height the view is clear from 45 deg left
            // to 45 deg right but for one armoured corner post a side, each no wider than 6 cm as seen (4 deg at 0.9 m).
            var added = new System.Collections.Generic.List<MeshCollider>();
            try
            {
                foreach (var mf in _fitting.Find("Shell").GetComponentsInChildren<MeshFilter>())
                {
                    if (mf.name == "Glass" || mf.name == "Wiper") continue;
                    var mc = mf.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                    added.Add(mc);
                }
                Physics.SyncTransforms();
                Vector3 eye = _fitting.Find("EyePoint").position;
                foreach (int side in new[] { -1, 1 })
                {
                    int runs = 0, run = 0, widest = 0;
                    for (int a = 0; a <= 45; a++)
                    {
                        Vector3 dir = Quaternion.Euler(0f, side * a, 0f) * Vector3.forward;
                        bool hit = Physics.RaycastAll(eye, dir, 2.5f).Any(h => h.collider.transform.parent == null || h.collider.transform.parent.name != "ShellColliders");   // keep-out boxes stop hands, not sight
                        if (hit) { if (run == 0) runs++; run++; widest = Mathf.Max(widest, run); }
                        else run = 0;
                    }
                    Assert.LessOrEqual(runs, 1, $"side {side}: one corner post at most");
                    Assert.LessOrEqual(widest, 4, $"side {side}: the post no wider than 4 deg");
                }
            }
            finally
            {
                foreach (var mc in added) Object.DestroyImmediate(mc);
            }
        }

        [Test]
        public void Windows_ArmouredFrames()
        {
            Transform f = Piece("WindowFrame");
            Vector3[] v = f.GetComponent<MeshFilter>().sharedMesh.vertices.Select(p => f.TransformPoint(p)).ToArray();
            Assert.IsTrue(v.Any(p => Mathf.Abs(p.x) < 0.40f && p.y > 3.29f && p.z <= 0.62f - 0.08f),
                "the front's top frame stands 8 cm or more into the cabin");
            foreach (int sx in new[] { -1, 1 })
                Assert.IsTrue(v.Any(p => sx * p.x > 0f && Mathf.Abs(p.x) <= 0.475f - 0.08f && p.z < 0.40f && p.y > 2.9f),
                    $"side {sx}: the side frame stands 8 cm or more in from the wall");
        }

        [Test]
        public void Chair_IsThePrefabAtTheOrigin()
        {
            Transform chair = _fitting.Find("PilotChair");
            Assert.IsNotNull(chair, "Fitting/PilotChair");
            Assert.AreEqual(ChairPrefab, PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(chair.gameObject), "an instance of the chair prefab");
            Assert.Less(chair.position.magnitude, 0.001f, "at the origin: " + chair.position.ToString("F3"));
            Assert.Less(Quaternion.Angle(chair.rotation, Quaternion.identity), 0.01f, "not turned");
            Transform body = chair.Find("Model/Chair");
            Assert.IsNotNull(body, "PilotChair/Model/Chair");
            var r = body.GetComponent<MeshRenderer>();
            Assert.IsNotNull(r, "the chair renders");
            var names = r.sharedMaterials.Select(m => m == null ? "none" : m.name).OrderBy(n => n).ToArray();
            CollectionAssert.AreEqual(new[] { "Chair_Paint", "Chair_Steel", "Chair_Vinyl", "Chair_Webbing" }, names,
                "the chair's materials (finish plan Task 2b: the crew seat on its own worn ones)");
        }

        // Cockpit finish plan, Task 2b (owner, 2026-12-11): the crew seat. The captain's chair's headrest wings hid the
        // valve station's wall and the ammo bay when the head turned; nothing of the seat sits beside the head now.

        (Vector3[] verts, int[] tris)[] ChairMeshes()
        {
            Transform model = _fitting.Find("PilotChair/Model");
            Assert.IsNotNull(model, "Fitting/PilotChair/Model");
            return model.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null)
                .Select(f => (f.sharedMesh.vertices.Select(v => f.transform.TransformPoint(v)).ToArray(), f.sharedMesh.triangles))
                .ToArray();
        }

        [Test]
        public void Seat_NothingBesideTheHead()
        {
            var near = ChairMeshes().SelectMany(m => m.verts)
                .Where(p => Mathf.Abs(p.x) > 0.08f && Mathf.Abs(p.x) < 0.35f && Mathf.Abs(p.y - Eye.y) <= 0.12f && p.z >= -0.60f && p.z <= Eye.z)
                .ToArray();
            Assert.IsEmpty(near.Take(5).Select(p => p.ToString("F3")).ToArray(),
                $"{near.Length} chair vertices beside the head (|x| 0.08..0.35, eye height +-0.12, z -0.60..{Eye.z})");
        }

        [Test]
        public void Seat_ValveStationAndAmmoSeen()
        {
            // The head turned 70 deg about the neck (9 cm behind the eye), sitting up and leaned back 10 cm against the seat.
            var meshes = ChairMeshes();
            var targets = new System.Collections.Generic.List<(string what, float yaw, Vector3 at)>();
            foreach (float y in new[] { 2.95f, 3.08f, 3.20f })
                foreach (float z in new[] { -0.40f, -0.50f })
                    targets.Add(("the valve station's wall", -70f, new Vector3(-0.455f, y, z)));
            foreach (float y in new[] { 3.00f, 3.15f })
                foreach (float z in new[] { -0.45f, -0.55f, -0.65f })
                    targets.Add(("the ammo bay", 70f, new Vector3(0.30f, y, z)));
            var blocked = new System.Collections.Generic.List<string>();
            foreach (float lean in new[] { 0f, 0.10f })
            {
                Vector3 neck = new Vector3(Eye.x, Eye.y, Eye.z - 0.09f - lean);
                foreach (var (what, yaw, at) in targets)
                {
                    Vector3 eye = neck + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 0f, 0.09f);
                    if (HitsAny(meshes, eye, at))
                        blocked.Add($"{what} {at.ToString("F2")} from {eye.ToString("F3")}");
                }
            }
            Assert.IsEmpty(blocked, "sight lines the chair blocks");
        }

        static bool HitsAny((Vector3[] verts, int[] tris)[] meshes, Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            foreach (var (v, t) in meshes)
                for (int i = 0; i < t.Length; i += 3)
                {
                    // Moller-Trumbore, both faces, 0 < t < 1 along the segment
                    Vector3 a = v[t[i]], e1 = v[t[i + 1]] - a, e2 = v[t[i + 2]] - a;
                    Vector3 p = Vector3.Cross(d, e2);
                    float det = Vector3.Dot(e1, p);
                    if (Mathf.Abs(det) < 1e-9f) continue;
                    Vector3 s = from - a;
                    float u = Vector3.Dot(s, p) / det;
                    if (u < 0f || u > 1f) continue;
                    Vector3 q = Vector3.Cross(s, e1);
                    float w = Vector3.Dot(d, q) / det;
                    if (w < 0f || u + w > 1f) continue;
                    float k = Vector3.Dot(e2, q) / det;
                    if (k > 1e-4f && k < 1f) return true;
                }
            return false;
        }

        [Test]
        public void Seat_HingesAndPadsUnmoved()
        {
            // Baseline recorded 2026-12-11 from PilotChair.prefab before the crew seat (chair-local = mech space).
            var baseline = new (string path, Vector3 at)[]
            {
                ("Model/Hinge_L", new Vector3(-0.22000f, 2.68235f, -0.05000f)),
                ("Model/Hinge_R", new Vector3(0.22000f, 2.68235f, -0.05000f)),
                ("Model/Plate_L", new Vector3(-0.22000f, 2.68235f, -0.05000f)),
                ("Model/Plate_R", new Vector3(0.22000f, 2.68235f, -0.05000f)),
                ("Model/Plate_L/Pad_L", new Vector3(-0.09000f, 2.70235f, -0.08076f)),
                ("Model/Plate_R/Pad_R", new Vector3(0.10300f, 2.70235f, -0.09076f)),
            };
            Transform chair = _fitting.Find("PilotChair");
            Assert.IsNotNull(chair, "Fitting/PilotChair");
            foreach (var (path, at) in baseline)
            {
                Transform t = chair.Find(path);
                Assert.IsNotNull(t, "PilotChair/" + path);
                Vector3 now = chair.InverseTransformPoint(t.position);
                Assert.Less(Vector3.Distance(now, at), 0.001f, $"{path} at {now.ToString("F4")}, was {at.ToString("F4")}");
            }
        }

        [Test]
        public void EyePoint_IsTodays()
        {
            Transform eye = _fitting.Find("EyePoint");
            Assert.IsNotNull(eye, "Fitting/EyePoint");
            Assert.Less(Vector3.Distance(eye.position, Eye), 0.001f, "eye at " + eye.position.ToString("F3"));
            Assert.Less(Vector3.Angle(eye.forward, Vector3.forward), 0.5f, "eye faces +Z");
        }

        [Test]
        public void Footwell_RunsForward()
        {
            Bounds well = Piece("Footwell").GetComponent<MeshRenderer>().bounds;
            Bounds body = Piece("Body").GetComponent<MeshRenderer>().bounds;
            Assert.Greater(well.center.z, Eye.z + 0.5f, "footwell forward of the eye");
            Assert.Greater(body.max.y, Eye.y + 0.3f, "roof above the eye");
        }

        [Test]
        public void Controls_AreTheLayoutsAndTheChairs()
        {
            // Pilot chair plan Task 5's swap, brought forward to Task 4 (owner, 2026-12-07): the chair now
            // carries the sticks, the gear lever and the fold; the overhead strip (Task 5) is the only other home.
            // Settings-screen plan Task 18 (design 13.1): and the settings flip-down under the left overhead.
            Transform chair = _fitting.Find("PilotChair");
            Transform strip = _fitting.Find("OverheadStrip");
            Transform flip = _fitting.Find("FlipScreen");
            Assert.IsNotNull(chair, "Fitting/PilotChair");
            // Overhead panels plan Task 2: and a layout zone's panel (Fitting/Panels/Panel_<zone>), each part on it
            // named for one of that zone's controls (Task 8: POWER complete, its BATT the chair's battery).
            Transform panels = _fitting.Find("Panels");
            bool OnAPanel(Component c)
            {
                if (panels == null) return false;
                foreach (Transform p in panels)
                    if (p.name.StartsWith("Panel_") && CockpitLayout.Zone(p.name.Substring(6)) != null && c.transform.IsChildOf(p))
                        return true;
                return false;
            }
            if (panels != null)
                foreach (Transform p in panels)
                {
                    PanelZone zone = p.name.StartsWith("Panel_") ? CockpitLayout.Zone(p.name.Substring(6)) : null;
                    if (zone == null) continue;
                    foreach (Transform part in p)
                        if (part.GetComponent<KitPart>() != null && part.name != "Plate")
                            Assert.IsTrue(zone.Controls.Any(c => c.Id == part.name), $"{p.name}/{part.name} is one of {zone.Id}'s controls");
                }
            Transform views = _fitting.Find("Views");   // cockpit move plan Phase 1: the old cockpit's parts, moved in on purpose
            Transform ammo = _fitting.Find("Ammo");     // cockpit move plan Task 2: the ammo rack and feed
            Transform shutter = _fitting.Find("Shutter");   // cockpit move plan Task 3: the front window's shutter
            Transform cabin = _fitting.Find("CabinVolume");   // cockpit move plan Task 5: the cabin the dropped key stays in
            bool Home(Component c) =>
                c.transform.IsChildOf(chair) || (strip != null && c.transform.IsChildOf(strip)) || (flip != null && c.transform.IsChildOf(flip))
                || (views != null && c.transform.IsChildOf(views)) || (ammo != null && c.transform.IsChildOf(ammo))
                || (shutter != null && c.transform.IsChildOf(shutter)) || (cabin != null && c.transform.IsChildOf(cabin)) || OnAPanel(c);
            string[] Stray<T>() where T : Component =>
                All<T>().Where(c => c != null && !Home(c)).Select(c => typeof(T).Name + " on " + c.name).ToArray();
            Assert.IsEmpty(Stray<XRBaseInteractable>(), "interactables");
            Assert.IsEmpty(Stray<PokeSwitch>(), "poke switches");
            Assert.IsEmpty(Stray<KitPart>(), "kit parts");
            var allowed = new[] { typeof(PilotSeat), typeof(Fingertips), typeof(CockpitStartup),   // cockpit move plan Task 6: the start-up, on Fitting
                                  typeof(CockpitHands), typeof(CockpitFan),   // deferred clean-up (owner 2026-12-09): the hands' pick, on Fitting; the cab fan on the dash
                                  typeof(CockpitAudio),   // cockpit finish Task 20: the start-up's sounds, on Fitting beside it
                                  typeof(CockpitElectrics) };   // cockpit finish Task 8: the electrical hub, on Fitting
            var mech = All<MonoBehaviour>()
                .Where(c => c != null && c.GetType().Namespace == "IronLiturgy.Mech" && !allowed.Contains(c.GetType()) && !Home(c))
                .Select(c => c.GetType().Name + " on " + c.name).ToArray();
            Assert.IsEmpty(mech, "mech parts");
            Assert.IsNotEmpty(chair.GetComponentsInChildren<XRBaseInteractable>(true), "the chair's controls (the guard sees them)");
        }

        [Test]
        public void Glass_IsSeeThrough()
        {
            var glass = AssetDatabase.LoadAssetAtPath<Material>(GlassPath);
            Assert.IsNotNull(glass, GlassPath);
            Assert.AreEqual("Universal Render Pipeline/Lit", glass.shader.name);
            // URP re-derives the keyword, queue and ZWrite from _Surface when it loads the material
            // (phase-end review, 2026-12-06: a .mat with _Surface 1 and opaque state came back transparent).
            Assert.AreEqual(1f, glass.GetFloat("_Surface"), "transparent surface");
            Assert.LessOrEqual(glass.GetColor("_BaseColor").a, 0.25f, "base alpha");
            Assert.AreEqual(glass, Piece("Glass").GetComponent<MeshRenderer>().sharedMaterial, "the Glass piece uses it");
        }

        [Test]
        public void CabinLight_LightsTheInside()
        {
            Bounds body = Piece("Body").GetComponent<MeshRenderer>().bounds;
            var inside = All<Light>()
                .Where(l => l.lightmapBakeType == LightmapBakeType.Realtime && body.Contains(l.transform.position)).ToArray();
            Assert.AreEqual(1, inside.Length, "realtime lights inside the shell");
            Light cabin = inside[0];
            Assert.AreNotEqual(LightType.Directional, cabin.type, "a local light");
            Assert.GreaterOrEqual(cabin.range, cabin.transform.position.y - FloorY, "reaches the floor");
        }

        [Test]
        public void CabinLight_IsDrawnAtEveryQuality()
        {
            // The cabin light is an additional light: URP skips it unless the pipeline asset draws them.
            // Every quality level (the Quest's default is Low) must draw at least one, per pixel.
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                RenderPipelineAsset rp = QualitySettings.GetRenderPipelineAssetAt(i) ?? GraphicsSettings.defaultRenderPipeline;
                Assert.IsNotNull(rp, QualitySettings.names[i] + ": a render pipeline");
                var so = new SerializedObject(rp);
                string at = QualitySettings.names[i] + " (" + rp.name + ")";
                Assert.AreEqual(1, so.FindProperty("m_AdditionalLightsRenderingMode").intValue, at + ": additional lights per pixel");
                Assert.GreaterOrEqual(so.FindProperty("m_AdditionalLightsPerObjectLimit").intValue, 1, at + ": per-object limit");
            }
        }

        [Test]
        public void Seat_RecentresToEye()
        {
            var seats = All<PilotSeat>();
            Assert.AreEqual(1, seats.Length, "one PilotSeat");
            var so = new SerializedObject(seats[0]);
            Assert.AreEqual(_fitting.Find("EyePoint"), so.FindProperty("eyePoint").objectReferenceValue, "eyePoint");
            var origins = All<XROrigin>();
            Assert.AreEqual(1, origins.Length, "one XR Origin");
            Assert.AreEqual(origins[0], so.FindProperty("origin").objectReferenceValue, "origin");
            Assert.AreEqual(XROrigin.TrackingOriginMode.Device, origins[0].RequestedTrackingOriginMode,
                "head-relative tracking, so Meta's recenter moves the rig");
        }

        [Test]
        public void InBuildSettings_AfterProvingGround()
        {
            var paths = EditorBuildSettings.scenes.Select(s => s.path).ToList();
            Assert.AreEqual(ProvingGround, paths[0], "the proving ground stays first");
            int i = paths.IndexOf(ScenePath);
            Assert.AreEqual(1, i, "the fitting scene is listed right after it");
            Assert.IsTrue(EditorBuildSettings.scenes[i].enabled, "enabled");
        }
    }
}
