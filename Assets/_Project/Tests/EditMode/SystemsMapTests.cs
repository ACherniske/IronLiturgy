using System.IO;
using System.Linq;
using IronLiturgy.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The cockpit's systems map (cockpit finish plan, Task 1): every run of pipe, loom, hose and conduit, by system,
    /// between named anchors. The art is built from it (Task 3), so these pin what the design asks of it: all five
    /// systems, nothing ending in mid-air, power going battery -> POWER -> breakers -> panels, signal reaching the HUD
    /// and both CRTs, coolant feeding the valve station and the purge, hydraulics from the valve down to the legs.
    /// </summary>
    public class SystemsMapTests
    {
        const string MapPath = "Assets/_Project/Data/SystemsMap.json";
        const string ScenePath = "Assets/_Project/Scenes/Cockpit_Fitting.unity";

        // The shell's inner skin, fitting space, measured by ray (ledger/builders/FN1_surfaces.txt): side walls at
        // x +-0.475, floor 2.05, roof lining 3.60, rear wall z -0.80, footwell nose 0.95; plus 1 mm so a bulkhead
        // set in the skin counts. A route point outside it is buried in the shell, where nobody sees it.
        static readonly Bounds Cab = Bounds(new Vector3(-0.476f, 2.049f, -0.801f), new Vector3(0.476f, 3.601f, 0.951f));

        static Bounds Bounds(Vector3 min, Vector3 max)
        {
            var b = new Bounds();
            b.SetMinMax(min, max);
            return b;
        }

        static readonly string[] PoweredZones =
            { "Comms", "Lights", "Armament", "Environment", "Avionics", "Caution", "Master", "Legs" };

        static SystemsMap Map() => SystemsMap.Load(File.ReadAllText(MapPath));

        [Test]
        public void Map_Loads_AllFiveSystems()
        {
            SystemsMap map = Map();
            foreach (SystemKind s in System.Enum.GetValues(typeof(SystemKind)))
                Assert.IsTrue(map.Runs.Any(r => r.System == s), "no " + s + " run");
        }

        [Test]
        public void EveryRun_EndsOnNamedAnchors()
        {
            SystemsMap map = Map();
            foreach (SystemsMap.Run r in map.Runs)
            {
                Assert.IsTrue(map.Anchors.ContainsKey(r.From), r.Id + " starts on unknown anchor " + r.From);
                Assert.IsTrue(map.Anchors.ContainsKey(r.To), r.Id + " ends on unknown anchor " + r.To);
                Assert.GreaterOrEqual(r.Route.Length, 2, r.Id + " needs a route");
            }
        }

        [Test]
        public void Runs_StartAndEndAtTheirAnchors()
        {
            SystemsMap map = Map();
            foreach (SystemsMap.Run r in map.Runs)
            {
                Assert.Less(Vector3.Distance(r.Route[0], map.Anchors[r.From].Point), 0.001f, r.Id + " route starts off " + r.From);
                Assert.Less(Vector3.Distance(r.Route[r.Route.Length - 1], map.Anchors[r.To].Point), 0.001f, r.Id + " route ends off " + r.To);
            }
        }

        [Test]
        public void EveryAnchor_UsedByARun()
        {
            SystemsMap map = Map();
            foreach (string id in map.Anchors.Keys)
                Assert.IsTrue(map.Runs.Any(r => r.From == id || r.To == id), id + " is used by no run");
        }

        [Test]
        public void Routes_InsideTheCab()
        {
            foreach (SystemsMap.Run r in Map().Runs)
                foreach (Vector3 p in r.Route)
                    Assert.IsTrue(Cab.Contains(p), r.Id + " point " + p.ToString("F3") + " is outside the cab");
        }

        [Test]
        public void EveryAnchor_Resolves()
        {
            SystemsMap map = Map();
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            bool listed = scene.IsValid(), opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                Transform fitting = scene.GetRootGameObjects().First(g => g.name == "Fitting").transform;
                foreach (SystemsMap.Anchor a in map.Anchors.Values)
                {
                    if (a.Kind == AnchorKind.Zone)
                        Assert.IsNotNull(CockpitLayout.Zone(a.Zone), a.Id + ": no zone " + a.Zone);
                    if (a.Kind == AnchorKind.Part)
                        Assert.IsNotNull(fitting.Find(a.Part), a.Id + ": no part " + a.Part);
                }
            }
            finally
            {
                if (opened && scene.IsValid()) EditorSceneManager.CloseScene(scene, !listed);
            }
        }

        [Test]
        public void PowerChain_IsComplete()
        {
            SystemsMap map = Map();
            string batt = Anchor(map, AnchorKind.Bulkhead, "BATT");
            string power = ZoneAnchor(map, "Power"), breakers = ZoneAnchor(map, "Breakers");
            Assert.IsTrue(map.Reaches(batt, power, SystemKind.Power), "battery -> POWER");
            Assert.IsFalse(map.Reaches(batt, breakers, SystemKind.Power, power), "the breakers are fed only through POWER");
            foreach (string z in PoweredZones)
            {
                string a = ZoneAnchor(map, z);
                Assert.IsTrue(map.Reaches(batt, a, SystemKind.Power), "battery -> " + z);
                Assert.IsFalse(map.Reaches(batt, a, SystemKind.Power, breakers), z + " is fed only through the breakers");
            }
        }

        [Test]
        public void Signal_ReachesHudAndBothCrts()
        {
            SystemsMap map = Map();
            string avionics = ZoneAnchor(map, "Avionics");
            foreach (string id in new[] { "HUD_PROJECTOR", "CRT_GUN", "CRT_TERM" })
                Assert.IsTrue(map.Reaches(avionics, id, SystemKind.Signal), "AVIONICS -> " + id);
            Assert.IsTrue(map.Reaches(ZoneAnchor(map, "Comms"), "HEADSET_JACK", SystemKind.Signal), "COMMS -> the headset jack");
        }

        [Test]
        public void ValveStation_FedByCoolant_AndPurgeVents()
        {
            SystemsMap map = Map();
            string coolantIn = Anchor(map, AnchorKind.Bulkhead, "COOLANT");
            Assert.IsTrue(map.Runs.Any(r => r.System == SystemKind.Coolant && (r.From == "VALVE_STATION" || r.To == "VALVE_STATION")),
                "a coolant run ends on the valve station");
            Assert.IsTrue(map.Reaches(coolantIn, "VALVE_STATION", SystemKind.Coolant), "coolant in -> valve station");
            Assert.IsTrue(map.Reaches("VALVE_STATION", ZoneAnchor(map, "Slot"), SystemKind.Coolant), "valve station -> PURGE");
            Assert.IsTrue(map.Reaches(ZoneAnchor(map, "Slot"), Anchor(map, AnchorKind.Bulkhead, "VENT"), SystemKind.Coolant), "PURGE -> its vent");
        }

        [Test]
        public void Hydraulics_ValveFeedsTheLegs()
        {
            SystemsMap map = Map();
            Assert.IsTrue(map.Reaches("HYD_VALVE", ZoneAnchor(map, "Legs"), SystemKind.Hydraulic), "HYD valve -> LEGS");
            Assert.IsTrue(map.Reaches(ZoneAnchor(map, "Legs"), Anchor(map, AnchorKind.Bulkhead, "LEGS"), SystemKind.Hydraulic), "LEGS -> down to the legs");
            Assert.IsTrue(map.Reaches(ZoneAnchor(map, "Hatch"), "ROOF_HATCH", SystemKind.Hydraulic), "HATCH -> the roof hatch's seal");
        }

        [Test]
        public void Air_FanFeedsBothVents()
        {
            SystemsMap map = Map();
            string intake = Anchor(map, AnchorKind.Bulkhead, "INTAKE");
            Assert.IsTrue(map.Reaches(intake, "FAN", SystemKind.Air), "intake -> fan");
            foreach (string v in new[] { "DASH_VENT_L", "DASH_VENT_R" })
                Assert.IsTrue(map.Reaches("FAN", v, SystemKind.Air), "fan -> " + v);
        }

        [Test]
        public void Reaches_HonoursTheAvoidedAnchor()
        {
            const string json = "{\"anchors\":[" +
                "{\"id\":\"A\",\"kind\":\"junction\",\"point\":\"0,2.5,0\"}," +
                "{\"id\":\"B\",\"kind\":\"junction\",\"point\":\"0,2.6,0\"}," +
                "{\"id\":\"C\",\"kind\":\"junction\",\"point\":\"0,2.7,0\"}]," +
                "\"runs\":[" +
                "{\"id\":\"r1\",\"system\":\"power\",\"kind\":\"loom\",\"from\":\"A\",\"to\":\"B\",\"route\":\"0,2.5,0; 0,2.6,0\"}," +
                "{\"id\":\"r2\",\"system\":\"power\",\"kind\":\"loom\",\"from\":\"B\",\"to\":\"C\",\"route\":\"0,2.6,0; 0,2.7,0\"}]}";
            SystemsMap map = SystemsMap.Load(json);
            Assert.IsTrue(map.Reaches("A", "C", SystemKind.Power));
            Assert.IsFalse(map.Reaches("A", "C", SystemKind.Power, "B"));
            Assert.IsFalse(map.Reaches("A", "C", SystemKind.Signal));
            Assert.AreEqual(new Vector3(0f, 2.6f, 0f), map.Runs[0].Route[1]);
        }

        static string ZoneAnchor(SystemsMap map, string zone)
        {
            SystemsMap.Anchor a = map.Anchors.Values.FirstOrDefault(x => x.Kind == AnchorKind.Zone && x.Zone == zone);
            Assert.IsNotNull(a, "no anchor on zone " + zone);
            return a.Id;
        }

        static string Anchor(SystemsMap map, AnchorKind kind, string idContains)
        {
            SystemsMap.Anchor a = map.Anchors.Values.FirstOrDefault(x => x.Kind == kind && x.Id.Contains(idContains));
            Assert.IsNotNull(a, "no " + kind + " anchor with " + idContains);
            return a.Id;
        }

        // ---- Task 3: the runs built from the map (Fitting/Runs/<System>_<Area>, from blender/parts/runs.py) ----
        // Each modelled run carries two end markers, End_<run>_From and End_<run>_To, at the centre of the fitting its end
        // lands in (the grommet, terminal strip, tee, connector or bulkhead flange the generator built there). Runs behind
        // the panels are not modelled and carry none.
        const float EndTol = 0.01f;
        const float HeadClear = 0.25f;   // no run within this of the eye: the head and a little room (my call, Task 3)
        const int RunBudget = 4000;
        const float Touch = 0.0015f;   // a part seated on the steel may graze it by this; past it, it is through
        const float EndZone = 0.04f;   // a run may go into the skin this near its End_ marker (its port or grommet)
        static readonly Vector3 Eye = new Vector3(0f, 3.20f, -0.25f);

        static void InFitting(System.Action<Transform> body)
        {
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            bool listed = scene.IsValid(), opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try { body(scene.GetRootGameObjects().First(g => g.name == "Fitting").transform); }
            finally { if (opened && scene.IsValid()) EditorSceneManager.CloseScene(scene, !listed); }
        }

        static MeshFilter[] RunMeshes(Transform fitting)
        {
            Transform runs = fitting.Find("Runs");
            Assert.IsNotNull(runs, "Fitting/Runs");
            var meshes = runs.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null).ToArray();
            Assert.IsNotEmpty(meshes, "run meshes under Fitting/Runs");
            return meshes;
        }

        [Test]
        public void EveryRun_MeetsItsAnchors_InTheFitting()
        {
            SystemsMap map = Map();
            InFitting(fitting =>
            {
                Transform runs = fitting.Find("Runs");
                Assert.IsNotNull(runs, "Fitting/Runs");
                var ends = runs.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("End_"))
                    .ToDictionary(t => t.name, t => fitting.InverseTransformPoint(t.position));
                var bad = new System.Collections.Generic.List<string>();
                foreach (SystemsMap.Run r in map.Runs)
                    foreach (var (end, anchor) in new[] { ("From", r.From), ("To", r.To) })
                    {
                        string name = "End_" + r.Id + "_" + end;
                        if (r.Behind)
                        {
                            if (ends.ContainsKey(name)) bad.Add(name + " built, but the run is behind the panels");
                            continue;
                        }
                        if (!ends.TryGetValue(name, out Vector3 at)) { bad.Add(name + " missing"); continue; }
                        float d = Vector3.Distance(at, map.Anchors[anchor].Point);
                        if (d > EndTol) bad.Add($"{name} {d * 1000f:F0} mm from {anchor}");
                    }
                Assert.IsEmpty(bad, "run ends off their anchors");
            });
        }

        // Seen runs stay slim (owner look gate, Task 3: "really thick and bulky in bad spots"): a loom or conduit at
        // most 16 mm across, a hose or pipe at most 36 mm.
        [Test]
        public void SeenRuns_AreSlim()
        {
            var bad = Map().Runs.Where(r => !r.Behind)
                .Where(r => r.Radius > ((r.Kind == RunKind.Loom || r.Kind == RunKind.Conduit) ? 0.008f : 0.018f) + 1e-5f)
                .Select(r => $"{r.Id} {r.Kind} r {r.Radius * 1000f:F0} mm").ToArray();
            Assert.IsEmpty(bad, "bulky runs");
        }

        [Test]
        public void Runs_ClearOfControls()
        {
            InFitting(fitting =>
            {
                // An interactable's colliders list is filled in Awake, which edit mode never runs: an empty one means
                // its own non-trigger colliders, as XRI would take them.
                var interactables = fitting.GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.Interactables.XRBaseInteractable>(true);
                var grabs = interactables.SelectMany(i => (i.colliders.Count > 0 ? i.colliders.Where(c => c != null)
                        : i.GetComponentsInChildren<Collider>(true).Where(c => !c.isTrigger)).Select(c => (i.name, c.bounds))).ToArray();
                Assert.IsNotEmpty(grabs, "the fitting's controls");
                Assert.IsTrue(interactables.All(i => grabs.Any(g => g.name == i.name)), "every control has a grab volume");
                var bad = new System.Collections.Generic.List<string>();
                foreach (MeshFilter f in RunMeshes(fitting))
                {
                    Bounds mb = f.GetComponent<Renderer>().bounds;
                    var near = grabs.Where(g => g.bounds.Intersects(mb)).ToArray();
                    if (near.Length == 0) continue;
                    var verts = f.sharedMesh.vertices.Select(v => f.transform.TransformPoint(v)).ToArray();
                    int[] tri = f.sharedMesh.triangles;
                    foreach (var (control, b) in near)
                        for (int k = 0; k < tri.Length; k += 3)   // every edge, not only the vertices: rings can be far apart
                            for (int e = 0; e < 3; e++)
                            {
                                Vector3 p = verts[tri[k + e]], q = verts[tri[k + (e + 1) % 3]];
                                float len = Vector3.Distance(p, q);
                                if (b.Contains(p) || (len > 1e-6f && b.IntersectRay(new Ray(p, q - p), out float d) && d <= len))
                                { bad.Add($"{f.name} through {control}'s grab volume"); k = tri.Length; break; }
                            }
                }
                Assert.IsEmpty(bad.Distinct().ToArray(), "runs in the way of a hand");
            });
        }

        [Test]
        public void Runs_ClearOfTheHead()
        {
            InFitting(fitting =>
            {
                var bad = RunMeshes(fitting)
                    .Select(f => (f.name, d: f.sharedMesh.vertices.Min(v => Vector3.Distance(fitting.InverseTransformPoint(f.transform.TransformPoint(v)), Eye))))
                    .Where(x => x.d < HeadClear).Select(x => $"{x.name} {x.d:F3} m from the eye").ToArray();
                Assert.IsEmpty(bad, "runs near the head");
            });
        }

        [Test]
        public void Runs_InsideTheShell()
        {
            // Owner, headset (Task 3): runs clipped through the walls. From each run vertex toward the seat's eye,
            // the first shell face met must face the eye: one facing away means the vertex is through the skin
            // (or inside a console). Only near a run's own fitting (its End_ marker) may it go into the skin.
            InFitting(fitting =>
            {
                var added = new System.Collections.Generic.List<MeshCollider>();
                bool backfaces = Physics.queriesHitBackfaces;
                try
                {
                    foreach (var mf in fitting.Find("Shell").GetComponentsInChildren<MeshFilter>())
                    {
                        if (mf.name.Contains("Glass") || mf.sharedMesh == null) continue;
                        var mc = mf.gameObject.AddComponent<MeshCollider>();
                        mc.sharedMesh = mf.sharedMesh;
                        added.Add(mc);
                    }
                    Physics.SyncTransforms();
                    Physics.queriesHitBackfaces = true;
                    var ends = fitting.Find("Runs").GetComponentsInChildren<Transform>(true).Where(x => x.name.StartsWith("End_")).Select(x => x.position).ToArray();
                    Vector3 eye = fitting.TransformPoint(Eye);
                    var bad = new System.Collections.Generic.List<string>();
                    foreach (var f in RunMeshes(fitting))
                    {
                        int n = 0;
                        Vector3 first = Vector3.zero;
                        foreach (var v in f.sharedMesh.vertices)
                        {
                            Vector3 p = f.transform.TransformPoint(v);
                            if (ends.Any(e => Vector3.Distance(e, p) < EndZone)) continue;
                            Vector3 to = eye - p;
                            RaycastHit best = default;
                            float bd = float.MaxValue;
                            foreach (var h in Physics.RaycastAll(p, to.normalized, to.magnitude))
                                if (h.collider is MeshCollider m && added.Contains(m) && h.distance < bd) { bd = h.distance; best = h; }
                            if (bd < float.MaxValue && bd > Touch && Vector3.Dot(best.normal, to) > 0f)
                            {
                                if (n++ == 0) first = fitting.InverseTransformPoint(p);
                            }
                        }
                        if (n > 0) bad.Add($"{f.name}: {n} vertices through the shell, first at {first:F3}");
                    }
                    Assert.IsEmpty(bad, "runs through the shell");
                }
                finally
                {
                    Physics.queriesHitBackfaces = backfaces;
                    foreach (var mc in added) Object.DestroyImmediate(mc);
                }
            });
        }

        [Test]
        public void RunMeshes_UnderBudget()
        {
            InFitting(fitting =>
            {
                var bad = RunMeshes(fitting).Where(f => f.sharedMesh.triangles.Length / 3 >= RunBudget)
                    .Select(f => $"{f.name} {f.sharedMesh.triangles.Length / 3} tris").ToArray();
                Assert.IsEmpty(bad, "run meshes over " + RunBudget);
            });
        }
    }
}
