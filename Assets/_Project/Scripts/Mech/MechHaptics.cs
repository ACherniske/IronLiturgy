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

        /// <summary>Raised on every pulse sent (hand, amplitude, duration), so loggers and tests can see them.</summary>
        public event System.Action<Hand, float, float> Pulsed;

        /// <param name="amplitude">Strength, 0..1.</param>
        /// <param name="duration">Seconds.</param>
        public void Pulse(Hand hand, float amplitude, float duration)
        {
            Pulsed?.Invoke(hand, amplitude, duration);
            var player = hand == Hand.Left ? left : right;
            if (player != null)
            {
                player.SendHapticImpulse(amplitude, duration);
            }
        }
    }
}
