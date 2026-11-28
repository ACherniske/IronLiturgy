using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// The cell slot low on the front panel (a socket that takes only the power cell). A seated cell
    /// is locked in (hands can no longer take it), clunks and hums, pulses the hand that let it go and
    /// lights the slot lamp, which also lights the checklist. On Cold Start the cell goes back to its
    /// bracket. With <c>startPowered</c> the cell starts in the slot.
    /// </summary>
    [RequireComponent(typeof(XRSocketInteractor))]
    public class CellSlot : MonoBehaviour
    {
        static readonly int ColorId = Shader.PropertyToID("_BaseColor");
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        [SerializeField] MechPower power;
        [Tooltip("The cell to put in the slot at start with startPowered.")]
        [SerializeField] PowerCell cell;
        [SerializeField] Renderer lamp;
        [SerializeField] Color lampColour = new Color(1f, 0.78f, 0.35f);
        [Tooltip("Breaths per second of the lamp while the slot is empty.")]
        [SerializeField] float waitingPulseHz = 0.8f;
        [SerializeField] MechHaptics haptics;
        [Tooltip("3D source at the slot. Created at runtime if empty.")]
        [SerializeField] AudioSource sfx;

        XRSocketInteractor _socket;
        PowerCell _seated;
        AudioClip _seat;
        MaterialPropertyBlock _block;
        bool _quiet;
        bool _releasing;
        bool _ready;

        /// <summary>The cell in the slot, or null.</summary>
        public PowerCell Seated => _seated;

        void Awake() => Init();

        public void Init()
        {
            if (_ready)
            {
                return;
            }

            _ready = true;
            _socket = GetComponent<XRSocketInteractor>();
            _block = new MaterialPropertyBlock();
            if (sfx == null)
            {
                sfx = gameObject.AddComponent<AudioSource>();
                sfx.spatialBlend = 1f;
                sfx.minDistance = 0.5f;
            }

            sfx.playOnAwake = false;
            _seat = MechSounds.CellSeat();
            _socket.selectEntered.AddListener(OnSelected);
            _socket.selectExited.AddListener(OnExited);
            if (power != null)
            {
                power.Init();
                power.PoweredOff += OnPoweredOff;
            }

            ShowLamp(false);
        }

        void OnDestroy()
        {
            if (!_ready) return;
            _socket.selectEntered.RemoveListener(OnSelected);
            _socket.selectExited.RemoveListener(OnExited);
            if (power != null) power.PoweredOff -= OnPoweredOff;
        }

        void Start()
        {
            if (power != null && power.Sequence.CellSeated && cell != null && _socket.interactionManager != null)
            {
                _quiet = true;
                _socket.interactionManager.SelectEnter((IXRSelectInteractor)_socket, (IXRSelectInteractable)cell.Item.Grab);
                _quiet = false;
            }
        }

        void Update() => Tick(Time.time);

        /// <summary>
        /// While the slot is empty its lamp breathes a dim amber, so a pilot in a dead cockpit finds
        /// where the cell goes (headset run). Seated, the lamp is steady.
        /// </summary>
        public void Tick(float now)
        {
            if (_seated != null || lamp == null) return;
            float k = 0.5f - 0.5f * Mathf.Cos(now * waitingPulseHz * 2f * Mathf.PI);
            lamp.GetPropertyBlock(_block);
            _block.SetColor(ColorId, Color.Lerp(new Color(0.08f, 0.08f, 0.08f), lampColour * 0.6f, k));
            _block.SetColor(EmissionId, lampColour * Mathf.Lerp(0.15f, 1.2f, k));
            lamp.SetPropertyBlock(_block);
        }

        void OnSelected(SelectEnterEventArgs args)
        {
            var seated = args.interactableObject.transform.GetComponent<PowerCell>();
            if (seated == null)
            {
                return;
            }

            _seated = seated;
            seated.Item.Grab.interactionLayers = InteractionLayerMask.GetMask("Cell");   // hands (Default) can no longer take it
            if (power != null) power.Sequence.SeatCell();
            ShowLamp(true);
            if (_quiet) return;
            sfx.PlayOneShot(_seat);
            if (haptics != null) haptics.Pulse(seated.Item.LastHand, 0.7f, 0.12f);
        }

        void OnExited(SelectExitEventArgs args)
        {
            if (_releasing) return;
            var gone = args.interactableObject.transform.GetComponent<PowerCell>();
            if (gone != null && gone == _seated)
            {
                Unlock(gone);
                _seated = null;
                ShowLamp(false);
                // The cell left the slot without a Cold Start (the slot switched off, a cancelled hold):
                // the mech has no cell, so it powers down. Not while the cockpit itself is switching off
                // (leaving Play), when nothing should run.
                if (power != null && isActiveAndEnabled && gameObject.activeInHierarchy && gone.gameObject.activeInHierarchy)
                {
                    power.ColdStart();
                }
            }
        }

        void OnPoweredOff()
        {
            if (_seated == null) return;
            PowerCell c = _seated;
            _seated = null;
            Unlock(c);
            _releasing = true;
            try
            {
                c.Item.GoHome();
            }
            finally
            {
                _releasing = false;
            }

            ShowLamp(false);
        }

        static void Unlock(PowerCell c) =>
            c.Item.Grab.interactionLayers = InteractionLayerMask.GetMask("Default", "Cell");

        void ShowLamp(bool lit)
        {
            if (lamp == null) return;
            lamp.GetPropertyBlock(_block);
            _block.SetColor(ColorId, lit ? lampColour : new Color(0.08f, 0.08f, 0.08f));
            _block.SetColor(EmissionId, lit ? lampColour * 2.5f : Color.black);
            lamp.SetPropertyBlock(_block);
        }
    }
}
