using IronLiturgy.Core;
using UnityEngine;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// The caged dome light in the centre slot (overhead panels plan Task 9, design zone 12): LIGHTS' CABIN sets its
    /// brightness (OFF, then five steps), WHITE / RED its colour (red combat glow at 0.6 of white), and it runs off
    /// the chair's power (POWER's BATT). CABIN set while dark lights at that step when BATT comes on. The light and
    /// the lens glow are written only when one of those changes; at OFF or with no power the light is disabled.
    /// </summary>
    public class DomeLight : MonoBehaviour
    {
        /// <summary>Intensity at each CABIN step: OFF, then 1-4 and BRT. BRT is the cabin light as look gate 1 left it (0.7).</summary>
        public static readonly float[] Steps = { 0f, 0.15f, 0.26f, 0.38f, 0.50f, 0.70f };
        public static readonly Color White = new Color(1f, 0.80f, 0.58f);
        public static readonly Color RedGlow = new Color(1f, 0.12f, 0.08f);
        public const float RedFactor = 0.6f;
        /// <summary>How bright the lens glows at BRT white (HDR emission).</summary>
        const float LensGlow = 1.6f;
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        [Tooltip("LIGHTS' CABIN: OFF at index 0, then five steps up to BRT.")]
        [SerializeField] RotaryKnob cabin;
        [Tooltip("LIGHTS' WHITE / RED: on is red.")]
        [SerializeField] PokeSwitch whiteRed;
        [Tooltip("The chair: its BatteryOn (POWER's BATT) powers the dome. Empty reads as off.")]
        [SerializeField] ChairFold power;
        [Tooltip("The electrical hub (cockpit finish Task 8): this system's power is its circuit there; none, as before.")]
        [SerializeField] CockpitElectrics electrics;
        [SerializeField] Light lamp;
        [SerializeField] Renderer lens;

        MaterialPropertyBlock _block;
        int _step = -1;
        bool _red;
        float _supply = 1f;

        /// <summary>0 (off or unpowered) .. 1 (BRT).</summary>
        public float Level => _step <= 0 ? 0f : Steps[_step] / Steps[Steps.Length - 1];
        public bool Red => _red;

        public void Bind(RotaryKnob cabinKnob, PokeSwitch whiteRedSwitch, ChairFold chair, Light light, Renderer lensRenderer)
        {
            cabin = cabinKnob;
            whiteRed = whiteRedSwitch;
            power = chair;
            lamp = light;
            lens = lensRenderer;
            _step = -1;
        }

        void Update() => Tick(Time.deltaTime);

        public void Tick(float dt)
        {
            // A battery circuit (BATT alone, the layout's word; cockpit finish Task 9), through CAB LT's breaker.
            bool powered = electrics != null ? electrics.HasHot(Circuit.CabinLt) : power != null && power.BatteryOn;
            float supply = electrics != null ? electrics.LampFlicker : 1f;
            int step = powered && cabin != null ? Mathf.Clamp(cabin.Index, 0, Steps.Length - 1) : 0;
            bool red = whiteRed != null && whiteRed.IsOn;
            if (step == _step && red == _red && supply == _supply) return;
            _step = step;
            _red = red;
            _supply = supply;
            Write();
        }

        void Write()
        {
            float intensity = Steps[_step] * (_red ? RedFactor : 1f) * _supply;
            Color colour = _red ? RedGlow : White;
            if (lamp != null)
            {
                lamp.enabled = _step > 0;
                lamp.color = colour;
                lamp.intensity = intensity;
            }
            if (lens != null)
            {
                _block ??= new MaterialPropertyBlock();
                lens.GetPropertyBlock(_block);
                _block.SetColor(EmissionId, _step > 0 ? colour * (LensGlow * Level) : Color.black);
                lens.SetPropertyBlock(_block);
            }
        }
    }
}
