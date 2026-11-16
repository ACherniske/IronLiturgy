using UnityEngine;

namespace IronLiturgy.Core
{
    /// <summary>What the effective aim is following this frame.</summary>
    public enum AimState
    {
        /// <summary>The stick's aim (<see cref="AimSwing.Aim"/>).</summary>
        Free,
        /// <summary>The head's gaze, while it rests near the stick's aim.</summary>
        Nudge,
        /// <summary>A target the pilot is looking at.</summary>
        Locked,
    }

    /// <summary>
    /// Lets the pilot nudge the aim with the head and lock onto a target by looking at it.
    /// A smaller cone enters a state and a larger one leaves it, so a gaze resting on the
    /// edge never flickers. A hard stick breaks the lock and keeps locking off until the
    /// stick eases back. Angles are yaw/pitch degrees; separations are true angles.
    /// </summary>
    public sealed class GazeLock
    {
        /// <summary>Gaze must come this close (degrees) to enter Nudge or Locked.</summary>
        public float LockCone { get; set; } = 4f;

        /// <summary>Gaze must stray this far (degrees) to leave Nudge or Locked.</summary>
        public float ReleaseCone { get; set; } = 6f;

        /// <summary>Stick magnitude at or above which a lock breaks and locking disarms.</summary>
        public float BreakStick { get; set; } = 0.7f;

        /// <summary>Stick magnitude below which locking is armed again.</summary>
        public float RearmStick { get; set; } = 0.5f;

        /// <summary>Fastest the effective aim moves toward its goal.</summary>
        public float PullDegreesPerSecond { get; set; } = 90f;

        /// <summary>What the effective aim is following.</summary>
        public AimState State { get; private set; }

        /// <summary>The effective aim the reticle and cannon use.</summary>
        public Vector2 Aim { get; private set; }

        private bool _armed = true;

        /// <summary>
        /// Advances one frame.
        /// <paramref name="baseAim"/>: the stick's aim. <paramref name="gaze"/>: head-forward.
        /// <paramref name="hasTarget"/>/<paramref name="target"/>: the locked target while it is
        /// still lockable, else the target under the gaze. <paramref name="targetInWindow"/>:
        /// the target is inside the arm window. <paramref name="stick"/>: magnitude 0..1.
        /// </summary>
        public AimState Update(Vector2 baseAim, Vector2 gaze, bool hasTarget, Vector2 target,
            bool targetInWindow, float stick, float dt)
        {
            if (stick >= BreakStick) _armed = false;
            else if (stick < RearmStick) _armed = true;

            bool lockable = hasTarget && targetInWindow;
            bool locked = State == AimState.Locked
                ? lockable && stick < BreakStick && AimMath.Separation(gaze, target) <= ReleaseCone
                : lockable && _armed && AimMath.Separation(gaze, Aim) <= LockCone
                    // Only enter where staying is possible, or it flips every other frame.
                    && AimMath.Separation(gaze, target) <= ReleaseCone;

            if (locked)
            {
                State = AimState.Locked;
            }
            else
            {
                float cone = State == AimState.Nudge ? ReleaseCone : LockCone;
                State = AimMath.Separation(gaze, baseAim) <= cone ? AimState.Nudge : AimState.Free;
            }

            Vector2 goal = State == AimState.Locked ? target
                : State == AimState.Nudge ? gaze
                : baseAim;
            Aim = Vector2.MoveTowards(Aim, goal, PullDegreesPerSecond * dt);
            return State;
        }
    }
}
