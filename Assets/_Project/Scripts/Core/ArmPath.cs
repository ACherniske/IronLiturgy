using System;
using UnityEngine;

namespace IronLiturgy.Core
{
    /// <summary>The swing arm's joint angles at one point of its path, in degrees.</summary>
    public struct ArmPose
    {
        /// <summary>The upper link's swing about the bracket's +Y.</summary>
        public float ShoulderYaw;
        /// <summary>The forearm's swing about +Y, relative to the upper link.</summary>
        public float ElbowYaw;
        /// <summary>The screen's turn about +Y, relative to the forearm.</summary>
        public float ScreenYaw;
        /// <summary>The screen's tilt about its own +X, after its yaw.</summary>
        public float ScreenTilt;

        public ArmPose(float shoulderYaw, float elbowYaw, float screenYaw, float screenTilt)
        {
            ShoulderYaw = shoulderYaw; ElbowYaw = elbowYaw; ScreenYaw = screenYaw; ScreenTilt = screenTilt;
        }

        public static ArmPose Lerp(ArmPose a, ArmPose b, float t) => new ArmPose(
            a.ShoulderYaw + (b.ShoulderYaw - a.ShoulderYaw) * t,
            a.ElbowYaw + (b.ElbowYaw - a.ElbowYaw) * t,
            a.ScreenYaw + (b.ScreenYaw - a.ScreenYaw) * t,
            a.ScreenTilt + (b.ScreenTilt - a.ScreenTilt) * t);
    }

    /// <summary>
    /// The settings screen's swing arm on one designed path (design D7.2, approach C). One number,
    /// <see cref="Value"/>, from 0 (stowed) to 1 (deployed), poses the whole arm: the poses at
    /// <c>stops</c> are designed, and between stops each angle runs in a straight line.
    /// While grabbed, the hand sets <see cref="Goal"/>: the path number whose handle point is nearest the
    /// hand (less the offset it was grabbed at), found by stepping along the path from where it is, so a
    /// hand that leaves the path moves the number only by its motion along it. <see cref="Value"/> follows
    /// the goal at <see cref="MaxSpeed"/> at most (it has some weight). Going out past
    /// <see cref="LatchAt"/> it latches at 1; going in past <see cref="StowAt"/> it stows at 0; at either end it holds until the hand pulls
    /// more than <see cref="BreakOut"/> away (so jolts never shake it loose). Let go, it stays.
    /// Positions are in the bracket's frame: the shoulder hinge at the origin, links along +Z.
    /// </summary>
    public sealed class ArmPath
    {
        const int NewtonSteps = 8;
        const float Probe = 1e-3f;

        readonly float _upper, _fore;
        readonly float[] _stops;
        readonly ArmPose[] _poses;

        bool _grabbed;
        Vector3 _grabOffset;   // hand minus handle at the grab
        float _handT;          // the path number nearest the hand, before the end detents
        float _value;

        /// <summary>Highest speed along the path, in path numbers per second.</summary>
        public float MaxSpeed = 2.5f;
        /// <summary>Going out, reaching this latches the arm at 1.</summary>
        public float LatchAt = 0.97f;
        /// <summary>Going in, reaching this stows the arm at 0 (the latch's mirror).</summary>
        public float StowAt = 0.03f;
        /// <summary>How far (in path numbers) the hand must pull from a latched or stowed end to move it.</summary>
        public float BreakOut = 0.08f;
        /// <summary>The handle's place in the screen's frame (after the screen's yaw and tilt).</summary>
        public Vector3 HandleOffset;

        /// <param name="upperLength">Shoulder to elbow, metres.</param>
        /// <param name="foreLength">Elbow to the screen's pivot, metres.</param>
        /// <param name="stops">Path numbers, rising, from 0 to 1.</param>
        /// <param name="poses">The pose at each stop.</param>
        public ArmPath(float upperLength, float foreLength, float[] stops, ArmPose[] poses)
        {
            if (stops == null || poses == null || stops.Length == 0 || stops.Length != poses.Length)
                throw new ArgumentException("one pose per stop, at least one stop");
            for (int i = 1; i < stops.Length; i++)
                if (!(stops[i] > stops[i - 1])) throw new ArgumentException("stops must rise", nameof(stops));
            _upper = upperLength;
            _fore = foreLength;
            _stops = (float[])stops.Clone();
            _poses = (ArmPose[])poses.Clone();
            IsStowed = true;
        }

