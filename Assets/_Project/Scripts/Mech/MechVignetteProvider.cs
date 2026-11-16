using IronLiturgy.Core;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Comfort;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// Drives XRI's tunneling vignette from the mech's own motion. Two requests go to the
    /// controller: a light one while walking or turning, and a tighter one while dashing.
    /// The controller shows whichever is tighter, so when a dash ends the vignette eases
    /// back to the walking level instead of jumping open.
    /// </summary>
    public class MechVignetteProvider : MonoBehaviour, ITunnelingVignetteProvider
    {
        [SerializeField] TunnelingVignetteController controller;
        [SerializeField] MechMover mover;
        [Tooltip("Optional: the torso twist turns the view too, so it counts as turning.")]
        [SerializeField] AimController aim;
        [Tooltip("Speed, m/s either way, above which walking closes the vignette.")]
        [SerializeField] float speedThreshold = 0.2f;
        [Tooltip("Seconds the vignette stays after a snap turn.")]
        [SerializeField] float snapHold = 0.4f;
        [SerializeField] VignetteParameters moveParameters = Make(0.80f, 0.3f);
        [Tooltip("Closes fast: the dash jumps to full speed in one frame.")]
        [SerializeField] VignetteParameters dashParameters = Make(0.60f, 0.08f);

        VignetteDemand _demand;
        DashRequest _dash;
        bool _moveOn;
        bool _dashOn;

        /// <summary>The walking/turning request's look.</summary>
        public VignetteParameters vignetteParameters => moveParameters;

        void Awake()
        {
            _demand = new VignetteDemand(speedThreshold, snapHold);
            _dash = new DashRequest(this);
        }

        void LateUpdate()
        {
            if (controller == null || mover == null || mover.Motion == null)
            {
                return;
            }

            float yaw = mover.YawDeltaThisFrame + (aim != null ? aim.TwistDeltaThisFrame : 0f);
            _demand.Update(mover.Motion.Speed, mover.Motion.IsDashing, yaw, mover.SnappedThisFrame, Time.deltaTime);
            _moveOn = Apply(this, _demand.Moving, _moveOn);
            _dashOn = Apply(_dash, _demand.Dashing, _dashOn);
        }

        void OnDisable()
        {
            if (controller == null) return;
            if (_moveOn) controller.EndTunnelingVignette(this);
            if (_dashOn) controller.EndTunnelingVignette(_dash);
            _moveOn = _dashOn = false;
        }

        // Only tell the controller when a request changes, so its ease timers run undisturbed.
        bool Apply(ITunnelingVignetteProvider request, bool wanted, bool wasOn)
        {
            if (wanted && !wasOn) controller.BeginTunnelingVignette(request);
            else if (!wanted && wasOn) controller.EndTunnelingVignette(request);
            return wanted;
        }

        static VignetteParameters Make(float aperture, float easeIn)
        {
            var p = new VignetteParameters();
            p.apertureSize = aperture;
            p.featheringEffect = 0.2f;
            p.easeInTime = easeIn;
            p.easeOutTime = 0.3f;
            p.easeInTimeLock = false;
            p.easeOutDelayTime = 0f;
            return p;
        }

        sealed class DashRequest : ITunnelingVignetteProvider
        {
            readonly MechVignetteProvider _owner;
            public DashRequest(MechVignetteProvider owner) { _owner = owner; }
            public VignetteParameters vignetteParameters => _owner.dashParameters;
        }
    }
}
