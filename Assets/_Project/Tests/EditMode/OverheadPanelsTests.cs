using System.Linq;
using IronLiturgy.Core;
using IronLiturgy.Mech;
using NUnit.Framework;
using TMPro;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// Overhead panels plan, Tasks 10-12: every layout zone built in Cockpit_Fitting as Fitting/Panels/Panel_&lt;Id&gt;,
    /// flush on its surface inside its rect, each control placed in its packed slot and named. A zone whose controls
    /// are all sculpted (the visor's end conduit packs) has no plate: its pieces stand for it. Reads the scene as
    /// saved (opened additively if it is not open); changes nothing.
    /// </summary>
    public class OverheadPanelsTests
    {
        const string ScenePath = "Assets/_Project/Scenes/Cockpit_Fitting.unity";
        const float Flush = 0.002f;

        Scene _scene;
        bool _opened;
        Transform _panels;

        [SetUp]
        public void SetUp()
        {
            Assert.IsTrue(System.IO.File.Exists(ScenePath), "no " + ScenePath);
            _scene = SceneManager.GetSceneByPath(ScenePath);
            _opened = !_scene.isLoaded;
            if (_opened) _scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            var fitting = _scene.GetRootGameObjects().FirstOrDefault(g => g.name == "Fitting")?.transform;
            Assert.IsNotNull(fitting, "a root Fitting");
            _panels = fitting.Find("Panels");
            Assert.IsNotNull(_panels, "Fitting/Panels");
        }

        [TearDown]
        public void TearDown()
        {
            if (_opened) EditorSceneManager.CloseScene(_scene, true);
        }

        Transform Panel(PanelZone z)
        {
            Transform p = _panels.Find("Panel_" + z.Id);
            Assert.IsNotNull(p, "Fitting/Panels/Panel_" + z.Id);
            return p;
        }

        static bool AllSculpted(PanelZone z) => z.Controls.All(c => c.Kit == KitKind.Sculpt);

        // The meshes that stand for the panel on its surface: the plate, or a sculpt-only zone's pieces.
        MeshFilter[] Faces(PanelZone z, Transform panel) => AllSculpted(z)
            ? z.Controls.SelectMany(c => panel.Find(c.Id)?.GetComponentsInChildren<MeshFilter>(true) ?? new MeshFilter[0]).ToArray()
            : new[] { panel.Find("Plate")?.GetComponent<MeshFilter>() }.Where(m => m != null).ToArray();

        [TestCase("Power")]
        [TestCase("Lights")]
        [TestCase("Avionics")]
        [TestCase("Caution")]
        [TestCase("Master")]
        [TestCase("EndL")]
        [TestCase("EndR")]
        [TestCase("Comms")]
        [TestCase("Breakers")]
        [TestCase("Armament")]
        [TestCase("Environment")]
        [TestCase("Hatch")]
        public void Zone_FlushAndInside(string zoneId)
        {
            PanelZone z = CockpitLayout.Zone(zoneId);
            SurfaceFrame f = CockpitLayout.Frame(z.Surface);
            Transform panel = Panel(z);
            MeshFilter[] faces = Faces(z, panel);
            Assert.IsNotEmpty(faces, zoneId + ": a plate or its pieces");
            float back = float.MaxValue, u0 = float.MaxValue, u1 = float.MinValue, v0 = float.MaxValue, v1 = float.MinValue;
            foreach (MeshFilter m in faces)
                foreach (Vector3 lv in m.sharedMesh.vertices)
                {
                    Vector3 d = m.transform.TransformPoint(lv) - f.Origin;
                    float u = Vector3.Dot(d, f.U), v = Vector3.Dot(d, f.V), n = Vector3.Dot(d, f.N);
                    back = Mathf.Min(back, n);
                    u0 = Mathf.Min(u0, u); u1 = Mathf.Max(u1, u); v0 = Mathf.Min(v0, v); v1 = Mathf.Max(v1, v);
                }
            Assert.AreEqual(0f, back, Flush, zoneId + ": its back face on the surface");
            Assert.GreaterOrEqual(u0, z.U0 - 0.001f, zoneId + ": inside its rect (u min)");
            Assert.LessOrEqual(u1, z.U1 + 0.001f, zoneId + ": inside its rect (u max)");
            Assert.GreaterOrEqual(v0, z.V0 - 0.001f, zoneId + ": inside its rect (v min)");
            Assert.LessOrEqual(v1, z.V1 + 0.001f, zoneId + ": inside its rect (v max)");
        }

        [TestCase("Avionics")]
        [TestCase("Caution")]
        [TestCase("Master")]
        [TestCase("EndL")]
        [TestCase("EndR")]
        [TestCase("Comms")]
        [TestCase("Breakers")]
        [TestCase("Armament")]
        [TestCase("Environment")]
        [TestCase("Hatch")]
        public void Zone_EveryControlPlaced(string zoneId)
        {
            PanelZone z = CockpitLayout.Zone(zoneId);
            Transform panel = Panel(z);
            Transform labels = panel.Find("Labels");
            string[] printed = labels != null ? labels.GetComponentsInChildren<TMP_Text>(true).Select(t => t.text).ToArray() : new string[0];
            foreach (PanelSlot s in PanelPacker.Pack(z))
            {
                PanelControl c = s.Control;
                Transform part = panel.Find(c.Id);
                Assert.IsNotNull(part, $"{zoneId}: {c.Id} placed");
                Assert.IsNotNull(part.GetComponent<KitPart>(), $"{zoneId}: {c.Id} is a kit part");
                if (!AllSculpted(z))
                {
                    Vector2 at = PanelPacker.Reading(z, s);
                    Assert.AreEqual(at.x, part.localPosition.x, 0.001f, $"{zoneId}: {c.Id} in its slot (across)");
                    Assert.AreEqual(at.y, part.localPosition.z, 0.001f, $"{zoneId}: {c.Id} in its slot (up)");
                }
                if (c.Kit == KitKind.Legend || c.Kit == KitKind.LegendButton)
                {
                    var words = part.GetComponentsInChildren<TMP_Text>(true).FirstOrDefault(t => t.name == "Legend");
                    Assert.IsNotNull(words, $"{zoneId}: {c.Id}'s own legend");
                    Assert.AreEqual(c.Label, words.text, $"{zoneId}: {c.Id} reads its name");
                }
                else if (AllSculpted(z))
                {
                    Assert.IsTrue(part.GetComponentsInChildren<TMP_Text>(true).Any(t => t.text == z.Title),
                        $"{zoneId}: {c.Id} stencilled {z.Title}");
                }
                else if (c.Kit != KitKind.Sculpt)   // a sculpted piece (MASTER's speaker) carries no printed name
                {
                    Assert.Contains(PanelPacker.Printed(z, c), printed, $"{zoneId}: {c.Id} labelled");
                }
            }
        }

        [Test]
        public void Breakers_SixteenIn_KeyInItsClip()
        {
            PanelZone z = CockpitLayout.Zone("Breakers");
            Transform panel = Panel(z);
            var breakers = z.Controls.Where(c => c.Kit == KitKind.Breaker).ToArray();
            Assert.AreEqual(16, breakers.Length, "sixteen breakers in the layout");
            foreach (PanelControl c in breakers)
            {
                var cb = panel.Find(c.Id)?.GetComponent<CircuitBreaker>();
                Assert.IsNotNull(cb, c.Id + ": a circuit breaker");
                Assert.IsTrue(cb.IsIn, c.Id + ": pushed in at start");
            }
            PanelControl clip = z.Controls.Single(c => c.Kit == KitKind.Sculpt);
            Transform hook = panel.Find(clip.Id);
            Assert.IsNotNull(hook, "the key's hook");
            Assert.IsNotNull(hook.GetComponent<HangingKey>(), "the key hangs on it");
            Renderer key = hook.GetComponentsInChildren<Renderer>(true).FirstOrDefault(r => r.name == "Key");
            Assert.IsNotNull(key, "the key");
            Assert.IsTrue(key.enabled && key.gameObject.activeInHierarchy, "the key shows on its hook");
        }

        [Test]
        public void Hatch_HandleOpen_PinsAndHosePlaced()
        {
            PanelZone z = CockpitLayout.Zone("Hatch");
            Transform panel = Panel(z);
            var lever = panel.Find("HATCH")?.GetComponent<KitLever>();
            Assert.IsNotNull(lever, "the hatch handle");
            Assert.AreEqual(0, lever.Band, "OPEN at start");
            foreach (string id in new[] { "LATCH_PINS", "SEAL_HOSE" })
            {
                Transform piece = panel.Find(id);
                Assert.IsNotNull(piece, id + " placed");
                var mf = piece.GetComponent<MeshFilter>();
                Assert.IsNotNull(mf, id + ": a mesh");
                Assert.Greater(mf.sharedMesh.vertexCount, 0, id + ": not empty");
                Assert.IsTrue(piece.GetComponent<Renderer>().enabled, id + " shows");
            }
        }

        [Test]
        public void Caution_15DarkLegends()
        {
            PanelZone z = CockpitLayout.Zone("Caution");
            Transform panel = Panel(z);
            Assert.AreEqual(15, z.Controls.Count, "fifteen caution legends");
            foreach (PanelControl c in z.Controls)
            {
                Transform part = panel.Find(c.Id);
                Assert.IsNotNull(part, c.Id + " placed");
                var lamp = part.GetComponent<KitLamp>();
                Assert.IsNotNull(lamp, c.Id + ": a lamp");
                Assert.AreEqual(LampMode.Off, lamp.Mode, c.Id + ": dark at start");
            }
        }
    }
}
