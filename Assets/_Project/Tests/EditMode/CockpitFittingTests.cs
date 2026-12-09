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
        const string GlassPath = MaterialsDir + "Shell_Glass.mat";
        const string ChairPrefab = "Assets/_Project/Prefabs/Cockpit/PilotChair.prefab";
        const float FloorY = 2.05f;
        static readonly Vector3 Eye = new Vector3(0f, 3.20f, -0.25f);
        static readonly string[] Pieces =
            { "Body", "Footwell", "FrontPanel", "Console_L", "Console_R", "WindowFrame", "Glass", "Overhead" };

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
            var shellMats = new[] { "Shell_Paint", "Shell_Steel", "Shell_Glass" }
                .Select(n => AssetDatabase.LoadAssetAtPath<Material>(MaterialsDir + n + ".mat")).ToArray();
            foreach (Material m in shellMats) Assert.IsNotNull(m, "a Shell_ material is missing");
            foreach (string p in Pieces)
            {
                var r = Piece(p).GetComponent<MeshRenderer>();
                Assert.IsNotNull(r, p + " renders");
                foreach (Material m in r.sharedMaterials)
                    Assert.Contains(m, shellMats, p + " uses " + (m == null ? "no material" : m.name) + ", not a Shell_ material");
            }
            Transform shell = _fitting.Find("Shell");
            Assert.AreEqual(Pieces.Length, shell.childCount, "only the eight pieces (the chair is its own model)");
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
            CollectionAssert.AreEqual(new[] { "Shell_Paint", "Shell_Steel" }, names, "the chair's materials");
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
        public void OnlyTheChairAndStripControls()
        {
            // Pilot chair plan Task 5's swap, brought forward to Task 4 (owner, 2026-12-07): the chair now
            // carries the sticks, the gear lever and the fold; the overhead strip (Task 5) is the only other home.
            // Settings-screen plan Task 18 (design 13.1): and the settings flip-down under the left overhead.
            Transform chair = _fitting.Find("PilotChair");
            Transform strip = _fitting.Find("OverheadStrip");
            Transform flip = _fitting.Find("FlipScreen");
            Assert.IsNotNull(chair, "Fitting/PilotChair");
            // Overhead panels plan Task 2: and a layout zone's panel (Fitting/Panels/Panel_<zone>), each part on it
            // named for one of that zone's controls. (Task 8 turns this into Controls_AreTheLayoutsAndTheChairs.)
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
            bool Home(Component c) =>
                c.transform.IsChildOf(chair) || (strip != null && c.transform.IsChildOf(strip)) || (flip != null && c.transform.IsChildOf(flip))
                || OnAPanel(c);
            string[] Stray<T>() where T : Component =>
                All<T>().Where(c => c != null && !Home(c)).Select(c => typeof(T).Name + " on " + c.name).ToArray();
            Assert.IsEmpty(Stray<XRBaseInteractable>(), "interactables");
            Assert.IsEmpty(Stray<PokeSwitch>(), "poke switches");
            Assert.IsEmpty(Stray<KitPart>(), "kit parts");
            var allowed = new[] { typeof(PilotSeat), typeof(Fingertips) };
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
