using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// Select filter on each chair stick (pilot chair plan 2026-12-06, Task 4): a hand may take the
    /// stick only while the chair's plates are locked in. XRI checks the filters on a held grab every
    /// frame too, so a grab already made always passes: the gate never drops a stick in the hand.
    /// Sits beside <see cref="CockpitGrabFilter"/>, which still picks the hand.
    /// </summary>
    public class StickGate : MonoBehaviour, IXRSelectFilter
    {
        [Tooltip("The chair's fold; empty refuses every new grab.")]
        [SerializeField] ChairFold fold;

        public ChairFold Fold => fold;

        public bool canProcess => isActiveAndEnabled;

        public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable)
        {
            if (interactable.interactorsSelecting.Contains(interactor))
            {
                return true;
            }

            return fold != null && fold.SticksFree;
        }
    }
}
