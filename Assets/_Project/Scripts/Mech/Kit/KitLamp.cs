using IronLiturgy.Core;
using UnityEngine;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// K11, a kit lamp (control kit Task 5): lights its lens by writing <c>_EmissionColor</c> =
    /// colour x level x intensity (<see cref="LampRule"/>) through one cached MaterialPropertyBlock,
    /// on the whole renderer or one of its materials (a lens that shares a mesh with its cap). No
    /// material copies, no garbage after the first frame. The lens material itself is dark tinted
    /// glass, so off reads as unlit glass and the colour is the lamp's, per lamp.
    /// </summary>
    public class KitLamp : MonoBehaviour
    {
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        [SerializeField] Renderer target;
        [Tooltip("Which of the renderer's materials is the lens; -1 for all of them.")]
        [SerializeField] int materialIndex = -1;
        [ColorUsage(false, true)]
        [SerializeField] Color colour = new Color(1f, 0.55f, 0.12f);
        [SerializeField] float intensity = 2f;
        [SerializeField] LampMode startMode = LampMode.Off;

        readonly LampRule _rule = new LampRule();
        MaterialPropertyBlock _block;
        float _written = -1f;
        bool _ready;

        public LampMode Mode
        {
            get
            {
                Init();
                return _rule.Mode;
            }
            set
            {
                Init();
                _rule.Mode = value;
            }
        }

        /// <summary>The lamp test (ANN LT at TEST): full on whatever its mode.</summary>
        public bool Test { get; set; }

        /// <summary>All the lamps turned down (ANN LT at DIM): 1 as they are.</summary>
        public float Brightness { get; set; } = 1f;

        /// <summary>The bus's supply (cockpit finish Task 9: dips while the generators are skipped): 1 steady.</summary>
        public float Supply { get; set; } = 1f;

        /// <summary>Sets the lens and colour from code (builders and tests).</summary>
        public void Bind(Renderer lens, int index, Color lampColour, float lampIntensity)
        {
            target = lens;
            materialIndex = index;
            colour = lampColour;
            intensity = lampIntensity;
            _written = -1f;
            Init();
        }

        void Awake() => Init();

        void Init()
        {
            if (_ready) return;
            _ready = true;
            _rule.Mode = startMode;
            _block = new MaterialPropertyBlock();
        }

        void Update() => Tick(Time.time);

        /// <summary>Writes the level for <paramref name="time"/> when it changed.</summary>
        public void Tick(float time)
        {
            Init();
            if (target == null) return;
            float level = (Test ? 1f : _rule.Level(time)) * Brightness * Supply;
            if (level == _written) return;
            _written = level;
            Color c = colour * (level * intensity);
            c.a = 1f;
            if (materialIndex >= 0)
            {
                target.GetPropertyBlock(_block, materialIndex);
                _block.SetColor(EmissionId, c);
                target.SetPropertyBlock(_block, materialIndex);
            }
            else
            {
                target.GetPropertyBlock(_block);
                _block.SetColor(EmissionId, c);
                target.SetPropertyBlock(_block);
            }
        }
    }
}
