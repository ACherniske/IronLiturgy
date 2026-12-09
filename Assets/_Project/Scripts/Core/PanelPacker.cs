using System.Collections.Generic;
using UnityEngine;

namespace IronLiturgy.Core
{
    /// <summary>One control's place on its panel: the centre of its footprint on the zone's surface, in metres.</summary>
    public readonly struct PanelSlot
    {
        public readonly PanelControl Control;
        public readonly float U, V;
        /// <summary>The footprint's width across the panel as read from the seat.</summary>
        public readonly float Width;

        public PanelSlot(PanelControl control, float u, float v, float width)
        {
            Control = control;
            U = u;
            V = v;
            Width = width;
        }
    }

    /// <summary>An L / R pair: L printed over the left part, R over the right; the title on its group box (<see cref="PanelPacker.Groups"/>).</summary>
    public readonly struct PanelPair
    {
        public readonly PanelSlot L, R;
        public readonly string Title;

        public PanelPair(PanelSlot l, PanelSlot r, string title)
        {
            L = l;
            R = r;
            Title = title;
        }
    }

    /// <summary>A boxed group: its members, and the box in reading coordinates about the zone's centre (metres; x to
    /// the reader's right, y up the text), its title set into the top edge.</summary>
    public readonly struct PanelGroup
    {
        public readonly string Title;
        public readonly PanelSlot[] Members;
        public readonly Rect Box;

        public PanelGroup(string title, PanelSlot[] members, Rect box)
        {
            Title = title;
            Members = members;
            Box = box;
        }
    }

    /// <summary>
    /// Packs a zone's controls onto its framed panel (overhead panels plan, Task 2): rows top to bottom by
    /// <see cref="PanelControl.Row"/> as read from the seat, each row's parts left to right as listed at <see cref="Gap"/>
    /// apart, the row centred on the panel, a <see cref="LabelBand"/> above each labelled part, the rows' tops in one
    /// line and the whole block centred on the zone. "Up" and "right" are the surface's text directions
    /// (<see cref="SurfaceFrame.Facing"/>), so a pod packs the same way it reads.
    /// </summary>
    public static class PanelPacker
    {
        public const float Gap = 0.006f;
        public const float LabelBand = 0.010f;
        public const float Margin = 0.008f;
        /// <summary>The printed labels' cap height (owner's aircraft-style ruling 2026-12-08: 5 mm).</summary>
        public const float LabelCap = 0.005f;
        /// <summary>What a second line of a stacked label adds to the band.</summary>
        public const float LineHeight = 0.007f;
        /// <summary>Group titles and the zone's title along the foot: 4 mm caps (look gate 1).</summary>
        public const float GroupCap = 0.004f;
        /// <summary>A group box's clearance round its members' footprints.</summary>
        public const float BoxPad = 0.0025f;
        /// <summary>A group box's top line above its row's label band.</summary>
        public const float BoxAbove = 0.003f;

        /// <summary>The zone's title line below the lowest part.</summary>
        public const float FootGap = 0.005f;

        /// <summary>A slot's footprint centre in reading coordinates about the zone's centre.</summary>
        public static Vector2 Reading(PanelZone z, PanelSlot s)
        {
            Signs(z, out float su, out float sv);
            return new Vector2(su * (s.U - (z.U0 + z.U1) / 2f), sv * (s.V - (z.V0 + z.V1) / 2f));
        }

        /// <summary>
        /// The zone's boxed groups: each named <see cref="PanelControl.Group"/> in the order first listed, then each L / R
        /// pair not already in one. A box holds its members' footprints <see cref="BoxPad"/> clear (a guarded switch's
        /// state names, printed beside its cover, too), from just under its row to <see cref="BoxAbove"/> over the row's
        /// label band, where its title sits in the line.
        /// </summary>
        public static PanelGroup[] Groups(PanelZone z, PanelSlot[] slots)
        {
            var groups = new List<PanelGroup>();
            var named = new List<string>();
            foreach (PanelSlot s in slots)
                if (s.Control.Group != null && !named.Contains(s.Control.Group)) named.Add(s.Control.Group);
            foreach (string title in named)
                groups.Add(Group(z, slots, title, System.Array.FindAll(slots, s => s.Control.Group == title)));
            foreach (PanelPair p in Pairs(z, slots))
                if (p.L.Control.Group == null && p.R.Control.Group == null) groups.Add(Group(z, slots, p.Title, new[] { p.L, p.R }));
            return groups.ToArray();
        }

