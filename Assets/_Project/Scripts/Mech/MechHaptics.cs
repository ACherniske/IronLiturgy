using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;

namespace IronLiturgy.Mech
{
    public enum Hand { Left, Right }

    /// <summary>One place to buzz the pilot's controllers. The players are the template's
    /// HapticImpulsePlayer components on the left and right controller objects.</summary>
    public class MechHaptics : MonoBehaviour
    {
        [SerializeField] HapticImpulsePlayer left;
        [SerializeField] HapticImpulsePlayer right;

        /// <param name="amplitude">Strength, 0..1.</param>
        /// <param name="duration">Seconds.</param>
        public void Pulse(Hand hand, float amplitude, float duration)
        {
            var player = hand == Hand.Left ? left : right;
            if (player != null)
            {
                player.SendHapticImpulse(amplitude, duration);
            }
        }
    }
}
