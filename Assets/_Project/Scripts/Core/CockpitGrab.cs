namespace IronLiturgy.Core
{
    /// <summary>
    /// Which hands may grab a cockpit control. A hand must actually reach it, so the
    /// pointer ray can't work controls from across the cockpit; some controls (the
    /// throttle) are for the left hand only.
    /// </summary>
    public static class CockpitGrab
    {
        /// <param name="isLeftHand">True if the grabbing hand is the left one.</param>
        /// <param name="leftHandOnly">True for controls only the left hand may use.</param>
        /// <param name="distance">Metres from the hand's grab point to the control.</param>
        /// <param name="reach">Furthest the grab point may be from the control, in metres.</param>
        public static bool Allows(bool isLeftHand, bool leftHandOnly, float distance, float reach)
        {
            return (isLeftHand || !leftHandOnly) && distance <= reach;
        }
    }
}
