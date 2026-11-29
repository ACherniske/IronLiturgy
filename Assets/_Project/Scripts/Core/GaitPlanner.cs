using System;
using UnityEngine;

namespace IronLiturgy.Core
{
    /// <summary>What kind of step a foot plant was.</summary>
    public enum StepKind
    {
        /// <summary>An ordinary walking step (forward or backward).</summary>
        Walk,
        /// <summary>A step taken as the legs turn on the spot or under a dragging torso.</summary>
        Turn,
        /// <summary>The last, soft step that brings the feet side by side as the mech stops.</summary>
        Square,
        /// <summary>A heavy landing: the end of a dash's roll, or a snap turn.</summary>
        Heavy,
    }

    /// <summary>A foot landing this frame. <see cref="Foot"/> is <see cref="Core.Foot.None"/> when nothing landed.</summary>
    public readonly struct FootPlant
    {
        /// <summary>The foot that landed, or <see cref="Core.Foot.None"/>.</summary>
        public readonly Foot Foot;
        /// <summary>Where it landed, mech-local metres: x right, y forward.</summary>
        public readonly Vector2 Position;
        public readonly StepKind Kind;
        /// <summary>How hard it landed, 0-1.</summary>
        public readonly float Strength;

        public FootPlant(Foot foot, Vector2 position, StepKind kind, float strength)
        {
            Foot = foot;
            Position = position;
            Kind = kind;
            Strength = strength;
        }
    }

    /// <summary>One frame of the gait.</summary>
    public readonly struct GaitFrame
    {
        /// <summary>The foot that landed this frame, if any.</summary>
        public readonly FootPlant Plant;
        /// <summary>The foot in the air, or <see cref="Foot.None"/> when both are down.</summary>
        public readonly Foot Swinging;
        /// <summary>How far through its swing the swinging foot is, 0-1 (0 when both are down).</summary>
        public readonly float Phase;
        /// <summary>Left foot, mech-local metres (x right, y forward).</summary>
        public readonly Vector2 Left;
        /// <summary>Right foot, mech-local metres (x right, y forward).</summary>
        public readonly Vector2 Right;
        /// <summary>Stopped, with the feet squared up.</summary>
        public readonly bool Resting;

        public GaitFrame(FootPlant plant, Foot swinging, float phase, Vector2 left, Vector2 right, bool resting)
        {
            Plant = plant;
            Swinging = swinging;
            Phase = phase;
            Left = left;
            Right = right;
            Resting = resting;
        }
    }

    /// <summary>
    /// The simulated walk: two virtual feet that lift, swing and plant under the moving, turning
    /// mech, so every footfall lines up with what the mech is doing. One foot swings at a time; a
    /// step completes every stride of travel (stride grows with speed) or every
    /// <see cref="TurnStepDegrees"/> of leg turn, never quicker than <see cref="MinSwingSeconds"/>.
    /// Stopping squares the feet with one soft step; rolling on a dash locks them, with one heavy
    /// landing when the roll ends; a snap turn squares them with one heavy landing.
    /// Pure rules with no Unity objects, so they are unit-tested in the Editor.
    /// </summary>
    public sealed class GaitPlanner
    {
        // Stride table: (speed m/s, stride m), linear between the points, clamped at both ends.
        static readonly float[] TableSpeed = { 0.5f, 2.5f, 4.0f };
        static readonly float[] TableStride = { 0.9f, 1.6f, 2.2f };

        const float SquareTolerance = 0.05f;   // feet closer than this front-to-back count as square

        Vector2 _left;
        Vector2 _right;
        Vector2 _liftFrom;
        Foot _swinging = Foot.None;
        Foot _lastPlanted = Foot.None;
        float _progress;
        float _walkShare;
        float _turnShare;
        float _idle;
        bool _squaring;
        float _squareTime;
        bool _rolling;
        bool _resting = true;
        GaitFrame _last;

        public GaitPlanner()
        {
            _left = new Vector2(-TrackWidth * 0.5f, 0f);
            _right = new Vector2(TrackWidth * 0.5f, 0f);
            _last = Frame(default);
        }

        /// <summary>Distance between the feet, side to side (m).</summary>
        public float TrackWidth { get; set; } = 1.4f;

        /// <summary>Degrees of leg turn per step when stepping round.</summary>
        public float TurnStepDegrees { get; set; } = 15f;

