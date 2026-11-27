using System;

namespace IronLiturgy.Core
{
    /// <summary>
    /// The barrel's recoil: a shot throws it straight back the full kick distance at once, then
    /// it eases home over the recovery time, fastest at first (a gas spring). A shot during the
    /// recovery throws it back to full again.
    /// </summary>
    public sealed class RecoilKick
    {
        private readonly float _distance;
        private readonly float _recoverSeconds;
        private float _elapsed;
        private bool _recovering;

        /// <param name="distance">How far back a shot throws the barrel (m).</param>
        /// <param name="recoverSeconds">How long it takes to come home.</param>
        public RecoilKick(float distance = 0.12f, float recoverSeconds = 0.3f)
        {
            _distance = Math.Max(0f, distance);
            _recoverSeconds = recoverSeconds;
        }

        /// <summary>How far back the barrel is now (m, 0 at rest).</summary>
        public float Offset { get; private set; }

        /// <summary>A shot.</summary>
        public void Kick()
        {
            Offset = _distance;
            _elapsed = 0f;
            _recovering = true;
        }

        /// <summary>Advances the recovery by <paramref name="dt"/> seconds.</summary>
        public void Tick(float dt)
        {
            if (!_recovering || !(dt > 0f))
            {
                return;
            }

            _elapsed += dt;
            float u = _recoverSeconds > 0f ? _elapsed / _recoverSeconds : 1f;
            if (u >= 1f)
            {
                Offset = 0f;
                _recovering = false;
                return;
            }

            float left = 1f - u;
            Offset = _distance * left * left;
        }
    }
}
