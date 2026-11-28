namespace IronLiturgy.Core
{
    /// <summary>
    /// After power-on the mech may not drive until the gear lever has passed through Stop, so a
    /// lever left in a gear does not start it walking. Losing power re-arms the interlock.
    /// </summary>
    public sealed class NeutralInterlock
    {
        bool _clear;

        /// <summary>Whether the mech may drive this frame, given power and the gear lever's notch.</summary>
        public bool Update(bool powered, ThrottleStep step)
        {
            if (!powered)
            {
                _clear = false;
                return false;
            }

            if (step == ThrottleStep.Stop)
            {
                _clear = true;
            }

            return _clear;
        }
    }
}