        /// <summary>The quickest a swing may be (s): caps the step rate on fast turns.</summary>
        public float MinSwingSeconds { get; set; } = 0.35f;

        /// <summary>How long the squaring step on a stop takes (s).</summary>
        public float SquareSeconds { get; set; } = 0.35f;

        /// <summary>How long the mech must be still before the feet square up (s).</summary>
        public float StopSettleSeconds { get; set; } = 0.3f;

        /// <summary>The speed at which a walking step lands at full strength (m/s).</summary>
        public float FastWalkSpeed { get; set; } = 4f;

        /// <summary>The stride (m) at a speed (m/s, either direction).</summary>
        public float StrideAt(float speed)
        {
            float s = Math.Abs(speed);
            if (s <= TableSpeed[0]) return TableStride[0];
            for (int i = 1; i < TableSpeed.Length; i++)
            {
                if (s <= TableSpeed[i])
                {
                    float t = (s - TableSpeed[i - 1]) / (TableSpeed[i] - TableSpeed[i - 1]);
                    return TableStride[i - 1] + t * (TableStride[i] - TableStride[i - 1]);
                }
            }
            return TableStride[TableStride.Length - 1];
        }

        /// <summary>
        /// One frame. <paramref name="forwardMetres"/>: how far the mech moved along its own forward
        /// axis (negative backward); <paramref name="yawDegrees"/>: how far the legs turned (positive
        /// right); <paramref name="rolling"/>: dashing or braking after a dash;
        /// <paramref name="snapped"/>: the legs snapped round this frame.
        /// </summary>
        public GaitFrame Update(float forwardMetres, float yawDegrees, bool rolling, bool snapped, float dt)
        {
            // A paused frame moves nothing.
            if (!(dt > 0f))
            {
                return _last = Frame(default);
            }

            if (snapped)
            {
                _last = Snap(yawDegrees);
                return _last;
            }

            if (rolling)
            {
                _last = Roll();
                return _last;
            }

            if (_rolling)
            {
                // The roll has ended: one heavy landing, then the walk picks up again.
                _rolling = false;
                Foot due = Other(_lastPlanted);
                _lastPlanted = due;
                _idle = 0f;
                _last = Frame(new FootPlant(due, FootPos(due), StepKind.Heavy, 1f));
                return _last;
            }

            Carry(forwardMetres, yawDegrees);

            float speed = forwardMetres / dt;
            float stride = StrideAt(speed);
            float walk = Math.Abs(forwardMetres) / stride;
            float turn = Math.Abs(yawDegrees) / TurnStepDegrees;
            float grow = Math.Min(walk + turn, dt / MinSwingSeconds);

            FootPlant plant = default;
            if (grow > 0f)
            {
                _idle = 0f;
                _squaring = false;
                plant = Step(grow, walk, turn, forwardMetres, yawDegrees, speed, stride);
            }
            else
            {
                _idle += dt;
                plant = Settle(dt);
            }

            _last = Frame(plant);
            return _last;
        }

        FootPlant Step(float grow, float walk, float turn, float forward, float yaw, float speed, float stride)
        {
            if (_swinging == Foot.None)
            {
                bool turning = turn > walk;
                _swinging = _resting && turning ? (yaw > 0f ? Foot.Right : Foot.Left) : Other(_lastPlanted);
                _liftFrom = FootPos(_swinging);
                _progress = 0f;
                _walkShare = 0f;
                _turnShare = 0f;
                _resting = false;
            }

            float share = walk + turn;
            _progress += grow;
            if (share > 0f)
            {
                _walkShare += grow * walk / share;
                _turnShare += grow * turn / share;
            }

            float ahead = forward > 0f ? stride * 0.5f : forward < 0f ? -stride * 0.5f : 0f;
            var target = new Vector2(Side(_swinging) * TrackWidth * 0.5f, ahead);

            if (_progress < 1f)
            {
                SetFoot(_swinging, Vector2.Lerp(_liftFrom, target, _progress));
                return default;
            }

            // The swing ends: the foot lands; any progress left over is dropped, so one frame never
            // plants twice.
            Foot landed = _swinging;
            SetFoot(landed, target);
            _swinging = Foot.None;
            _progress = 0f;
            _lastPlanted = landed;

            if (_turnShare > _walkShare)
            {
                return new FootPlant(landed, target, StepKind.Turn, 0.4f);
            }

            float strength = Mathf.Clamp(Math.Abs(speed) / FastWalkSpeed, 0.4f, 1f);
            return new FootPlant(landed, target, StepKind.Walk, strength);
        }

