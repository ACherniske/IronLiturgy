using System;
using UnityEngine;

namespace IronLiturgy.Core
{
    /// <summary>
    /// Swings the arm cannon with the right stick inside a small window, and twists the
    /// torso when the arm is held against its yaw stop. Pure rules with no Unity objects,
    /// so they are unit-tested in the Editor. Angles are degrees, rates degrees per second.
    /// </summary>
    public sealed class AimSwing
    {
        /// <summary>Arm yaw stop either side of the torso's forward.</summary>
        public float YawLimit { get; set; } = 20f;

        /// <summary>Lowest arm pitch (negative is down).</summary>
        public float PitchMin { get; set; } = -10f;

        /// <summary>Highest arm pitch.</summary>
        public float PitchMax { get; set; } = 20f;

        /// <summary>Arm swing speed at full stick. The arm has no ease.</summary>
        public float ArmDegreesPerSecond { get; set; } = 45f;

        /// <summary>Each stick axis below this reads 0.</summary>
        public float Deadzone { get; set; } = 0.15f;

        /// <summary>Torso twist stop either side of the hull's forward.</summary>
        public float TwistLimit { get; set; } = 45f;

        /// <summary>Torso twist speed at full stick.</summary>
        public float TwistDegreesPerSecond { get; set; } = 30f;

        /// <summary>Seconds for the twist to spin up from rest to full rate (and to wind down); 0 is instant.</summary>
        public float TwistEaseSeconds { get; set; } = 0.25f;

        /// <summary>Comfort cap: hull turn rate plus twist rate stays within this.</summary>
        public float ViewRateCap { get; set; } = 35f;

        /// <summary>The stick-set arm aim (yaw, pitch) against the torso. Starts (0, 0).</summary>
        public Vector2 Aim { get; private set; }

        /// <summary>Torso twist against the hull. Starts 0; never recentres by itself.</summary>
        public float Twist { get; private set; }

        /// <summary>Current twist rate; positive twists right.</summary>
        public float TwistRate { get; private set; }

        /// <summary>The arm is at a yaw stop and the stick pushes further that way.</summary>
        public bool YawPinned { get; private set; }

