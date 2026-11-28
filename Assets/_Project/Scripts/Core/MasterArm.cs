namespace IronLiturgy.Core
{
    /// <summary>
    /// The covered Master Arm switch. It starts with the cover down and the gun SAFE. The arm
    /// switch can only be flipped while the cover is up, and closing the cover forces SAFE.
    /// Master Arm blocks firing only: aiming, lock, lasing and toe-in work while SAFE.
    /// </summary>
    public sealed class MasterArm
    {
        /// <param name="startArmed">Start with the cover up and armed (for testing).</param>
        public MasterArm(bool startArmed = false)
        {
            CoverOpen = startArmed;
            Armed = startArmed;
        }

        /// <summary>The flip-up cover over the arm switch is up.</summary>
        public bool CoverOpen { get; private set; }

        /// <summary>The gun can fire.</summary>
        public bool Armed { get; private set; }

        /// <summary>Flips the cover; closing it pushes the switch back to SAFE.</summary>
        public void ToggleCover()
        {
            CoverOpen = !CoverOpen;
            if (!CoverOpen)
            {
                Armed = false;
            }
        }

        /// <summary>Flips the arm switch. Refused (false, no change) while the cover is down.</summary>
        public bool ToggleSwitch()
        {
            if (!CoverOpen)
            {
                return false;
            }

            Armed = !Armed;
            return true;
        }
    }
}
