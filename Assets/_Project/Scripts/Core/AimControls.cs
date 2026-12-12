using UnityEngine;

namespace IronLiturgy.Core
{
    /// <summary>One frame of the pilot's aim inputs.</summary>
    public readonly struct AimInput
    {
        /// <summary>Aim stick tilt, each axis -1..1: +x right, +y pushed forward.</summary>
        public readonly Vector2 Tilt;
        /// <summary>Trigger went down this frame: one shot per pull, never true while merely held.</summary>
        public readonly bool Fire;
        /// <summary>Lase button went down this frame.</summary>
        public readonly bool Lase;
        /// <summary>+1 or -1 on the frame of a range flick, else 0.</summary>
        public readonly int RangeStep;
        /// <summary>Auto/Manual range toggle clicked this frame.</summary>
        public readonly bool ToggleMode;
        /// <summary>B went down this frame with the stick in hand: wind the torso back to centre.</summary>
        public readonly bool ReturnTorso;

        public AimInput(Vector2 tilt, bool fire, bool lase, int rangeStep, bool toggleMode, bool returnTorso = false)
        {
            ReturnTorso = returnTorso;
            Tilt = tilt;
            Fire = fire;
            Lase = lase;
            RangeStep = rangeStep;
            ToggleMode = toggleMode;
        }
    }

    /// <summary>
    /// The right hand's weapon inputs count only while it holds the aim stick, so a hand
    /// resting elsewhere can't fire by accident. A thumbstick flick up or down steps the
    /// range once per flick; letting go of the stick reads as centred, so it re-arms.
    /// </summary>
    public sealed class AimControls
    {
        /// <summary>How far the thumbstick must be pushed to step the range.</summary>
        public const float FlickAt = 0.75f;
        /// <summary>The thumbstick must come back under this before the next flick.</summary>
        public const float RearmBelow = 0.25f;

        readonly ThresholdTrigger _flick = new ThresholdTrigger(FlickAt, RearmBelow);

        /// <summary>Head-led pitch: a flick of the aim stick forward or back steps the range too.</summary>
        public bool StickFlicksRange { get; set; }

        readonly ThresholdTrigger _stickFlick = new ThresholdTrigger(FlickAt, RearmBelow);

        /// <param name="stickHeld">The right hand holds the aim stick.</param>
        /// <param name="tilt">The stick's tilt, each axis -1..1.</param>
        /// <param name="firePressed">Trigger went down this frame (WasPressedThisFrame), not "is held".</param>
        /// <param name="lasePressed">Lase button went down this frame.</param>
        /// <param name="rangeStickY">Thumbstick up/down, -1..1.</param>
        /// <param name="modeClicked">Thumbstick click went down this frame.</param>
        /// <param name="returnPressed">B went down this frame (B with the stick released recentres the view instead).</param>
        public AimInput Update(bool stickHeld, Vector2 tilt, bool firePressed, bool lasePressed, float rangeStickY, bool modeClicked,
            bool returnPressed = false)
        {
            if (!stickHeld)
            {
                _flick.Update(0f);
                _stickFlick.Update(0f);
                return default;
            }

            int step = _flick.Update(Mathf.Abs(rangeStickY)) ? (rangeStickY > 0f ? 1 : -1) : 0;

            // A stick flick counts only when it is mostly forward or back, so a hard swing
            // to the side with some forward in it never steps the range.
            float forward = StickFlicksRange && Mathf.Abs(tilt.y) >= 2f * Mathf.Abs(tilt.x) ? Mathf.Abs(tilt.y) : 0f;
            if (_stickFlick.Update(forward) && step == 0)
            {
                step = tilt.y > 0f ? 1 : -1;
            }

            return new AimInput(tilt, firePressed, lasePressed, step, modeClicked, returnPressed);
        }
    }
}
