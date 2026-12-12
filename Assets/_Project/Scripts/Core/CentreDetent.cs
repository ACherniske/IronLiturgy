namespace IronLiturgy.Core
{
    /// <summary>
    /// A detent at the torso's centre: one click on the frame the twist reaches or passes 0.
    /// The torso must first be at least <see cref="RearmDegrees"/> off centre, so it never
    /// chatters around 0 and a torso that starts centred stays silent.
    /// </summary>
    public sealed class CentreDetent
    {
        /// <summary>How far off centre the torso must be before the next click can come.</summary>
        public float RearmDegrees { get; set; } = 1f;

        /// <summary>Feed this frame's twist; true on the frame the torso comes back to centre.</summary>
        public bool Update(float twist)
        {
            // Reaching 0 or crossing to the other side counts, even in one long frame.
            bool click = _armed && twist * _side <= 0f;
            if (click) _armed = false;

            if (System.Math.Abs(twist) >= RearmDegrees)
            {
                _armed = true;
                _side = System.Math.Sign(twist);
            }

            return click;
        }

        bool _armed;
        float _side;
    }
}