        /// <summary>
        /// Feed this frame's stick (-1..1; x right, y up) and the hull's turn rate this frame
        /// (degrees per second, right positive). Returns the twist change in degrees this frame.
        /// </summary>
        public float Update(Vector2 stick, float hullYawRate, float dt)
        {
            LegDrag = 0f;
            SnappedThisFrame = false;

            // A paused frame changes nothing (and an instant ease times dt 0 would be NaN).
            if (!(dt > 0f)) return 0f;

            float sx = Math.Abs(stick.x) < Deadzone ? 0f : stick.x;
            // Head-led pitch: the stick's forward-back is a range flick, never a pitch.
            float sy = PitchFollowsHead || Math.Abs(stick.y) < Deadzone ? 0f : stick.y;

            // The stick moves the arm inside its window. A yaw a lock left outside the window
            // (see HoldAim) stays until the stick brings it back in; it never goes further out.
            Vector2 moved = Aim + new Vector2(sx, sy) * (ArmDegreesPerSecond * dt);
            Aim = new Vector2(
                Mathf.Clamp(moved.x, Math.Min(-YawLimit, Aim.x), Math.Max(YawLimit, Aim.x)),
                Mathf.Clamp(moved.y, PitchMin, PitchMax));

            YawPinned = (sx > 0f && Aim.x >= YawLimit) || (sx < 0f && Aim.x <= -YawLimit);

            // Pushing into a stop is the pilot taking the torso back; otherwise a return heads home.
            if (YawPinned) Returning = false;

            // A swing past centre ends once the torso stops heading home (it may come to rest
            // just short of centre, and then winds home as a normal return).
            if (_swingPast && Math.Sign(TwistRate) != -Math.Sign(Twist)) _swingPast = false;

            // Snap twist: the torso moves only by whole steps (and by B's smooth return).
            // The trigger hears every Snap frame, the return's too, so a let-go always rearms it.
            if (TwistMode == TurnMode.Snap)
            {
                bool fire = _snapTrigger.Update(YawPinned ? Math.Abs(sx) : 0f);
                if (!Returning) return SnapStep(sx, fire);
            }

            float assist = AssistRate(dt);
            float target = YawPinned ? sx * TwistDegreesPerSecond
                : Returning && !_swingPast ? -Math.Sign(Twist) * TwistDegreesPerSecond
                : assist;
            float accel = TwistEaseSeconds > 0f ? TwistDegreesPerSecond / TwistEaseSeconds : float.PositiveInfinity;
            float rate = SpeedRamp.Step(TwistRate, target, accel * dt);

            // (a) Wind down onto the stop: no faster than the ease could brake from.
            if (rate != 0f)
            {
                bool homing = Returning && !_swingPast && Math.Sign(rate) == -Math.Sign(Twist);
                // With the legs following at the stop there is no stop to brake for.
                float left = homing ? Math.Abs(Twist)
                    : LegsFollowAtStop ? float.PositiveInfinity
                    : rate > 0f ? TwistLimit - Twist : TwistLimit + Twist;
                float brakeCap = float.IsPositiveInfinity(accel)
                    ? float.PositiveInfinity
                    : Mathf.Sqrt(2f * accel * Math.Max(0f, left));
                rate = Mathf.Clamp(rate, -brakeCap, brakeCap);
            }

            // (b) Comfort: the twist gives way at once so hull + twist stays inside the cap.
            // It only gives way (down to 0), never reverses: a hull turn faster than the cap
            // on its own (a snap turn reads as thousands of deg/s for one frame) must not
            // fling the torso the other way.
            rate = Mathf.Clamp(
                rate,
                Math.Min(0f, -ViewRateCap - hullYawRate),
                Math.Max(0f, ViewRateCap - hullYawRate));

            float before = Twist;
            float next = Twist + rate * dt;

            // A swing past carries on over centre and comes back from the other side.
            if (_swingPast && next != 0f && Math.Sign(next) != Math.Sign(before))
            {
                _swingPast = false;
            }
            // A return lands exactly on centre and stops there (the brake leaves a hair to cover).
            else if (Returning && (next == 0f || Math.Sign(next) != Math.Sign(before)))
            {
                Twist = 0f;
                TwistRate = 0f;
                Returning = false;
                return -before;
            }

            // Legs follow at the stop: the torso stays on it and the rest of this frame's turn goes
            // to the legs, so the view turns on at the same rate with no jolt at the hand-over.
            if (LegsFollowAtStop && rate != 0f && Math.Abs(next) >= TwistLimit && Math.Sign(rate) == Math.Sign(next))
            {
                float stop = Math.Sign(next) * TwistLimit;
                LegDrag = next - stop;
                Twist = stop;
                TwistRate = rate;
                return Twist - before;
            }

            Twist = Mathf.Clamp(next, -TwistLimit, TwistLimit);
            TwistRate = Math.Abs(Twist) >= TwistLimit && Math.Sign(rate) == Math.Sign(Twist) ? 0f : rate;
            return Twist - before;
        }

        /// <summary>
        /// Smooth: the stick at the stop turns the torso at an eased rate. Snap (settings D6.4):
        /// each tilt past 75 % turns it one <see cref="SnapDegrees"/> step at once; the next step
        /// waits for the stick to come back under 25 %. B's return is smooth in both.
        /// </summary>
        public TurnMode TwistMode
        {
            get => _twistMode;
            set
            {
                if (value == _twistMode) return;
                _twistMode = value;
                // A tilt already held into the stop when the mode changes is not a snap: the next
                // step needs a fresh one. Otherwise the trigger starts ready.
                _snapTrigger.SetArmed(!YawPinned);
            }
        }

        TurnMode _twistMode = TurnMode.Smooth;

        /// <summary>Snap twist: degrees per step.</summary>
        public float SnapDegrees { get; set; } = 30f;

        /// <summary>A snap step happened this frame (for the thud and the vignette).</summary>
        public bool SnappedThisFrame { get; private set; }

