using System.Collections;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// "Recenter Seat": moves the XR Origin so the pilot's tracked head lands on the
    /// cockpit eye point, facing the canopy. The origin is a child of the eye point,
    /// so after recentering the pilot rides along with the mech.
    /// </summary>
    public class PilotSeat : MonoBehaviour
    {
        [SerializeField] XROrigin origin;
        [SerializeField] Transform eyePoint;
        [SerializeField] InputActionReference recenterAction;
        [Tooltip("Seconds after start before the automatic recenter, so head tracking has settled.")]
        [SerializeField] float autoRecenterDelay = 0.5f;

        IEnumerator Start()
        {
            yield return new WaitForSeconds(autoRecenterDelay);
            Recenter();
        }

        void OnEnable()
        {
            if (recenterAction == null) return;
            recenterAction.action.performed += OnRecenterPressed;
            recenterAction.action.Enable();
        }

        void OnDisable()
        {
            if (recenterAction == null) return;
            recenterAction.action.performed -= OnRecenterPressed;
        }

        void OnRecenterPressed(InputAction.CallbackContext _) => Recenter();

        public void Recenter()
        {
            // Both calls pivot on the tracked camera, so their order does not matter.
            origin.MatchOriginUpCameraForward(eyePoint.up, eyePoint.forward);
            origin.MoveCameraToWorldLocation(eyePoint.position);
        }
    }
}
