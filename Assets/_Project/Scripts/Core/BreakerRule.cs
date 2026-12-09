namespace IronLiturgy.Core
{
    /// <summary>
    /// The push-pull circuit breaker (overhead panels plan, Task 5). Its cap travels <see cref="Travel"/>
    /// between flush (in) and out, where it shows its white band. It goes in only when pushed to within
    /// <see cref="DeadBand"/> of flush and out only when pulled to within it of full out; between, it
    /// keeps its state. Let go, it latches flush if in and springs to full out if out.
    /// </summary>
    public sealed class BreakerRule
    {
        /// <summary>The cap's travel, metres.</summary>
        public const float Travel = 0.005f;

        /// <summary>How near each end the cap must come to change state, metres.</summary>
        public const float DeadBand = 0.001f;

        public bool IsIn { get; private set; } = true;

        /// <summary>How far the cap stands out from flush, 0 to <see cref="Travel"/>.</summary>
        public float CapOut { get; private set; }

        /// <summary>A fingertip pushes the cap <paramref name="depth"/> metres in from full out.</summary>
        public void Push(float depth)
        {
            if (float.IsNaN(depth)) return;
            float to = Clamp(Travel - depth);
            if (to < CapOut) CapOut = to;
            if (CapOut <= DeadBand) IsIn = true;
        }

        /// <summary>A hand pulls the cap <paramref name="outward"/> metres out from flush.</summary>
        public void Pull(float outward)
        {
            if (float.IsNaN(outward)) return;
            float to = Clamp(outward);
            if (to > CapOut) CapOut = to;
            if (CapOut >= Travel - DeadBand) IsIn = false;
        }

        /// <summary>Let go: flush if in, full out if out.</summary>
        public void Release() => CapOut = IsIn ? 0f : Travel;

        /// <summary>Sets the state from code, the cap at its end.</summary>
        public void Set(bool isIn)
        {
            IsIn = isIn;
            Release();
        }

        static float Clamp(float v) => v < 0f ? 0f : v > Travel ? Travel : v;
    }
}
