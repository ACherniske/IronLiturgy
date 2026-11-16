using IronLiturgy.Core;
using TMPro;
using UnityEngine;

namespace IronLiturgy.Mech
{
    /// <summary>Readout on the canopy glass: speed, throttle notch, dash heat and purge status.</summary>
    public class CockpitHud : MonoBehaviour
    {
        [SerializeField] MechMover mover;
        [SerializeField] ThrottleLever throttle;
        [SerializeField] TMP_Text text;
        [Tooltip("Readout refreshes per second; no need to rebuild the text every frame.")]
        [SerializeField] float refreshRate = 15f;

        float _nextRefresh;

        // What the readout currently shows, so the text (and its garbage) is only rebuilt on change.
        int _shownSpeedTenths = int.MinValue;
        int _shownHeatPercent = -1;
        int _shownPurgeSeconds = -1;
        ThrottleStep _shownStep = (ThrottleStep)(-1);

        void Update()
        {
            if (Time.unscaledTime < _nextRefresh || mover == null || mover.Motion == null)
            {
                return;
            }

            _nextRefresh = Time.unscaledTime + 1f / refreshRate;
            var heat = mover.Motion.Heat;
            int speedTenths = Mathf.RoundToInt(mover.Motion.Speed * 10f);
            int heatPercent = Mathf.RoundToInt(heat.Heat * 100f);
            int purgeSeconds = heat.PurgeSecondsShown;
            var step = throttle.Step;

            if (speedTenths == _shownSpeedTenths && heatPercent == _shownHeatPercent &&
                purgeSeconds == _shownPurgeSeconds && step == _shownStep)
            {
                return;
            }

            _shownSpeedTenths = speedTenths;
            _shownHeatPercent = heatPercent;
            _shownPurgeSeconds = purgeSeconds;
            _shownStep = step;

            string purge = purgeSeconds > 0 ? $"{purgeSeconds}s" : "READY";
            text.text =
                $"SPD   {speedTenths / 10f,5:0.0} m/s\n" +
                $"THR   {StepLabel(step)}\n" +
                $"HEAT  {heatPercent,3}%\n" +
                $"PURGE {purge}";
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
