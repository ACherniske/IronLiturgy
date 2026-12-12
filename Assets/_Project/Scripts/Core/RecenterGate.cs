using UnityEngine;

namespace IronLiturgy.Core
{
    /// <summary>
    /// Decides when the seat places the pilot by itself: when the headset is worn and the head has
    /// stayed within <c>stillMetres</c> and <c>stillDegrees</c> of one pose for <c>settleSeconds</c>.
    /// It fires once, then waits to be re-armed: by a not-worn frame (over Link the headset reports
    /// "not worn" while the Meta menu is open, so each menu close and each headset off-and-on reseats;
    /// owner ruling 2026-12-07) or by <see cref="Rearm"/> (a future in-game menu). A move past the
    /// limits restarts the wait, so a glitch pose on the way back never seats the pilot.
    /// </summary>
    public sealed class RecenterGate
    {
        readonly float _settleSeconds;
        readonly float _stillMetres;
        readonly float _stillDegrees;
        Vector3 _anchorPos;
        float _anchorYaw;
        float _stillFor = -1f;
        bool _fired;

        public RecenterGate(float settleSeconds = 0.5f, float stillMetres = 0.01f, float stillDegrees = 2f)
        {
            _settleSeconds = settleSeconds;
            _stillMetres = stillMetres;
            _stillDegrees = stillDegrees;
        }

        /// <summary>Advance one frame. Returns true only on the frame the seat should place the pilot.</summary>
        public bool Update(bool headWorn, Vector3 headLocalPos, float headLocalYaw, float dt) =>
            Update(headWorn, true, headLocalPos, headLocalYaw, dt);

        /// <summary>As <see cref="Update(bool, Vector3, float, float)"/>, but the head must also be level (looking
        /// ahead): a head looking down or up restarts the still window without re-arming a seat already made.</summary>
        public bool Update(bool headWorn, bool headLevel, Vector3 headLocalPos, float headLocalYaw, float dt)
        {
            if (!headWorn)
            {
                _fired = false;
                _stillFor = -1f;
                return false;
            }
            if (_fired) return false;
            if (!headLevel)
            {
                _stillFor = -1f;
                return false;
            }

            bool moved = _stillFor < 0f
                || (headLocalPos - _anchorPos).sqrMagnitude > _stillMetres * _stillMetres
                || Mathf.Abs(Mathf.DeltaAngle(_anchorYaw, headLocalYaw)) > _stillDegrees;
            if (moved)
            {
                _anchorPos = headLocalPos;
                _anchorYaw = headLocalYaw;
                _stillFor = dt;
            }
            else
            {
                _stillFor += dt;
            }

            if (_stillFor < _settleSeconds) return false;
            _fired = true;
            return true;
        }

        /// <summary>Fire again once the head is next worn and still for the settle time.</summary>
        public void Rearm()
        {
            _fired = false;
            _stillFor = -1f;
        }
    }
}
