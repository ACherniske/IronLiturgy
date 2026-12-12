using IronLiturgy.Core;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// A grabbable cockpit joystick: the aim stick under the right hand, and (Modern drive) the
    /// move stick under the left. This object is the pivot;
    /// <see cref="handle"/> tilts on two axes, up to <see cref="maxAngle"/> each way, following
    /// the hand relative to where it was grabbed. Let go and it springs back to centre.
    /// A short buzz on grab and on release tells the pilot the stick is (or isn't) in hand.
    /// </summary>
    public class AimStick : XRBaseInteractable
    {
        [SerializeField] Transform handle;
        [Tooltip("Full deflection either way on each axis, in degrees.")]
        [SerializeField] float maxAngle = 25f;
        [Tooltip("How fast the released stick returns to centre, in full deflections per second.")]
        [SerializeField] float springPerSecond = 5f;
        [SerializeField] MechHaptics haptics;
        [Tooltip("The hand that works this stick: its controller buzzes on grab and release.")]
        [SerializeField] Hand hand = Hand.Right;
        [SerializeField] float pulseAmplitude = 0.3f;
        [SerializeField] float pulseDuration = 0.04f;

        StickTilt _tilt;

        /// <summary>(side, forward) tilt, each -1..1: +x is right, +y is pushed forward.</summary>
        public Vector2 Tilt => DebugHeld ? _debugTilt : _tilt != null ? _tilt.Value : Vector2.zero;

        public bool IsHeld => isSelected || DebugHeld;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        bool _debugHeld;
        Vector2 _debugTilt;
        bool DebugHeld => _debugHeld;

        /// <summary>
        /// Play checks only (Editor and development builds): reads as held at this tilt without
        /// a hand, so a script can drive the aim. Call DebugRelease() to hand back to the hand.
        /// </summary>
        public void DebugHold(Vector2 tilt)
        {
            _debugHeld = true;
            _debugTilt = new Vector2(Mathf.Clamp(tilt.x, -1f, 1f), Mathf.Clamp(tilt.y, -1f, 1f));
        }

        public void DebugRelease() => _debugHeld = false;
#else
        const bool DebugHeld = false;
        static readonly Vector2 _debugTilt = Vector2.zero;
#endif

        protected override void Awake()
        {
            base.Awake();
            _tilt = new StickTilt(maxAngle, springPerSecond);
            ApplyHandleRotation();
        }

        protected override void OnSelectEntered(SelectEnterEventArgs args)
        {
            base.OnSelectEntered(args);
            _tilt.BeginGrab(LocalHand(args.interactorObject));
            Buzz();
        }

        protected override void OnSelectExited(SelectExitEventArgs args)
        {
            base.OnSelectExited(args);
            Buzz();
        }

        public override void ProcessInteractable(XRInteractionUpdateOrder.UpdatePhase updatePhase)
        {
            base.ProcessInteractable(updatePhase);

            if (updatePhase != XRInteractionUpdateOrder.UpdatePhase.Dynamic)
            {
                return;
            }

            if (isSelected)
            {
                _tilt.Drag(LocalHand(interactorsSelecting[0]));
            }
            else
            {
                _tilt.Spring(Time.deltaTime);
            }

            ApplyHandleRotation();
        }

        /// <summary>
        /// Call after the pilot's rig has been moved under a held stick (a recenter): takes the
        /// hand's new position as the grab point, so the stick keeps its tilt instead of jumping.
        /// </summary>
        public void RebaseGrab()
        {
            if (isSelected && _tilt != null)
            {
                _tilt.BeginGrab(LocalHand(interactorsSelecting[0]));
            }
        }

        public override Transform GetAttachTransform(IXRInteractor interactor) => handle;

        Vector3 LocalHand(IXRInteractor interactor)
        {
            return transform.InverseTransformPoint(interactor.GetAttachTransform(this).position);
        }

        // Point the handle along the direction whose side and forward angles are the tilt, so
        // the grip sits where those angles say (an Euler pair would bend it off at full tilt).
        void ApplyHandleRotation()
        {
            if (handle == null)
            {
                return;
            }

            Vector2 angles = Tilt * (maxAngle * Mathf.Deg2Rad);   // shows a debug hold too
            var dir = new Vector3(Mathf.Tan(angles.x), 1f, Mathf.Tan(angles.y));
            handle.localRotation = Quaternion.FromToRotation(Vector3.up, dir);
        }

        void Buzz()
        {
            if (haptics != null)
            {
                haptics.Pulse(hand, pulseAmplitude, pulseDuration);
            }
        }
    }
}
