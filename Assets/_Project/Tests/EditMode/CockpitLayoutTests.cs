using System.Collections.Generic;
using System.Linq;
using IronLiturgy.Core;
using NUnit.Framework;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The new cockpit's layout list (overhead panels plan, Task 1; design 2026-12-08 sections 5 and 6): every
    /// zone on the overhead and the centre pillar, and every control on it with its label, named positions,
    /// purpose, kit part and whether it works in this pass.
    /// </summary>
    public class CockpitLayoutTests
    {
        static readonly Vector3 Eye = new Vector3(0f, 3.20f, -0.25f);

        static readonly KitKind[] SwitchLike =
        {
            KitKind.Toggle, KitKind.Toggle3, KitKind.Guarded, KitKind.Key, KitKind.Rotary, KitKind.RotarySpring,
            KitKind.LeverLock,
        };

        [Test]
        public void Zones_AreTheDesignsFourteen()
        {
            var want = new (string id, CockpitSurface s, float u0, float u1, float v0, float v1)[]
            {
                ("Legs", CockpitSurface.Pillar, -0.06f, 0.06f, 0.01f, 0.39f),   // look gate 2 (owner): down from under the dash
                ("Power", CockpitSurface.Visor, -0.40f, -0.02f, 0.005f, 0.175f),
                ("Avionics", CockpitSurface.Visor, 0.02f, 0.32f, 0.005f, 0.175f),
                ("Caution", CockpitSurface.Dash, -0.22f, 0.04f, 0.015f, 0.175f),
                ("Master", CockpitSurface.Dash, 0.07f, 0.26f, 0.015f, 0.175f),
                ("EndL", CockpitSurface.Visor, -0.475f, -0.41f, 0.005f, 0.175f),
                ("EndR", CockpitSurface.Visor, 0.33f, 0.475f, 0.005f, 0.175f),
                ("Comms", CockpitSurface.PodL, 0.02f, 0.24f, 0.03f, 0.28f),
                ("Lights", CockpitSurface.PodL, 0.27f, 0.45f, 0.03f, 0.28f),
                ("Breakers", CockpitSurface.PodL, 0.48f, 0.68f, 0.03f, 0.28f),
                ("Armament", CockpitSurface.PodR, 0.02f, 0.24f, 0.03f, 0.28f),
                ("Environment", CockpitSurface.PodR, 0.27f, 0.47f, 0.03f, 0.28f),
                ("Hatch", CockpitSurface.PodR, 0.50f, 0.68f, 0.03f, 0.28f),
                ("Slot", CockpitSurface.Slot, -0.20f, 0.20f, 0.32f, 0.70f),   // 0.32: clear of the settings hatch bracket (z -0.115)
            };
            CollectionAssert.AreEquivalent(want.Select(w => w.id), CockpitLayout.Zones.Select(z => z.Id), "zone ids");
            foreach (var w in want)
            {
                PanelZone z = CockpitLayout.Zone(w.id);
                Assert.AreEqual(w.s, z.Surface, w.id + " surface");
                Assert.AreEqual(w.u0, z.U0, 1e-4f, w.id + " u0");
                Assert.AreEqual(w.u1, z.U1, 1e-4f, w.id + " u1");
                Assert.AreEqual(w.v0, z.V0, 1e-4f, w.id + " v0");
                Assert.AreEqual(w.v1, z.V1, 1e-4f, w.id + " v1");
                Assert.IsNotEmpty(z.Title, w.id + " title");
            }
        }

        [Test]
        public void EveryControl_HasALabel_APurpose_AndNamedPositions()
        {
            foreach (PanelZone z in CockpitLayout.Zones)
            foreach (PanelControl c in z.Controls)
            {
                string at = z.Id + "/" + c.Id;
                Assert.IsFalse(string.IsNullOrWhiteSpace(c.Label), at + ": a label");
                Assert.IsFalse(string.IsNullOrWhiteSpace(c.Purpose), at + ": a purpose");
                Assert.IsNotNull(c.Positions, at + ": positions (empty for a one-state part)");
                if (SwitchLike.Contains(c.Kit))
                    Assert.GreaterOrEqual(c.Positions.Length, 2, at + ": every position named");
                foreach (string p in c.Positions)
                    Assert.IsFalse(string.IsNullOrWhiteSpace(p), at + ": a named position");
            }
        }

        [Test]
        public void Ids_AreTheLabelUpperCased_UniqueInTheirZone()
        {
            foreach (PanelZone z in CockpitLayout.Zones)
            {
                foreach (PanelControl c in z.Controls)
                    Assert.AreEqual(CockpitLayout.IdFor(c.Label), c.Id, z.Id + ": " + c.Label);
                var ids = z.Controls.Select(c => c.Id).ToArray();
                CollectionAssert.AllItemsAreUnique(ids, z.Id + " ids");
            }
            Assert.AreEqual("WHITE_RED", CockpitLayout.IdFor("WHITE / RED"));
            Assert.AreEqual("CUTOFF_IDLE_L", CockpitLayout.IdFor("CUTOFF / IDLE L"));
        }

        [Test]
        public void ControlCounts_AreTheDesigns()
        {
            var want = new Dictionary<string, int>
            {
                { "Legs", 11 }, { "Power", 10 }, { "Avionics", 7 }, { "Caution", 15 }, { "Master", 4 },
                { "EndL", 0 }, { "EndR", 0 }, { "Comms", 7 }, { "Lights", 4 }, { "Breakers", 17 },
                { "Armament", 6 }, { "Environment", 5 }, { "Hatch", 3 }, { "Slot", 4 },
            };
            foreach (var kv in want)
                Assert.AreEqual(kv.Value, CockpitLayout.Zone(kv.Key).Controls.Count, kv.Key);
            Assert.AreEqual(16, CockpitLayout.Zone("Breakers").Controls.Count(c => c.Kit == KitKind.Breaker), "breakers");
            Assert.IsTrue(CockpitLayout.Zone("Caution").Controls.All(c => c.Kit == KitKind.Legend), "caution legends");
        }

        [Test]
        public void Working_IsOnlyBattCabinWhiteRedDome()
        {
            var working = CockpitLayout.Zones
                .SelectMany(z => z.Controls.Where(c => c.Working).Select(c => z.Id + "/" + c.Id)).ToArray();
            CollectionAssert.AreEquivalent(new[] { "Power/BATT", "Lights/CABIN", "Lights/WHITE_RED", "Slot/DOME" }, working);
        }

        [Test]
        public void TheWorkingControls_AreTheirKitParts()
        {
            Assert.AreEqual(KitKind.Guarded, Control("Power", "BATT").Kit, "BATT under a red flip cover");
            Assert.AreEqual(KitKind.Rotary, Control("Lights", "CABIN").Kit, "CABIN a dimmer knob");
            Assert.AreEqual("OFF", Control("Lights", "CABIN").Positions[0], "CABIN's OFF click at the left end");
            Assert.AreEqual(6, Control("Lights", "CABIN").Positions.Length, "OFF and five levels");
            Assert.AreEqual(KitKind.Toggle, Control("Lights", "WHITE_RED").Kit, "WHITE / RED a toggle");
            Assert.AreEqual(KitKind.Dome, Control("Slot", "DOME").Kit, "a caged dome lamp");
        }

        [Test]
        public void Zones_InsideTheirSurface_NoTwoOverlap()
        {
            foreach (PanelZone z in CockpitLayout.Zones)
            {
                Assert.Less(z.U0, z.U1, z.Id + " u");
                Assert.Less(z.V0, z.V1, z.Id + " v");
                (float u0, float u1, float v0, float v1) = Bounds(z.Surface);
                Assert.GreaterOrEqual(z.U0, u0, z.Id + " u0 on its surface");
                Assert.LessOrEqual(z.U1, u1, z.Id + " u1 on its surface");
                Assert.GreaterOrEqual(z.V0, v0, z.Id + " v0 on its surface");
                Assert.LessOrEqual(z.V1, v1, z.Id + " v1 on its surface");
            }
            var zones = CockpitLayout.Zones.ToArray();
            for (int i = 0; i < zones.Length; i++)
            for (int j = i + 1; j < zones.Length; j++)
            {
                PanelZone a = zones[i], b = zones[j];
                if (a.Surface != b.Surface) continue;
                bool apart = a.U1 <= b.U0 || b.U1 <= a.U0 || a.V1 <= b.V0 || b.V1 <= a.V0;
                Assert.IsTrue(apart, a.Id + " overlaps " + b.Id);
            }
        }

        [Test]
        public void Frames_AreOrthonormal_AndFaceTheSeat()
        {
            foreach (CockpitSurface s in System.Enum.GetValues(typeof(CockpitSurface)))
            {
                SurfaceFrame f = CockpitLayout.Frame(s);
                Assert.AreEqual(1f, f.U.magnitude, 1e-4f, s + " |U|");
                Assert.AreEqual(1f, f.V.magnitude, 1e-4f, s + " |V|");
                Assert.AreEqual(1f, f.N.magnitude, 1e-4f, s + " |N|");
                Assert.AreEqual(0f, Vector3.Dot(f.U, f.V), 1e-4f, s + " U.V");
                Assert.AreEqual(0f, Vector3.Dot(f.U, f.N), 1e-4f, s + " U.N");
                Assert.AreEqual(0f, Vector3.Dot(f.V, f.N), 1e-4f, s + " V.N");
                Assert.Greater(Vector3.Dot(f.N, Eye - f.Origin), 0f, s + ": N out toward the seat");
                Assert.AreEqual(f.Origin + f.U * 0.1f + f.V * 0.2f, f.At(0.1f, 0.2f), s + " At");
                Assert.AreEqual(1f, Vector3.Dot(f.Facing * Vector3.up, f.N), 1e-4f, s + ": a part's +Y out");
            }
            // Text reads upright from the seat: on the pods and the slot the near edge is up (-V); on the pillar, the
            // visor and the dash the far (top) edge (+V).
            foreach (CockpitSurface s in new[] { CockpitSurface.PodL, CockpitSurface.PodR, CockpitSurface.Slot })
                Assert.AreEqual(1f, Vector3.Dot(CockpitLayout.Frame(s).Facing * Vector3.forward, -CockpitLayout.Frame(s).V), 1e-4f, s + " text up");
            foreach (CockpitSurface s in new[] { CockpitSurface.Pillar, CockpitSurface.Visor, CockpitSurface.Dash })
                Assert.AreEqual(1f, Vector3.Dot(CockpitLayout.Frame(s).Facing * Vector3.forward, CockpitLayout.Frame(s).V), 1e-4f, s + " text up");
            // The surfaces' far edges land where the shell puts them.
            AssertNear(new Vector3(0f, 3.32f, 0.2815f), CockpitLayout.Frame(CockpitSurface.Visor).Origin, "visor bottom edge");
            AssertNear(new Vector3(0f, 3.48f, 0.20f), CockpitLayout.Frame(CockpitSurface.Visor).At(0f, 0.1796f), "visor top edge");
            AssertNear(new Vector3(0f, 2.95f, 0.30f), CockpitLayout.Frame(CockpitSurface.Dash).At(0f, 0.1879f), "dash sill");
            AssertNear(new Vector3(-0.475f, 3.45f, 0.20f), CockpitLayout.Frame(CockpitSurface.PodL).At(0f, 0.3132f), "left pod wall");
            AssertNear(new Vector3(0.475f, 3.45f, -0.50f), CockpitLayout.Frame(CockpitSurface.PodR).At(0.70f, 0.3132f), "right pod rear");
            AssertNear(new Vector3(0f, 3.60f, -0.50f), CockpitLayout.Frame(CockpitSurface.Slot).At(0f, 0.70f), "slot rear");
        }

        [Test]
        public void Visor_FacesTheEye_AboveTheWindscreenLine()
        {
            SurfaceFrame f = CockpitLayout.Frame(CockpitSurface.Visor);
            Vector3 mid = f.At(0f, 0.09f);
            Assert.Less(Vector3.Angle(f.N, Eye - mid), 6f, "angled to look at the eye (design 3)");
            // The windscreen's top (y 3.30 at z 0.65) seen from the eye: the visor's bottom edge stays over that line.
            float sight = Eye.y + (3.30f - Eye.y) / (0.65f - Eye.z) * (f.Origin.z - Eye.z);
            Assert.Greater(f.Origin.y, sight + 0.04f, "4 cm or more over the windscreen sight line");
        }

        // Every zone lies on its shell piece: its corners (1.5 cm in, off the bevels) and centre each sit within 1.5 mm
        // of a triangle of that piece facing the same way (within 1 deg). The layout's frames and the shell's
        // generator (blender/shell/build_shell.py) are set apart; this keeps them together.
        [Test]
        public void Zones_LieOnTheShell()
        {
            var shell = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Models/Cockpit/CockpitShell.fbx");
            Assert.IsNotNull(shell, "CockpitShell.fbx");
            var pieceOf = new Dictionary<CockpitSurface, string>
            {
                { CockpitSurface.Visor, "Overhead" }, { CockpitSurface.Dash, "FrontPanel" }, { CockpitSurface.PodL, "Overhead" },
                { CockpitSurface.PodR, "Overhead" }, { CockpitSurface.Pillar, "Footwell" }, { CockpitSurface.Slot, "Body" },
            };
            foreach (PanelZone z in CockpitLayout.Zones)
            {
                SurfaceFrame f = CockpitLayout.Frame(z.Surface);
                MeshFilter mf = shell.GetComponentsInChildren<MeshFilter>().Single(m => m.name == pieceOf[z.Surface]);
                Vector3[] v = mf.sharedMesh.vertices;
                int[] t = mf.sharedMesh.triangles;
                Matrix4x4 w = mf.transform.localToWorldMatrix;
                const float In = 0.015f;
                var points = new[]
                {
                    f.At(z.U0 + In, z.V0 + In), f.At(z.U1 - In, z.V0 + In), f.At(z.U0 + In, z.V1 - In), f.At(z.U1 - In, z.V1 - In),
                    f.At((z.U0 + z.U1) / 2f, (z.V0 + z.V1) / 2f),
                };
                foreach (Vector3 p in points)
                {
                    bool on = false;
                    for (int i = 0; i < t.Length && !on; i += 3)
                    {
                        Vector3 a = w.MultiplyPoint3x4(v[t[i]]), b = w.MultiplyPoint3x4(v[t[i + 1]]), c = w.MultiplyPoint3x4(v[t[i + 2]]);
                        Vector3 n = Vector3.Cross(b - a, c - a);
                        if (n.sqrMagnitude < 1e-12f) continue;
                        n.Normalize();
                        if (Vector3.Dot(n, f.N) < Mathf.Cos(Mathf.Deg2Rad)) continue;
                        float d = Vector3.Dot(p - a, n);
                        if (Mathf.Abs(d) > 0.0015f) continue;
                        on = InTriangle(p - n * d, a, b, c, n);
                    }
                    Assert.IsTrue(on, z.Id + ": " + p.ToString("F3") + " not on a " + pieceOf[z.Surface] + " face facing " + f.N.ToString("F2"));
                }
            }
        }

        static bool InTriangle(Vector3 p, Vector3 a, Vector3 b, Vector3 c, Vector3 n) =>
            Vector3.Dot(Vector3.Cross(b - a, p - a), n) >= -1e-7f && Vector3.Dot(Vector3.Cross(c - b, p - b), n) >= -1e-7f &&
            Vector3.Dot(Vector3.Cross(a - c, p - c), n) >= -1e-7f;

        [Test]
        public void Twins_LListedBeforeR()
        {
            int pairs = 0;
            foreach (PanelZone z in CockpitLayout.Zones)
            {
                var list = z.Controls.ToList();
                foreach (PanelControl l in list)
                {
                    string twin = RightTwin(l.Label);
                    if (twin == null) continue;
                    int li = list.IndexOf(l);
                    int ri = list.FindIndex(c => c.Label == twin);
                    if (ri < 0) continue;
                    pairs++;
                    Assert.AreEqual(l.Row, list[ri].Row, z.Id + ": " + l.Label + " and its twin share a row");
                    Assert.Less(li, ri, z.Id + ": " + l.Label + " listed before " + twin);
                }
            }
            Assert.AreEqual(7, pairs, "STARTER, DRIVE, CUTOFF / IDLE, DRIVE OFF on LEGS; GEN, GEN OFF on POWER; GEN breakers");
        }

        [Test]
        public void Rows_SwitchesAboveGaugesAndLights()
        {
            foreach (string id in new[] { "Power", "Avionics", "Comms", "Armament", "Environment" })
            foreach (PanelControl c in CockpitLayout.Zone(id).Controls)
            {
                bool shows = c.Kit == KitKind.Gauge || c.Kit == KitKind.Legend || c.Kit == KitKind.Counter
                             || c.Kit == KitKind.Attitude;
                if (SwitchLike.Contains(c.Kit)) Assert.AreEqual(0, c.Row, id + "/" + c.Id + ": switches on the top row");
                if (shows) Assert.AreEqual(1, c.Row, id + "/" + c.Id + ": gauges and lights below");
            }
        }

        static PanelControl Control(string zone, string id) =>
            CockpitLayout.Zone(zone).Controls.Single(c => c.Id == id);

        // "GEN L" -> "GEN R"; "L DRIVE OFF" -> "R DRIVE OFF"; null when the label names no left side.
        static string RightTwin(string label)
        {
            if (label.EndsWith(" L")) return label.Substring(0, label.Length - 2) + " R";
            if (label.StartsWith("L ")) return "R " + label.Substring(2);
            return null;
        }

        static (float, float, float, float) Bounds(CockpitSurface s)
        {
            switch (s)
            {
                case CockpitSurface.Visor: return (-0.475f, 0.475f, 0f, 0.1796f);
                case CockpitSurface.Dash: return (-0.475f, 0.475f, 0f, 0.1879f);
                case CockpitSurface.PodL:
                case CockpitSurface.PodR: return (0f, 0.70f, 0f, 0.3132f);
                case CockpitSurface.Pillar: return (-0.06f, 0.06f, 0.0f, 0.45f);   // the face from its foot to under the dash's overhang (look gate 2: the plates fold clear, OverheadPanelsTests.Legs_ClearOfTheSticksFold)
                default: return (-0.20f, 0.20f, 0f, 0.70f);
            }
        }

        static void AssertNear(Vector3 want, Vector3 got, string what) =>
            Assert.Less(Vector3.Distance(want, got), 0.002f, what + ": " + got.ToString("F3"));

        [Test]
        public void EveryToggle3_HasAStart()
        {
            // Cockpit finish plan, Task 7: every three-way switch starts somewhere on purpose (the index into its
            // Positions: 0 the printed bottom, Down; 1 the middle; 2 the top, Up).
            var expected = new Dictionary<string, string> { ["FAN"] = "OFF", ["SHUTTER"] = "AUTO", ["ANN_LT"] = "BRT" };
            var all = CockpitLayout.Zones.SelectMany(z => z.Controls).Where(c => c.Kit == KitKind.Toggle3).ToArray();
            Assert.IsNotEmpty(all, "three-way switches");
            foreach (PanelControl c in all)
            {
                Assert.That(c.Start >= 0 && c.Start < c.Positions.Length, $"{c.Id} has a start ({c.Start})");
                if (expected.TryGetValue(c.Id, out string at)) Assert.AreEqual(at, c.Positions[c.Start], c.Id + " starts at " + at);
            }
            Assert.That(expected.Keys.All(k => all.Any(c => c.Id == k)), "FAN, SHUTTER and ANN LT are three-way switches");
        }
    }
}
