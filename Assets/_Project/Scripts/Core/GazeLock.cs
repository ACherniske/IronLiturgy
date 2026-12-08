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

    /// <summary>How the pilot aims (the settings screen's AIM row).</summary>
    public enum AimMode
    {
        /// <summary>Default: the stick swings and twists; the head nudges, locks and (head-led) pitches.</summary>
        StickHeadLock,
        /// <summary>The stick does all the aiming: no head lock, nudge, head pitch or range flick.</summary>
        StickOnly,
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

        /// <summary>
        /// Seconds for the effective aim to cover about two thirds of the way to its goal (an ease,
        /// still no faster than <see cref="PullDegreesPerSecond"/>). 0 is the plain capped pull.
        /// </summary>
        public float PullSeconds { get; set; }

        /// <summary>With an ease: inside this many degrees the aim lands exactly on its goal.</summary>
        public float PullStopBand { get; set; } = 0.05f;

        /// <summary>
        /// Half width (yaw degrees) of the box round the stick's aim where the gaze takes over:
        /// it nudges the aim, or locks a target it rests on. 0 (or a 0 <see cref="ZoneHalfPitch"/>):
        /// the round <see cref="LockCone"/>/<see cref="ReleaseCone"/> round the aim instead.
        /// </summary>
        public float ZoneHalfYaw { get; set; }

        /// <summary>Half height (pitch degrees) of the take-over box.</summary>
        public float ZoneHalfPitch { get; set; }

        /// <summary>Degrees past the box's edge the gaze must stray to leave it, so it never flickers.</summary>
        public float ZoneMargin { get; set; } = 2f;

        /// <summary>The gaze is inside the take-over box round <paramref name="centre"/> (plus the margin when <paramref name="leaving"/>).</summary>
        public bool InZone(Vector2 gaze, Vector2 centre, bool leaving)
        {
            float margin = leaving ? ZoneMargin : 0f;
            return Mathf.Abs(Mathf.DeltaAngle(centre.x, gaze.x)) <= ZoneHalfYaw + margin
                && Mathf.Abs(gaze.y - centre.y) <= ZoneHalfPitch + margin;
        }

        /// <summary>
        /// Off (stick-only aim): the head neither nudges nor locks, so <see cref="State"/> is
        /// <see cref="AimState.Free"/> from the next <see cref="Update"/>, whatever the inputs.
        /// </summary>
        public bool Enabled { get; set; } = true;

        /// <summary>What the effective aim is following.</summary>
        public AimState State { get; private set; }

        /// <summary>The effective aim the reticle and cannon use.</summary>
        public Vector2 Aim { get; private set; }

        private bool _armed = true;
        private bool _tracking = true;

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

            bool boxed = ZoneHalfYaw > 0f && ZoneHalfPitch > 0f;
            bool lockable = hasTarget && targetInWindow;
            bool locked = !Enabled ? false
                : State == AimState.Locked
                ? lockable && stick < BreakStick && AimMath.Separation(gaze, target) <= ReleaseCone
                : lockable && _armed
                    && (boxed ? InZone(gaze, baseAim, false) : AimMath.Separation(gaze, Aim) <= LockCone)
                    // Only enter where staying is possible, or it flips every other frame.
                    && AimMath.Separation(gaze, target) <= ReleaseCone;

            if (locked)
            {
                State = AimState.Locked;
            }
            else
            {
                bool leaving = State == AimState.Nudge;
                bool near = Enabled && (boxed
                    ? InZone(gaze, baseAim, leaving)
                    : AimMath.Separation(gaze, baseAim) <= (leaving ? ReleaseCone : LockCone));
                State = near ? AimState.Nudge : AimState.Free;
            }

            Vector2 goal = State == AimState.Locked ? target
                : State == AimState.Nudge ? gaze
                : baseAim;
            if (PullSeconds <= 0f)
            {
                Aim = Vector2.MoveTowards(Aim, goal, PullDegreesPerSecond * dt);
            }
            else if (State == AimState.Free && (_tracking || (goal - Aim).magnitude <= PullStopBand))
            {
                // Caught up with the stick's aim: follow it with no lag (head-led pitch already eases it).
                _tracking = true;
                Aim = goal;
            }
            else
            {
                _tracking = false;
                Vector2 step = (goal - Aim) * (1f - Mathf.Exp(-dt / PullSeconds));
                Aim += Vector2.ClampMagnitude(step, PullDegreesPerSecond * dt);
                if ((goal - Aim).magnitude <= PullStopBand) Aim = goal;
            }
            return State;
        }
    }
}
