namespace IronLiturgy.Core
{
    /// <summary>
    /// The lever-lock toggle (overhead panels plan, Task 4): the bat sits in a slot of its collar at
    /// either end of its throw, OFF at -<see cref="Throw"/> and ON at +<see cref="Throw"/>. Pulled out
    /// at least <see cref="LiftToClear"/> it swings with the hand; it is ON once past the middle.
    /// Released, it drops into the lock on the side it is on. Unlifted, nothing moves it.
    /// </summary>
    public sealed class LeverLockRule
    {
        /// <summary>How far the bat must come out of its lock before it swings, metres.</summary>
        public const float LiftToClear = 0.004f;

        /// <summary>Each lock's angle from the middle, degrees.</summary>
        public const float Throw = 25f;

        public bool IsOn { get; private set; }
        public bool Lifted { get; private set; }
        public float Angle { get; private set; }

        public LeverLockRule(bool on)
        {
            IsOn = on;
            Angle = on ? Throw : -Throw;
        }

        /// <summary>The bat pulled out <paramref name="lift"/> metres, the hand asking for <paramref name="swingDegrees"/>.</summary>
        public void Step(float lift, float swingDegrees)
        {
            Lifted = lift >= LiftToClear;
            if (!Lifted || float.IsNaN(swingDegrees)) return;
            Angle = swingDegrees < -Throw ? -Throw : swingDegrees > Throw ? Throw : swingDegrees;
            if (Angle > 0f) IsOn = true;
            else if (Angle < 0f) IsOn = false;
        }

        /// <summary>Let go: it drops into the lock on the side it is on.</summary>
        public void Release()
        {
            Lifted = false;
            Angle = IsOn ? Throw : -Throw;
        }
    }
}