        /// <summary>
        /// Where the arm is, 0 (stowed) to 1 (deployed). Setting it (say, to restore a saved pose) clamps
        /// it, moves the goal with it, and latches or stows it at an end.
        /// </summary>
        public float Value
        {
            get => _value;
            set
            {
                if (float.IsNaN(value)) return;
                _value = Mathf.Clamp01(value);
                Goal = _value;
                _handT = _value;
                IsLatched = _value >= 1f;
                IsStowed = _value <= 0f;
            }
        }

        /// <summary>Where the hand is taking it.</summary>
        public float Goal { get; private set; }

        /// <summary>Latched open at 1.</summary>
        public bool IsLatched { get; private set; }

        /// <summary>Stowed flush at 0.</summary>
        public bool IsStowed { get; private set; }

        public bool IsGrabbed => _grabbed;

        /// <summary>The pose at <see cref="Value"/>.</summary>
        public ArmPose Pose() => PoseAt(_value);

        /// <summary>The pose at path number <paramref name="t"/> (clamped to the stops).</summary>
        public ArmPose PoseAt(float t)
        {
            if (t <= _stops[0]) return _poses[0];
            int last = _stops.Length - 1;
            if (t >= _stops[last]) return _poses[last];
            int i = 1;
            while (_stops[i] < t) i++;
            float f = (t - _stops[i - 1]) / (_stops[i] - _stops[i - 1]);
            return ArmPose.Lerp(_poses[i - 1], _poses[i], f);
        }

        /// <summary>The handle's position at path number <paramref name="t"/>, in the bracket's frame.</summary>
        public Vector3 HandleAt(float t)
        {
            var p = PoseAt(t);
            var q = Quaternion.Euler(0f, p.ShoulderYaw, 0f);
            var at = q * new Vector3(0f, 0f, _upper);
            q *= Quaternion.Euler(0f, p.ElbowYaw, 0f);
            at += q * new Vector3(0f, 0f, _fore);
            q *= Quaternion.Euler(0f, p.ScreenYaw, 0f) * Quaternion.Euler(p.ScreenTilt, 0f, 0f);
            return at + q * HandleOffset;
        }

        /// <summary>A hand closes on the handle at <paramref name="localHand"/> (bracket frame).</summary>
        public void BeginGrab(Vector3 localHand)
        {
            if (!Finite(localHand)) return;
            _grabbed = true;
            _grabOffset = localHand - HandleAt(_value);
            _handT = _value;
        }

        /// <summary>The grabbing hand moved: set the goal to the path number nearest it.</summary>
        public void Drag(Vector3 localHand)
        {
            if (!_grabbed || !Finite(localHand)) return;
            _handT = Nearest(localHand - _grabOffset, _handT);

            if (IsLatched && _handT > 1f - BreakOut) Goal = 1f;
            else if (IsStowed && _handT < BreakOut) Goal = 0f;
            else Goal = _handT;
        }

        /// <summary>The hand let go: the arm stays where it is (a stiff hinge).</summary>
        public void EndGrab()
        {
            _grabbed = false;
            Goal = _value;
        }

        /// <summary>Moves toward the goal at the capped speed; latches going out, stows at 0.</summary>
        public void Tick(float dt)
        {
            if (!(dt > 0f) || float.IsInfinity(dt)) return;
            float before = _value;
            float step = MaxSpeed * dt;
            _value = Goal > _value ? Math.Min(Goal, _value + step) : Math.Max(Goal, _value - step);

            if (_value > before && _value >= LatchAt)
            {
                _value = 1f;
                Goal = 1f;
                IsLatched = true;
            }
            else if (_value < 1f) IsLatched = false;

            if (_value < before && _value <= StowAt)
            {
                // A hand pushing home lands near 0, never on it: the catch takes it the rest of the way.
                _value = 0f;
                Goal = 0f;
            }
            IsStowed = _value <= 0f;
        }

        /// <summary>Gauss-Newton steps along the path from <paramref name="t"/> toward the point nearest <paramref name="target"/>.</summary>
        float Nearest(Vector3 target, float t)
        {
            t = Mathf.Clamp01(t);
            for (int i = 0; i < NewtonSteps; i++)
            {
                float a = Math.Max(0f, t - Probe), b = Math.Min(1f, t + Probe);
                Vector3 tangent = (HandleAt(b) - HandleAt(a)) / (b - a);
                float len2 = tangent.sqrMagnitude;
                if (len2 < 1e-12f) break;   // a still stretch of path: nothing to follow
                float next = Mathf.Clamp01(t + Vector3.Dot(target - HandleAt(t), tangent) / len2);
                if (Math.Abs(next - t) < 1e-6f) { t = next; break; }
                t = next;
            }
            return t;
        }

        static bool Finite(Vector3 v) =>
            !(float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) ||
              float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z));
    }
}
