using System;

namespace IronLiturgy.Core
{
    /// <summary>
    /// What the arm and torso servos sound like: a whir whose level follows the faster of
    /// the arm swing and the torso twist, and a knock on the frame either reaches its stop.
    /// Pure rules, unit-tested in the Editor. Rates are degrees per second.
    /// </summary>
    public sealed class ServoFeedback
    {
        /// <summary>Arm rate that gives a full whir.</summary>
        public float ArmFullRate { get; set; } = 45f;

        /// <summary>Twist rate that gives a full whir.</summary>
        public float TwistFullRate { get; set; } = 30f;

        /// <summary>Levels below this read 0, so a nudge following a steady head stays silent.</summary>
        public float Quiet { get; set; } = 0.05f;

        /// <summary>Whir level 0..1.</summary>
        public float Level { get; private set; }

        /// <summary>The arm arrived at a yaw stop this frame.</summary>
        public bool ArmStopHit { get; private set; }

        /// <summary>The torso arrived at its twist limit this frame.</summary>
        public bool TwistStopHit { get; private set; }

        public void Update(float armRate, float twistRate, bool armAtStop, bool twistAtStop)
        {
            float level = Math.Max(Math.Abs(armRate) / ArmFullRate, Math.Abs(twistRate) / TwistFullRate);
            Level = level < Quiet ? 0f : Math.Min(level, 1f);

            // A knock on arrival only: held against the stop it stays quiet until it leaves.
            ArmStopHit = armAtStop && !_armWasAtStop;
            TwistStopHit = twistAtStop && !_twistWasAtStop;
            _armWasAtStop = armAtStop;
            _twistWasAtStop = twistAtStop;
        }

        bool _armWasAtStop;
        bool _twistWasAtStop;
    }
}
