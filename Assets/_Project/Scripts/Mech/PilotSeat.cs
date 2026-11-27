using IronLiturgy.Core;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using CommonUsages = UnityEngine.XR.CommonUsages;
using InputDevice = UnityEngine.XR.InputDevice;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// "Recenter Seat": moves the XR Origin so the pilot's tracked head lands on the
    /// cockpit eye point, facing the canopy. The origin is a child of the eye point,
    /// so after recentering the pilot rides along with the mech. Runs by itself once the
    /// headset is tracked (and again whenever tracking comes back), and on the B button
    /// unless the right hand is holding the aim stick.
    /// </summary>
    public class PilotSeat : MonoBehaviour
    {
        [SerializeField] XROrigin origin;
        [SerializeField] Transform eyePoint;
        [SerializeField] InputActionReference recenterAction;
        [Tooltip("B does nothing while this stick is held, so a thumb slip mid-fight can't recenter the view.")]
        [SerializeField] AimStick aimStick;
        [Tooltip("The left-hand move stick: re-based after a recenter like the aim stick.")]
        [SerializeField] AimStick moveStick;
        [Tooltip("Seconds the headset must report a steady tracked pose before the automatic recenter. " +
                 "It recenters at spawn and again each time tracking or presence comes back.")]
        [SerializeField] float autoRecenterSettle = 0.2f;

        RecenterGate autoRecenter;

        void Awake() => autoRecenter = new RecenterGate(autoRecenterSettle);

        void Update()
        {
            if (autoRecenter.Update(HeadTracked(), Time.unscaledDeltaTime))
            {
                Recenter();
            }

            // Polled here rather than in a callback, so this sees the same "stick held" as
            // AimController (both run after XRI updates the grab): on the frame the stick is
            // grabbed or let go, B goes to exactly one of the view recenter or the torso return.
            if (recenterAction != null && recenterAction.action.WasPressedThisFrame()
                && !(aimStick != null && aimStick.IsHeld))
            {
                Recenter();
            }
        }

        // Over Link the first tracked head pose arrives about a second after Play; before that
        // the camera sits at its zero pose, so recentering then does nothing.
        static bool HeadTracked()
        {
            var head = InputDevices.GetDeviceAtXRNode(XRNode.CenterEye);
            if (!head.isValid) return false;
            if (!head.TryGetFeatureValue(CommonUsages.isTracked, out bool tracked) || !tracked) return false;
            // Runtimes without a presence sensor report nothing: treat that as worn.
            return !head.TryGetFeatureValue(CommonUsages.userPresence, out bool present) || present;
        }

        void OnEnable()
        {
            if (recenterAction != null) recenterAction.action.Enable();
        }

        public void Recenter()
        {
            // Both calls pivot on the tracked camera, so their order does not matter.
            origin.MatchOriginUpCameraForward(eyePoint.up, eyePoint.forward);
            origin.MoveCameraToWorldLocation(eyePoint.position);

            // The hands moved with the rig; a held stick takes the new hand point as its grab
            // so an automatic recenter mid-fight doesn't swing the aim or steer the legs.
            if (aimStick != null) aimStick.RebaseGrab();
            if (moveStick != null) moveStick.RebaseGrab();
        }
    }
}
