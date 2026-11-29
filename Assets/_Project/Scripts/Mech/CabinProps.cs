using IronLiturgy.Core;
using UnityEngine;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// The cockpit answers each footfall: the hanging chain swings toward the landing foot, dust
    /// shakes down from the roof seam, loose items on the floor hop, and a hard landing (a dash's
    /// end, a snap) knocks the cabin lamp out for three frames. Runs after the gait, so a plant
    /// and its reaction land on the same frame.
    /// </summary>
    [DefaultExecutionOrder(20)]
    public class CabinProps : MonoBehaviour
    {
        const int FlickerFrames = 3;
        static readonly Color LampOffColour = new Color(0.08f, 0.08f, 0.08f);   // as CellSlot's dark lamp
        static readonly int ColorId = Shader.PropertyToID("_BaseColor");
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        [SerializeField] MechGait gait;
        [Tooltip("The chain's pivot under the roof: swung about its local z.")]
        [SerializeField] Transform chain;
        [SerializeField] ParticleSystem dust;
        [Tooltip("The cabin's own lamp (not a status lamp: those are driven by their panels).")]
        [SerializeField] Renderer lamp;
        [SerializeField] Color lampColour = new Color(1f, 0.78f, 0.35f);
        [SerializeField] LooseItem[] loose;
        [Tooltip("Radians per second of chain swing for a full-strength plant.")]
        [SerializeField] float chainKick = 2f;
        [Tooltip("Dust specks per full-strength plant. 0 in the greybox: the owner found it read as visual artifacting.")]
        [SerializeField] int dustPerPlant = 0;
        [Tooltip("Metres per second up for a loose item at a full-strength plant.")]
        [SerializeField] float hopVelocity = 0.4f;
        [Tooltip("Heavy plants at least this strong flicker the lamp.")]
        [SerializeField] float flickerStrength = 0.9f;

        MaterialPropertyBlock _block;
        Quaternion _chainRest;
        int _flickerLeft;
        bool _lampOff;
        bool _subscribed;
        bool _ready;

        /// <summary>The chain's swing.</summary>
        public Pendulum Chain { get; private set; }

        void Awake() => Init();

        void OnEnable()
        {
            Init();
            if (gait != null && !_subscribed)
            {
                gait.Planted += OnPlanted;
                _subscribed = true;
            }
        }

        void OnDisable()
        {
            if (gait != null && _subscribed)
            {
                gait.Planted -= OnPlanted;
                _subscribed = false;
            }
        }

        /// <summary>Builds the swing, records the chain's rest and lights the lamp: from Awake in play, or by an EditMode test.</summary>
        public void Init()
        {
            if (_ready) return;
            _ready = true;
            Chain = new Pendulum();
            _block = new MaterialPropertyBlock();
            if (chain != null) _chainRest = chain.localRotation;
            SetLamp(true);
        }

        /// <summary>One footfall (the gait raises it; tests call it).</summary>
        public void OnPlanted(FootPlant p)
        {
            Init();
            float s = p.Strength;
            Chain.Kick((p.Foot == Foot.Left ? -1f : 1f) * chainKick * s);

            if (dust != null)
            {
                int count = Mathf.RoundToInt(dustPerPlant * s);
                if (count > 0) dust.Emit(count);
            }

            if (loose != null)
            {
                for (int i = 0; i < loose.Length; i++)
                {
                    if (loose[i] != null) loose[i].Hop(hopVelocity * s);
                }
            }

            // A hard landing (the end of a dash, a snap): not a full-strength fast-walk step.
            if (p.Kind == StepKind.Heavy && s >= flickerStrength && lamp != null)
            {
                _flickerLeft = FlickerFrames;
                SetLamp(false);
            }
        }

        void LateUpdate() => Tick(Time.deltaTime);

        /// <summary>One frame: swings the chain and counts the lamp's flicker down.</summary>
        public void Tick(float dt)
        {
            Init();
            float angle = Chain.Update(dt);
            if (chain != null)
            {
                chain.localRotation = _chainRest * Quaternion.Euler(0f, 0f, angle * Mathf.Rad2Deg);
            }

            if (_flickerLeft > 0)
            {
                _flickerLeft--;
            }
            else if (_lampOff)
            {
                SetLamp(true);
            }
        }

        void SetLamp(bool on)
        {
            if (lamp == null) return;
            _lampOff = !on;
            lamp.GetPropertyBlock(_block);
            // The greybox lamp material has no _EMISSION keyword, so "off" must show in the base colour.
            _block.SetColor(ColorId, on ? lampColour : LampOffColour);
            _block.SetColor(EmissionId, on ? lampColour * 2f : Color.black);
            lamp.SetPropertyBlock(_block);
        }
    }
}
