using IronLiturgy.Core;
using UnityEngine;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// Drives the mech each frame: the throttle's notch sets the speed model's target, and the
    /// CharacterController moves the mech along its forward axis (so walls stop it).
    /// </summary>
    public class MechMover : MonoBehaviour
    {
        const float Gravity = 9.81f;

        [SerializeField] CharacterController controller;
        [SerializeField] ThrottleLever throttle;

        public MechMotion Motion { get; private set; }
        public PivotTurn Turn { get; private set; }

        /// <summary>Yaw applied this frame in degrees (set once pivot turning is wired in).</summary>
        public float YawDeltaThisFrame { get; private set; }

        void Awake()
        {
            Motion = new MechMotion(new DashHeat());
            Turn = new PivotTurn();

            // Cockpit parts (the throttle grip, later the stick and purge handle) need solid
            // colliders for the hands to grab them; keep the mech's own body from bumping into them.
            foreach (var c in GetComponentsInChildren<Collider>(true))
            {
                if (c != controller)
                {
                    Physics.IgnoreCollision(controller, c);
                }
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            YawDeltaThisFrame = 0f;
            Motion.Tick(throttle.Step, dt);
            controller.Move(transform.forward * (Motion.Speed * dt) + Vector3.down * (Gravity * dt));
        }
    }
}
