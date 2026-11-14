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

        void Update()
        {
            if (Time.unscaledTime < _nextRefresh || mover == null || mover.Motion == null)
            {
                return;
            }

            _nextRefresh = Time.unscaledTime + 1f / refreshRate;
            var heat = mover.Motion.Heat;
            string purge = heat.PurgeCooldownRemaining > 0f
                ? $"{heat.PurgeCooldownRemaining:0}s"
                : "READY";

            text.text =
                $"SPD   {mover.Motion.Speed,5:0.0} m/s\n" +
                $"THR   {StepLabel(throttle.Step)}\n" +
                $"HEAT  {heat.Heat * 100f,3:0}%\n" +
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
