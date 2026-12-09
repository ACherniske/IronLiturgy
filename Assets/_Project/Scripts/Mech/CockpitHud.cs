using IronLiturgy.Core;
using TMPro;
using UnityEngine;

namespace IronLiturgy.Mech
{
    /// <summary>Readout on the canopy glass: speed, throttle notch (Classic; Modern's gear is in the
    /// aim HUD's gear box), dash heat and purge status, a first-minute prompt until the mech first
    /// moves, plus a debug line with the aim stick's tilt.</summary>
    public class CockpitHud : MonoBehaviour
    {
        [SerializeField] MechMover mover;
        [Tooltip("The old multi-line readout (speed, throttle, heat, purge); optional.")]
        [SerializeField] TMP_Text text;
        [Tooltip("Optional (windscreen HUD, cockpit move plan Task 1b): the speed alone, for its box.")]
        [SerializeField] TMP_Text speedText;
        [Tooltip("Optional: shows its tilt on a debug line.")]
        [SerializeField] AimStick aimStick;
        [Tooltip("Show the aim stick's tilt as a debug line. Off by default: while the stick moves it rewrites the text every refresh.")]
        [SerializeField] bool showAimDebug;
        [Tooltip("Readout refreshes per second; no need to rebuild the text every frame.")]
        [SerializeField] float refreshRate = 15f;

        float _nextRefresh;
        bool _taught;   // the pilot has moved the mech once: the start-up prompt is gone
        readonly CockpitReadout _readout = new CockpitReadout();

        // What the readout currently shows, so the text is only rewritten on change.
        int _shownSpeedTenths = int.MinValue;
        int _shownHeatPercent = -1;
        int _shownPurgeSeconds = -1;
        ThrottleStep _shownStep = (ThrottleStep)(-1);
        Vector2Int _shownTiltHundredths = new Vector2Int(int.MinValue, int.MinValue);
        int _shownModern = -1;   // the drive scheme is a run-time setting: Classic shows THR, Modern the gear prompt

        void Update()
        {
            if (Time.unscaledTime < _nextRefresh)
            {
                return;
            }

            _nextRefresh = Time.unscaledTime + 1f / refreshRate;
            Refresh();
        }

        /// <summary>Rewrites the readout if anything it shows has changed (Update calls it at the refresh rate; tests call it directly).</summary>
        public void Refresh()
        {
            if (mover == null || mover.Motion == null)
            {
                return;
            }

            var heat = mover.Motion.Heat;
            int speedTenths = Mathf.RoundToInt(mover.Motion.Speed * 10f);
            bool taughtNow = _taught || speedTenths != 0;
            int heatPercent = Mathf.RoundToInt(heat.Heat * 100f);
            int purgeSeconds = heat.PurgeSecondsShown;
            var step = mover.Gear;   // null-safe: Stop with no lever
            bool showAim = showAimDebug && aimStick != null;
            var tilt = showAim ? aimStick.Tilt : Vector2.zero;
            var tiltHundredths = new Vector2Int(Mathf.RoundToInt(tilt.x * 100f), Mathf.RoundToInt(tilt.y * 100f));
            bool modern = mover.Scheme == DriveScheme.Modern;

            if (speedTenths == _shownSpeedTenths && heatPercent == _shownHeatPercent &&
                purgeSeconds == _shownPurgeSeconds && step == _shownStep &&
                tiltHundredths == _shownTiltHundredths && taughtNow == _taught && (modern ? 1 : 0) == _shownModern)
            {
                return;
            }

            _shownSpeedTenths = speedTenths;
            _shownHeatPercent = heatPercent;
            _shownPurgeSeconds = purgeSeconds;
            _shownStep = step;
            _shownTiltHundredths = tiltHundredths;
            _taught = taughtNow;
            _shownModern = modern ? 1 : 0;

            int length = _readout.Write(speedTenths, modern, step, heatPercent, purgeSeconds,
                !_taught && modern, showAim, tiltHundredths.x, tiltHundredths.y);
            if (text != null) text.SetText(_readout.Buffer, 0, length);   // copies the characters: no garbage
            if (speedText != null) speedText.SetText("{0:1}", speedTenths / 10f);
        }
    }
}
