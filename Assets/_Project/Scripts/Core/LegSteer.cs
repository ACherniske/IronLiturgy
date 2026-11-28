using System;
using UnityEngine;

namespace IronLiturgy.Core
{
    /// <summary>One frame of leg steering.</summary>
    public readonly struct LegFrame
    {
        /// <summary>Leg turn this frame in degrees; positive turns right.</summary>
        public readonly float Yaw;
        /// <summary>Speed to head for along the legs' forward (m/s); negative is backward.</summary>
        public readonly float TargetSpeed;
        /// <summary>The foot planted this frame by the turn, or None.</summary>
        public readonly Foot Step;

        public LegFrame(float yaw, float targetSpeed, Foot step)
        {
            Yaw = yaw;
            TargetSpeed = targetSpeed;
            Step = step;
        }
    }

    /// <summary>
    /// Modern drive: the move stick's direction is judged from the pilot's view (the torso),
    /// and the legs step round by themselves to walk that way. Mechs do not sidestep: for the
    /// front half of the stick the legs face that way and walk forward; for the rear half they
    /// face the opposite way and walk backward, so the torso is never more than 90 degrees off
    /// the legs. Pure rules with no Unity objects, so they are unit-tested in the Editor.
    /// Angles are degrees, right positive.
    /// </summary>
    public sealed class LegSteer
    {
        private readonly TurnSteps _steps = new TurnSteps();
        private float _rate;   // current leg turn rate, degrees per second

        /// <summary>How fast the legs step round.</summary>
        public float TurnDegreesPerSecond { get; set; } = 35f;

        /// <summary>Seconds for the leg turn to spin up from rest to full rate (and to wind down); 0 is instant.</summary>
        public float TurnEaseSeconds { get; set; } = 0.25f;

        /// <summary>A stick tilt below this reads as centred.</summary>
        public float Deadzone { get; set; } = 0.15f;

        /// <summary>Top speed walking backward, whatever the gear (m/s).</summary>
        public float BackwardMaxSpeed { get; set; } = 1.5f;

        /// <summary>
        /// Within this many degrees of exactly sideways the stick picks forward or backward walking
        /// by where the legs already point, swapping only if the other way saves more than this much turn.
        /// </summary>
        public float SidewaysStickiness { get; set; } = 15f;

        /// <summary>The legs walk backward (the stick points into the rear half). Starts false.</summary>
        public bool WalkingBackward { get; private set; }

        /// <param name="stick">The move stick, each axis -1..1: x right, y forward.</param>
        /// <param name="twist">The torso against the legs (AimSwing.Twist), right positive.</param>
        /// <param name="gearSpeed">The gear's top speed (m/s); 0 in neutral.</param>
        /// <param name="dt">Frame time (s).</param>
        public LegFrame Update(Vector2 stick, float twist, float gearSpeed, float dt)
        {
            // A paused frame moves nothing.
            if (!(dt > 0f)) return default;

            float accel = TurnEaseSeconds > 0f ? TurnDegreesPerSecond / TurnEaseSeconds : float.PositiveInfinity;
            float tilt = Mathf.Min(1f, stick.magnitude);
            float yaw;
            float speed = 0f;

            bool tilted = tilt >= Deadzone;
            float error = 0f;
            if (tilted)
            {
                // The way to walk follows a tilted stick in any gear, so a dash in neutral goes the
                // way the stick points.
                float angle = Mathf.Atan2(stick.x, stick.y) * Mathf.Rad2Deg;
                float off = Math.Abs(angle);

                // Where the legs should point, against the torso, walking each way; they now point at -twist.
                float forwardError = Mathf.Clamp(angle, -90f, 90f) + twist;
                float backwardError = Mathf.Clamp(angle - Math.Sign(angle) * 180f, -90f, 90f) + twist;

                if (Math.Abs(off - 90f) > SidewaysStickiness)
                {
                    // Clearly in the front or rear half.
                    WalkingBackward = off > 90f;
                }
                else
                {
                    // Near sideways either way works: keep the mode the legs already suit, and only
                    // swap when the other needs a turn shorter by more than the stickiness.
                    float keep = Math.Abs(WalkingBackward ? backwardError : forwardError);
                    float other = Math.Abs(WalkingBackward ? forwardError : backwardError);
                    if (other < keep - SidewaysStickiness) WalkingBackward = !WalkingBackward;
                }

                error = WalkingBackward ? backwardError : forwardError;
            }

            if (!tilted || !(gearSpeed > 0f))
            {
                // No drive: a turn under way winds down at the ease; the legs then stay put.
                _rate = SpeedRamp.Step(_rate, 0f, accel * dt);
                yaw = _rate * dt;
            }
            else
            {
                // Ease toward full rate, braking onto the wanted heading at the same ease.
                _rate = SpeedRamp.Step(_rate, Math.Sign(error) * TurnDegreesPerSecond, accel * dt);
                float brakeCap = float.IsPositiveInfinity(accel)
                    ? float.PositiveInfinity
                    : Mathf.Sqrt(2f * accel * Math.Abs(error));
                _rate = Mathf.Clamp(_rate, -brakeCap, brakeCap);
                yaw = _rate * dt;

                // Never turn past it: a long frame lands exactly on it.
                if (Math.Sign(yaw) == Math.Sign(error) && Math.Abs(yaw) >= Math.Abs(error))
                {
                    yaw = error;
                    _rate = 0f;
                }

                // Slow down while the legs still have to come round.
                float stillToTurn = (error - yaw) * Mathf.Deg2Rad;
                float top = WalkingBackward ? Math.Min(gearSpeed, BackwardMaxSpeed) : gearSpeed;
                speed = (WalkingBackward ? -1f : 1f) * top * tilt * Math.Max(0f, Mathf.Cos(stillToTurn));
            }

            return new LegFrame(yaw, speed, _steps.Update(yaw));
        }
    }
}
