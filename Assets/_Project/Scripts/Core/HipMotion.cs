using System;

namespace IronLiturgy.Core
{
    /// <summary>Where the hips are this frame, against their rest pose.</summary>
    public readonly struct HipPose
    {
        /// <summary>Metres up.</summary>
        public readonly float Bob;
        /// <summary>Metres right.</summary>
        public readonly float Sway;
        /// <summary>Degrees; positive = right side down.</summary>
        public readonly float Roll;

        public HipPose(float bob, float sway, float roll)
        {
            Bob = bob;
            Sway = sway;
            Roll = roll;
        }
    }

    /// <summary>
    /// The slow layer of the walk, from the gait: the hips rise through each swing and lean and
    /// roll toward the planted foot, easing toward that pose so a plant never snaps it. The whole
    /// torso rides it, view included; <see cref="Scale"/> is the pilot's sway setting.
    /// Pure rules with no Unity objects, so they are unit-tested in the Editor.
    /// </summary>
    public sealed class HipMotion
    {
        public float BobMetres = 0.04f;
        public float SwayMetres = 0.03f;
        public float RollDegrees = 1.5f;
        /// <summary>Time constant of the easing (s).</summary>
        public float SmoothSeconds = 0.08f;
        /// <summary>The sway setting, 0-1.</summary>
        public float Scale = 1f;

        float _bob;
        float _sway;
        float _roll;

        public HipPose Update(in GaitFrame gait, float dt)
        {
            if (dt > 0f)
            {
                float bob = 0f, sway = 0f, roll = 0f;
                if (gait.Swinging != Foot.None && !gait.Resting)
                {
                    float lift = (float)Math.Sin(Math.PI * Math.Max(0f, Math.Min(1f, gait.Phase)));
                    float toward = gait.Swinging == Foot.Left ? 1f : -1f;   // the planted foot's side
                    bob = BobMetres * lift;
                    sway = SwayMetres * lift * toward;
                    roll = RollDegrees * lift * toward;
                }

                float k = SmoothSeconds > 0f ? 1f - (float)Math.Exp(-dt / SmoothSeconds) : 1f;
                _bob += (bob - _bob) * k;
                _sway += (sway - _sway) * k;
                _roll += (roll - _roll) * k;
            }

            return new HipPose(_bob * Scale, _sway * Scale, _roll * Scale);
        }
    }
}
