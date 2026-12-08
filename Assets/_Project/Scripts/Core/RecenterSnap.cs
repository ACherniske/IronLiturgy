using UnityEngine;

namespace IronLiturgy.Core
{
    /// <summary>
    /// Spots Meta's recenter (a hold of the Meta button) in head-relative tracking. Unity raises no
    /// event for it over Link, but the tracked head jumps in one frame to the tracking origin, facing
    /// ahead, its tilt kept. A real head cannot move that far in a frame, and the Meta menu's glitch
    /// poses jump but land elsewhere, so: a jump of at least <c>minJumpMetres</c> or
    /// <c>minJumpDegrees</c> from the last tracked frame that lands within <c>landMetres</c> across the
    /// floor, <c>landHeight</c> up or down and <c>landDegrees</c> of yaw of the origin.
    /// </summary>
    public sealed class RecenterSnap
    {
        readonly float _minJumpMetres;
        readonly float _minJumpDegrees;
        readonly float _landMetres;
        readonly float _landHeight;
        readonly float _landDegrees;
        Vector3 _lastPos;
        float _lastYaw;
        bool _hasLast;

        public RecenterSnap(float minJumpMetres = 0.05f, float minJumpDegrees = 10f,
            float landMetres = 0.05f, float landHeight = 0.10f, float landDegrees = 8f)
        {
            _minJumpMetres = minJumpMetres;
            _minJumpDegrees = minJumpDegrees;
            _landMetres = landMetres;
            _landHeight = landHeight;
            _landDegrees = landDegrees;
        }

        /// <summary>
        /// Advance one frame with the head's tracked pose (yaw in degrees, any range). Untracked frames
        /// are skipped and the last tracked pose kept. True on the frame a recenter lands.
        /// </summary>
        public bool Update(bool headTracked, Vector3 headLocalPos, float headLocalYaw)
        {
            if (!headTracked) return false;

            bool snapped = false;
            if (_hasLast)
            {
                bool jumped = (headLocalPos - _lastPos).sqrMagnitude >= _minJumpMetres * _minJumpMetres
                    || Mathf.Abs(Mathf.DeltaAngle(_lastYaw, headLocalYaw)) >= _minJumpDegrees;
                bool landed = headLocalPos.x * headLocalPos.x + headLocalPos.z * headLocalPos.z <= _landMetres * _landMetres
                    && Mathf.Abs(headLocalPos.y) <= _landHeight
                    && Mathf.Abs(Mathf.DeltaAngle(0f, headLocalYaw)) <= _landDegrees;
                snapped = jumped && landed;
            }

            _lastPos = headLocalPos;
            _lastYaw = headLocalYaw;
            _hasLast = true;
            return snapped;
        }
    }
}