        static PanelGroup Group(PanelZone z, PanelSlot[] slots, string title, PanelSlot[] members)
        {
            int row = members[0].Control.Row;
            float x0 = float.MaxValue, x1 = float.MinValue;
            foreach (PanelSlot m in members)
            {
                float x = Reading(z, m).x, half = Footprint(m.Control).x / 2f;
                x0 = Mathf.Min(x0, x - half);
                x1 = Mathf.Max(x1, x + half + (m.Control.Kit == KitKind.Guarded ? GuardedStates : 0f));
            }
            RowSpan(z, slots, row, out float bottom, out float top);
            return new PanelGroup(title, members,
                Rect.MinMaxRect(x0 - BoxPad, bottom - Gap / 4f, x1 + BoxPad, top + Band(z, row) + BoxAbove));
        }

        // How far a guarded switch's state names reach past its footprint's right edge.
        const float GuardedStates = 0.0045f;

        /// <summary>Each rule the layout asks for (<see cref="PanelZone.RulesAfter"/>): reading y, half a gap under its row.</summary>
        public static float[] Rules(PanelZone z, PanelSlot[] slots)
        {
            var rules = new float[z.RulesAfter.Count];
            for (int i = 0; i < rules.Length; i++)
            {
                RowSpan(z, slots, z.RulesAfter[i], out float bottom, out _);
                rules[i] = bottom - Gap / 2f;
            }
            return rules;
        }

        /// <summary>The reading y of the line along the foot with the zone's title set into it.</summary>
        public static float FootLine(PanelZone z, PanelSlot[] slots)
        {
            float bottom = float.MaxValue;
            foreach (PanelSlot s in slots) bottom = Mathf.Min(bottom, Reading(z, s).y - Footprint(s.Control).y / 2f);
            return bottom - FootGap;
        }

        // A row's lowest footprint bottom and highest footprint top, reading y.
        static void RowSpan(PanelZone z, PanelSlot[] slots, int row, out float bottom, out float top)
        {
            bottom = float.MaxValue;
            top = float.MinValue;
            foreach (PanelSlot s in slots)
            {
                if (s.Control.Row != row) continue;
                float y = Reading(z, s).y, half = Footprint(s.Control).y / 2f;
                bottom = Mathf.Min(bottom, y - half);
                top = Mathf.Max(top, y + half);
            }
        }

        static void Signs(PanelZone z, out float su, out float sv)
        {
            SurfaceFrame f = CockpitLayout.Frame(z.Surface);
            su = Vector3.Dot(f.U, f.Facing * Vector3.right) >= 0f ? 1f : -1f;
            sv = Vector3.Dot(f.V, f.Facing * Vector3.forward) >= 0f ? 1f : -1f;
        }

        /// <summary>A control's footprint: its own size if it has one (a sculpted piece), else its kind's.</summary>
        public static Vector2 Footprint(PanelControl c) => c.Size ?? Footprint(c.Kit);

        /// <summary>A part's footprint on the panel: x across, y up the text, metres (the measured kit bases).</summary>
        public static Vector2 Footprint(KitKind k)
        {
            switch (k)
            {
                case KitKind.Toggle:
                case KitKind.Toggle3:
                case KitKind.Button: return new Vector2(0.030f, 0.040f);
                case KitKind.Guarded:
                case KitKind.LeverLock: return new Vector2(0.030f, 0.046f);
                case KitKind.Key:
                case KitKind.Rotary:
                case KitKind.RotarySpring:
                case KitKind.THandle: return new Vector2(0.044f, 0.046f);
                case KitKind.Gauge:
                case KitKind.Attitude: return new Vector2(0.046f, 0.052f);
                case KitKind.Legend:
                case KitKind.LegendButton: return new Vector2(0.026f, 0.018f);
                case KitKind.Breaker: return new Vector2(0.018f, 0.018f);
                case KitKind.Counter: return new Vector2(0.040f, 0.024f);
                case KitKind.HatchHandle: return new Vector2(0.060f, 0.180f);
                case KitKind.Dome: return new Vector2(0.100f, 0.100f);
                case KitKind.Chain: return new Vector2(0.020f, 0.040f);
                default: return new Vector2(0.030f, 0.030f);   // Sculpt: provisional until its piece is modelled
            }
        }

        /// <summary>Whether the panel prints a label above the part (a legend light carries its text on its face).</summary>
        public static bool HasLabel(KitKind k) =>
            k != KitKind.Legend && k != KitKind.LegendButton && k != KitKind.Sculpt && k != KitKind.Dome && k != KitKind.Chain;

        /// <summary>A row's label band: none if nothing in it prints a label, one line, or a line more for a stacked label.</summary>
        public static float Band(PanelZone z, int row)
        {
            int lines = 0;
            foreach (PanelControl c in z.Controls)
                if (c.Row == row && HasLabel(c.Kit)) lines = Mathf.Max(lines, c.Print.Split('\n').Length);
            return lines == 0 ? 0f : LabelBand + (lines - 1) * LineHeight;
        }

