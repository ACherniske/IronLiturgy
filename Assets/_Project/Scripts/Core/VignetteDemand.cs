using System;

namespace IronLiturgy.Core
{
    /// <summary>The VIGNETTE setting: how far the comfort vignette closes in. Off by default.</summary>
    public enum VignetteLevel
    {
        /// <summary>No vignette at all, moving or dashing.</summary>
        Off,
        /// <summary>A light vignette (the original walk and dash apertures).</summary>
        Low,
        /// <summary>A tighter vignette.</summary>
        High,
    }

    /// <summary>
    /// Decides when the comfort vignette should close in. <see cref="Moving"/> (a light
    /// vignette) is on while the mech walks above a small speed, while it smooth-turns, and
    /// for a short hold after a snap turn. <see cref="Dashing"/> (a tighter vignette) is on
    /// during a roller dash.
    /// </summary>
    public sealed class VignetteDemand
    {
        readonly float _speedThreshold;
        readonly float _snapHold;
        float _snapHoldLeft;

        /// <param name="speedThreshold">Speed, in m/s either way, above which the mech counts as moving.</param>
        /// <param name="snapHold">Seconds to keep the moving vignette after a snap turn.</param>
        public VignetteDemand(float speedThreshold = 0.2f, float snapHold = 0.4f)
        {
            _speedThreshold = speedThreshold;
            _snapHold = snapHold;
        }

        /// <summary>True while the light, moving-level vignette is wanted.</summary>
        public bool Moving { get; private set; }

        /// <summary>True while the tighter, dash-level vignette is wanted.</summary>
        public bool Dashing { get; private set; }

        /// <param name="speed">Mech speed this frame, m/s; negative is reverse.</param>
        /// <param name="dashing">True while a roller dash runs.</param>
        /// <param name="yawDelta">Degrees turned this frame.</param>
        /// <param name="snapped">True on the frame a snap turn happened.</param>
        /// <param name="dt">Seconds since the last update.</param>
        public void Update(float speed, bool dashing, float yawDelta, bool snapped, float dt)
        {
            _snapHoldLeft = snapped ? _snapHold : Math.Max(0f, _snapHoldLeft - dt);

            bool smoothTurning = yawDelta != 0f && !snapped;
            Moving = Math.Abs(speed) > _speedThreshold || smoothTurning || _snapHoldLeft > 0f;
            Dashing = dashing;
        }
    }
}
