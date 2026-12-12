using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace IronLiturgy.Core
{
    /// <summary>
    /// The cockpit surfaces that carry panels (design 2026-12-08 section 3): the visor hung from the front of the roof,
    /// the dash's face toward the pilot, the two side pods, the centre pillar and the centre slot.
    /// </summary>
    public enum CockpitSurface { Visor, Dash, PodL, PodR, Pillar, Slot }

    /// <summary>The kit part a control is built from (design section 10; the overhead panels plan's map).</summary>
    public enum KitKind
    {
        Toggle, Toggle3, Guarded, Button, Key, Rotary, RotarySpring, Gauge, THandle, Chain, Legend, LeverLock, Breaker,
        Counter, Attitude, HatchHandle, Dome, Sculpt,
        /// <summary>A lit legend window you press (MASTER CAUTION / WARN): its text on its face.</summary>
        LegendButton,
    }

    /// <summary>
    /// A flat surface in mech space: <see cref="U"/> across, <see cref="V"/> down a pod's slope (or up the pillar, the
    /// visor and the dash), <see cref="N"/> out of the surface toward the seat. Zone rectangles are metres along U and V.
    /// </summary>
    public readonly struct SurfaceFrame
    {
        public readonly Vector3 Origin, U, V, N;
        readonly Vector3 _textUp;

        public SurfaceFrame(Vector3 origin, Vector3 u, Vector3 v, Vector3 n, Vector3 textUp)
        {
            Origin = origin;
            U = u;
            V = v;
            N = n;
            _textUp = textUp;
        }

        /// <summary>The point u across and v along the surface.</summary>
        public Vector3 At(float u, float v) => Origin + U * u + V * v;

        /// <summary>A part's rotation on this surface: its +Y out along N, its +Z toward the edge that reads as up from the seat.</summary>
        public Quaternion Facing => Quaternion.LookRotation(_textUp, N);
    }

    /// <summary>One control on a panel: what it is called, what each position says, what it is for.</summary>
    /// <summary>How the panel marks a part out (look gate 1, owner 2026-12-08).</summary>
    public enum Emphasis
    {
        None,
        /// <summary>Its label printed black on a white plate: the master switch.</summary>
        Reversed,
        /// <summary>A yellow and black striped ring round it: a spring-loaded start.</summary>
        Hazard,
    }

    public sealed class PanelControl
    {
        /// <summary>The label upper-cased, each run of other characters as one '_' (WHITE / RED -> WHITE_RED).</summary>
        public string Id { get; }
        /// <summary>Its name in the design and the scene.</summary>
        public string Label { get; }
        /// <summary>What the panel prints above it: the label, a short form, or two lines split by a newline.</summary>
        public string Print { get; private set; }
        /// <summary>Every position's name, as the design writes them; empty for a one-state part.</summary>
        public string[] Positions { get; }
        /// <summary>What it does, or will do once its system is built.</summary>
        public string Purpose { get; }
        public KitKind Kit { get; }
        /// <summary>Built to work in this pass; otherwise label only.</summary>
        public bool Working { get; }
        /// <summary>0 = the panel's top row as read from the seat; within a row, left to right as listed.</summary>
        public int Row { get; }
        /// <summary>The boxed group it belongs to, its title printed in the box's top line; null for none.</summary>
        public string Group { get; private set; }
        public Emphasis Emphasis { get; private set; }
        /// <summary>Where a three-way switch starts: an index into <see cref="Positions"/> (0 the printed bottom, Down;
        /// 1 the middle; 2 the top, Up); -1 for anything else (cockpit finish Task 7).</summary>
        public int Start { get; private set; } = -1;

        public PanelControl(string label, KitKind kit, int row, string purpose, bool working, params string[] positions)
        {
            Label = label;
            Print = label;
            Id = CockpitLayout.IdFor(label);
            Kit = kit;
            Row = row;
            Purpose = purpose;
            Working = working;
            Positions = positions ?? new string[0];
        }

        /// <summary>Sets what the panel prints when the label won't fit as it is.</summary>
        /// <summary>Its own footprint (x across, y up the text, metres) when its piece isn't its kind's size (a sculpted piece).</summary>
        public Vector2? Size { get; private set; }

        internal PanelControl Sized(float across, float up)
        {
            Size = new Vector2(across, up);
            return this;
        }

        internal PanelControl Prints(string text)
        {
            Print = text;
            return this;
        }

        internal PanelControl In(string group)
        {
            Group = group;
            return this;
        }

        internal PanelControl Starts(int position)
        {
            Start = position;
            return this;
        }

        internal PanelControl Emphasised(Emphasis e)
        {
            Emphasis = e;
            return this;
        }
    }

    /// <summary>One panel's rectangle on its surface and the controls on it.</summary>
    public sealed class PanelZone
    {
        public string Id { get; }
        public string Title { get; }
        public CockpitSurface Surface { get; }
        public float U0 { get; }
        public float U1 { get; }
        public float V0 { get; }
        public float V1 { get; }
        public IReadOnlyList<PanelControl> Controls { get; }

        public PanelZone(string id, string title, CockpitSurface surface, float u0, float u1, float v0, float v1,
            params PanelControl[] controls)
        {
            Id = id;
            Title = title;
            Surface = surface;
            U0 = u0;
            U1 = u1;
            V0 = v0;
            V1 = v1;
            Controls = controls;
        }

        readonly List<int> _rulesAfter = new List<int>();
        /// <summary>The rows with a printed rule under them, between them and the next row.</summary>
        public IReadOnlyList<int> RulesAfter => _rulesAfter;

        internal PanelZone RuleAfter(int row)
        {
            _rulesAfter.Add(row);
            return this;
        }
    }

    /// <summary>
    /// The new cockpit's overhead and centre pillar, zone by zone (design 2026-12-08 section 6; the rectangles are the
    /// colour-box mock-up's; the front ones moved to the visor and the dash by the owner's reach ruling). Only BATT,
    /// CABIN, WHITE / RED and the dome light work in this pass.
    /// </summary>
    public static class CockpitLayout
    {
        static readonly Vector3 Eye = new Vector3(0f, 3.20f, -0.25f);
        static readonly float VisorTan = Mathf.Tan(27f * Mathf.Deg2Rad);

        public static IReadOnlyList<PanelZone> Zones { get; } = Build();

        public static PanelZone Zone(string id)
        {
            foreach (PanelZone z in Zones)
                if (z.Id == id) return z;
            return null;
        }

        public static SurfaceFrame Frame(CockpitSurface s)
        {
            switch (s)
            {
                case CockpitSurface.Visor:
                    // From its bottom edge up its face, angled 27 deg from vertical to the top edge (the shell's visor).
                    return Make(new Vector3(0f, 3.32f, 0.20f + 0.16f * VisorTan), Vector3.right, new Vector3(0f, 3.48f, 0.20f), true);
                case CockpitSurface.Dash:
                    return Make(new Vector3(0f, 2.78f, 0.22f), Vector3.right, new Vector3(0f, 2.95f, 0.30f), true);
                case CockpitSurface.PodL:
                    return Make(new Vector3(-0.20f, 3.60f, 0.20f), Vector3.back, new Vector3(-0.475f, 3.45f, 0.20f), false);   // the shell's pod: down to 3.45 at the wall
                case CockpitSurface.PodR:
                    return Make(new Vector3(0.20f, 3.60f, 0.20f), Vector3.back, new Vector3(0.475f, 3.45f, 0.20f), false);   // the shell's pod: down to 3.45 at the wall
                case CockpitSurface.Pillar:
                    return Make(new Vector3(0f, 2.55f, -0.14f), Vector3.right, new Vector3(0f, 2.80f, 0.36f), true);   // the shell's pillar top
                default:
                    return Make(new Vector3(0f, 3.60f, 0.20f), Vector3.right, new Vector3(0f, 3.60f, 0.10f), false);
            }
        }

        // v runs from the origin toward `toward`; n is out of the surface on the seat's side; text reads up toward
        // -v on the pods and the slot (their near edge looks higher from the seat), +v on the pillar, visor and dash.
        static SurfaceFrame Make(Vector3 origin, Vector3 u, Vector3 toward, bool textAlongV)
        {
            Vector3 v = (toward - origin).normalized;
            Vector3 n = Vector3.Cross(u, v).normalized;
            if (Vector3.Dot(n, Eye - origin) < 0f) n = -n;
            return new SurfaceFrame(origin, u, v, n, textAlongV ? v : -v);
        }

        /// <summary>A label's id: upper-cased, each run of characters other than letters and digits as one '_'.</summary>
        public static string IdFor(string label)
        {
            var sb = new StringBuilder(label.Length);
            bool gap = false;
            foreach (char ch in label)
            {
                if (char.IsLetterOrDigit(ch))
                {
                    if (gap && sb.Length > 0) sb.Append('_');
                    sb.Append(char.ToUpperInvariant(ch));
                    gap = false;
                }
                else gap = true;
            }
            return sb.ToString();
        }

        static PanelControl C(string label, KitKind kit, int row, string purpose, params string[] positions) =>
            new PanelControl(label, kit, row, purpose, false, positions);

        static PanelControl W(string label, KitKind kit, int row, string purpose, params string[] positions) =>
            new PanelControl(label, kit, row, purpose, true, positions);

        static PanelControl Skipped(string label, string step) =>
            C(label, KitKind.Legend, 0, "Lit while the start-up's " + step + " step is skipped");

        static PanelZone[] Build()
        {
            var caution = new[]
            {
                Skipped("SEAL", "hatch seal"), Skipped("HARNESS", "harness"), Skipped("COOLANT PUMP", "coolant pump"),
                Skipped("HYD VALVE", "hydraulic valve"), C("ELEC", KitKind.Legend, 0, "Lit while the generators are off"),
                Skipped("AVIONICS", "avionics"), Skipped("GYRO", "gyro"), Skipped("BEACON", "beacon"),
                C("RANGE", KitKind.Legend, 0, "Lit while range control hasn't been called"),
                C("BUS LOW", KitKind.Legend, 0, "Red under 22 V: on the battery alone too long, the HUD and the CRTs drop out"),   // cockpit finish Task 9: was the spare BLANK window
                C("COOLANT PRESS", KitKind.Legend, 0, "Amber at 75 % coolant pressure"),
                C("OVERHEAT", KitKind.Legend, 0, "Red at 90 % coolant pressure"),
                C("DERATE", KitKind.Legend, 0, "Amber at 100 % until a purge: the drives are held back"),
                C("LOW AMMO", KitKind.Legend, 0, "Amber when the ammo runs low"),
                C("LOCKS SET", KitKind.Legend, 0, "Red while the leg locks are set"),
            };
            for (int i = 0; i < caution.Length; i++)
                caution[i] = new PanelControl(caution[i].Label, KitKind.Legend, i / 5, caution[i].Purpose, false);

            const KitKind Bk = KitKind.Breaker;
            string[] breakerNames =
            {
                "BATT", "GEN L", "GEN R", "APU", "AVNX", "GYRO", "HUD", "RADIO",
                "CABIN LT", "BEACON", "FLOODS", "FAN", "SHUTTER", "COOLANT", "ARM", "FEED",
            };
            var breakers = new PanelControl[breakerNames.Length + 1];
            for (int i = 0; i < breakerNames.Length; i++)
                breakers[i] = C(breakerNames[i], Bk, i / 4,
                    "Breaker for " + breakerNames[i] + ": pulled out (or popped by damage, later) that system goes dead; push it in to restore");
            breakers[8].Prints("CAB LT");
            breakers[9].Prints("BCN");
            breakers[10].Prints("FLOOD");
            breakers[12].Prints("SHTR");
            breakers[13].Prints("CLNT");
            breakers[breakerNames.Length] = C("KEY CLIP", KitKind.Sculpt, 4,
                "Spring clip holding the master key, a red tag on its ring");

            return new[]
            {
                new PanelZone("Legs", "LEGS", CockpitSurface.Pillar, -0.06f, 0.06f, 0.01f, 0.39f,   // look gate 2: down from under the dash, taller
                    C("LEG LOCKS", KitKind.THandle, 0,
                        "Start-up must-do 5: pushed home the mech sags onto its legs and the shutters open; out = set (cold)",
                        "SET", "RELEASED"),
                    C("LOCKS SET", KitKind.Legend, 0, "Red, out when the leg locks release"),
                    C("HYD PRESS", KitKind.Gauge, 1, "Hydraulic pressure: low until the hydraulic valve (left wall) is open"),
                    C("L DRIVE OFF", KitKind.Legend, 2, "Amber while the left leg's drive isn't running"),
                    C("R DRIVE OFF", KitKind.Legend, 2, "Amber while the right leg's drive isn't running"),
                    C("CUTOFF / IDLE L", KitKind.LeverLock, 3,
                        "Lift and flip to IDLE once the left drive's needle passes the mark; too early and it coughs",
                        "CUTOFF", "IDLE").Prints("CUTOFF L"),
                    C("CUTOFF / IDLE R", KitKind.LeverLock, 3,
                        "Lift and flip to IDLE once the right drive's needle passes the mark; too early and it coughs",
                        "CUTOFF", "IDLE").Prints("CUTOFF R"),
                    C("DRIVE L", KitKind.Gauge, 4, "The left drive's spin-up: green band, red line, white start mark"),
                    C("DRIVE R", KitKind.Gauge, 4, "The right drive's spin-up: green band, red line, white start mark"),
                    C("STARTER L", KitKind.Button, 5, "Start-up must-do 4: hold to spin up the left drive; lit while engaged").Prints("START L"),
                    C("STARTER R", KitKind.Button, 5, "Start-up must-do 4: hold to spin up the right drive; lit while engaged").Prints("START R")),

                new PanelZone("Power", "ELECTRICAL POWER", CockpitSurface.Visor, -0.40f, -0.02f, 0.005f, 0.175f,
                    C("MASTER KEY", KitKind.Key, 0, "Start-up must-do 1; the key lives in its clip on BREAKERS", "OFF", "ON")
                        .In("BATTERY").Emphasised(Emphasis.Reversed),
                    W("BATT", KitKind.Guarded, 0,
                        "Start-up must-do 2; powers the chair, the settings screen and the dome light (works without the key)",
                        "OFF", "ON").In("BATTERY"),
                    C("APU", KitKind.RotarySpring, 0, "Start-up must-do 3: hold at START while a whine builds; let go early and it winds down",
                        "OFF", "ON", "START").Emphasised(Emphasis.Hazard),
                    C("GEN L", KitKind.Toggle, 0, "Left generator; with both on the APU can go off, skipped the lights flicker", "OFF", "ON"),
                    C("GEN R", KitKind.Toggle, 0, "Right generator; with both on the APU can go off, skipped the lights flicker", "OFF", "ON"),
                    C("DC VOLTS", KitKind.Gauge, 1, "Jumps when BATT goes on, sags until the generators are on"),
                    C("BATT DISCH", KitKind.Legend, 1, "Amber while running on the battery alone"),
                    C("APU RPM", KitKind.Gauge, 1, "The APU's spin-up, with a green running band"),
                    C("GEN OFF L", KitKind.Legend, 1, "Amber while the left generator is off with its drive running"),
                    C("GEN OFF R", KitKind.Legend, 1, "Amber while the right generator is off with its drive running"))
                    .RuleAfter(0),

                new PanelZone("Avionics", "AVIONICS", CockpitSurface.Visor, 0.02f, 0.32f, 0.005f, 0.175f,
                    C("AVIONICS", KitKind.Toggle, 0, "Optional step; off means no HUD, aim glass or side screens", "OFF", "ON"),
                    C("GYRO", KitKind.Rotary, 0, "Optional step: ALIGN about 10 s, then NAV; skipped, the aim can't lock",
                        "OFF", "ALIGN", "NAV"),
                    C("HUD BRT", KitKind.Rotary, 0, "HUD brightness", "DIM", "BRT"),
                    C("HUD COLOR", KitKind.Toggle, 0, "HUD colour", "GRN", "AMB").Prints("HUD\nCOLOR"),
                    C("AVNX OFF", KitKind.Legend, 1, "Amber while the battery is on and the avionics are off"),
                    C("ALIGN", KitKind.Legend, 1, "White while the gyro aligns, out when ready"),
                    C("ATTITUDE", KitKind.Attitude, 1, "Standby horizon: tumbles while the gyro spins up, settles level when aligned")),

                new PanelZone("Caution", "CAUTION", CockpitSurface.Dash, -0.22f, 0.04f, 0.015f, 0.175f, caution),

                new PanelZone("Master", "MASTER CAUTION", CockpitSurface.Dash, 0.07f, 0.26f, 0.015f, 0.175f,
                    C("MASTER CAUTION", KitKind.LegendButton, 0, "Flashes amber with any new amber light; press to silence the chime and reset"),
                    C("MASTER WARN", KitKind.LegendButton, 0, "Flashes red with any new red light and an alarm; press to silence and reset"),
                    C("ANN LT", KitKind.Toggle3, 0, "TEST lights every lamp and sweeps every needle (springs back); BRT / DIM set all legend lights",
                        "TEST", "BRT", "DIM").Starts(1),
                    C("ALARM", KitKind.Sculpt, 1, "Speaker grille: where the chime and the alarm come from").Sized(0.060f, 0.060f)),

                // The visor's ends: no controls; the conduits that met them are map runs now (SystemsMap.json, finish
                // plan Task 3), ending on these zones (Z_ENDL, Z_ENDR).
                new PanelZone("EndL", "PWR", CockpitSurface.Visor, -0.475f, -0.41f, 0.005f, 0.175f),

                new PanelZone("EndR", "AVNX", CockpitSurface.Visor, 0.33f, 0.475f, 0.005f, 0.175f),

                new PanelZone("Comms", "COMMS", CockpitSurface.PodL, 0.02f, 0.24f, 0.03f, 0.28f,
                    C("RADIO", KitKind.Rotary, 0, "Channel; RANGE is range control", "OFF", "RANGE", "STATIC", "MUSIC").Sized(0.058f, 0.046f),   // look gate 2: room for MUSIC beside it
                    C("VOL", KitKind.Rotary, 0, "Radio volume", "MIN", "MAX"),
                    C("SHUTTER", KitKind.Toggle3, 0, "The window armour: CLOSE shuts it by hand, AUTO follows power, OPEN winds it up while powered", "CLOSE", "AUTO", "OPEN").Starts(1),
                    C("TALK", KitKind.Button, 1, "Optional step: hold on RANGE to call range control and get cleared; lit while transmitting"),
                    C("CALL", KitKind.Legend, 1, "Green, blinks when range control calls"),
                    C("HORN", KitKind.Button, 1, "The horn outside"),
                    C("WASH", KitKind.Button, 1, "Sprays the glass: wipe alone smears the mud, wash and wipe clears it")),

                new PanelZone("Lights", "LIGHTS", CockpitSurface.PodL, 0.27f, 0.45f, 0.03f, 0.28f,
                    W("CABIN", KitKind.Rotary, 0, "The dome light's brightness, down to an OFF click at the left end",
                        "OFF", "1", "2", "3", "4", "BRT"),
                    C("PANEL", KitKind.Rotary, 0, "Panel label and gauge-face backlight", "OFF", "BRT"),
                    W("WHITE / RED", KitKind.Toggle, 1, "The dome light normal white or red combat glow", "WHITE", "RED").Prints("DOME"),
                    C("BEACON", KitKind.Toggle, 1, "Optional step: the big lamp sweeps amber through start-up", "OFF", "ON")),

                new PanelZone("Breakers", "BREAKERS", CockpitSurface.PodL, 0.48f, 0.68f, 0.03f, 0.28f, breakers),

                new PanelZone("Armament", "ARMAMENT", CockpitSurface.PodR, 0.02f, 0.24f, 0.03f, 0.28f,
                    C("MASTER ARM", KitKind.Guarded, 0, "The cannon won't fire until armed; the HUD shows SAFE until then", "SAFE", "ARM")
                        .Prints("MASTER\nARM"),
                    C("RANGE", KitKind.Toggle, 0, "AUTO ranges where you look; MAN uses the RANGE SET knob", "AUTO", "MAN"),
                    C("RANGE SET", KitKind.Rotary, 0, "The manual range in metres", "25", "50", "75", "100", "125", "150"),
                    C("ARMED", KitKind.Legend, 1, "Green while armed"),
                    C("ROUNDS", KitKind.Counter, 1, "Rounds left, clicking down as you fire"),
                    C("FEED", KitKind.Legend, 1, "Amber when a box is empty or the feed is jammed: reload")),

                new PanelZone("Environment", "ENVIRONMENT", CockpitSurface.PodR, 0.27f, 0.47f, 0.03f, 0.28f,
                    C("FAN", KitKind.Toggle3, 0, "The cabin fan (front left end)", "OFF", "LO", "HI").Starts(0),
                    C("COOLANT PUMP", KitKind.Toggle, 0, "Optional step; off, pressure builds faster and the purge does nothing", "OFF", "ON").Prints("COOLANT\nPUMP"),
                    C("WINDOW HEAT", KitKind.Toggle, 0, "Clears misted windscreen edges on a cold start in about 20 s", "OFF", "ON").Prints("WINDOW\nHEAT"),
                    C("COOLANT PRESS", KitKind.Gauge, 1, "Coolant pressure: green, amber from 75 %, red from 90 %").Prints("COOLANT\nPRESS"),
                    C("PURGE", KitKind.Legend, 1, "Amber while a purge vents and through its cooldown")),

                new PanelZone("Hatch", "HATCH", CockpitSurface.PodR, 0.50f, 0.68f, 0.03f, 0.28f,
                    C("HATCH", KitKind.HatchHandle, 0,
                        "Optional step (SEAL): pull down and forward until it clunks into its latch; drags the roof hatch shut and drives the pins in",
                        "OPEN", "SHUT"),
                    C("LATCH PINS", KitKind.Sculpt, 0, "Two indicator pins that pop flush when the hatch is sealed"),   // beside the handle, run up the panel (Task 11: a row of their own overran the pod)
                    C("SEAL HOSE", KitKind.Sculpt, 0, "Ribbed hose from the latch along the pod into the roof")),

                new PanelZone("Slot", "SLOT", CockpitSurface.Slot, -0.20f, 0.20f, 0.32f, 0.70f,   // behind the settings hatch bracket (owner)
                    C("PURGE", KitKind.Chain, 0, "Striped pull: vents the coolant pressure, only while the pump is on"),
                    W("DOME", KitKind.Dome, 0, "The caged cabin light, set by CABIN and WHITE / RED; powered by BATT"),
                    C("RIBS", KitKind.Sculpt, 0, "Two steel ribs across the slot"),
                    C("CONDUITS", KitKind.Sculpt, 0, "Two conduits down each edge of the slot")),
            };
        }
    }
}
