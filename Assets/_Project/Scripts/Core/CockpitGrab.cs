namespace IronLiturgy.Core
{
    /// <summary>Which hands may grab a cockpit control.</summary>
    public enum GrabHand
    {
        Either,
        /// <summary>The throttle.</summary>
        LeftOnly,
        /// <summary>The aim stick.</summary>
        RightOnly,
    }

    /// <summary>What is trying to take a grabbable item.</summary>
    public enum GrabberKind
    {
        /// <summary>A hand's near grab.</summary>
        Hand,
        /// <summary>A socket (box mount, cell slot).</summary>
        Socket,
        /// <summary>A ray, gaze or poke interactor.</summary>
        Other,
    }

    /// <summary>
    /// Which hands may grab a cockpit control. A hand must actually reach it, so the
    /// pointer ray can't work controls from across the cockpit; some controls are for one
    /// hand only (the throttle left, the aim stick right).
    /// </summary>
    public static class CockpitGrab
    {
        /// <param name="isLeftHand">True if the grabbing hand is the left one.</param>
        /// <param name="hands">Which hands may use this control.</param>
        /// <param name="distance">Metres from the hand's grab point to the control.</param>
        /// <param name="reach">Furthest the grab point may be from the control, in metres.</param>
        public static bool Allows(bool isLeftHand, GrabHand hands, float distance, float reach)
        {
            bool handOk = hands == GrabHand.Either
                       || (hands == GrabHand.LeftOnly && isLeftHand)
                       || (hands == GrabHand.RightOnly && !isLeftHand);
            return handOk && distance <= reach;
        }

        /// <summary>
        /// As above, for any grabber: a socket always takes the item (the socket's own
        /// interaction layer decides what fits), a ray, gaze or poke never grabs, and a hand
        /// follows the hand-and-reach rule.
        /// </summary>
        public static bool Allows(GrabberKind kind, bool isLeftHand, GrabHand hands, float distance, float reach)
        {
            switch (kind)
            {
                case GrabberKind.Socket: return true;
                case GrabberKind.Hand: return Allows(isLeftHand, hands, distance, reach);
                default: return false;
            }
        }
    }
}
