using UnityEngine;
using UnityEngine.Events;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// K3, the guarded toggle: a flip-up cover over a toggle, two <see cref="PokeSwitch"/>es (control
    /// kit Task 4). The toggle takes no fingertips while the cover is shut; shutting the cover over a
    /// toggle that is on pushes it off and raises <see cref="onChanged"/>(false). The cockpit's Master
    /// Arm panel does the same with its power and unlock delay on top; this is the plain kit part.
    /// </summary>
    public class GuardedToggle : MonoBehaviour
    {
        [Tooltip("The flip-up cover: on = open.")]
        [SerializeField] PokeSwitch cover;
        [SerializeField] PokeSwitch toggle;

        /// <summary>The toggle's state changes, from a flick or from the cover pushing it off.</summary>
        public UnityEvent<bool> onChanged = new UnityEvent<bool>();

        bool _ready;

        public bool IsOn => toggle != null && toggle.IsOn;

        public bool CoverOpen => cover != null && cover.IsOn;

        /// <summary>The cover and the switch under it (the showcase demo flicks them).</summary>
        public PokeSwitch Cover => cover;
        public PokeSwitch Toggle => toggle;

        /// <summary>A fingertip is on the cover or the switch.</summary>
        public bool Touched => (cover != null && cover.Touched) || (toggle != null && toggle.Touched);

        void Awake() => Init();

        // After the switches' own Awake, which sets their start states.
        void Start() => OnCover(CoverOpen);

        /// <summary>Hooks the two switches together (once).</summary>
        public void Init()
        {
            if (_ready || cover == null || toggle == null) return;
            _ready = true;
            cover.onChanged.AddListener(OnCover);
            toggle.onChanged.AddListener(onChanged.Invoke);
            OnCover(CoverOpen);
        }

        void OnCover(bool open)
        {
            if (toggle == null) return;
            toggle.Pokeable = open;
            if (!open && toggle.IsOn) toggle.Set(false);
        }
    }
}
