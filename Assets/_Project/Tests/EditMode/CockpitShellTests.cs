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
    /// Review R5: the cockpit shell stops the gaze ray (MechParts colliders), so the gaze dot can hide
    /// instead of being drawn far away over a surface half a metre from the eye; the windows stay clear.
    /// Works on a copy of the Mech prefab placed high above the scene.
    /// </summary>
    public class CockpitShellTests
    {
        const string PrefabPath = "Assets/_Project/Prefabs/Mech.prefab";
        const float Reach = 5f;

        static readonly string[] Shell =
        {
            "FrontPanel", "Roof", "Floor", "Console_L", "Console_R", "Wall_L", "Wall_R", "Wall_Back",
            "SeatBack", "Post_FL", "Post_FR", "Post_ML", "Post_MR", "Rail_Top_Front", "Rail_Sill_Front",
            "Rail_Top_L", "Rail_Top_R", "Rail_Sill_L", "Rail_Sill_R",
        };

        GameObject _mech;
        Transform _eye;
        int _parts;

        [SetUp]
        public void SetUp()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            _mech = Object.Instantiate(prefab, new Vector3(0f, 5000f, 0f), Quaternion.identity);
            Physics.SyncTransforms();
            var hud = _mech.GetComponentInChildren<AimHud>(true);
            _eye = (Transform)new SerializedObject(hud).FindProperty("eyePoint").objectReferenceValue;
            _parts = LayerMask.GetMask("MechParts");
        }

        [TearDown]
        public void TearDown()
        {
            if (_mech != null) Object.DestroyImmediate(_mech);
        }

        bool Blocked(Vector3 toward) =>
            Physics.Raycast(_eye.position, toward.normalized, Reach, _parts, QueryTriggerInteraction.Ignore);

        // ---- Cockpit finish plan, Task 2: the shell finish (armour edges, gaskets, grime) ----------------------

        const string FittingPath = "Assets/_Project/Scenes/Cockpit_Fitting.unity";
        const string FinishDir = "Assets/_Project/Materials/Cockpit/Finish/";
        const float PlaneTol = 0.001f;    // 1 mm
        const float AngleTol = 0.2f;      // degrees
        const float Inset = 0.012f;       // sample points this far inside each zone's rect (clear of the 6 mm edge bevel)
        const int PieceBudget = 6000;

        // Every shell piece's renderer in the fitting scene (the authoring copy) and in the mech (the playable copy).
        static void WithFittingShell(System.Action<Transform> body)
        {
            Scene scene = SceneManager.GetSceneByPath(FittingPath);
            bool opened = !scene.isLoaded;
            bool listed = scene.IsValid();
            if (opened) scene = EditorSceneManager.OpenScene(FittingPath, OpenSceneMode.Additive);
            try
            {
                Transform fitting = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "Fitting")?.transform;
                Assert.IsNotNull(fitting, "a root Fitting");
                Transform shell = fitting.Find("Shell");
                Assert.IsNotNull(shell, "Fitting/Shell");
                body(shell);
            }
            finally
            {
                if (opened && scene.IsValid()) EditorSceneManager.CloseScene(scene, !listed);
            }
        }

        static Transform ShellIn(GameObject root) =>
            root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.Find("Overhead") != null && t.Find("WindowFrame") != null);

        // Every surface a panel sits on keeps its plane (design 2026-12-11, 2): rays from just off each zone, at its
        // centre and four corners (inset), meet the shell on the zone's surface frame. The frames in CockpitLayout are the
        // baseline: every panel is placed on them, so the shell must stay on them.
        [Test]
        public void PanelSurfaces_Unmoved()
        {
            WithFittingShell(shell =>
            {
                var tris = new List<(Vector3 a, Vector3 b, Vector3 c)>();
                foreach (MeshFilter mf in shell.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.name == "Glass") continue;
                    Mesh m = mf.sharedMesh;
                    Vector3[] v = m.vertices;
                    int[] t = m.triangles;
                    for (int i = 0; i < t.Length; i += 3)
                        tris.Add((mf.transform.TransformPoint(v[t[i]]), mf.transform.TransformPoint(v[t[i + 1]]), mf.transform.TransformPoint(v[t[i + 2]])));
                }
                var bad = new List<string>();
                foreach (PanelZone z in CockpitLayout.Zones)
                {
                    SurfaceFrame f = CockpitLayout.Frame(z.Surface);
                    float cu = (z.U0 + z.U1) / 2f, cv = (z.V0 + z.V1) / 2f;
                    // A zone with no plate (only sculpted pieces, the dome and the chain: the visor's ends) stands on its
                    // own pieces, and the pod's end already crosses the visor's top corner at each end: its centre only.
                    bool plated = z.Controls.Any(c => c.Kit != KitKind.Sculpt && c.Kit != KitKind.Dome && c.Kit != KitKind.Chain);
                    var at = !plated ? new[] { (cu, cv) } : new[]
                    {
                        (cu, cv), (z.U0 + Inset, z.V0 + Inset), (z.U1 - Inset, z.V0 + Inset),
                        (z.U0 + Inset, z.V1 - Inset), (z.U1 - Inset, z.V1 - Inset),
                    };
                    foreach (var (u, v) in at)
                    {
                        Vector3 from = f.At(u, v) + f.N * 0.05f;
                        if (!Nearest(tris, from, -f.N, out float dist, out Vector3 normal))
                        {
                            bad.Add($"{z.Id} ({u:0.000},{v:0.000}): no shell under it");
                            continue;
                        }
                        float off = dist - 0.05f;
                        float angle = Vector3.Angle(normal, f.N);
                        if (Mathf.Abs(off) > PlaneTol || angle > AngleTol)
                            bad.Add($"{z.Id} ({u:0.000},{v:0.000}): {off * 1000f:0.0} mm off its plane, {angle:0.00} deg");
                    }
                }
                Assert.IsEmpty(bad, string.Join("\n", bad));
            });
        }

        // The nearest triangle a ray meets (Moller-Trumbore), either side; its normal turned toward the ray's start.
        static bool Nearest(List<(Vector3 a, Vector3 b, Vector3 c)> tris, Vector3 o, Vector3 d, out float best, out Vector3 normal)
        {
            best = float.MaxValue;
            normal = Vector3.zero;
            foreach (var (a, b, c) in tris)
            {
                Vector3 e1 = b - a, e2 = c - a, p = Vector3.Cross(d, e2);
                float det = Vector3.Dot(e1, p);
                if (Mathf.Abs(det) < 1e-9f) continue;
                float inv = 1f / det;
                Vector3 s = o - a;
                float u = Vector3.Dot(s, p) * inv;
                if (u < 0f || u > 1f) continue;
                Vector3 q = Vector3.Cross(s, e1);
                float v = Vector3.Dot(d, q) * inv;
                if (v < 0f || u + v > 1f) continue;
                float t = Vector3.Dot(e2, q) * inv;
                if (t <= 0f || t >= best) continue;
                best = t;
                normal = Vector3.Cross(e1, e2).normalized;
                if (Vector3.Dot(normal, d) > 0f) normal = -normal;
            }
            return best < float.MaxValue;
        }

        [Test]
        public void Shell_UsesFinishMaterials()
        {
            void Check(Transform shell, string where)
            {
                Assert.IsNotNull(shell, where + ": no shell");
                foreach (var r in shell.GetComponentsInChildren<MeshRenderer>(true))
                    foreach (Material m in r.sharedMaterials)
                    {
                        Assert.IsNotNull(m, $"{where}/{r.name}: a missing material");
                        string path = AssetDatabase.GetAssetPath(m);
                        Assert.IsFalse(m.name.StartsWith("Shell_"), $"{where}/{r.name} still uses {m.name}");
                        StringAssert.StartsWith(FinishDir, path, $"{where}/{r.name}: {m.name} is not a Finish material");
                    }
            }
            WithFittingShell(shell => Check(shell, "fitting"));
            Check(ShellIn(_mech), "mech");
        }

        [Test]
        public void ShellPieces_UnderBudget()
        {
            WithFittingShell(shell =>
            {
                foreach (MeshFilter mf in shell.GetComponentsInChildren<MeshFilter>(true))
                    Assert.Less(mf.sharedMesh.triangles.Length / 3, PieceBudget, mf.name + " triangles");
            });
        }

        [Test]
        public void AimHud_HidesTheDotOnMechParts()
        {
            var hud = _mech.GetComponentInChildren<AimHud>(true);
            var mask = new SerializedObject(hud).FindProperty("cockpitMask");
            Assert.IsNotNull(mask, "AimHud has no cockpitMask");
            Assert.AreEqual(_parts, mask.intValue & _parts, "cockpitMask must include MechParts");
        }
    }
}
