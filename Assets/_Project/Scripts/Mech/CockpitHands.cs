using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// On the cockpit's root (so the mech carries it into any scene): at start, gives every hand (each
    /// <see cref="NearFarInteractor"/>) its <see cref="HandGrabPick"/> as its target filter, with the dot's material.
    /// The rig is the scene's own (XRI's starter rig), so this is done in play, never saved into it.
    /// </summary>
    [DisallowMultipleComponent]
    public class CockpitHands : MonoBehaviour
    {
        [SerializeField] Material dotMaterial;

        void Start()
        {
            foreach (var hand in FindObjectsByType<NearFarInteractor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                Install(hand);
        }

        /// <summary>Fits <paramref name="hand"/> with its pick (once).</summary>
        public void Install(NearFarInteractor hand)
        {
            if (hand == null) return;
            var pick = hand.GetComponent<HandGrabPick>();
            if (pick == null) pick = hand.gameObject.AddComponent<HandGrabPick>();
            pick.SetDotMaterial(dotMaterial);
            hand.targetFilter = pick;
        }
    }
}
