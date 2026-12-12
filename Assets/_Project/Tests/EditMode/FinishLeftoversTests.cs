using System.Collections.Generic;
using System.Linq;
using IronLiturgy.Core;
using NUnit.Framework;
using TMPro;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The finish's leftovers (cockpit finish plan, Task 6): the MASTER speaker in budget, the attitude ball and the
    /// round counter's hood seated on their panels, the purge chain at its real size, the key's hook clear of
    /// BREAKERS' footer, and wear on the outer window glass only.
    /// </summary>
    public class FinishLeftoversTests
    {
        const string ScenePath = "Assets/_Project/Scenes/Cockpit_Fitting.unity";
        static readonly Vector3 Eye = new Vector3(0f, 3.20f, -0.25f);

        static void InFitting(System.Action<Transform> body)
        {
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            bool listed = scene.IsValid(), opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try { body(scene.GetRootGameObjects().First(g => g.name == "Fitting").transform); }
            finally { if (opened && scene.IsValid()) EditorSceneManager.CloseScene(scene, !listed); }
        }

        static Transform Find(Transform fitting, string path)
        {
            Transform t = fitting.Find(path);
            Assert.IsNotNull(t, "Fitting/" + path);
            return t;
        }

        static IEnumerable<Vector3> Verts(Transform fitting, Transform t) =>
            t.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null)
                .SelectMany(f => f.sharedMesh.vertices.Select(v => fitting.InverseTransformPoint(f.transform.TransformPoint(v))));

        // How far a part stands proud of its panel's face (+) or sinks behind it (-): in the panel's own space, its up the
        // face's normal (as Zone_PiecesClearTheFooter reads it), the part's top-most point (front) or its bottom-most,
        // against the plate's face.
        static float StandOff(Transform fitting, string panel, Transform part, bool front)
        {
            Transform p = Find(fitting, panel);
            float Up(Transform t, bool max)
            {
                var ys = t.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null)
                    .SelectMany(f => f.sharedMesh.vertices.Select(v => p.InverseTransformPoint(f.transform.TransformPoint(v)).y));
                return max ? ys.Max() : ys.Min();
            }
            // the plate's face: the height most of its top vertices share (its screws and raised frames stand above it)
            var plateYs = Find(fitting, panel + "/Plate").GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null)
                .SelectMany(f => f.sharedMesh.vertices.Select(v => p.InverseTransformPoint(f.transform.TransformPoint(v)).y)).ToArray();
            float top = plateYs.Max();
            float face = plateYs.Where(y => y > top - 0.010f).GroupBy(y => Mathf.Round(y * 2000f)).OrderByDescending(g => g.Count()).First().Key / 2000f;
            return Up(part, front) - face;
        }

        [Test]
        public void Speaker_UnderBudget()
        {
            InFitting(fitting =>
            {
                int tris = Find(fitting, "Panels/Panel_Master/ALARM").GetComponentsInChildren<MeshFilter>(true)
                    .Where(f => f.sharedMesh != null).Sum(f => f.sharedMesh.triangles.Length / 3);
                Assert.Less(tris, 2000, "MASTER's speaker (ALARM) triangles");
            });
        }

        [Test]
        public void AttitudeBall_WithinFiveMillimetresOfItsPanel()
        {
            InFitting(fitting =>
            {
                float d = StandOff(fitting, "Panels/Panel_Avionics", Find(fitting, "Panels/Panel_Avionics/ATTITUDE/KitAttitude/Ball"), true);
                Assert.LessOrEqual(Mathf.Abs(d), 0.005f, $"the ball's face {d * 1000f:F0} mm off the panel's face");
            });
        }

        [Test]
        public void CounterHood_WithinThreeMillimetresOfFlush()
        {
            InFitting(fitting =>
            {
                float d = StandOff(fitting, "Panels/Panel_Armament", Find(fitting, "Panels/Panel_Armament/ROUNDS/KitCounter/Hood"), false);
                Assert.LessOrEqual(Mathf.Abs(d), 0.003f, $"the hood's foot {d * 1000f:F0} mm off the panel's face");
            });
        }

        [Test]
        public void PurgeChain_AtScaleOne()
        {
            InFitting(fitting =>
            {
                foreach (string p in new[] { "Panels/Panel_Slot/PURGE", "Panels/Panel_Slot/PURGE/KitChain" })
                {
                    Vector3 s = Find(fitting, p).lossyScale;
                    Assert.That(Mathf.Abs(s.x - 1f) < 0.001f && Mathf.Abs(s.y - 1f) < 0.001f && Mathf.Abs(s.z - 1f) < 0.001f, $"{p} at scale {s:F3}");
                }
            });
        }

        [Test]
        public void KeyHook_ClearOfBreakersFooter()
        {
            // As OverheadPanelsTests.Zone_PiecesClearTheFooter, for BREAKERS' key hook (the tag swings: excepted).
            PanelZone z = CockpitLayout.Zone("Breakers");
            float foot = PanelPacker.FootLine(z, PanelPacker.Pack(z));
            InFitting(fitting =>
            {
                Transform panel = Find(fitting, "Panels/Panel_Breakers");
                var over = new List<string>();
                foreach (var mf in Find(fitting, "Panels/Panel_Breakers/KEY_CLIP").GetComponentsInChildren<MeshFilter>(true))
                {
                    var r = mf.GetComponent<Renderer>();
                    if (mf.sharedMesh == null || r == null || !r.enabled || !mf.gameObject.activeInHierarchy) continue;
                    if (mf.GetComponent<TMP_Text>() != null || r.name == "Tag" || r.name.StartsWith("Face_")) continue;
                    foreach (Vector3 v in mf.sharedMesh.vertices)
                    {
                        Vector3 local = panel.InverseTransformPoint(mf.transform.TransformPoint(v));
                        if (local.y >= 0.006f && local.z <= foot + 0.001f) { over.Add($"{mf.name} at {local.z:F3} (footer line {foot:F3})"); break; }
                    }
                }
                Assert.IsEmpty(over, "the key hook over BREAKERS' footer");
            });
        }

        [Test]
        public void Glass_HasWearMaps()
        {
            InFitting(fitting =>
            {
                var mats = Find(fitting, "Shell/Glass").GetComponent<Renderer>().sharedMaterials;
                Material outer = mats.FirstOrDefault(m => m != null && m.name == "Finish_GlassOuter");
                Assert.IsNotNull(outer, "the outer panes' own material, Finish_GlassOuter: got " + string.Join(", ", mats.Select(m => m ? m.name : "none")));
                Texture wear = outer.GetTexture("_BaseMap");
                Assert.IsNotNull(wear, "the outer glass's streak and scratch map");
                StringAssert.Contains("GlassWear", wear.name);
                Material inner = mats.FirstOrDefault(m => m != null && m.name == "Finish_Glass");
                Assert.IsNotNull(inner, "the inner panes keep Finish_Glass");
                Assert.IsNull(inner.GetTexture("_BaseMap"), "the inner panes stay clean");
            });
        }
    }
}
