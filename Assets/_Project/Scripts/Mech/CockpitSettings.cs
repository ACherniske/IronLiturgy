using System;
using System.IO;
using IronLiturgy.Core;
using UnityEngine;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// The cockpit's settings (settings screen, Task 7; design 2026-12-05, D6.1). Loads settings.json
    /// before any target's Awake or first Update and pushes every row in; a pilot's change (a step or
    /// a reset on the screen) applies in the same call and is saved at once. RECENTER SEAT runs the
    /// seat and is never saved. The aim stick's own range button moves the RANGE row too, and is saved. A missing file is quiet; a broken, older or partial one gives the
    /// defaults for what it can't give, with one warning. A failed save warns once and is tried
    /// again on the next change. A target left empty is skipped.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public class CockpitSettings : MonoBehaviour
    {
        /// <summary>LOCK CONE SMALL / MEDIUM / LARGE (plan decision): MEDIUM is the Inspector's sizes.</summary>
        static readonly float[] LockScales = { 0.75f, 1f, 1.5f };

        [SerializeField] MechMover mover;
        [SerializeField] AimController aim;
        [SerializeField] MechGait gait;
        [SerializeField] MechVignetteProvider vignette;
        [SerializeField] PilotSeat seat;
        [Tooltip("The settings screen: it shows and changes these settings (fed at load, before its own Awake).")]
        [SerializeField] SettingsScreen screen;
        [Tooltip("A showcase copy: keeps its file in the temp folder, so it never touches the pilot's settings.")]
        [SerializeField] bool showcase;

        bool _ready;
        bool _saveWarned;
        RangeSetting _range;

        /// <summary>The values; the settings screen binds to this one (at placement).</summary>
        public SettingsModel Model { get; private set; }

        /// <summary>Where the file lives. Defaults to the player's save folder; tests set their own.</summary>
        public string FilePath { get; set; }

        /// <summary>The CHECKLIST setting: CREW ASSIST. Read by the start-up rework later.</summary>
        public bool CrewAssist { get; private set; }

        void Awake() => Init();

        /// <summary>Loads and applies once: from Awake in play, or on first use in an EditMode test.</summary>
        public void Init()
        {
            if (_ready) return;
            _ready = true;
            Model = new SettingsModel();
            if (string.IsNullOrEmpty(FilePath))
                FilePath = showcase
                    ? Path.Combine(Application.temporaryCachePath, "settings_showcase.json")
                    : Path.Combine(Application.persistentDataPath, "settings.json");
            Load();
            ApplyAll();
            Model.Changed += OnChanged;
            if (screen != null) screen.UseSettings(Model);
            if (aim != null)
            {
                // Owner ruling (Task 8): the aim stick's own range button moves the RANGE row and saves it.
                aim.Init();
                _range = aim.Range;
                _range.ModeChanged += OnRangeToggled;
            }
        }

        void OnDestroy()
        {
            if (Model != null) Model.Changed -= OnChanged;
            if (_range != null) _range.ModeChanged -= OnRangeToggled;
        }

        // A row change that switches the range echoes back here with the value it already has: no change.
        void OnRangeToggled(RangeMode mode) => Model.Change(SettingId.Range, mode == RangeMode.Auto ? 0 : 1);

        /// <summary>Reads the file into the model, silently (no change events). Warns once for anything but Ok or Missing.</summary>
        public void Load()
        {
            string json = null;
            LoadResult result;
            try
            {
                if (File.Exists(FilePath)) json = File.ReadAllText(FilePath);
                result = SettingsFile.Read(json, Model);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Model.SetDefaults();
                result = LoadResult.Broken;
            }

            if (result != LoadResult.Ok && result != LoadResult.Missing)
                Debug.LogWarning($"Cockpit settings: {FilePath} read as {result}; using the defaults for what it couldn't give.");
        }

        /// <summary>Pushes every saved row into its target (never runs an action).</summary>
        public void ApplyAll()
        {
            foreach (var row in Model.Rows)
                if (row.Persisted) Apply(row.Id);
        }

        /// <summary>Pushes one row into its target; an action row runs.</summary>
        public void Apply(SettingId id)
        {
            int v = Model.Get(id);
            switch (id)
            {
                case SettingId.Drive:
                    if (mover != null) mover.SetScheme(v == 0 ? DriveScheme.Modern : DriveScheme.Classic);
                    break;
                case SettingId.Twist:
                    if (aim != null)
                    {
                        aim.TwistMode = v == 0 ? TurnMode.Smooth : TurnMode.Snap;
                        aim.SnapDegrees = v == 2 ? 45f : 30f;
                    }
                    break;
                case SettingId.Aim:
                    if (aim != null) aim.Mode = v == 0 ? AimMode.StickHeadLock : AimMode.StickOnly;
                    break;
                case SettingId.LockCone:
                    if (aim != null) aim.LockScale = LockScales[v];
                    break;
                case SettingId.Range:
                    if (aim != null)
                    {
                        // The range can only be switched, so switch only when it differs.
                        aim.Init();
                        var want = v == 0 ? RangeMode.Auto : RangeMode.Manual;
                        if (aim.Range.Mode != want) aim.Range.ToggleMode();
                    }
                    break;
                case SettingId.InvertPitch:
                    if (aim != null) aim.InvertPitch = v == 1;
                    break;
                case SettingId.Sway:
                    if (gait != null) gait.Sway = v / 10f;
                    break;
                case SettingId.Shake:
                    if (gait != null) gait.Shake = v / 10f;
                    break;
                case SettingId.RideJolt:
                    if (gait != null) gait.RideJolt = v == 1;
                    break;
                case SettingId.Vignette:
                    if (vignette != null)
                        vignette.Level = v == 0 ? VignetteLevel.Off : v == 1 ? VignetteLevel.Low : VignetteLevel.High;
                    break;
                case SettingId.Volume:
                    AudioListener.volume = v / 10f;
                    break;
                case SettingId.Checklist:
                    CrewAssist = v == 1;
                    break;
                case SettingId.RecenterSeat:
                    if (seat != null) seat.Recenter();
                    break;
            }
        }

        /// <summary>Writes the saved rows to the file. A failure warns once (until a save works) and is not thrown.</summary>
        public void Save()
        {
            try
            {
                string dir = Path.GetDirectoryName(FilePath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(FilePath, SettingsFile.Write(Model));
                _saveWarned = false;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                if (_saveWarned) return;
                _saveWarned = true;
                Debug.LogWarning($"Cockpit settings: couldn't save {FilePath} ({e.Message}); will try again on the next change.");
            }
        }

        void OnChanged(SettingId id)
        {
            Apply(id);
            if (Model.Row(id).Persisted) Save();
        }
    }
}
