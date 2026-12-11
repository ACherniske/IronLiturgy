using System;
using System.Collections.Generic;

namespace IronLiturgy.Core
{
    /// <summary>Every row on the settings screen (design 2026-12-05, D6.1).</summary>
    public enum SettingId
    {
        Drive, Twist, Aim, LockCone, Range, InvertPitch, Sway, Shake, Vignette, Volume, Checklist, RecenterSeat, RideJolt
    }

    /// <summary>A row picks one of its words, holds 0–10 tens of percent, or runs an action.</summary>
    public enum SettingKind { Choice, Percent, Action }

    /// <summary>What a step did: changed the value, hit an end (nothing changed), or ran an action.</summary>
    public enum StepResult { Changed, AtEnd, Ran }

    /// <summary>One settings row: its id, JSON name, screen label, kind, words and default.</summary>
    public sealed class SettingRow
    {
        public SettingId Id { get; }
        /// <summary>The name in settings.json.</summary>
        public string Key { get; }
        public string Label { get; }
        public SettingKind Kind { get; }
        /// <summary>The screen words for a Choice row; empty otherwise.</summary>
        public string[] Choices { get; }
        public int Default { get; }
        /// <summary>Saved to the file (every row but an action).</summary>
        public bool Persisted => Kind != SettingKind.Action;

        /// <summary>Highest value: the last word, or 10 for a percent, or 0 for an action.</summary>
        public int Max => Kind == SettingKind.Choice ? Choices.Length - 1 : Kind == SettingKind.Percent ? 10 : 0;

        internal SettingRow(SettingId id, string key, string label, SettingKind kind, int def, params string[] choices)
        {
            Id = id; Key = key; Label = label; Kind = kind; Default = def; Choices = choices;
        }
    }

    /// <summary>
    /// The settings screen's values (Part B, Task 1). <see cref="Step"/> and <see cref="Reset"/> are the
    /// pilot's changes and raise <see cref="Changed"/>; <see cref="Set"/> is the file loading values and
    /// raises nothing (a load is not a change to save back). Values never wrap: an end is reported.
    /// </summary>
    public sealed class SettingsModel
    {
        readonly SettingRow[] _rows;
        readonly int[] _values;

        /// <summary>A pilot's change (a step, a reset, an action run). Not raised by <see cref="Set"/>.</summary>
        public event Action<SettingId> Changed;

        public IReadOnlyList<SettingRow> Rows => _rows;

        public SettingsModel()
        {
            _rows = new[]
            {
                new SettingRow(SettingId.Drive, "drive", "DRIVE", SettingKind.Choice, 0, "MODERN", "CLASSIC"),
                new SettingRow(SettingId.Twist, "twist", "TWIST", SettingKind.Choice, 0, "SMOOTH", "SNAP 30", "SNAP 45"),
                new SettingRow(SettingId.Aim, "aim", "AIM", SettingKind.Choice, 0, "STICK+LOCK", "STICK"),
                new SettingRow(SettingId.LockCone, "lockCone", "LOCK CONE", SettingKind.Choice, 1, "SMALL", "MEDIUM", "LARGE"),
                new SettingRow(SettingId.Range, "range", "RANGE", SettingKind.Choice, 0, "AUTO", "MANUAL"),
                new SettingRow(SettingId.InvertPitch, "invertPitch", "INVERT PITCH", SettingKind.Choice, 0, "OFF", "ON"),
                new SettingRow(SettingId.Sway, "sway", "SWAY", SettingKind.Percent, 10),
                new SettingRow(SettingId.Shake, "shake", "SHAKE", SettingKind.Percent, 5),   // 50 %: owner, headset 2026-12-11 (with RIDE JOLT)
                new SettingRow(SettingId.Vignette, "vignette", "VIGNETTE", SettingKind.Choice, 0, "OFF", "LOW", "HIGH"),
                new SettingRow(SettingId.Volume, "volume", "VOLUME", SettingKind.Percent, 10),
                new SettingRow(SettingId.Checklist, "checklist", "CHECKLIST", SettingKind.Choice, 0, "FULL", "CREW ASSIST"),
                new SettingRow(SettingId.RecenterSeat, "recenterSeat", "RECENTER SEAT", SettingKind.Action, 0),
                new SettingRow(SettingId.RideJolt, "rideJolt", "RIDE JOLT", SettingKind.Choice, 1, "OFF", "ON"),   // owner ruling 2026-12-11
            };
            _values = new int[_rows.Length];
            for (int i = 0; i < _rows.Length; i++) _values[i] = _rows[i].Default;
        }

        public SettingRow Row(SettingId id) => _rows[(int)id];

        public int Get(SettingId id) => _values[(int)id];

        /// <summary>Whether a row counts now (design 13.2): LOCK CONE only with AIM on STICK+LOCK. Its value is kept either way.</summary>
        public bool IsActive(SettingId id) => id != SettingId.LockCone || Get(SettingId.Aim) == 0;   // Aim 0: STICK+LOCK

        /// <summary>One step up (+1) or down (-1). An action row runs either way.</summary>
        public StepResult Step(SettingId id, int dir)
        {
            var row = Row(id);
            if (row.Kind == SettingKind.Action)
            {
                Changed?.Invoke(id);
                return StepResult.Ran;
            }
            int next = Get(id) + Math.Sign(dir);
            if (dir == 0 || next < 0 || next > row.Max) return StepResult.AtEnd;
            _values[(int)id] = next;
            Changed?.Invoke(id);
            return StepResult.Changed;
        }

        /// <summary>This one row back to its default (raises <see cref="Changed"/> only if it moved); true if it moved.</summary>
        public bool Reset(SettingId id) => Change(id, Row(id).Default);

        /// <summary>
        /// A change made outside the screen (the aim stick's range button): sets the value and raises
        /// <see cref="Changed"/> only if it moved, so it is applied, saved and redrawn. True if it moved.
        /// </summary>
        public bool Change(SettingId id, int value)
        {
            if (!Set(id, value)) return false;
            Changed?.Invoke(id);
            return true;
        }

        /// <summary>Sets a value, clamped to the row's range; true if it changed. Raises nothing.</summary>
        public bool Set(SettingId id, int value)
        {
            int v = Math.Max(0, Math.Min(Row(id).Max, value));
            if (_values[(int)id] == v) return false;
            _values[(int)id] = v;
            return true;
        }

        /// <summary>Every row back to its default, silently (a broken file).</summary>
        public void SetDefaults()
        {
            for (int i = 0; i < _rows.Length; i++) _values[i] = _rows[i].Default;
        }
    }
}
