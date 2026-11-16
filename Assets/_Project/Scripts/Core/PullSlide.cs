using System;

namespace IronLiturgy.Core
{
    /// <summary>
    /// A pull handle's slide: the handle travels down its mount's local -Y from rest (0) to
    /// <see cref="MaxTravel"/>. While held it follows the hand relative to where it was grabbed,
    /// so a grab never makes it jump; when let go it springs back up at a steady speed.
    /// Hand heights are the hand's local Y in the mount, so pulling down makes them smaller.
    /// </summary>
    public sealed class PullSlide
    {
        readonly float _returnSpeed;
        float _grabRef;   // hand height that would put the handle at rest, fixed at grab time

        /// <param name="maxTravel">Full pull distance, in metres.</param>
        /// <param name="returnSpeed">Spring-back speed once released, in metres per second.</param>
        public PullSlide(float maxTravel = 0.15f, float returnSpeed = 0.6f)
        {
            MaxTravel = maxTravel;
            _returnSpeed = returnSpeed;
        }

        /// <summary>Full pull distance, in metres.</summary>
        public float MaxTravel { get; }

        /// <summary>How far the handle is pulled down, in metres.</summary>
        public float Travel { get; private set; }

        /// <summary>How far the handle is pulled, 0 (rest) to 1 (full travel).</summary>
        public float Pull01 => MaxTravel > 0f ? Travel / MaxTravel : 0f;

        /// <summary>Start a grab: remember where the hand is relative to the handle.</summary>
        public void BeginGrab(float handY)
        {
            _grabRef = handY + Travel;
        }

        /// <summary>Follow the hand while grabbed; the handle stops at rest and at full travel.</summary>
        public void Drag(float handY)
        {
            Travel = Math.Min(Math.Max(_grabRef - handY, 0f), MaxTravel);
        }

        /// <summary>Released: slide back toward rest.</summary>
        public void Spring(float dt)
        {
            Travel = Math.Max(0f, Travel - _returnSpeed * dt);
        }
    }
}
