namespace IronLiturgy.Core
{
    /// <summary>Which foot the mech plants.</summary>
    public enum Foot
    {
        None,
        Left,
        Right,
    }

    /// <summary>
    /// While the mech turns in place it plants a foot every <see cref="StepDegrees"/>,
    /// alternating feet and leading with the foot on the side it turns toward.
    /// Pure rules with no Unity objects, so they are unit-tested in the Editor.
    /// </summary>
    public sealed class TurnSteps
    {
        private float _progress;      // degrees turned toward the next footfall
        private float _direction;     // +1 right, -1 left, 0 standing still
        private Foot _lastFoot = Foot.None;

        /// <summary>Degrees of turn between footfalls.</summary>
        public float StepDegrees { get; set; } = 15f;

        /// <summary>
        /// Feed this frame's yaw change (degrees, positive right). Returns the foot planted this
        /// frame, or <see cref="Foot.None"/>. Stopping or reversing forgets the partial step.
        /// </summary>
        public Foot Update(float yawDegrees)
        {
            float direction = yawDegrees > 0f ? 1f : yawDegrees < 0f ? -1f : 0f;
            if (direction != _direction)
            {
                _progress = 0f;
                _lastFoot = Foot.None;
                _direction = direction;
            }

            if (direction == 0f)
            {
                return Foot.None;
            }

            _progress += System.Math.Abs(yawDegrees);
            if (_progress < StepDegrees)
            {
                return Foot.None;
            }

            _progress -= StepDegrees;
            if (_lastFoot == Foot.None)
            {
                _lastFoot = direction > 0f ? Foot.Right : Foot.Left;
            }
            else
            {
                _lastFoot = _lastFoot == Foot.Right ? Foot.Left : Foot.Right;
            }

            return _lastFoot;
        }
    }
}
