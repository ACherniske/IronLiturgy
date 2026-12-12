namespace IronLiturgy.Core
{
    /// <summary>What a kit lamp shows.</summary>
    public enum LampMode
    {
        Off,
        On,
        Blink,
        Dim,
    }

    /// <summary>
    /// A kit lamp's brightness (control kit K11): On 1, Off 0, Dim 0.3, Blink on for a quarter second
    /// and off for a quarter second (a half-second period, on at the start of each).
    /// </summary>
    public sealed class LampRule
    {
        public const float DimLevel = 0.3f;
        public const float BlinkHalfPeriod = 0.25f;

        public LampMode Mode { get; set; }

        public float Level(float time)
        {
            switch (Mode)
            {
                case LampMode.On:
                    return 1f;
                case LampMode.Dim:
                    return DimLevel;
                case LampMode.Blink:
                    float phase = time % (2f * BlinkHalfPeriod);
                    if (phase < 0f) phase += 2f * BlinkHalfPeriod;
                    return phase < BlinkHalfPeriod ? 1f : 0f;
                default:
                    return 0f;
            }
        }
    }
}
