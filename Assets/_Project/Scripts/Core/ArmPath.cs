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
        /// <summary>The parallelogram's lift, 0 (level) up: it raises the elbow and keeps the forearm level.</summary>
        public float Lift;
        /// <summary>The whole arm's slide straight down the bracket's -Y, metres (the overhead hatch mount, design 7).</summary>
        public float Drop;

        public ArmPose(float shoulderYaw, float elbowYaw, float screenYaw, float screenTilt)
        {
            ShoulderYaw = shoulderYaw; ElbowYaw = elbowYaw; ScreenYaw = screenYaw; ScreenTilt = screenTilt; Lift = 0f; Drop = 0f;
        }

        public ArmPose(float shoulderYaw, float lift, float elbowYaw, float screenYaw, float screenTilt)
        {
            ShoulderYaw = shoulderYaw; ElbowYaw = elbowYaw; ScreenYaw = screenYaw; ScreenTilt = screenTilt; Lift = lift; Drop = 0f;
        }

        public ArmPose(float shoulderYaw, float lift, float elbowYaw, float screenYaw, float screenTilt, float drop)
        {
            ShoulderYaw = shoulderYaw; ElbowYaw = elbowYaw; ScreenYaw = screenYaw; ScreenTilt = screenTilt; Lift = lift; Drop = drop;
        }

        public static ArmPose Lerp(ArmPose a, ArmPose b, float t) => new ArmPose(
            a.ShoulderYaw + (b.ShoulderYaw - a.ShoulderYaw) * t,
            a.ElbowYaw + (b.ElbowYaw - a.ElbowYaw) * t,
            a.ScreenYaw + (b.ScreenYaw - a.ScreenYaw) * t,
            a.ScreenTilt + (b.ScreenTilt - a.ScreenTilt) * t)
        {
            Lift = a.Lift + (b.Lift - a.Lift) * t,
            Drop = a.Drop + (b.Drop - a.Drop) * t,
        };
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
    /// more than <see cref="BreakOut"/> away (so jolts never shake it loose). Let go, it stays, unless nearer home than <see cref="HomeAt"/>: then it goes home (design 13). <see cref="SendHome"/> takes it home by itself at <see cref="HomeSpeed"/> (the chair folding the sticks up), <see cref="Stop"/> ends that trip where it is.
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
        /// <summary>The screen's hinge from the yoke's swivel, in the yoke's frame (it turns with the screen's yaw).</summary>
        public Vector3 ScreenPivot;
        /// <summary>Let go nearer home than this (in path numbers), it goes home by itself: the return assist.</summary>
        public float HomeAt = 0.15f;
        /// <summary>The trip home's speed, path numbers per second: one second end to end.</summary>
        public float HomeSpeed = 1f;
        /// <summary>
        /// The overhead hatch (headset check, owner 2026-12-08): a hand pulled straight down the bracket's -Y runs
        /// the whole path, its fall since the grab taken as distance along the handle's path (so the bar comes
        /// down with the hand through the drop, and the flip runs on as the hand keeps pulling); pushed up, back.
        /// A hand that rides the bar still moves it by the nearest point; whichever has gone further from where
        /// the hand took it wins.
        /// </summary>
        public bool PullDown;

        const int ArcSamples = 64;
        readonly float[] _arc = new float[ArcSamples + 1];   // the handle's path length from 0 to i / ArcSamples
        Vector3 _grabHand;
        float _grabT, _grabS;

        /// <summary>On its way home by itself (<see cref="SendHome"/>).</summary>
        public bool IsHoming { get; private set; }

        /// <summary>On its way out by itself (<see cref="SendOut"/>).</summary>
        public bool IsSendingOut { get; private set; }

        /// <summary>Sends it home by itself at <see cref="HomeSpeed"/>. Ignored while grabbed.</summary>
        public void SendHome()
        {
            if (_grabbed || IsStowed) return;
            IsSendingOut = false;
            IsHoming = true;
            Goal = 0f;
        }

        /// <summary>Sends it out by itself at <see cref="HomeSpeed"/>, to latch at 1 (the menu button). Ignored while grabbed or latched.</summary>
        public void SendOut()
        {
            if (_grabbed || IsLatched) return;
            IsHoming = false;
            IsSendingOut = true;
            Goal = 1f;
        }

        /// <summary>Stops a trip home or out where it is.</summary>
        public void Stop()
        {
            if (!IsHoming && !IsSendingOut) return;
            IsHoming = false;
            IsSendingOut = false;
            Goal = _value;
        }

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
                IsHoming = false;
                IsSendingOut = false;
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
            float lift = p.Lift * Mathf.Deg2Rad;
            var q = Quaternion.Euler(0f, p.ShoulderYaw, 0f);
            // The parallelogram: the elbow rises on a circle and the forearm stays level; the drop slides it all down.
            var at = new Vector3(0f, -p.Drop, 0f) + q * new Vector3(0f, _upper * Mathf.Sin(lift), _upper * Mathf.Cos(lift));
            q *= Quaternion.Euler(0f, p.ElbowYaw, 0f);
            at += q * new Vector3(0f, 0f, _fore);
            q *= Quaternion.Euler(0f, p.ScreenYaw, 0f);
            at += q * ScreenPivot;
            q *= Quaternion.Euler(p.ScreenTilt, 0f, 0f);
            return at + q * HandleOffset;
        }

        /// <summary>A hand closes on the handle at <paramref name="localHand"/> (bracket frame).</summary>
        public void BeginGrab(Vector3 localHand)
        {
            if (!Finite(localHand)) return;
            _grabbed = true;
            IsHoming = false;
            IsSendingOut = false;
            Goal = _value;   // a hand taking it mid-trip holds it where it is
            _grabOffset = localHand - HandleAt(_value);
            _handT = _value;
            _grabHand = localHand;
            _grabT = _value;
            if (PullDown)
            {
                MeasureArc();
                _grabS = ArcAt(_value);
            }
        }

        /// <summary>The grabbing hand moved: set the goal to the path number nearest it.</summary>
        public void Drag(Vector3 localHand)
        {
            if (!_grabbed || !Finite(localHand)) return;
            float near = Nearest(localHand - _grabOffset, _handT);
            if (PullDown && _arc[ArcSamples] > 1e-6f)
            {
                float pulled = AtArc(_grabS + (_grabHand.y - localHand.y));
                _handT = Math.Abs(pulled - _grabT) > Math.Abs(near - _grabT) ? pulled : near;
            }
            else _handT = near;

            if (IsLatched && _handT > 1f - BreakOut) Goal = 1f;
            else if (IsStowed && _handT < BreakOut) Goal = 0f;
            else Goal = _handT;
        }

        /// <summary>The hand let go: the arm stays where it is (a stiff hinge).</summary>
        public void EndGrab()
        {
            _grabbed = false;
            // Near home it goes home by itself (the return assist); anywhere else it stays.
            Goal = _value > 0f && _value < HomeAt ? 0f : _value;
        }

        /// <summary>Moves toward the goal at the capped speed; latches going out, stows at 0.</summary>
        public void Tick(float dt)
        {
            if (!(dt > 0f) || float.IsInfinity(dt)) return;
            float before = _value;
            float step = (IsHoming || IsSendingOut ? HomeSpeed : MaxSpeed) * dt;
            _value = Goal > _value ? Math.Min(Goal, _value + step) : Math.Max(Goal, _value - step);

            if (_value > before && _value >= LatchAt)
            {
                _value = 1f;
                Goal = 1f;
                IsLatched = true;
                IsSendingOut = false;
            }
            else if (_value < 1f) IsLatched = false;

            if (_value < before && _value <= StowAt)
            {
                // A hand pushing home lands near 0, never on it: the catch takes it the rest of the way.
                _value = 0f;
                Goal = 0f;
            }
            IsStowed = _value <= 0f;
            if (IsStowed) IsHoming = false;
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

        // The handle's path length from 0 to each sample (no allocation: the table is the path's own).
        void MeasureArc()
        {
            Vector3 last = HandleAt(0f);
            _arc[0] = 0f;
            for (int i = 1; i <= ArcSamples; i++)
            {
                Vector3 p = HandleAt((float)i / ArcSamples);
                _arc[i] = _arc[i - 1] + Vector3.Distance(p, last);
                last = p;
            }
        }

        float ArcAt(float t)
        {
            float x = Mathf.Clamp01(t) * ArcSamples;
            int i = Math.Min((int)x, ArcSamples - 1);
            return _arc[i] + (_arc[i + 1] - _arc[i]) * (x - i);
        }

        // The path number a length <paramref name="s"/> along the handle's path, clamped to the ends.
        float AtArc(float s)
        {
            if (s <= 0f) return 0f;
            if (s >= _arc[ArcSamples]) return 1f;
            int i = 1;
            while (_arc[i] < s) i++;
            float span = _arc[i] - _arc[i - 1];
            float f = span > 1e-9f ? (s - _arc[i - 1]) / span : 0f;
            return (i - 1 + f) / ArcSamples;
        }

        static bool Finite(Vector3 v) =>
            !(float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) ||
              float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z));
    }
}
