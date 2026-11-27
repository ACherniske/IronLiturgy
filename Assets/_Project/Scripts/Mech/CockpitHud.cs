using IronLiturgy.Core;
using TMPro;
using UnityEngine;

namespace IronLiturgy.Mech
{
    /// <summary>Readout on the canopy glass: speed, gear (Modern) or throttle notch (Classic), dash
    /// heat and purge status, a first-minute prompt until the mech first moves, plus a debug line
    /// with the aim stick's tilt.</summary>
    public class CockpitHud : MonoBehaviour
    {
        [SerializeField] MechMover mover;
        [SerializeField] ThrottleLever throttle;
        [SerializeField] TMP_Text text;
        [Tooltip("Optional: shows its tilt on a debug line.")]
        [SerializeField] AimStick aimStick;
        [Tooltip("Show the aim stick's tilt as a debug line. Off by default: while the stick moves it rebuilds the text every refresh.")]
        [SerializeField] bool showAimDebug;
        [Tooltip("Readout refreshes per second; no need to rebuild the text every frame.")]
        [SerializeField] float refreshRate = 15f;

        float _nextRefresh;
        bool _taught;   // the pilot has moved the mech once: the start-up prompt is gone

        // What the readout currently shows, so the text (and its garbage) is only rebuilt on change.
        int _shownSpeedTenths = int.MinValue;
        int _shownHeatPercent = -1;
        int _shownPurgeSeconds = -1;
        ThrottleStep _shownStep = (ThrottleStep)(-1);
        Vector2Int _shownTiltHundredths = new Vector2Int(int.MinValue, int.MinValue);

        void Update()
        {
            if (Time.unscaledTime < _nextRefresh || mover == null || mover.Motion == null)
            {
                return;
            }

            _nextRefresh = Time.unscaledTime + 1f / refreshRate;
            var heat = mover.Motion.Heat;
            int speedTenths = Mathf.RoundToInt(mover.Motion.Speed * 10f);
            bool taughtNow = _taught || speedTenths != 0;
            int heatPercent = Mathf.RoundToInt(heat.Heat * 100f);
            int purgeSeconds = heat.PurgeSecondsShown;
            var step = throttle.Step;
            bool showAim = showAimDebug && aimStick != null;
            var tilt = showAim ? aimStick.Tilt : Vector2.zero;
            var tiltHundredths = new Vector2Int(Mathf.RoundToInt(tilt.x * 100f), Mathf.RoundToInt(tilt.y * 100f));

            if (speedTenths == _shownSpeedTenths && heatPercent == _shownHeatPercent &&
                purgeSeconds == _shownPurgeSeconds && step == _shownStep &&
                tiltHundredths == _shownTiltHundredths && taughtNow == _taught)
            {
                return;
            }

            _shownSpeedTenths = speedTenths;
            _shownHeatPercent = heatPercent;
            _shownPurgeSeconds = purgeSeconds;
            _shownStep = step;
            _shownTiltHundredths = tiltHundredths;
            _taught = taughtNow;
            bool modern = mover.Scheme == DriveScheme.Modern;

            string purge = purgeSeconds > 0 ? $"{purgeSeconds}s" : "READY";
            text.text =
                $"SPD   {speedTenths / 10f,5:0.0} m/s\n" +
                (modern ? $"GEAR  {GearLabel(step)}\n" : $"THR   {StepLabel(step)}\n") +
                $"HEAT  {heatPercent,3}%\n" +
                $"PURGE {purge}" +
                (_taught || !modern ? "" : "\nSET GEAR - HOLD LEFT STICK") +
                (showAim ? $"\nAIM  {tiltHundredths.x / 100f,5:+0.00;-0.00} {tiltHundredths.y / 100f,5:+0.00;-0.00}" : "");
        }

        // Modern: Stop and Reverse are neutral.
        static string GearLabel(ThrottleStep step)
        {
            switch (step)
            {
                case ThrottleStep.Walk: return "WALK";
                case ThrottleStep.FastWalk: return "FAST";
                default: return "N";
            }
        }

        static string StepLabel(ThrottleStep step)
        {
            switch (step)
            {
                case ThrottleStep.Reverse: return "REVERSE";
                case ThrottleStep.Walk: return "WALK";
                case ThrottleStep.FastWalk: return "FAST";
                default: return "STOP";
            }
        }
    }
}
