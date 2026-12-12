using IronLiturgy.Core;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Comfort;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// Drives XRI's tunneling vignette from the mech's own motion. Two requests go to the
    /// controller: a light one while walking or turning, and a tighter one while dashing.
    /// The controller shows whichever is tighter, so when a dash ends the vignette eases
    /// back to the walking level instead of jumping open. <see cref="Level"/> (the VIGNETTE
    /// setting) is Off by default: no request at all; Low uses the Inspector's look, High a
    /// tighter aperture with the same eases.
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
        [Tooltip("High: the walking/turning aperture (Low uses Move Parameters as set).")]
        [SerializeField] float highMoveAperture = 0.65f;
        [Tooltip("High: the dash aperture (Low uses Dash Parameters as set).")]
        [SerializeField] float highDashAperture = 0.50f;

        VignetteDemand _demand;
        DashRequest _dash;
        VignetteParameters _highMove;
        VignetteParameters _highDash;
        VignetteLevel _level = VignetteLevel.Off;
        bool _moveOn;
        bool _dashOn;

        /// <summary>The VIGNETTE setting. Off ends any request at once and makes none.</summary>
        public VignetteLevel Level
        {
            get => _level;
            set
            {
                _level = value;
                if (value == VignetteLevel.Off) EndAll();
            }
        }

        /// <summary>The walking/turning request's look at this level.</summary>
        public VignetteParameters vignetteParameters => _level == VignetteLevel.High ? HighMove : moveParameters;

        /// <summary>The dash request's look at this level.</summary>
        public VignetteParameters DashParameters => _level == VignetteLevel.High ? HighDash : dashParameters;

        /// <summary>The walking/turning request is with the controller.</summary>
        public bool MoveRequested => _moveOn;

        /// <summary>The dash request is with the controller.</summary>
        public bool DashRequested => _dashOn;

        VignetteParameters HighMove => _highMove ??= Tighter(moveParameters, highMoveAperture);
        VignetteParameters HighDash => _highDash ??= Tighter(dashParameters, highDashAperture);

        void Awake() => Init();

        /// <summary>Builds the demand once: from Awake in play, or on first use in an EditMode test.</summary>
        public void Init()
        {
            if (_demand != null) return;
            _demand = new VignetteDemand(speedThreshold, snapHold);
            _dash = new DashRequest(this);
        }

        // An Inspector edit in play rebuilds the High looks from the new values.
        void OnValidate() => _highMove = _highDash = null;

        void LateUpdate() => Tick(Time.deltaTime);

        /// <summary>One frame (LateUpdate calls it, after the mover and the aim; EditMode tests call it with their own dt).</summary>
        public void Tick(float dt)
        {
            Init();
            if (controller == null || mover == null || mover.Motion == null)
            {
                return;
            }

            // A snap twist step (torso, or legs at the stop) is a snap, not a smooth turn.
            float yaw = mover.YawDeltaThisFrame + (aim != null ? aim.TwistDeltaThisFrame : 0f);
            bool snapped = mover.SnappedThisFrame || (aim != null && aim.SnappedThisFrame);
            _demand.Update(mover.Motion.Speed, mover.Motion.IsDashing, yaw, snapped, dt);
            bool on = _level != VignetteLevel.Off;
            _moveOn = Apply(this, on && _demand.Moving, _moveOn);
            _dashOn = Apply(_dash, on && _demand.Dashing, _dashOn);
        }

        void OnDisable() => EndAll();

        void EndAll()
        {
            if (controller != null)
            {
                if (_moveOn) controller.EndTunnelingVignette(this);
                if (_dashOn) controller.EndTunnelingVignette(_dash);
            }

            _moveOn = _dashOn = false;
        }

        static VignetteParameters Tighter(VignetteParameters look, float aperture)
        {
            var p = new VignetteParameters();
            p.CopyFrom(look);
            p.apertureSize = aperture;
            return p;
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
            public VignetteParameters vignetteParameters => _owner.DashParameters;
        }
    }
}
