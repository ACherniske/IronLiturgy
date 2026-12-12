using UnityEngine;
using UnityEngine.InputSystem;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// The left controller's menu button calls the settings screen (overhead design 2026-12-08 section 7,
    /// settings-screen plan Task 18c): out if it is stowed or going home, home if it is out
    /// (<see cref="SwingArm.Toggle"/>). It is an electric release, so it does nothing without the screen's power,
    /// and nothing while a hand holds the screen. The right controller's menu button belongs to the headset.
    /// </summary>
    public class SettingsCall : MonoBehaviour
    {
        [Tooltip("Mech.inputactions' Mech/Settings: the left controller's menu button.")]
        [SerializeField] InputActionReference callAction;
        [SerializeField] SwingArm arm;
        [Tooltip("Its power is the release's: no power, no call.")]
        [SerializeField] SettingsScreen screen;

        /// <summary>Wires it from code (builders and tests).</summary>
        public void Bind(SwingArm swingArm, SettingsScreen settingsScreen)
        {
            arm = swingArm;
            screen = settingsScreen;
        }

        /// <summary>One press of the button. True if it sent the screen out or home.</summary>
        public bool Press()
        {
            if (arm == null || screen == null || !screen.IsPowered || arm.IsHeld) return false;
            arm.Toggle();
            return true;
        }

        // No InputActionManager lists Mech.inputactions, so enable what this reads.
        void OnEnable()
        {
            if (callAction != null && callAction.action != null) callAction.action.Enable();
        }

        void OnDisable()
        {
            if (callAction != null && callAction.action != null) callAction.action.Disable();
        }

        void Update()
        {
            if (callAction != null && callAction.action != null && callAction.action.WasPressedThisFrame()) Press();
        }
    }
}
