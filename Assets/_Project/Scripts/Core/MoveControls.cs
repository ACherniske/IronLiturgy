using UnityEngine;

namespace IronLiturgy.Core
{
    /// <summary>One frame of the pilot's left-hand drive inputs.</summary>
    public readonly struct MoveInput
    {
        /// <summary>Move stick tilt, each axis -1..1: +x right, +y pushed forward.</summary>
        public readonly Vector2 Tilt;
        /// <summary>X went down this frame: roller dash.</summary>
        public readonly bool Dash;

        public MoveInput(Vector2 tilt, bool dash)
        {
            Tilt = tilt;
            Dash = dash;
        }
    }

    /// <summary>
    /// The left hand's drive inputs count only while it holds the move stick, so a hand
    /// reaching for the gear lever or a switch can't walk or dash the mech by accident.
    /// The left-hand twin of <see cref="AimControls"/>.
    /// </summary>
    public sealed class MoveControls
    {
        /// <param name="stickHeld">The left hand holds the move stick.</param>
        /// <param name="tilt">The stick's tilt, each axis -1..1.</param>
        /// <param name="dashPressed">X went down this frame (WasPressedThisFrame).</param>
        public MoveInput Update(bool stickHeld, Vector2 tilt, bool dashPressed)
        {
            return stickHeld ? new MoveInput(tilt, dashPressed) : default;
        }
    }
}
