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
    }
}