        readonly ThresholdTrigger _snapTrigger = new ThresholdTrigger(0.75f, 0.25f);

        // One snap frame (fire: the trigger fired; only a pinned arm feeds it the stick, an unpinned
        // one reads 0, which rearms it). No ease, no comfort cap, no torso assist: the torso holds
        // between steps.
        float SnapStep(float sx, bool fire)
        {
            TwistRate = 0f;
            _assisting = false;
            _assistHeld = 0f;

            if (!fire) return 0f;

            float before = Twist;
            float next = Twist + Math.Sign(sx) * SnapDegrees;
            if (LegsFollowAtStop && Math.Abs(next) > TwistLimit)
            {
                float stop = Math.Sign(next) * TwistLimit;
                LegDrag = next - stop;
                Twist = stop;
            }
            else
            {
                Twist = Mathf.Clamp(next, -TwistLimit, TwistLimit);
            }

            // A step that could not move (on a hard stop) is no snap: no thud, no vignette.
            SnappedThisFrame = Twist != before || LegDrag != 0f;
            return Twist - before;
        }

        /// <summary>The torso is winding back to centre by itself (see <see cref="ReturnToCentre"/>).</summary>
        public bool Returning { get; private set; }

        /// <summary>
        /// Winds the torso back to 0 at the twist rate, with the same ease and braking, and
        /// stops exactly there. Pushing the arm into a yaw stop hands control back to the stick.
        /// If the torso is already swinging home too fast to stop on centre, it eases down,
        /// swings a little past, and comes back, rather than braking harder than the ease.
        /// </summary>
        public void ReturnToCentre()
        {
            if (Twist == 0f || Returning) return;
            Returning = true;

            // Already heading home too fast to stop on centre: braking hard would jolt the view,
            // so ease down at the normal rate, swing a little past, and come back.
            float accel = TwistEaseSeconds > 0f ? TwistDegreesPerSecond / TwistEaseSeconds : float.PositiveInfinity;
            _swingPast = !float.IsPositiveInfinity(accel)
                && Math.Sign(TwistRate) == -Math.Sign(Twist)
                && TwistRate * TwistRate / (2f * accel) > Math.Abs(Twist);
        }

        bool _swingPast;

        /// <summary>Torso assist: seconds a plate must stay past the lock reach before the torso turns toward it (a glance turns nothing).</summary>
        public float AssistDelay { get; set; } = 0.3f;

        /// <summary>Torso assist: the turn rate is the degrees still to go over this (an ease-in to the stop), capped at the twist rate.</summary>
        public float AssistSeconds { get; set; } = 0.5f;

        /// <summary>Torso assist: degrees inside the lock reach the plate is brought to, so the lock starts and holds.</summary>
        public float AssistInset { get; set; } = 1f;

        /// <summary>Yaw (either side of the torso's forward) inside which a new lock may start: the arm's reach less the gain margin.</summary>
        public float LockReach => Math.Max(YawLimit, ArmYawAllowance) - LockGainMargin;

        float _assistGoal = float.NaN;
        float _assistHeld;
        bool _assisting;
        bool _assistBlocked;

        /// <summary>
        /// Torso assist (owner ruling 2026-11-28): the yaw against the torso of a plate the pilot
        /// looks at (NaN: none). Set every frame before <see cref="Update"/>. Past the
        /// <see cref="LockReach"/> for <see cref="AssistDelay"/>, the torso turns toward it, with the
        /// twist's ease and comfort cap, until it sits <see cref="AssistInset"/> inside. The stick
        /// wins while it twists; a return to centre stops the assist until the goal clears.
        /// </summary>
        public void SetTwistAssist(float goalYaw)
        {
            _assistGoal = goalYaw;
        }

