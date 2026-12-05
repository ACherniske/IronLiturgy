namespace IronLiturgy.Core
{
    /// <summary>
    /// A complete pull handle: the <see cref="PullSlide"/> the hand drags plus a one-shot
    /// <see cref="ThresholdTrigger"/>. Pulling most of the way fires once; holding it down
    /// never fires again; it re-arms only after the handle springs most of the way back up.
    /// </summary>
    public sealed class PullTrigger
    {
        readonly PullSlide _slide;
        readonly ThresholdTrigger _trigger;
        readonly float _fireAt;

        /// <param name="maxTravel">Full pull distance, in metres.</param>
        /// <param name="returnSpeed">Spring-back speed once released, in metres per second.</param>
        /// <param name="fireAt">Fraction of full travel that fires.</param>
        /// <param name="rearmBelow">Fraction of full travel the handle must return above before it can fire again.</param>
        public PullTrigger(float maxTravel = 0.15f, float returnSpeed = 0.6f, float fireAt = 0.85f, float rearmBelow = 0.2f)
        {
            _slide = new PullSlide(maxTravel, returnSpeed);
            _trigger = new ThresholdTrigger(fireAt, rearmBelow);
            _fireAt = fireAt;
        }

        /// <summary>How far the handle is pulled down, in metres.</summary>
        public float Travel => _slide.Travel;

        /// <summary>How far the handle is pulled, 0 (rest) to 1 (full travel).</summary>
        public float Pull01 => _slide.Pull01;

        /// <summary>Latches out when let go past <see cref="PullSlide.LatchAt"/> (the kit's T-handle).</summary>
        public bool Latching
        {
            get => _slide.Latching;
            set => _slide.Latching = value;
        }

        /// <summary>Where the latch catches, a fraction of full travel.</summary>
        public float LatchAt
        {
            get => _slide.LatchAt;
            set => _slide.LatchAt = value;
        }

        public bool IsLatched => _slide.IsLatched;

        /// <summary>Start a grab at this hand height.</summary>
        public void BeginGrab(float handY) => _slide.BeginGrab(handY);

        /// <summary>
        /// Advance one frame: follow the hand while held, spring back otherwise.
        /// Returns true only on the frame the pull fires.
        /// </summary>
        public bool Update(bool held, float handY, float dt)
        {
            if (held)
            {
                _slide.Drag(handY);
            }
            else
            {
                _slide.Spring(dt);
            }

            // Latched out counts as pulled, even with the latch short of the fire point (review finding 3).
            float pulled = _slide.IsLatched && _slide.Pull01 < _fireAt ? _fireAt : _slide.Pull01;
            return _trigger.Update(pulled);
        }
    }
}
