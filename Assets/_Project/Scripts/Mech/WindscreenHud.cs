using IronLiturgy.Core;
using TMPro;
using UnityEngine;

namespace IronLiturgy.Mech
{
    /// <summary>The HUD painted on the front window (cockpit move plan Task 1b, the panels design's Zone 13). Owns the
    /// look, not the numbers: CockpitHud and AimHud keep writing their text. Blank until AVIONICS is on, then types
    /// in; HUD BRT sets the brightness and HUD COLOR green or amber on every text and mark; adds the compass tape,
    /// the clock and CAUTION (while MASTER CAUTION is lit).</summary>
    public class WindscreenHud : MonoBehaviour
    {
        static readonly int FaceColorId = Shader.PropertyToID("_FaceColor");
        static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");
        static readonly int MarkColorId = Shader.PropertyToID("_Color");

        [Header("Switches (empty: on, full bright, amber, no caution)")]
        [SerializeField] PokeSwitch avionics;
        [Tooltip("The electrical hub (cockpit finish Task 8): this system's power is its circuit there; none, as before.")]
        [SerializeField] CockpitElectrics electrics;
        [SerializeField] RotaryKnob brightness;
        [Tooltip("HUD COLOR: off GRN, on AMB.")]
        [SerializeField] PokeSwitch colour;
        [SerializeField] KitLamp masterCaution;
        [Tooltip("Its yaw is the compass heading; empty reads 000.")]
        [SerializeField] Transform heading;

        [Header("The glass")]
        [Tooltip("The HUD's parts, hidden while AVIONICS is off.")]
        [SerializeField] GameObject[] parts = new GameObject[0];
        [Tooltip("Every HUD text: they share the phosphor material this colours.")]
        [SerializeField] TMP_Text[] texts = new TMP_Text[0];
        [Tooltip("The lines and pips (HudMark shader).")]
        [SerializeField] Renderer[] marks = new Renderer[0];
        [SerializeField] TMP_Text compassText;
        [SerializeField] TMP_Text clockText;
        [SerializeField] TMP_Text cautionText;
        [SerializeField] float refreshRate = 15f;

        readonly char[] _compass = new char[32];
        readonly char[] _clock = new char[8];
        Material _phosphor;
        MaterialPropertyBlock _block;
        float _boot, _lastRefresh = -1f, _nextRefresh;
        int _shownCompass = -1, _shownSecond = -1;

        public bool Shown { get; private set; } = true;
        /// <summary>How far into its boot, seconds: runs while shown, holds while its breaker is out (cockpit finish
        /// Task 8, Review Focus 1), starts again when AVIONICS goes off.</summary>
        public float BootElapsed => _boot;
        public Color Colour { get; private set; }

        void Update()
        {
            if (Time.unscaledTime < _nextRefresh) return;
            _nextRefresh = Time.unscaledTime + 1f / refreshRate;
            Refresh(Time.unscaledTime);
        }

        /// <summary>Sets the HUD from its switches (Update calls it at the refresh rate; tests call it directly).</summary>
        public void Refresh(float time)
        {
            bool switchOn = avionics == null || avionics.IsOn;
            bool on = switchOn && (electrics == null || electrics.Has(Circuit.Hud));
            float step = _lastRefresh < 0f ? 0f : Mathf.Max(0f, time - _lastRefresh);
            _lastRefresh = time;
            if (!switchOn) _boot = 0f;
            else if (on) _boot = Mathf.Min(_boot + step, HudFace.BootSeconds + 1f);
            if (on != Shown || _block == null)
                foreach (var p in parts)
                    if (p != null) p.SetActive(on);
            Shown = on;
            if (!on) return;

            float brt = brightness == null ? 1f : HudFace.Brightness(brightness.Index, brightness.Positions);
            Colour = HudFace.Phosphor(colour == null || colour.IsOn, brt);
            if (!Application.isPlaying) return;   // edit mode (tests, the fitting): work out the look, touch no scene object
            Paint();

            int boot = Mathf.RoundToInt(_boot < HudFace.BootSeconds ? _boot * 1000f : -1);
            foreach (var t in texts)
                if (t != null) t.maxVisibleCharacters = boot < 0 ? 99999 : HudFace.BootCharacters(boot / 1000f, t.textInfo.characterCount);

            if (compassText != null)
            {
                int deg = heading == null ? 0 : Mathf.RoundToInt(heading.eulerAngles.y);
                if (deg != _shownCompass)
                {
                    _shownCompass = deg;
                    compassText.SetText(_compass, 0, HudFace.WriteCompass(deg, _compass));
                }
            }
            if (clockText != null)
            {
                var now = System.DateTime.Now;
                int second = now.Hour * 3600 + now.Minute * 60 + now.Second;
                if (second != _shownSecond)
                {
                    _shownSecond = second;
                    Two(now.Hour, 0); _clock[2] = ':'; Two(now.Minute, 3); _clock[5] = ':'; Two(now.Second, 6);
                    clockText.SetText(_clock, 0, 8);
                }
            }
            if (cautionText != null)
                cautionText.enabled = masterCaution != null && HudFace.CautionShown(masterCaution.Mode, time);
        }

        void Two(int v, int at)
        {
            _clock[at] = (char)('0' + v / 10);
            _clock[at + 1] = (char)('0' + v % 10);
        }

        void Paint()
        {
            if (_block == null) _block = new MaterialPropertyBlock();
            if (_phosphor == null && texts.Length > 0 && texts[0] != null)
            {
                _phosphor = new Material(texts[0].fontSharedMaterial) { name = "Hud_Phosphor (live)", hideFlags = HideFlags.DontSave };
                foreach (var t in texts)
                    if (t != null) t.fontSharedMaterial = _phosphor;
            }
            if (_phosphor != null)
            {
                _phosphor.SetColor(FaceColorId, Colour);
                Color glow = Colour;
                glow.a = 0.55f;
                _phosphor.SetColor(GlowColorId, glow);
            }
            _block.SetColor(MarkColorId, Colour);
            foreach (var m in marks)
                if (m != null) m.SetPropertyBlock(_block);
        }

        void OnDestroy()
        {
            if (_phosphor != null) DestroyImmediate(_phosphor);
        }
    }
}
