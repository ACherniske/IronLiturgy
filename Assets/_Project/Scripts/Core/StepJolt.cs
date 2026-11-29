using System;

namespace IronLiturgy.Core
{
    /// <summary>Where the cabin is this frame, against its rest pose.</summary>
    public readonly struct CabinPose
    {
        /// <summary>Metres down.</summary>
        public readonly float Drop;
        /// <summary>Degrees; positive = right side down.</summary>
        public readonly float Tilt;
        /// <summary>Metres up or down (the dash's rumble).</summary>
        public readonly float Rumble;

        public CabinPose(float drop, float tilt, float rumble)
        {
            Drop = drop;
            Tilt = tilt;
            Rumble = rumble;
        }
    }

    /// <summary>
    /// The sharp layer of the walk: each landing kicks the cabin down and tilts it toward the
    /// foot at once, and the kick dies away within <see cref="DecaySeconds"/>. Kicks stack but
    /// clamp, so quick steps never build into a big shake. While rolling on a dash the cabin
    /// rumbles. Only the cabin shell rides this, never the view or the controls;
    /// <see cref="Scale"/> is the pilot's shake setting.
    /// Pure rules with no Unity objects, so they are unit-tested in the Editor.
    /// </summary>
    public sealed class StepJolt
    {
        // exp(-3.5) ≈ 3 %: what is left of a kick after DecaySeconds.
        const float DecayRate = 3.5f;

        public float DropMetres = 0.012f;
        public float TiltDegrees = 0.6f;
        public float DecaySeconds = 0.2f;
        public float MaxDropMetres = 0.025f;
        public float RumbleMetres = 0.002f;
        public float RumbleHz = 18f;
        /// <summary>The shake setting, 0-1.</summary>
        public float Scale = 1f;

        float _drop;    // kick strengths, summed
        float _tilt;    // signed: right +
        float _rumbleTime;

        /// <summary>A foot landed with a strength 0-1.</summary>
        public void Kick(Foot foot, float strength)
        {
            float most = DropMetres > 0f ? MaxDropMetres / DropMetres : 0f;
            float side = foot == Foot.Left ? -1f : foot == Foot.Right ? 1f : 0f;
            _drop = Math.Min(most, _drop + strength);
            _tilt = Math.Max(-most, Math.Min(most, _tilt + side * strength));
        }

        public CabinPose Update(bool rolling, float dt)
        {
            float rumble = 0f;
            if (rolling)
            {
                if (dt > 0f) _rumbleTime += dt;
                rumble = RumbleMetres * (float)Math.Sin(2.0 * Math.PI * RumbleHz * _rumbleTime);
            }
            else
            {
                _rumbleTime = 0f;
            }

            var pose = new CabinPose(_drop * DropMetres * Scale, _tilt * TiltDegrees * Scale, rumble * Scale);

            if (dt > 0f && DecaySeconds > 0f)
            {
                float k = (float)Math.Exp(-DecayRate * dt / DecaySeconds);
                _drop *= k;
                _tilt *= k;
            }

            return pose;
        }
    }
}