        // The twist rate the assist asks for this frame (0: none).
        float AssistRate(float dt)
        {
            if (float.IsNaN(_assistGoal))
            {
                _assistHeld = 0f;
                _assisting = false;
                _assistBlocked = false;
                return 0f;
            }

            float inner = Math.Max(0f, LockReach - AssistInset);
            float beyond = _assistGoal - Mathf.Clamp(_assistGoal, -inner, inner);
            bool outside = Math.Abs(_assistGoal) > LockReach;
            if (Returning) _assistBlocked = true;
            if (YawPinned || _assistBlocked || Math.Abs(beyond) < 0.05f)
            {
                _assisting = false;
                _assistHeld = 0f;
                return 0f;
            }

            if (!_assisting)
            {
                _assistHeld = outside ? _assistHeld + dt : 0f;
                if (_assistHeld < AssistDelay) return 0f;
                _assisting = true;
            }

            return Mathf.Clamp(beyond / Math.Max(1e-3f, AssistSeconds), -TwistDegreesPerSecond, TwistDegreesPerSecond);
        }

        /// <summary>
        /// Arm yaw either side that the lock, the head nudge and the toe-in may use, even when the
        /// stick's own window (<see cref="YawLimit"/>) is 0 and the gun is pinned to the torso.
        /// </summary>
        public float ArmYawAllowance { get; set; } = 6f;

        /// <summary>
        /// Modern drive: at a twist stop the legs step round so the torso can keep turning.
        /// Off, the stop is a hard stop as before.
        /// </summary>
        public bool LegsFollowAtStop { get; set; }

        /// <summary>
        /// Degrees the legs must turn this frame, the same way as the twist, because the torso is
        /// on its stop and the stick (or the twist's ease-out) still turns that way. 0 unless
        /// <see cref="LegsFollowAtStop"/> is set.
        /// </summary>
        public float LegDrag { get; private set; }

        /// <summary>An aim pulled inside the arm's real reach: yaw within the larger of the stick window and the allowance, pitch within the window.</summary>
        public Vector2 ClampArm(Vector2 aim)
        {
            float yaw = Math.Max(YawLimit, ArmYawAllowance);
            return new Vector2(Mathf.Clamp(aim.x, -yaw, yaw), Mathf.Clamp(aim.y, PitchMin, PitchMax));
        }

        /// <summary>
        /// The legs turned under the torso by <paramref name="legYawDelta"/> degrees (right
        /// positive): the twist changes the opposite way so the torso, and the view, hold their
        /// heading. Clamped to the twist limit. A return to centre under way is cancelled while
        /// the pilot steers the legs (<paramref name="steering"/>), not by the legs easing to a
        /// stop after the stick is let go.
        /// </summary>
        /// <returns>
        /// The part of the leg turn the torso could not take up at its stop (same sign as
        /// <paramref name="legYawDelta"/>; 0 when it took it all). The legs must not turn this
        /// part, or it would turn the view.
        /// </returns>
        public float FollowLegs(float legYawDelta, bool steering)
        {
            if (legYawDelta == 0f) return 0f;
            float wanted = Twist - legYawDelta;
            Twist = Mathf.Clamp(wanted, -TwistLimit, TwistLimit);
            if (steering)
            {
                Returning = false;
                _swingPast = false;
            }
            return Twist - wanted;
        }

        /// <summary>The aim is inside the arm's real reach (see <see cref="ClampArm"/>), so a lock there can be held.</summary>
        public bool InArmReach(Vector2 aim)
        {
            float yaw = Math.Max(YawLimit, ArmYawAllowance);
            return Math.Abs(aim.x) <= yaw && aim.y >= PitchMin && aim.y <= PitchMax;
        }

        /// <summary>
        /// Degrees inside the arm's reach (yaw and pitch) that a new lock must start. A held lock
        /// keeps the full reach, so a target near the edge does not flicker locked and lost (review R4).
        /// </summary>
        public float LockGainMargin { get; set; } = 1f;

        /// <summary>A new lock may start here: <see cref="LockGainMargin"/> inside <see cref="InArmReach"/> on every edge.</summary>
        public bool InGainReach(Vector2 aim)
        {
            float yaw = Math.Max(YawLimit, ArmYawAllowance) - LockGainMargin;
            return Math.Abs(aim.x) <= yaw
                && aim.y >= PitchMin + LockGainMargin
                && aim.y <= PitchMax - LockGainMargin;
        }

