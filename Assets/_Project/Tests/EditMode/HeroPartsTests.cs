using System.Collections.Generic;
using System.Linq;
using IronLiturgy.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The cockpit's hero parts (cockpit finish plan, Task 4): the valve station on the left pod wall (four steam
    /// joints and the hydraulic valve, each with its handwheel) and the two dash CRTs. The wheels are in the seated
    /// reach, the screens in the seated gaze and unblocked, the parts kit parts, and the systems map's anchors for
    /// them name the parts.
    /// </summary>
    public class HeroPartsTests
    {
        const string ScenePath = "Assets/_Project/Scenes/Cockpit_Fitting.unity";
        static readonly Vector3 Eye = new Vector3(0f, 3.20f, -0.25f);
        // OV1_Reach's seated reach: within 0.75 m of either shoulder (the eye + (+-0.18, -0.25, 0)).
        const float Reach = 0.75f;
        static readonly Vector3[] Shoulders = { Eye + new Vector3(-0.18f, -0.25f, 0f), Eye + new Vector3(0.18f, -0.25f, 0f) };
        // The seated line of sight rests about 15 deg below level (my call, Task 4: the plan's "the eye's forward"
        // taken as that, not as level, which puts the whole dash face outside 35 deg).
        static readonly Vector3 Gaze = Quaternion.Euler(15f, 0f, 0f) * Vector3.forward;
        const float LookCone = 35f;
        const int TriBudget = 2000;

        static readonly string[] Wheels =
        {
            "ValveStation/Joint_1/Wheel", "ValveStation/Joint_2/Wheel", "ValveStation/Joint_3/Wheel",
            "ValveStation/Joint_4/Wheel", "ValveStation/HydValve/Wheel",
        };
        static readonly string[] Screens = { "Dash/CRT_Gun/Screen", "Dash/CRT_Term/Screen" };
        static readonly string[] Parts = { "ValveStation", "Dash/CRT_Gun", "Dash/CRT_Term" };
        static readonly string[] KitSlots = { "Kit_Paint", "Kit_Steel", "Kit_Brass", "Kit_Rubber", "Kit_Lens", "Kit_Red", "Kit_Glass" };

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

        [Test]
        public void Wheels_InReach()
        {
            InFitting(fitting =>
            {
                var far = new List<string>();
                foreach (string w in Wheels)
                {
                    Vector3 at = fitting.InverseTransformPoint(Find(fitting, w).position);
                    float d = Shoulders.Min(s => Vector3.Distance(s, at));
                    if (d > Reach) far.Add($"{w} {d:F2} m");
                }
                Assert.IsEmpty(far, "wheels past the seated reach");
            });
        }

        [Test]
        public void Crts_VisibleFromTheEye()
        {
            InFitting(fitting =>
            {
                var bad = new List<string>();
                var added = new List<MeshCollider>();
                bool backfaces = Physics.queriesHitBackfaces;
                try
                {
                    // The shell and the panels block; the CRTs themselves don't.
                    foreach (string root in new[] { "Shell", "Panels" })
                        foreach (var mf in Find(fitting, root).GetComponentsInChildren<MeshFilter>(true))
                            if (mf.sharedMesh != null && mf.name != "Glass" && mf.GetComponent<Collider>() == null)
                            {
                                var mc = mf.gameObject.AddComponent<MeshCollider>();
                                mc.sharedMesh = mf.sharedMesh;
                                added.Add(mc);
                            }
                    Physics.SyncTransforms();
                    Physics.queriesHitBackfaces = true;
                    Vector3 eye = fitting.TransformPoint(Eye);
                    foreach (string s in Screens)
                    {
                        Vector3 at = Find(fitting, s).position;
                        float angle = Vector3.Angle(fitting.TransformDirection(Gaze), at - eye);
                        if (angle > LookCone) bad.Add($"{s} {angle:F0} deg off the gaze");
                        Vector3 d = at - eye;
                        var hit = Physics.RaycastAll(eye, d.normalized, d.magnitude - 0.002f)
                            .Where(h => added.Contains(h.collider as MeshCollider)).OrderBy(h => h.distance).FirstOrDefault();
                        if (hit.collider != null) bad.Add($"{s} hidden by {hit.collider.name} at {fitting.InverseTransformPoint(hit.point):F3}");
                    }
                }
                finally
                {
                    Physics.queriesHitBackfaces = backfaces;
                    foreach (var mc in added) Object.DestroyImmediate(mc);
                }
                Assert.IsEmpty(bad, "CRT screens the seated pilot can't see");
            });
        }

        [Test]
        public void HeroParts_KitRules()
        {
            InFitting(fitting =>
            {
                var bad = new List<string>();
                foreach (string p in Parts)
                    foreach (var r in Find(fitting, p).GetComponentsInChildren<MeshRenderer>(true))
                    {
                        if (r.name == "Screen") continue;   // the CRT's face: the render texture's, not the kit's
                        var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                        int tris = mesh.triangles.Length / 3;
                        if (tris >= TriBudget) bad.Add($"{p}/{r.name} {tris} tris");
                        if (mesh.uv.Length == 0) bad.Add($"{p}/{r.name} has no mask UVs");
                        foreach (var m in r.sharedMaterials)
                            if (m == null || !KitSlots.Contains(m.name)) bad.Add($"{p}/{r.name} material {(m ? m.name : "none")}");
                    }
                Assert.IsEmpty(bad, "hero parts off the kit's rules");
            });
        }

        [Test]
        public void Anchors_NowParts()
        {
            var map = SystemsMap.Load(System.IO.File.ReadAllText("Assets/_Project/Data/SystemsMap.json"));
            var want = new Dictionary<string, string>
            {
                ["VALVE_STATION"] = "ValveStation", ["HYD_VALVE"] = "ValveStation/HydValve",
                ["CRT_GUN"] = "Dash/CRT_Gun", ["CRT_TERM"] = "Dash/CRT_Term",
            };
            InFitting(fitting =>
            {
                var bad = new List<string>();
                foreach (var kv in want)
                {
                    var a = map.Anchors[kv.Key];
                    if (a.Kind != AnchorKind.Part || a.Part != kv.Value) { bad.Add($"{kv.Key} is {a.Kind} {a.Part}, not part {kv.Value}"); continue; }
                    if (fitting.Find(a.Part) == null) bad.Add($"{kv.Key}: no Fitting/{a.Part}");
                }
                Assert.IsEmpty(bad, "anchors still fixed points");
            });
        }
    }
}
