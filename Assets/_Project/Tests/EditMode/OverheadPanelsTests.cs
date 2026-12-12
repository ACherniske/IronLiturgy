using System.Linq;
using IronLiturgy.Core;
using IronLiturgy.Mech;
using NUnit.Framework;
using TMPro;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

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

        // An unframed zone (only sculpted pieces, the dome and the chain: the visor's ends, the slot) has no plate.
        static bool Framed(PanelZone z) => z.Controls.Any(c => c.Kit != KitKind.Sculpt && c.Kit != KitKind.Dome && c.Kit != KitKind.Chain);

        // The meshes that stand for the panel on its surface: the plate, or an unframed zone's pieces.
        MeshFilter[] Faces(PanelZone z, Transform panel) => !Framed(z)
            ? z.Controls.SelectMany(c => panel.Find(c.Id)?.GetComponentsInChildren<MeshFilter>(true) ?? new MeshFilter[0]).ToArray()
            : new[] { panel.Find("Plate")?.GetComponent<MeshFilter>() }.Where(m => m != null).ToArray();

        [TestCase("Power")]
        [TestCase("Lights")]
        [TestCase("Avionics")]
        [TestCase("Caution")]
        [TestCase("Master")]
        [TestCase("Comms")]
        [TestCase("Breakers")]
        [TestCase("Armament")]
        [TestCase("Environment")]
        [TestCase("Hatch")]
        [TestCase("Legs")]
        [TestCase("Slot")]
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
        [TestCase("Legs")]
        [TestCase("Slot")]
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
                if (Framed(z))   // an unframed zone's pieces stand where the cockpit wants them (the slot's dome at z -0.22)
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
                else if (Framed(z) && c.Kit != KitKind.Sculpt)   // a sculpted piece (MASTER's speaker) or an unframed zone's carries no printed name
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

        [TestCase("Power")]
        [TestCase("Lights")]
        [TestCase("Avionics")]
        [TestCase("Caution")]
        [TestCase("Master")]
        [TestCase("Comms")]
        [TestCase("Breakers")]
        [TestCase("Armament")]
        [TestCase("Environment")]
        [TestCase("Hatch")]
        [TestCase("Legs")]
        public void Zone_PiecesClearTheFooter(string zoneId)
        {
            // Look gate 2: MASTER's speaker sat over the footer line and its title; LEGS' title was cut off. Every part
            // shown above the top face stays above the footer line (the key's hanging tag excepted: it swings).
            PanelZone z = CockpitLayout.Zone(zoneId);
            Transform panel = Panel(z);
            float foot = PanelPacker.FootLine(z, PanelPacker.Pack(z));
            foreach (PanelControl c in z.Controls)
            {
                Transform part = panel.Find(c.Id);
                Assert.IsNotNull(part, $"{zoneId}: {c.Id} placed");
                foreach (var mf in part.GetComponentsInChildren<MeshFilter>(true))
                {
                    var r = mf.GetComponent<Renderer>();
                    if (mf.sharedMesh == null || r == null || !r.enabled || !mf.gameObject.activeInHierarchy) continue;
                    if (mf.GetComponent<TMP_Text>() != null || r.name == "Tag" || r.name.StartsWith("Face_")) continue;
                    foreach (Vector3 v in mf.sharedMesh.vertices)
                    {
                        Vector3 local = panel.InverseTransformPoint(mf.transform.TransformPoint(v));
                        if (local.y < 0.006f) continue;   // under the top face: hidden in the panel
                        Assert.Greater(local.z, foot + 0.001f, $"{zoneId}: {c.Id}'s {mf.name} over the footer line");
                    }
                }
            }
        }

        [Test]
        public void Breakers_PickedByTheNearestSurface()
        {
            // Look gate 2: breakers 24 mm apart grabbed by their cap's centre picked the wrong one.
            var all = Panel(CockpitLayout.Zone("Breakers")).GetComponentsInChildren<CircuitBreaker>(true);
            Assert.AreEqual(16, all.Length);
            foreach (var b in all)
                Assert.AreEqual(XRBaseInteractable.DistanceCalculationMode.ColliderVolume, b.distanceCalculationMode, b.transform.parent.name);
        }

        [Test]
        public void Master_AnnLt_TestsEveryLamp()
        {
            // Look gate 2 ("Ann lt doesnt work"): TEST momentary, a lamp test over the cockpit.
            Transform master = Panel(CockpitLayout.Zone("Master"));
            var ann = master.Find("ANN_LT").GetComponentInChildren<ThreeWaySwitch>(true);
            var so = new UnityEditor.SerializedObject(ann);
            Assert.IsTrue(so.FindProperty("springDownOnly").boolValue, "TEST springs back");
            Assert.AreEqual(ThreeWay.Centre, (ThreeWay)(so.FindProperty("start").enumValueIndex - 1), "starts at BRT");
            var lt = master.GetComponent<LampTest>();
            Assert.IsNotNull(lt, "a lamp test on MASTER");
            var lso = new UnityEditor.SerializedObject(lt);
            Assert.AreSame(ann, lso.FindProperty("annLt").objectReferenceValue);
            Assert.AreEqual("Fitting", ((Transform)lso.FindProperty("scope").objectReferenceValue).name);
        }

        [Test]
        public void SlotConduits_RunOnToFrontBoxes()
        {
            // Cockpit finish look gate (owner, Task 3): the slot's conduits stopped mid-roof; they run on to the front
            // and end in junction boxes like the back ones.
            foreach (string side in new[] { "L", "R" })
            {
                string name = side == "L" ? "Left" : "Right";
                Bounds back = GameObject.Find("Fitting/Panels/Panel_Slot/CONDUITS/" + name).GetComponent<Renderer>().bounds;
                GameObject frontGo = GameObject.Find("Fitting/Panels/Detail/ConduitsFront" + side);
                Assert.IsNotNull(frontGo, "ConduitsFront" + side + ": the conduits carry on forward");
                Bounds front = frontGo.GetComponent<Renderer>().bounds;
                Assert.AreEqual(back.max.z, front.min.z, 0.003f, name + "Front: carries on from where the back run ends");
                Assert.Less(Mathf.Abs(front.center.x - back.center.x), 0.001f, name + "Front: on the same line");
                GameObject boxGo = GameObject.Find("Fitting/Panels/Detail/JunctionBoxF" + side);
                Assert.IsNotNull(boxGo, "JunctionBoxF" + side + ": a box at the front end");
                Bounds box = boxGo.GetComponent<Renderer>().bounds;
                Assert.Greater(front.max.z - box.min.z, 0.003f, "JunctionBoxF" + side + ": the tubes run into its glands");
                Assert.Less(Mathf.Abs(box.center.x - front.center.x), 0.001f, "JunctionBoxF" + side + ": on the run's line");
            }
        }

        [Test]
        public void Detail_VentsOnTheShell_BoxesTakeTheConduits()
        {
            // Look gate 2 (owner): the vents floated past the pods' ends; the junction boxes didn't meet the conduits.
            var added = new System.Collections.Generic.List<MeshCollider>();
            try
            {
                foreach (var mf in GameObject.Find("Fitting/Shell").GetComponentsInChildren<MeshFilter>())
                {
                    var mc = mf.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                    added.Add(mc);
                }
                Physics.SyncTransforms();
                foreach (string side in new[] { "PodL", "PodR" })
                {
                    Transform v = GameObject.Find("Fitting/Panels/Detail/Vent" + side).transform;
                    Assert.IsTrue(Physics.Raycast(v.position + v.up * 0.01f, -v.up, out RaycastHit hit, 0.02f), $"Vent{side}: shell behind it");
                    Assert.AreEqual(0.01f, hit.distance, 0.002f, $"Vent{side}: its back on the shell");
                    Assert.Greater(Vector3.Dot(hit.normal, v.up), 0.97f, $"Vent{side}: flat to it");
                }
                foreach (string side in new[] { "L", "R" })
                {
                    Bounds box = GameObject.Find("Fitting/Panels/Detail/JunctionBox" + side).GetComponent<Renderer>().bounds;
                    Bounds run = GameObject.Find("Fitting/Panels/Panel_Slot/CONDUITS/" + (side == "L" ? "Left" : "Right")).GetComponent<Renderer>().bounds;
                    Assert.Greater(box.max.z - run.min.z, 0.003f, $"JunctionBox{side}: the tubes run into its glands");
                    Assert.Less(Mathf.Abs(box.center.x - run.center.x), 0.001f, $"JunctionBox{side}: on the run's line");
                }
            }
            finally
            {
                foreach (var mc in added) Object.DestroyImmediate(mc);
            }
        }

        [TestCase("Power")]
        [TestCase("Lights")]
        [TestCase("Avionics")]
        [TestCase("Caution")]
        [TestCase("Master")]
        [TestCase("Comms")]
        [TestCase("Breakers")]
        [TestCase("Armament")]
        [TestCase("Environment")]
        [TestCase("Hatch")]
        [TestCase("Legs")]
        public void Zone_NoTwoTextsOverlap(string zoneId)
        {
            // Look gate 2 (owner): RADIO's names ran into VOL's, LEGS' group titles onto the lines above. No two
            // printed texts on a panel overlap (0.3 mm allowed).
            Transform panel = Panel(CockpitLayout.Zone(zoneId));
            var rects = new System.Collections.Generic.List<(string text, Rect r)>();
            foreach (TMP_Text t in panel.GetComponentsInChildren<TMP_Text>(true))
            {
                if (!t.gameObject.activeInHierarchy || !t.enabled || string.IsNullOrWhiteSpace(t.text)) continue;
                t.ForceMeshUpdate();
                Bounds b = t.textBounds;
                Vector3 a0 = panel.InverseTransformPoint(t.transform.TransformPoint(b.min));
                Vector3 a1 = panel.InverseTransformPoint(t.transform.TransformPoint(b.max));
                rects.Add((t.text, Rect.MinMaxRect(Mathf.Min(a0.x, a1.x), Mathf.Min(a0.z, a1.z), Mathf.Max(a0.x, a1.x), Mathf.Max(a0.z, a1.z))));
            }
            Assert.Greater(rects.Count, 0, $"{zoneId}: printed");
            for (int i = 0; i < rects.Count; i++)
                for (int j = i + 1; j < rects.Count; j++)
                {
                    Rect p = rects[i].r, q = rects[j].r;
                    float ox = Mathf.Min(p.xMax, q.xMax) - Mathf.Max(p.xMin, q.xMin), oy = Mathf.Min(p.yMax, q.yMax) - Mathf.Max(p.yMin, q.yMin);
                    Assert.IsFalse(ox > 0.0003f && oy > 0.0003f, $"{zoneId}: \"{rects[i].text}\" over \"{rects[j].text}\"");
                }
        }

        [Test]
        public void Legs_ClearOfTheSticksFold()
        {
            // The stick plates fold in (BATT and AUX 1 on) and back out: no plate mesh may touch a LEGS piece.
            Transform legs = Panel(CockpitLayout.Zone("Legs"));
            Transform fitting = _panels.parent;
            var fold = fitting.Find("PilotChair").GetComponent<ChairFold>();
            var so = new UnityEditor.SerializedObject(fold);
            var plates = new[] { (Transform)so.FindProperty("plateL").objectReferenceValue, (Transform)so.FindProperty("plateR").objectReferenceValue };
            Assert.IsTrue(plates.All(p => p != null), "the chair's stick plates");
            var batt = fitting.Find("Panels/Panel_Power/BATT").GetComponent<GuardedToggle>().Toggle;
            var sticks = (PokeSwitch)so.FindProperty("sticksSwitch").objectReferenceValue;
            var added = new System.Collections.Generic.List<Collider>();
            bool wasBatt = batt.IsOn, wasSticks = sticks.IsOn;
            try
            {
                foreach (var mf in legs.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh == null || mf.GetComponent<TMP_Text>() != null || mf.GetComponent<Collider>() != null) continue;
                    var mc = mf.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                    added.Add(mc);
                }
                var mine = new System.Collections.Generic.HashSet<Collider>(added);
                MeshFilter[] plateMeshes = plates.SelectMany(p => p.GetComponentsInChildren<MeshFilter>(true)).Where(m => m.sharedMesh != null).ToArray();
                var hits = new Collider[16];
                void Check(string when)
                {
                    Physics.SyncTransforms();
                    foreach (var f in plateMeshes)
                    {
                        Bounds b = f.sharedMesh.bounds;
                        Vector3 half = Vector3.Max(Vector3.Scale(b.extents, f.transform.lossyScale) - Vector3.one * 0.001f, Vector3.one * 0.0005f);
                        int n = Physics.OverlapBoxNonAlloc(f.transform.TransformPoint(b.center), half, hits, f.transform.rotation, ~0, QueryTriggerInteraction.Collide);
                        for (int h = 0; h < n; h++)
                            Assert.IsFalse(mine.Contains(hits[h]), $"{f.name} into LEGS' {hits[h].name} {when}");
                    }
                }
                fold.Init();
                Check("out");
                batt.Set(true, false);
                sticks.Set(true, false);
                for (int i = 0; i < 150; i++) { fold.Tick(1f / 72f); Check("folding in, step " + i); }
                Assert.IsTrue(fold.SticksFree, "setup: folded in");
                sticks.Set(false, false);
                for (int i = 0; i < 150; i++) { fold.Tick(1f / 72f); Check("folding out, step " + i); }
            }
            finally
            {
                batt.Set(wasBatt, false);
                sticks.Set(wasSticks, false);
                for (int i = 0; i < 150; i++) fold.Tick(1f / 72f);
                foreach (var c in added) if (c != null) Object.DestroyImmediate(c);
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