        /// <summary>What the panel prints above a part: "L" or "R" for one of a pair, otherwise its printed text.</summary>
        public static string Printed(PanelZone z, PanelControl c)
        {
            string side = Side(c);
            return side != null && Twin(z, c) != null ? side : c.Print;
        }

        /// <summary>The zone's L / R pairs among its labelled parts, each with its title (the printed text less L / R).</summary>
        public static PanelPair[] Pairs(PanelZone z, PanelSlot[] slots)
        {
            var pairs = new List<PanelPair>();
            foreach (PanelSlot l in slots)
            {
                if (Side(l.Control) != "L") continue;
                PanelControl r = Twin(z, l.Control);
                if (r == null) continue;
                foreach (PanelSlot s in slots)
                    if (s.Control == r)
                        pairs.Add(new PanelPair(l, s, string.Join(" ", System.Array.FindAll(l.Control.Print.Split(' '), w => w != "L"))));
            }
            return pairs.ToArray();
        }

        static string Side(PanelControl c)
        {
            if (!HasLabel(c.Kit)) return null;
            foreach (string t in c.Id.Split('_'))
                if (t == "L" || t == "R") return t;
            return null;
        }

        // The other of a labelled pair in the same zone and row (L <-> R in its id), or null.
        static PanelControl Twin(PanelZone z, PanelControl c)
        {
            string side = Side(c);
            if (side == null) return null;
            string[] t = c.Id.Split('_');
            for (int i = 0; i < t.Length; i++)
                if (t[i] == side) t[i] = side == "L" ? "R" : "L";
            string id = string.Join("_", t);
            foreach (PanelControl o in z.Controls)
                if (o.Id == id && o.Row == c.Row && HasLabel(o.Kit)) return o;
            return null;
        }

        /// <summary>A zone gets a framed panel unless it holds only sculpted pieces, the dome and the chain.</summary>
        public static bool IsFramed(PanelZone z)
        {
            foreach (PanelControl c in z.Controls)
                if (c.Kit != KitKind.Sculpt && c.Kit != KitKind.Dome && c.Kit != KitKind.Chain) return true;
            return false;
        }

        /// <summary>The room a boxed row takes above it for its group title, past the row gap (look gate 2: boxed rows
        /// stacked a row gap apart put the lower box's title on the upper box's line).</summary>
        public const float TitleRoom = 0.003f;

        public static PanelSlot[] Pack(PanelZone z)
        {
            PanelSlot[] first = Stack(z, null);
            var boxed = new HashSet<int>();
            foreach (PanelGroup g in Groups(z, first)) boxed.Add(g.Members[0].Control.Row);
            return boxed.Count == 0 ? first : Stack(z, boxed);
        }

        static PanelSlot[] Stack(PanelZone z, HashSet<int> boxed)
        {
            Signs(z, out float su, out float sv);
            float cu = (z.U0 + z.U1) / 2f, cv = (z.V0 + z.V1) / 2f;

            var rows = new SortedDictionary<int, List<int>>();
            for (int i = 0; i < z.Controls.Count; i++)
            {
                if (!rows.TryGetValue(z.Controls[i].Row, out List<int> list)) rows[z.Controls[i].Row] = list = new List<int>();
                list.Add(i);
            }

            float total = 0f;
            bool firstRow = true;
            foreach (KeyValuePair<int, List<int>> row in rows)
            {
                total += RowHeight(z, row.Key, row.Value) + Room(boxed, row.Key, firstRow);
                firstRow = false;
            }
            total += Gap * (rows.Count - 1);

            var slots = new PanelSlot[z.Controls.Count];
            float top = total / 2f;   // reading y, from the zone's centre
            firstRow = true;
            foreach (KeyValuePair<int, List<int>> pair in rows)
            {
                top -= Room(boxed, pair.Key, firstRow);
                firstRow = false;
                List<int> row = pair.Value;
                float band = Band(z, pair.Key), width = -Gap;
                foreach (int i in row) width += Footprint(z.Controls[i]).x + Gap;

                float x = -width / 2f;
                foreach (int i in row)
                {
                    Vector2 fp = Footprint(z.Controls[i]);
                    float cx = x + fp.x / 2f, cy = top - band - fp.y / 2f;
                    slots[i] = new PanelSlot(z.Controls[i], cu + su * cx, cv + sv * cy, fp.x);
                    x += fp.x + Gap;
                }
                top -= RowHeight(z, pair.Key, row) + Gap;
            }
            return slots;
        }

        // A boxed row under another row takes title room above it.
        static float Room(HashSet<int> boxed, int row, bool firstRow) => !firstRow && boxed != null && boxed.Contains(row) ? TitleRoom : 0f;

        static float RowHeight(PanelZone z, int rowIndex, List<int> row)
        {
            float h = 0f;
            foreach (int i in row) h = Mathf.Max(h, Footprint(z.Controls[i]).y);
            return h + Band(z, rowIndex);
        }
    }
}