        FootPlant Settle(float dt)
        {
            if (_idle < StopSettleSeconds || _resting)
            {
                return default;
            }

            if (_swinging == Foot.None)
            {
                Vector2 other = FootPos(Other(_lastPlanted));
                Vector2 last = FootPos(_lastPlanted);
                if (Math.Abs(other.y - last.y) <= SquareTolerance)
                {
                    _resting = true;
                    return default;
                }

                // Stopped mid-stride with both feet down: the trailing foot steps up beside the other.
                _swinging = Other(_lastPlanted);
                _liftFrom = FootPos(_swinging);
            }

            if (!_squaring)
            {
                _squaring = true;
                _squareTime = 0f;
                _liftFrom = FootPos(_swinging);
            }

            _squareTime += dt;
            Foot foot = _swinging;
            var target = new Vector2(Side(foot) * TrackWidth * 0.5f, FootPos(Other(foot)).y);
            float t = SquareSeconds > 0f ? Math.Min(1f, _squareTime / SquareSeconds) : 1f;
            _progress = t;
            SetFoot(foot, Vector2.Lerp(_liftFrom, target, t));
            if (t < 1f)
            {
                return default;
            }

            _swinging = Foot.None;
            _squaring = false;
            _progress = 0f;
            _lastPlanted = foot;
            _resting = true;
            return new FootPlant(foot, target, StepKind.Square, 0.35f);
        }

        GaitFrame Roll()
        {
            // The feet lock and roll with the mech: they stay put in its own frame. A foot in the air
            // is set down beside the other, quietly.
            _rolling = true;
            if (_swinging != Foot.None)
            {
                Foot foot = _swinging;
                SetFoot(foot, new Vector2(Side(foot) * TrackWidth * 0.5f, FootPos(Other(foot)).y));
                _swinging = Foot.None;
                _lastPlanted = foot;
            }

            _progress = 0f;
            _squaring = false;
            _resting = false;
            _idle = 0f;
            return Frame(default);
        }

        GaitFrame Snap(float yaw)
        {
            _left = new Vector2(-TrackWidth * 0.5f, 0f);
            _right = new Vector2(TrackWidth * 0.5f, 0f);
            _swinging = Foot.None;
            _progress = 0f;
            _squaring = false;
            _rolling = false;
            _idle = 0f;
            _resting = true;
            Foot foot = yaw < 0f ? Foot.Left : Foot.Right;
            _lastPlanted = foot;
            return Frame(new FootPlant(foot, FootPos(foot), StepKind.Heavy, 1f));
        }

        // Planted feet stay fixed on the ground, so in the mech's own frame they turn against the
        // legs' yaw and slide back by the distance moved. The point a swing lifted from moves the same way.
        void Carry(float forward, float yaw)
        {
            float a = yaw * Mathf.Deg2Rad;
            float c = Mathf.Cos(a);
            float s = Mathf.Sin(a);
            if (_swinging != Foot.Left) _left = Move(_left, c, s, forward);
            if (_swinging != Foot.Right) _right = Move(_right, c, s, forward);
            _liftFrom = Move(_liftFrom, c, s, forward);
        }

        static Vector2 Move(Vector2 p, float c, float s, float forward)
        {
            return new Vector2(p.x * c - p.y * s, p.x * s + p.y * c - forward);
        }

        GaitFrame Frame(FootPlant plant)
        {
            float phase = _swinging == Foot.None ? 0f : _progress;
            return new GaitFrame(plant, _swinging, phase, _left, _right, _resting && _swinging == Foot.None);
        }

        Vector2 FootPos(Foot foot) => foot == Foot.Right ? _right : _left;

        void SetFoot(Foot foot, Vector2 p)
        {
            if (foot == Foot.Right) _right = p;
            else _left = p;
        }

        static Foot Other(Foot foot) => foot == Foot.Left ? Foot.Right : Foot.Left;

        static float Side(Foot foot) => foot == Foot.Right ? 1f : -1f;
    }
}