        /// <summary>
        /// Head-led pitch (owner ruling 2026-11-27): the stick swings yaw only and
        /// <see cref="FollowHeadPitch"/> sets the gun's pitch. Off, the stick pitches as before.
        /// </summary>
        public bool PitchFollowsHead { get; set; }

        /// <summary>
        /// Degrees below <see cref="PitchMin"/> past which the head counts as looking down into the
        /// cockpit (gauges, levers): the gun holds its pitch there instead of following.
        /// </summary>
        public float HeadHoldBelow { get; set; } = 5f;

        /// <summary>Head-led pitch: seconds for the gun to cover about two thirds of the way to the head's pitch (an ease, not a snap).</summary>
        public float HeadPitchSeconds { get; set; } = 0.6f;

        /// <summary>Head-led pitch: the gun starts following only once the head is this many degrees away, so small looks stay quiet.</summary>
        public float HeadStartBand { get; set; } = 2f;

        /// <summary>Head-led pitch: inside this many degrees the gun lands exactly on the head's pitch and stops.</summary>
        public float HeadStopBand { get; set; } = 0.2f;

        /// <summary>Head-led pitch: looking more than this many degrees to the side of the gun (a side console, a side window) holds the pitch.</summary>
        public float HeadFollowYawCone { get; set; } = 25f;

        bool _followingHead;

        /// <summary>
        /// Head-led pitch: eases the gun's pitch toward the head's (<paramref name="gaze"/> is
        /// head-forward as yaw, pitch against the torso), no faster than the arm rate, inside the
        /// window. It holds while the head looks down into the cockpit or well off to the side, and
        /// ignores looks smaller than <see cref="HeadStartBand"/>.
        /// </summary>
        public void FollowHeadPitch(Vector2 gaze, float dt)
        {
            if (!PitchFollowsHead || !(dt > 0f)) return;
            if (gaze.y < PitchMin - HeadHoldBelow) return;                 // reading the cockpit: hold
            if (Math.Abs(gaze.x - Aim.x) > HeadFollowYawCone) return;      // looking off to the side: hold

            float goal = Mathf.Clamp(gaze.y, PitchMin, PitchMax);
            float error = goal - Aim.y;
            if (!_followingHead && Math.Abs(error) <= HeadStartBand) return;
            _followingHead = true;

            float step = error * (1f - Mathf.Exp(-dt / Math.Max(1e-4f, HeadPitchSeconds)));
            float cap = ArmDegreesPerSecond * dt;
            float next = Aim.y + Mathf.Clamp(step, -cap, cap);
            if (Math.Abs(goal - next) <= HeadStopBand)
            {
                next = goal;
                _followingHead = false;
            }

            Aim = new Vector2(Aim.x, next);
        }

        /// <summary>
        /// The stick's strength for breaking a lock (0..1). Head-led pitch counts side-to-side
        /// only, so a range flick forward or back never breaks a lock.
        /// </summary>
        public float StickStrength(Vector2 tilt)
        {
            return PitchFollowsHead ? Math.Min(1f, Math.Abs(tilt.x)) : Math.Min(1f, tilt.magnitude);
        }

        /// <summary>An aim pulled inside the arm's yaw and pitch window (the arm itself does not move).</summary>
        public Vector2 Clamp(Vector2 aim)
        {
            return new Vector2(
                Mathf.Clamp(aim.x, -YawLimit, YawLimit),
                Mathf.Clamp(aim.y, PitchMin, PitchMax));
        }

        /// <summary>Sets the arm aim, clamped to the yaw and pitch window (used while locked).</summary>
        public void SetAim(Vector2 aim)
        {
            Aim = Clamp(aim);
        }

        /// <summary>
        /// Keeps an aim a lock left behind, with yaw up to the arm's real reach (see
        /// <see cref="ClampArm"/>), so a broken lock leaves the gun where it was even when the
        /// stick's window is 0. A yaw outside the window stays until the stick brings it back in.
        /// </summary>
        public void HoldAim(Vector2 aim)
        {
            Aim = ClampArm(aim);
        }
    }
}
