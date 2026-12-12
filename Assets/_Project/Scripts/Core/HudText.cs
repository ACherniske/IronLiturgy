using System;

namespace IronLiturgy.Core
{
    /// <summary>
    /// The canopy HUD's text boxes. Each call builds a new string (except <see cref="Ammo"/> and <see cref="Feed"/>), so
    /// the HUD calls these only when the value shown changes.
    /// </summary>
    public static class HudText
    {
        /// <summary>"RNG 074 AUTO", "RNG 050 MAN", or "RNG 074 LASE" for a lased Manual range. Rounds to the metre.</summary>
        public static string Range(float metres, RangeMode mode, bool lased)
        {
            int m = (int)Math.Round(metres, MidpointRounding.AwayFromZero);
            string tag = mode == RangeMode.Auto ? "AUTO" : lased ? "LASE" : "MAN";
            return $"RNG {m:000} {tag}";
        }

        static readonly string[] RangeNumbers = BuildRangeNumbers();

        static string[] BuildRangeNumbers()
        {
            var a = new string[1000];
            for (int i = 0; i < a.Length; i++) a[i] = i.ToString("000");
            return a;
        }

        /// <summary>The range alone, "074", for the windscreen HUD's range box (cockpit move plan Task 1b). Rounds to
        /// the metre; each label built once, so a moving AUTO range costs no garbage.</summary>
        public static string RangeNumber(float metres)
        {
            int m = (int)Math.Round(metres, MidpointRounding.AwayFromZero);
            return RangeNumbers[Math.Max(0, Math.Min(999, m))];
        }

        /// <summary>"SAFE" or "ARMED".</summary>
        public static string Arm(bool armed) => armed ? "ARMED" : "SAFE";

        static readonly string[] AmmoLabels = BuildAmmoLabels();

        /// <summary>"AMMO 07": rounds left, two digits (clamped to 00..99). Each label is built once,
        /// so a shot costs no garbage.</summary>
        public static string Ammo(int rounds) => AmmoLabels[Math.Max(0, Math.Min(99, rounds))];

        /// <summary>
        /// The ammo box with a chain feed: the next step ("NO CHAIN", "LAY CHAIN", "CLOSE LID", "PRIME",
        /// "EMPTY - OPEN LID", "EMPTY - DUMP BOX") or, when Ready, the cached <see cref="Ammo"/> label. Never allocates.
        /// </summary>
        public static string Feed(FeedStatus status, int rounds)
        {
            switch (status)
            {
                case FeedStatus.NoBox: return "NO CHAIN";
                case FeedStatus.OpenLid: return "OPEN LID";
                case FeedStatus.LayChain: return "LAY CHAIN";
                case FeedStatus.CloseLid: return "CLOSE LID";
                case FeedStatus.Prime: return "PRIME";
                case FeedStatus.Empty: return "EMPTY - OPEN LID";
                case FeedStatus.DumpBox: return "EMPTY - DUMP BOX";
                default: return Ammo(rounds);
            }
        }

        /// <summary>
        /// The start-up checklist: five lines ("[x] POWER CELL" ... "[ ] MASTER ARM") joined with
        /// newlines. All 16 texts are built once; the call never allocates.
        /// </summary>
        public static string Checklist(bool cell, int switchesOn, bool armed)
        {
            int s = Math.Max(0, Math.Min(3, switchesOn));
            return ChecklistTexts[(cell ? 8 : 0) + s * 2 + (armed ? 1 : 0)];
        }

        static readonly string[] ChecklistTexts = BuildChecklist();

        static string[] BuildChecklist()
        {
            var texts = new string[16];
            for (int c = 0; c < 2; c++)
            {
                for (int s = 0; s < 4; s++)
                {
                    for (int a = 0; a < 2; a++)
                    {
                        texts[c * 8 + s * 2 + a] =
                            (c == 1 ? "[x]" : "[ ]") + " POWER CELL\n" +
                            (s >= 1 ? "[x]" : "[ ]") + " SWITCH 1\n" +
                            (s >= 2 ? "[x]" : "[ ]") + " SWITCH 2\n" +
                            (s >= 3 ? "[x]" : "[ ]") + " SWITCH 3\n" +
                            (a == 1 ? "[x]" : "[ ]") + " MASTER ARM";
                    }
                }
            }

            return texts;
        }

        static string[] BuildAmmoLabels()
        {
            var labels = new string[100];
            for (int i = 0; i < labels.Length; i++)
            {
                labels[i] = $"AMMO {i:00}";
            }

            return labels;
        }

        /// <summary>"GEAR N" (Stop and Reverse are neutral in Modern), "GEAR WALK" or "GEAR FAST".</summary>
        public static string Gear(ThrottleStep step)
        {
            switch (step)
            {
                case ThrottleStep.Walk: return "GEAR WALK";
                case ThrottleStep.FastWalk: return "GEAR FAST";
                default: return "GEAR N";
            }
        }

        /// <summary>The throttle notch: "REVERSE", "STOP", "WALK" or "FAST" (the readout's THR line).</summary>
        public static string Notch(ThrottleStep step)
        {
            switch (step)
            {
                case ThrottleStep.Reverse: return "REVERSE";
                case ThrottleStep.Walk: return "WALK";
                case ThrottleStep.FastWalk: return "FAST";
                default: return "STOP";
            }
        }

        /// <summary>
        /// The aim HUD's gear box. Modern: <see cref="Gear"/>. Classic: the lever notch, "THR REVERSE" and so
        /// on, since Classic's Reverse is a real notch, not neutral (review R7). No "CLASSIC" suffix: it
        /// overflowed the box (owner ruling); the THR wording already marks Classic. Fixed strings, no garbage.
        /// </summary>
        public static string GearBox(ThrottleStep step, bool classic)
        {
            if (!classic)
            {
                return Gear(step);
            }

            switch (step)
            {
                case ThrottleStep.Reverse: return "THR REVERSE";
                case ThrottleStep.Walk: return "THR WALK";
                case ThrottleStep.FastWalk: return "THR FAST";
                default: return "THR STOP";
            }
        }
    }
}
