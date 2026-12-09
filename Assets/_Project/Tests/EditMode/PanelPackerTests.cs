using System.Collections.Generic;
using System.Linq;
using System.Text;
using IronLiturgy.Core;
using IronLiturgy.Mech;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The shared panel type (overhead panels plan, Task 2; owner's aircraft-style ruling 2026-12-08): each framed
    /// zone's controls packed into slots, rows top to bottom as read from the seat, left to right as listed, a label
    /// band above each labelled part (taller for a two-line label), the whole inside the zone less its margin; each
    /// L / R pair printed as L and R over its parts; and no two printed labels touching (Review Focus 5). Look gate 1
    /// (owner, 2026-12-08): related controls boxed with their title set into the box's top line (each pair is a box of
    /// its own), a rule between rows where the layout asks, the zone's title set into a line along the foot.
    /// </summary>
    public class PanelPackerTests
    {
        const float Eps = 1e-5f;

        static IEnumerable<string> FramedZones() =>
            CockpitLayout.Zones.Where(PanelPacker.IsFramed).Select(z => z.Id);

        // A slot in reading coordinates from the seat: x to the reader's right, y up the text, from the zone's centre.
        struct Box
        {
            public PanelSlot Slot;
            public float X, Y, W, H, Band;
            public float Left => X - W / 2f;
            public float Right => X + W / 2f;
            public float Bottom => Y - H / 2f;
            public float Top => Y + H / 2f + Band;   // the label band sits above the part
        }

        static Box[] Boxes(PanelZone z)
        {
            SurfaceFrame f = CockpitLayout.Frame(z.Surface);
            Vector3 right = f.Facing * Vector3.right, up = f.Facing * Vector3.forward;
            float cu = (z.U0 + z.U1) / 2f, cv = (z.V0 + z.V1) / 2f;
            return PanelPacker.Pack(z).Select(s =>
            {
                Vector3 d = f.U * (s.U - cu) + f.V * (s.V - cv);
                Vector2 fp = PanelPacker.Footprint(s.Control);   // its own size where it has one (RADIO, ALARM)
                return new Box
                {
                    Slot = s, X = Vector3.Dot(d, right), Y = Vector3.Dot(d, up), W = fp.x, H = fp.y,
                    Band = PanelPacker.HasLabel(s.Control.Kit) ? PanelPacker.Band(z, s.Control.Row) : 0f,
                };
            }).ToArray();
        }

        [Test]
        public void FramedZones_AreThePanels_NotTheSculptedEndsOrTheSlot()
        {
            CollectionAssert.AreEquivalent(
                new[] { "Legs", "Power", "Avionics", "Caution", "Master", "Comms", "Lights", "Breakers", "Armament", "Environment", "Hatch" },
                FramedZones().ToArray());
        }

        [Test]
        public void EveryFramedZone_PacksEachControlOnce()
        {
            foreach (PanelZone z in CockpitLayout.Zones.Where(PanelPacker.IsFramed))
                CollectionAssert.AreEqual(z.Controls.ToArray(), PanelPacker.Pack(z).Select(s => s.Control).ToArray(), z.Id);
        }

        [Test]
        public void Footprints_AreTheMeasuredKitBases()
        {
            Assert.AreEqual(new Vector2(0.030f, 0.040f), PanelPacker.Footprint(KitKind.Toggle));
            Assert.AreEqual(new Vector2(0.030f, 0.046f), PanelPacker.Footprint(KitKind.Guarded));
            Assert.AreEqual(new Vector2(0.044f, 0.046f), PanelPacker.Footprint(KitKind.Rotary));
            Assert.AreEqual(new Vector2(0.046f, 0.052f), PanelPacker.Footprint(KitKind.Gauge));
            Assert.AreEqual(new Vector2(0.026f, 0.018f), PanelPacker.Footprint(KitKind.Legend));
            Assert.AreEqual(new Vector2(0.026f, 0.018f), PanelPacker.Footprint(KitKind.LegendButton));
            Assert.AreEqual(new Vector2(0.018f, 0.018f), PanelPacker.Footprint(KitKind.Breaker));
        }

        [Test]
        public void Band_OneLine_TwoLines_OrNone()
        {
            Assert.AreEqual(PanelPacker.LabelBand, PanelPacker.Band(CockpitLayout.Zone("Power"), 0), 1e-6f, "POWER's switches: one line");
            Assert.AreEqual(PanelPacker.LabelBand + PanelPacker.LineHeight, PanelPacker.Band(CockpitLayout.Zone("Environment"), 0), 1e-6f,
                "COOLANT / PUMP and WINDOW / HEAT stack: two lines");
            Assert.AreEqual(0f, PanelPacker.Band(CockpitLayout.Zone("Caution"), 0), 1e-6f, "legend lights print on their faces");
        }

        [TestCaseSource(nameof(FramedZones))]
        public void GroupTitles_ClearOfWhatsAbove(string id)
        {
            // Look gate 2 (owner): LEGS' DRIVE and START titles sat on the line of the box above (boxed rows stacked
            // 1.5 mm apart). A title, set into its box's top line, clears the box and the parts above it by 1 mm.
            PanelZone z = CockpitLayout.Zone(id);
            PanelSlot[] slots = PanelPacker.Pack(z);
            PanelGroup[] groups = PanelPacker.Groups(z, slots);
            foreach (PanelGroup g in groups)
            {
                float titleTop = g.Box.yMax + PanelPacker.GroupCap / 2f;
                foreach (PanelGroup h in groups)
                {
                    if (h.Box.yMin <= g.Box.yMax || h.Box.xMax <= g.Box.xMin || h.Box.xMin >= g.Box.xMax) continue;
                    Assert.GreaterOrEqual(h.Box.yMin, titleTop + 0.001f - 1e-5f, $"{id}: {g.Title}'s title on {h.Title}'s box");
                }
                foreach (PanelSlot s in slots)
                {
                    if (s.Control.Row >= g.Members[0].Control.Row) continue;
                    Vector2 at = PanelPacker.Reading(z, s), fp = PanelPacker.Footprint(s.Control);
                    if (at.x + fp.x / 2f <= g.Box.xMin || at.x - fp.x / 2f >= g.Box.xMax) continue;
                    Assert.GreaterOrEqual(at.y - fp.y / 2f, titleTop + 0.001f - 1e-5f, $"{id}: {g.Title}'s title on {s.Control.Id}");
                }
            }
        }

        [TestCaseSource(nameof(FramedZones))]
        public void EveryZone_FitsItsRect(string id)
        {
            PanelZone z = CockpitLayout.Zone(id);
            float halfW = (z.U1 - z.U0) / 2f - PanelPacker.Margin, halfH = (z.V1 - z.V0) / 2f - PanelPacker.Margin;
            var over = new StringBuilder();
            foreach (Box b in Boxes(z))
            {
                float dx = Mathf.Max(-halfW - b.Left, b.Right - halfW), dy = Mathf.Max(-halfH - b.Bottom, b.Top - halfH);
                if (dx > Eps || dy > Eps)
                    over.Append($"{b.Slot.Control.Id}: {dx * 1000f:F1} mm over across, {dy * 1000f:F1} mm over up/down; ");
            }
            Assert.IsEmpty(over.ToString(), $"{id} ({(z.U1 - z.U0) * 1000f:F0} x {(z.V1 - z.V0) * 1000f:F0} mm)");
        }

        [TestCaseSource(nameof(FramedZones))]
        public void NoTwoSlotsOverlap(string id)
        {
            Box[] b = Boxes(CockpitLayout.Zone(id));
            for (int i = 0; i < b.Length; i++)
            for (int j = i + 1; j < b.Length; j++)
            {
                bool apart = b[i].Right <= b[j].Left + Eps || b[j].Right <= b[i].Left + Eps ||
                             b[i].Top <= b[j].Bottom + Eps || b[j].Top <= b[i].Bottom + Eps;
                Assert.IsTrue(apart, $"{id}: {b[i].Slot.Control.Id} overlaps {b[j].Slot.Control.Id}");
            }
        }

        [TestCaseSource(nameof(FramedZones))]
        public void Rows_TopToBottom_LeftToRightAsListed(string id)
        {
            PanelZone z = CockpitLayout.Zone(id);
            Box[] b = Boxes(z);
            for (int i = 0; i < b.Length; i++)
            for (int j = i + 1; j < b.Length; j++)
            {
                PanelControl ci = b[i].Slot.Control, cj = b[j].Slot.Control;
                if (ci.Row == cj.Row)
                {
                    Assert.AreEqual(b[i].Y + b[i].H / 2f, b[j].Y + b[j].H / 2f, 1e-4f,
                        $"{id}: {ci.Id} and {cj.Id} share a row: tops in line, so their labels read as one line");
                    bool listedFirst = z.Controls.ToList().IndexOf(ci) < z.Controls.ToList().IndexOf(cj);
                    Assert.AreEqual(listedFirst, b[i].X < b[j].X, $"{id}: {ci.Id} / {cj.Id} left to right as listed");
                }
                else
                {
                    Box upper = ci.Row < cj.Row ? b[i] : b[j], lower = ci.Row < cj.Row ? b[j] : b[i];
                    Assert.Greater(upper.Bottom, lower.Top - Eps,
                        $"{id}: row {upper.Slot.Control.Row} ({upper.Slot.Control.Id}) above row {lower.Slot.Control.Row} ({lower.Slot.Control.Id})");
                }
            }
        }

        [TestCaseSource(nameof(FramedZones))]
        public void Rows_CentredOnThePanel(string id)
        {
            foreach (IGrouping<int, Box> row in Boxes(CockpitLayout.Zone(id)).GroupBy(b => b.Slot.Control.Row))
                Assert.AreEqual(0f, (row.Min(b => b.Left) + row.Max(b => b.Right)) / 2f, 1e-4f, $"{id} row {row.Key}");
        }

        [Test]
        public void Pairs_PrintLAndRAtTheirParts_TheTitleBetween()
        {
            string Titles(string id)
            {
                PanelZone z = CockpitLayout.Zone(id);
                return string.Join(",", PanelPacker.Pairs(z, PanelPacker.Pack(z)).Select(p => p.Title));
            }
            Assert.AreEqual("CUTOFF,DRIVE,START", Titles("Legs"));
            Assert.AreEqual("GEN", Titles("Power"));
            Assert.AreEqual("GEN", Titles("Breakers"), "the GEN L / GEN R breakers print as a pair too");
            Assert.AreEqual("", Titles("Caution"), "legend twins print on their faces: no pair line");

            PanelZone power = CockpitLayout.Zone("Power");
            PanelControl genL = power.Controls.First(c => c.Id == "GEN_L"), genR = power.Controls.First(c => c.Id == "GEN_R");
            Assert.AreEqual("L", PanelPacker.Printed(power, genL));
            Assert.AreEqual("R", PanelPacker.Printed(power, genR));
            Assert.AreEqual("MASTER KEY", PanelPacker.Printed(power, power.Controls.First(c => c.Id == "MASTER_KEY")));
        }

        [Test]
        public void Groups_PowerHasBatteryAndGen()
        {
            PanelZone z = CockpitLayout.Zone("Power");
            string got = string.Join(" | ", PanelPacker.Groups(z, PanelPacker.Pack(z))
                .Select(g => g.Title + ": " + string.Join(" ", g.Members.Select(m => m.Control.Id))));
            Assert.AreEqual("BATTERY: MASTER_KEY BATT | GEN: GEN_L GEN_R", got);
            Assert.AreEqual("CUTOFF,DRIVE,START", string.Join(",", PanelPacker.Groups(CockpitLayout.Zone("Legs"),
                PanelPacker.Pack(CockpitLayout.Zone("Legs"))).Select(g => g.Title)), "each pair is a box of its own");
        }

        [TestCaseSource(nameof(FramedZones))]
        public void Groups_HoldTheirMembers_InOneRow_ApartAndOnTheZone(string id)
        {
            PanelZone z = CockpitLayout.Zone(id);
            Box[] boxes = Boxes(z);
            PanelGroup[] groups = PanelPacker.Groups(z, boxes.Select(b => b.Slot).ToArray());
            float halfW = (z.U1 - z.U0) / 2f, halfH = (z.V1 - z.V0) / 2f;
            var bad = new StringBuilder();
            for (int i = 0; i < groups.Length; i++)
            {
                PanelGroup g = groups[i];
                Rect r = g.Box;
                if (g.Members.Select(m => m.Control.Row).Distinct().Count() != 1) bad.Append($"{g.Title} spans rows; ");
                foreach (PanelSlot m in g.Members)
                {
                    Box b = boxes.First(x => x.Slot.Control == m.Control);
                    if (b.Left < r.xMin + PanelPacker.BoxPad - Eps || b.Right > r.xMax - PanelPacker.BoxPad + Eps
                        || b.Bottom < r.yMin + Eps || b.Top > r.yMax - Eps)
                        bad.Append($"{g.Title}: {m.Control.Id} not inside its box; ");
                }
                if (r.xMin < -halfW - Eps || r.xMax > halfW + Eps || r.yMin < -halfH - Eps || r.yMax + PanelPacker.GroupCap / 2f > halfH + Eps)
                    bad.Append($"{g.Title} off the zone ({r.xMin * 1000f:F1}..{r.xMax * 1000f:F1} x {r.yMin * 1000f:F1}..{r.yMax * 1000f:F1} mm); ");
                for (int j = i + 1; j < groups.Length; j++)
                    if (r.Overlaps(groups[j].Box)) bad.Append($"{g.Title} overlaps {groups[j].Title}; ");
            }
            Assert.IsEmpty(bad.ToString(), id);
        }

        [Test]
        public void Rules_PowerBetweenItsRows_BelowItsBoxes()
        {
            PanelZone z = CockpitLayout.Zone("Power");
            Box[] boxes = Boxes(z);
            PanelSlot[] slots = boxes.Select(b => b.Slot).ToArray();
            float[] rules = PanelPacker.Rules(z, slots);
            Assert.AreEqual(1, rules.Length);
            Assert.Less(rules[0], boxes.Where(b => b.Slot.Control.Row == 0).Min(b => b.Bottom));
            Assert.Greater(rules[0], boxes.Where(b => b.Slot.Control.Row == 1).Max(b => b.Top));
            foreach (PanelGroup g in PanelPacker.Groups(z, slots)) Assert.Greater(g.Box.yMin, rules[0], g.Title);
            Assert.IsEmpty(PanelPacker.Rules(CockpitLayout.Zone("Breakers"), PanelPacker.Pack(CockpitLayout.Zone("Breakers"))),
                "only where the layout asks");
        }

        [TestCaseSource(nameof(FramedZones))]
        public void FootLine_BelowEverything_OnTheZone(string id)
        {
            PanelZone z = CockpitLayout.Zone(id);
            Box[] boxes = Boxes(z);
            float y = PanelPacker.FootLine(z, boxes.Select(b => b.Slot).ToArray());
            Assert.Less(y + PanelPacker.GroupCap / 2f, boxes.Min(b => b.Bottom) + Eps, "under the parts");
            Assert.GreaterOrEqual(y - PanelPacker.GroupCap / 2f, -(z.V1 - z.V0) / 2f - Eps, "on the zone");
        }

        [Test]
        public void Emphasis_MasterKeyReversed_ApuStartStriped_PowerTitled()
        {
            PanelZone z = CockpitLayout.Zone("Power");
            Assert.AreEqual("ELECTRICAL POWER", z.Title);
            Assert.AreEqual(Emphasis.Reversed, z.Controls.First(c => c.Id == "MASTER_KEY").Emphasis);
            Assert.AreEqual(Emphasis.Hazard, z.Controls.First(c => c.Id == "APU").Emphasis);
            Assert.AreEqual(2, CockpitLayout.Zones.SelectMany(q => q.Controls).Count(c => c.Emphasis != Emphasis.None), "only those two so far");
        }

        // Review Focus 5: printed labels (each line centred on its part; a pair's L and R on their parts) never touch
        // in a row, 1 mm clear, and stay on the panel. A label may be wider than its part. A group's title fits its
        // box's top line, 2 mm clear of each corner.
        [Test]
        public void Labels_FitTheirSlots()
        {
            var font = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/ControlKit/Kit_Toggle.prefab")
                .GetComponentInChildren<TMP_Text>(true).font;
            var go = new GameObject("LabelMeasure");
            try
            {
                var tmp = go.AddComponent<TextMeshPro>();
                tmp.font = font;
                tmp.textWrappingMode = TextWrappingModes.NoWrap;
                float size = PanelMount.LabelFontSize(font);
                tmp.fontSize = size;
                tmp.text = "H";
                tmp.ForceMeshUpdate();
                TMP_CharacterInfo h = tmp.textInfo.characterInfo[0];
                Assert.AreEqual(PanelPacker.LabelCap, h.topLeft.y - h.baseLine, 0.0002f, "the font size gives the cap height");

                // TMP rounds preferred sizes to 0.01 units: measure 1000x up and scale back.
                tmp.fontSize = size * 1000f;
                float Width(string s) => s.Split('\n').Max(line => tmp.GetPreferredValues(line).x) / 1000f;

                var bad = new StringBuilder();
                foreach (PanelZone z in CockpitLayout.Zones.Where(PanelPacker.IsFramed))
                {
                    Box[] boxes = Boxes(z);
                    PanelSlot[] slots = boxes.Select(b => b.Slot).ToArray();
                    float halfW = (z.U1 - z.U0) / 2f - PanelPacker.Margin;
                    var items = new List<(int row, float x, float w, string text)>();
                    foreach (Box b in boxes.Where(b => PanelPacker.HasLabel(b.Slot.Control.Kit)))
                    {
                        string t = PanelPacker.Printed(z, b.Slot.Control);
                        items.Add((b.Slot.Control.Row, b.X, Width(t), t));
                    }
                    foreach (PanelGroup g in PanelPacker.Groups(z, slots))
                        if (Width(g.Title) * PanelPacker.GroupCap / PanelPacker.LabelCap + 0.004f > g.Box.width + Eps)
                            bad.Append($"{z.Id}.{g.Title} too long for its box; ");
                    foreach (var row in items.GroupBy(i => i.row))
                    {
                        var sorted = row.OrderBy(i => i.x).ToList();
                        for (int i = 0; i < sorted.Count; i++)
                        {
                            var a = sorted[i];
                            if (a.x - a.w / 2f < -halfW - Eps || a.x + a.w / 2f > halfW + Eps)
                                bad.Append($"{z.Id}.{a.text.Replace('\n', ' ')} off the panel; ");
                            if (i + 1 < sorted.Count)
                            {
                                var b = sorted[i + 1];
                                float clear = (b.x - b.w / 2f) - (a.x + a.w / 2f);
                                if (clear < 0.001f - Eps)
                                    bad.Append($"{z.Id}: {a.text.Replace('\n', ' ')} / {b.text.Replace('\n', ' ')} {clear * 1000f:F1} mm clear; ");
                            }
                        }
                    }
                }
                Assert.IsEmpty(bad.ToString());
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Legs_LeftLegLeftOfRight()
        {
            foreach (PanelZone z in CockpitLayout.Zones.Where(PanelPacker.IsFramed))
            {
                Box[] b = Boxes(z);
                foreach (Box l in b)
                {
                    string[] tokens = l.Slot.Control.Id.Split('_');
                    int at = System.Array.IndexOf(tokens, "L");
                    if (at < 0) continue;
                    tokens[at] = "R";
                    string twin = string.Join("_", tokens);
                    Box[] r = b.Where(x => x.Slot.Control.Id == twin).ToArray();
                    if (r.Length == 0) continue;
                    // Left as read from the seat: on the pillar and the visor that is smaller U, on the left pod larger.
                    Assert.Less(l.X, r[0].X, $"{z.Id}: {l.Slot.Control.Id} left of {twin} from the seat");
                }
            }
        }

        [Test]
        public void Breakers_FourRowsOfFour_KeyClipBelow()
        {
            PanelControl[] c = CockpitLayout.Zone("Breakers").Controls.ToArray();
            for (int i = 0; i < 16; i++) Assert.AreEqual(i / 4, c[i].Row, c[i].Id);
            Assert.AreEqual(4, c[16].Row, "KEY CLIP");
        }

        [Test]
        public void Printed_ShortFormsWhereTheyWontFit()
        {
            string P(string zone, string id) => CockpitLayout.Zone(zone).Controls.First(c => c.Id == id).Print;
            Assert.AreEqual("DOME", P("Lights", "WHITE_RED"), "WHITE and RED are its throws");
            Assert.AreEqual("MASTER\nARM", P("Armament", "MASTER_ARM"));
            Assert.AreEqual("COOLANT\nPUMP", P("Environment", "COOLANT_PUMP"));
            Assert.AreEqual("CLNT", P("Breakers", "COOLANT"));
            Assert.AreEqual("GEN L", P("Power", "GEN_L"), "unset: the label");
            Assert.AreEqual(KitKind.LegendButton, CockpitLayout.Zone("Master").Controls.First(c => c.Id == "MASTER_CAUTION").Kit,
                "MASTER CAUTION is a lit window you press, its text on its face");
        }
    }
}
