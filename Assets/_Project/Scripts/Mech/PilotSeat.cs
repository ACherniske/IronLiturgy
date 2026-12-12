using IronLiturgy.Core;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR;
using CommonUsages = UnityEngine.XR.CommonUsages;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// Seats the pilot: moves the XR Origin so the pilot's head lands at the cockpit eye point, facing
    /// the canopy. The origin is a child of the eye point, so the pilot then rides along with the mech.
    /// It seats by itself when the worn headset has held still: at startup and after each "not worn"
    /// stretch (each Meta menu close, headset off and on; owner ruling 2026-12-07), and when a tracking
    /// reset lands (the rig tracks head-relative: Link resets it as the headset wakes, and Meta's
    /// recenter does where it works). The head is taken to turn about a neck point, so a look down at
    /// the sticks as it seats lands the pilot the same as a look ahead.
    /// </summary>
    public class PilotSeat : MonoBehaviour
    {
        [SerializeField] XROrigin origin;
        [SerializeField] Transform eyePoint;
        [Tooltip("The right-hand aim stick: re-based after a reseat so a held grab doesn't swing the aim.")]
        [SerializeField] AimStick aimStick;
        [Tooltip("The left-hand move stick: re-based after a reseat like the aim stick.")]
        [SerializeField] AimStick moveStick;
        [Tooltip("Where the head turns, from the eyes, in the head's frame (m). Fitted to one seated " +
                 "sample (2026-12-07): looking 45 deg down put the eyes 7 cm forward and 6 cm down.")]
        [SerializeField] Vector3 neckOffset = new Vector3(0f, -0.116f, -0.034f);

        [Tooltip("How far the head may pitch or roll (deg) and still count as level for the seat.")]
        [SerializeField] float levelDegrees = 20f;

        readonly RecenterGate settle = new RecenterGate();
        readonly RecenterSnap reset = new RecenterSnap();

        void Update()
        {
            var head = InputDevices.GetDeviceAtXRNode(XRNode.CenterEye);
            bool tracked = head.isValid && head.TryGetFeatureValue(CommonUsages.isTracked, out bool t) && t;
            // Runtimes without a presence sensor report nothing: treat that as worn.
            bool worn = tracked && (!head.TryGetFeatureValue(CommonUsages.userPresence, out bool present) || present);

            Transform cam = origin.Camera.transform;
            Vector3 pos = cam.localPosition;
            float yaw = cam.localEulerAngles.y;

            // Both run every frame so each keeps its own last pose.
            // A level head only (owner, 2026-12-09: the spawn seat sat higher than the menu's, taken
            // looking ahead): the neck model is least sure with the head pitched or rolled.
            Vector3 tilt = cam.localEulerAngles;
            bool level = Mathf.Abs(Mathf.DeltaAngle(0f, tilt.x)) <= levelDegrees && Mathf.Abs(Mathf.DeltaAngle(0f, tilt.z)) <= levelDegrees;
            bool settled = settle.Update(worn, level, pos, yaw, Time.unscaledDeltaTime);
            bool wasReset = reset.Update(tracked, pos, yaw);
            if (settled || wasReset)
            {
                float before = cam.position.y;
                Recenter();
                Debug.Log($"[PilotSeat] seated ({(settled ? "head settled" : "recenter")}): head local {pos:F3}, pitch {Mathf.DeltaAngle(0f, tilt.x):F0}, eye y {before:F3} -> {cam.position.y:F3}");
            }
        }

        /// <summary>
        /// Seat the pilot again once the head is next still (for an in-game menu to call as it closes).
        /// </summary>
        public void ReseatWhenSteady() => settle.Rearm();

        public void Recenter()
        {
            // Turn: pivots on the tracked camera, so the head's level forward meets the eye point's.
            origin.MatchOriginUpCameraForward(eyePoint.up, eyePoint.forward);

            // Move: the head's neck point onto the eye point's. A level head lands on the eye point.
            Transform head = origin.Camera.transform;
            Vector3 neck = head.position + head.rotation * neckOffset;
            Vector3 target = eyePoint.position + eyePoint.rotation * neckOffset;
            origin.transform.position += target - neck;

            // The hands moved with the rig; a held stick takes the new hand point as its grab
            // so a reseat mid-fight doesn't swing the aim or steer the legs.
            if (aimStick != null) aimStick.RebaseGrab();
            if (moveStick != null) moveStick.RebaseGrab();
        }
    }
}
