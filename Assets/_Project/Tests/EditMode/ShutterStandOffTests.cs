using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// Outside the front window and over the head (cockpit finish plan, Task 5): the shutter's armour plates stand off
    /// their glass far enough for the wiper at any opening; the wiper sweeps under the shut plates and parks out of
    /// the seated view; the roof hatch shuts onto its coaming and sits cracked 3 cm at its front rim when cold.
    /// </summary>
    public class ShutterStandOffTests
    {
        const string ScenePath = "Assets/_Project/Scenes/Cockpit_Fitting.unity";
        static readonly Vector3 Eye = new Vector3(0f, 3.20f, -0.25f);
        const float Margin = 0.01f;       // the plan's: plate to glass at least the wiper's depth and this
        const float SideClear = 0.01f;    // the side windows have no wiper: their plates just clear the glass by this
        const float Sweep = 165f;         // wiper.py SWEEP: up from parked along -x
        const float RimTol = 0.005f;
        const float ColdGap = 0.03f;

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

        // Every vertex under t, in fitting space.
        static Vector3[] Verts(Transform fitting, Transform t) =>
            t.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null)
                .SelectMany(f => f.sharedMesh.vertices.Select(v => fitting.InverseTransformPoint(f.transform.TransformPoint(v)))).ToArray();

        // The front pane's outer face (the glass's front quad, |x| inside the corner panes).
        static float FrontGlassZ(Transform fitting) =>
            Verts(fitting, Find(fitting, "Shell/Glass")).Where(v => Mathf.Abs(v.x) < 0.47f && v.z > 0.6f).Max(v => v.z);

        static float WiperDepth(Transform fitting) => Verts(fitting, Find(fitting, "Front/Wiper")).Max(v => v.z) - FrontGlassZ(fitting);

        [Test]
        public void Slabs_ClearOfGlass_AtEveryOpen()
        {
            InFitting(fitting =>
            {
                Transform shutter = Find(fitting, "Shutter"), slabs = Find(fitting, "Shutter/Slabs");
                float travel = new SerializedObject(shutter.GetComponent("Shutter")).FindProperty("travel").floatValue;
                float glassZ = FrontGlassZ(fitting), need = WiperDepth(fitting) + Margin;
                Vector3 closed = slabs.localPosition;
                var bad = new List<string>();
                try
                {
                    for (int i = 0; i <= 20; i++)
                    {
                        float open = i / 20f;
                        slabs.localPosition = closed + Vector3.up * (travel * open);
                        // the plate where it still covers the glass (y 2.95..3.30)
                        var front = Verts(fitting, Find(fitting, "Shutter/Slabs/Plate")).Where(v => v.y > 2.95f && v.y < 3.30f).ToArray();
                        if (front.Length > 0 && front.Min(v => v.z) - glassZ < need)
                            bad.Add($"open {open:F2}: front plate {(front.Min(v => v.z) - glassZ) * 1000f:F0} mm off the glass, needs {need * 1000f:F0}");
                        foreach (string side in new[] { "SidePlate_L", "SidePlate_R" })
                        {
                            var sv = Verts(fitting, Find(fitting, "Shutter/Slabs/" + side)).Where(v => v.y > 2.97f && v.y < 3.28f).ToArray();
                            if (sv.Length > 0 && sv.Min(v => Mathf.Abs(v.x)) - 0.525f < SideClear)
                                bad.Add($"open {open:F2}: {side} {(sv.Min(v => Mathf.Abs(v.x)) - 0.525f) * 1000f:F0} mm off its glass");
                        }
                    }
                }
                finally { slabs.localPosition = closed; }
                Assert.IsEmpty(bad, "plates too near their glass");
            });
        }

        [Test]
        public void Wiper_SweepClearOfSlabs()
        {
            InFitting(fitting =>
            {
                Transform arm = Find(fitting, "Front/Wiper/Arm");
                float plateZ = Verts(fitting, Find(fitting, "Shutter/Slabs/Plate")).Min(v => v.z);
                Quaternion rest = arm.localRotation;
                var bad = new List<string>();
                try
                {
                    for (float a = 0f; a <= Sweep + 0.01f; a += Sweep / 22f)
                    {
                        arm.localRotation = rest * Quaternion.Euler(0f, 0f, -a);
                        var v = Verts(fitting, arm);
                        if (v.Max(p => p.z) >= plateZ) bad.Add($"{a:F0} deg: the arm reaches z {v.Max(p => p.z):F4}, the shut plate {plateZ:F4}");
                        if (v.Min(p => p.z) < 0.6795f) bad.Add($"{a:F0} deg: the arm into the shell's face (z {v.Min(p => p.z):F4})");
                    }
                }
                finally { arm.localRotation = rest; }
                Assert.IsEmpty(bad, "the wiper's sweep");
            });
        }

        [Test]
        public void Wiper_ParkedOutOfView()
        {
            InFitting(fitting =>
            {
                // Seen from the eye, the pane's bottom edge (y 2.95 on the glass) is the lowest line visible: every
                // parked arm vertex lies below it.
                float glassZ = FrontGlassZ(fitting);
                float edge = (2.95f - Eye.y) / (glassZ - Eye.z);
                var seen = Verts(fitting, Find(fitting, "Front/Wiper/Arm")).Where(v => (v.y - Eye.y) / (v.z - Eye.z) >= edge).ToArray();
                Assert.IsEmpty(seen.Take(5).Select(v => v.ToString("F3")).ToArray(), $"{seen.Length} parked wiper vertices in view over the pane's bottom edge");
            });
        }

        [Test]
        public void Hatch_ShutsIntoItsFrame()
        {
            InFitting(fitting =>
            {
                Transform hatch = Find(fitting, "Roof/Hatch");
                Quaternion cold = hatch.localRotation;
                var bad = new List<string>();
                try
                {
                    hatch.localRotation = Quaternion.identity;   // shut
                    var seal = Verts(fitting, Find(fitting, "Roof/Hatch/Seal"));
                    var lip = Verts(fitting, Find(fitting, "Roof/HatchFrame/Coaming"));
                    float lipTop = lip.Max(v => v.y);
                    // all round: each side of the seal's outline over the coaming's outline
                    foreach (var (what, s, c) in new[]
                    {
                        ("left", seal.Min(v => v.x), lip.Min(v => v.x)), ("right", seal.Max(v => v.x), lip.Max(v => v.x)),
                        ("aft", seal.Min(v => v.z), lip.Min(v => v.z)), ("fore", seal.Max(v => v.z), lip.Max(v => v.z)),
                    })
                        if (Mathf.Abs(s - c) > RimTol) bad.Add($"{what} rim {Mathf.Abs(s - c) * 1000f:F0} mm off the coaming");
                    float drop = seal.Min(v => v.y) - lipTop;
                    if (drop > RimTol || drop < -0.001f) bad.Add($"seal {drop * 1000f:F1} mm above the coaming's lip");
                }
                finally { hatch.localRotation = cold; }
                Assert.IsEmpty(bad, "the hatch shut");
            });
        }

        [Test]
        public void Hatch_ColdGap()
        {
            InFitting(fitting =>
            {
                Transform hatch = Find(fitting, "Roof/Hatch"), sealT = Find(fitting, "Roof/Hatch/Seal");
                float lipTop = Verts(fitting, Find(fitting, "Roof/HatchFrame/Coaming")).Max(v => v.y);
                Quaternion cold = hatch.localRotation;
                List<Vector3> frontLocal;
                try
                {
                    hatch.localRotation = Quaternion.identity;
                    var shut = Verts(fitting, sealT);
                    float fore = shut.Max(v => v.z);
                    frontLocal = shut.Where(v => v.z > fore - 0.01f).Select(v => sealT.InverseTransformPoint(fitting.TransformPoint(v))).ToList();
                }
                finally { hatch.localRotation = cold; }
                float gap = frontLocal.Select(p => fitting.InverseTransformPoint(sealT.TransformPoint(p)).y).Min() - lipTop;
                Assert.AreEqual(ColdGap, gap, RimTol, $"cold, the front rim stands {gap * 1000f:F0} mm off the coaming");
            });
        }
    }
}
