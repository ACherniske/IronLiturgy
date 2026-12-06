using System;
using IronLiturgy.Core;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// The settings screen unit (design D6.2, D6.3): its ten keys run the <see cref="ScreenMenu"/> and its
    /// title and five lines show it. The keys are live only while the mech is powered and the arm is
    /// latched open; otherwise a key still travels and clicks (the button's own) and nothing else happens,
    /// so a hand pushing the screen home over the keys changes nothing. Unpowered, the tube is dark: no
    /// text and the phosphor's glow turned down. A change shows the same frame; a value at the end of its
    /// list flashes (0.3 s) with a dull click; RESET with nothing to reset is the dull click alone; an
    /// action row shows [DONE] for a second. The text is written from preallocated buffers, and only when
    /// something on it changed. With no <see cref="MechPower"/> (the showcase stand) it runs as powered.
    /// </summary>
    public class SettingsScreen : MonoBehaviour
    {
        const float FlashSeconds = 0.3f;
        const float DoneSeconds = 1f;
        const string Done = "[DONE]";

        [SerializeField] SwingArm arm;
        [Tooltip("The mech's power; found up the hierarchy when empty. None at all (the showcase) = powered.")]
        [SerializeField] MechPower power;
        [SerializeField] TMP_Text title;
        [Tooltip("The five row lines, top to bottom.")]
        [SerializeField] TMP_Text[] lines = new TMP_Text[ScreenPage.MaxRows];
        [Tooltip("The tube's face (CrtScreen phosphor): its glow is turned down while unpowered.")]
        [SerializeField] Renderer phosphor;
        [Tooltip("The keys in ScreenKey order: Row0-4 down the left edge, then Up, Down, Spare, Page, Reset.")]
        [SerializeField] PushButton[] keys = new PushButton[10];
        [SerializeField] AudioSource sound;
        [Tooltip("The unpowered tube's faint colour.")]
        [SerializeField] Color offColour = new Color(0.30f, 0.36f, 0.31f);
        [Tooltip("The unit's name: the standby page's title (design 12.2), as stamped on its plate.")]
        [SerializeField] string unitName = "SETTINGS";

        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int HazeId = Shader.PropertyToID("_Haze");
        static readonly int RollId = Shader.PropertyToID("_RollStrength");

        SettingsModel _model;
        ScreenMenu _menu;
        readonly char[][] _buf = new char[ScreenPage.MaxRows + 1][];   // the five lines, then the title
        readonly HudFlash _flash = new HudFlash(FlashSeconds, 0.1f);
        int _flashSlot = -1;
        int _doneSlot = -1;
        float _doneLeft;
        bool _lit;
        bool _standby;   // lit and showing the standby page (stowed or going home)
        Color[] _bright;   // each line's own colour, then the title's: the menu's brightness
        bool _glowSet;   // the phosphor's block set for _lit
        bool _dirty;   // the model changed outside a key press (a load, another screen)
        MaterialPropertyBlock _off;
        UnityAction[] _pressers;
        PushButton[] _wired;
        Action<SettingId> _onChanged;
        AudioClip _dull;
        bool _ready;

        /// <summary>The menu the keys drive (its page and picked row).</summary>
        public ScreenMenu Menu
        {
            get
            {
                Init();
                return _menu;
            }
        }

        /// <summary>The keys do something (design 12.1): powered, out (not stowed or going home), not held, and still.</summary>
        public bool Live
        {
            get
            {
                Init();
                return Powered && arm != null && arm.IsOut && !arm.IsHeld && arm.IsStill;
            }
        }

        /// <summary>The tube is on (powered); as of the last <see cref="Tick"/> or bind.</summary>
        public bool Lit => _lit;

        /// <summary>The standby page's text brightness, a share of the menu's (owner, 2026-12-06).</summary>
        public const float StandbyDim = 0.45f;

        /// <summary>Lit and showing the standby page (design 12.2): stowed or on its way home. As of the last
        /// <see cref="Tick"/> or bind.</summary>
        public bool Standby => _lit && _standby;

        /// <summary>Dull clicks played (an end of a list, a RESET with nothing to do). For tests.</summary>
        public int DullClicks { get; private set; }

        /// <summary>Text objects rewritten so far. For tests.</summary>
        public int Redraws { get; private set; }

        bool Powered => power == null || power.Powered;

        // The menu shows as soon as the screen leaves the cradle (owner, 2026-12-06); the keys wait for Live.
        bool Stowed => arm != null && !arm.IsOut;

        void Awake() => Init();

        void OnDestroy()
        {
            if (_model != null && _onChanged != null) _model.Changed -= _onChanged;
            Unwire();
        }

        void Update() => Tick(Time.deltaTime);

        /// <summary>Sets what the screen shows and reads (the cockpit's settings, its arm, the mech's power).</summary>
        public void Bind(SettingsModel model, SwingArm swingArm, MechPower mechPower)
        {
            Init();
            arm = swingArm;
            power = mechPower;
            UseModel(model ?? new SettingsModel());
        }

        /// <summary>The key for <paramref name="key"/>, or null (the showcase demo presses them).</summary>
        public PushButton Key(ScreenKey key) => keys != null && (int)key < keys.Length ? keys[(int)key] : null;

        /// <summary>Shows and changes these settings (the cockpit's, fed by <see cref="CockpitSettings"/> once loaded).</summary>
        public void UseSettings(SettingsModel model)
        {
            Init();
            UseModel(model ?? new SettingsModel());
        }

        /// <summary>Sets the text and the tube's face from code (builders and tests).</summary>
        public void BindView(TMP_Text titleText, TMP_Text[] lineTexts, Renderer phosphorFace)
        {
            if (_ready) Tint(false);   // the old texts back to their own colour
            title = titleText;
            lines = lineTexts;
            phosphor = phosphorFace;
            _glowSet = false;
            TakeColours();
            if (_ready) Show(_lit, _standby, true);
        }

        /// <summary>Sets the ten keys from code (builders and tests), in <see cref="ScreenKey"/> order.</summary>
        public void BindKeys(PushButton[] keyButtons)
        {
            keys = keyButtons;
            if (_ready) Wire();
        }

        public void Init()
        {
            if (_ready) return;
            _ready = true;
            for (int i = 0; i < _buf.Length; i++) _buf[i] = new char[ScreenText.Width];
            if (_bright == null) TakeColours();
            if (arm == null) arm = GetComponent<SwingArm>();
            if (power == null) power = GetComponentInParent<MechPower>();
            if (sound == null)
            {
                sound = gameObject.AddComponent<AudioSource>();
                sound.playOnAwake = false;
                sound.spatialBlend = 1f;
                sound.minDistance = 0.3f;
            }
            _dull = MechSounds.DryClick();
            _off = new MaterialPropertyBlock();
            _off.SetColor(ColorId, offColour);
            _off.SetFloat(HazeId, 0.012f);
            _off.SetFloat(RollId, 0f);
            _onChanged = _ => _dirty = true;
            _pressers = new UnityAction[10];
            for (int i = 0; i < _pressers.Length; i++)
            {
                var key = (ScreenKey)i;
                _pressers[i] = () => Press(key);
            }
            Wire();
            UseModel(new SettingsModel());
        }

        void UseModel(SettingsModel model)
        {
            if (_model != model)
            {
                if (_model != null) _model.Changed -= _onChanged;
                _model = model;
                _model.Changed += _onChanged;
                _menu = new ScreenMenu(_model, ScreenMenu.SettingsPages);
                _flashSlot = _doneSlot = -1;
            }
            bool lit = Powered;
            Show(lit, lit && Stowed, false);
        }

        void Wire()
        {
            Unwire();
            if (keys == null) return;
            for (int i = 0; i < keys.Length && i < _pressers.Length; i++)
                if (keys[i] != null) keys[i].onPressed.AddListener(_pressers[i]);
            _wired = keys;
        }

        void Unwire()
        {
            if (_wired == null || _pressers == null) return;
            for (int i = 0; i < _wired.Length && i < _pressers.Length; i++)
                if (_wired[i] != null) _wired[i].onPressed.RemoveListener(_pressers[i]);
            _wired = null;
        }

        /// <summary>A key went down. Runs the menu only while <see cref="Live"/>.</summary>
        public MenuResult Press(ScreenKey key)
        {
            if (!Live) return MenuResult.None;
            var result = _menu.Press(key);
            switch (result)
            {
                case MenuResult.None:
                    return result;
                case MenuResult.AtEnd:
                    DullClick();
                    if (key != ScreenKey.Reset)   // RESET with nothing to do: the click alone (owner, 2026-12-05)
                    {
                        _flashSlot = _menu.Picked;
                        _flash.Trigger();
                    }
                    break;
                case MenuResult.Ran:
                    _doneSlot = _menu.Picked;
                    _doneLeft = DoneSeconds;
                    break;
                case MenuResult.Paged:
                    _flashSlot = _doneSlot = -1;
                    break;
                case MenuResult.Changed:
                case MenuResult.ResetDone:
                    if (_flashSlot == _menu.Picked) _flashSlot = -1;
                    break;
            }
            Show(_lit, _standby, false);
            return result;
        }

        /// <summary>Follows the power, and runs the flash and the DONE timer.</summary>
        public void Tick(float dt)
        {
            Init();
            bool lit = Powered;
            bool standby = lit && Stowed;
            if (lit != _lit || standby != _standby || _dirty) Show(lit, standby, false);

            if (_flashSlot >= 0)
            {
                bool was = _flash.Visible;
                _flash.Tick(dt);
                if (!_flash.Active)
                {
                    int slot = _flashSlot;
                    _flashSlot = -1;
                    DrawLine(slot);
                }
                else if (_flash.Visible != was)
                {
                    DrawLine(_flashSlot);
                }
            }

            if (_doneSlot >= 0 && dt > 0f)
            {
                _doneLeft -= dt;
                if (_doneLeft <= 0f)
                {
                    int slot = _doneSlot;
                    _doneSlot = -1;
                    DrawLine(slot);
                }
            }
        }

        void DullClick()
        {
            DullClicks++;
            if (sound != null && _dull != null) sound.PlayOneShot(_dull, 0.6f);
        }

        // Lights or darkens the tube, picks the menu or the standby page, and rewrites every text.
        void Show(bool lit, bool standby, bool retint)
        {
            // The tube's glow only when the power flips: SetPropertyBlock allocates. Standby keeps it on.
            if (phosphor != null && (lit != _lit || !_glowSet))
            {
                phosphor.SetPropertyBlock(lit ? null : _off);
                _glowSet = true;
            }
            if (standby != _standby || retint) Tint(standby);
            if (standby && !_standby) _flashSlot = _doneSlot = -1;   // a flash or DONE ends with the menu
            _lit = lit;
            _standby = standby;
            _dirty = false;
            for (int i = 0; i < ScreenPage.MaxRows; i++) DrawLine(i);
            DrawTitle();
        }

        void DrawTitle()
        {
            if (title == null) return;
            Redraws++;
            if (!_lit)
            {
                title.text = string.Empty;
                return;
            }
            var buf = _buf[ScreenPage.MaxRows];
            title.SetText(buf, 0, _standby ? ScreenText.StandbyTitle(unitName, buf) : ScreenText.Title(_menu, buf));
        }

        void DrawLine(int slot)
        {
            if (lines == null || slot < 0 || slot >= lines.Length || lines[slot] == null) return;
            Redraws++;
            var text = lines[slot];
            var buf = _buf[slot];
            int n = !_lit ? 0 : _standby ? ScreenText.Standby(slot, buf) : ScreenText.Line(_menu, slot, buf);
            if (n == 0)
            {
                text.text = string.Empty;
                return;
            }
            if (_standby)
            {
                text.SetText(buf, 0, n);
                return;
            }

            if (slot == _doneSlot) WriteDone(slot, buf);
            if (slot == _flashSlot && !_flash.Visible)
            {
                // The value goes dark: from its '[' to the edge.
                int open = n - 1;
                while (open > 0 && buf[open] != '[') open--;
                for (int i = open; i < n; i++) buf[i] = ' ';
            }
            text.SetText(buf, 0, n);   // copies the characters: no garbage
        }

        // Each text's own colour (the menu's), the lines then the title, as bound.
        void TakeColours()
        {
            int n = lines != null ? lines.Length : 0;
            _bright = new Color[n + 1];
            for (int i = 0; i < n; i++) _bright[i] = lines[i] != null ? lines[i].color : Color.white;
            _bright[n] = title != null ? title.color : Color.white;
        }

        // The standby page dimmed to StandbyDim of the menu's brightness; else each text's own colour.
        // Only on a change: TMP rebuilds the text's colours.
        void Tint(bool dim)
        {
            if (_bright == null) return;
            int n = _bright.Length - 1;
            for (int i = 0; i < n && lines != null && i < lines.Length; i++)
                if (lines[i] != null) lines[i].color = dim ? Dimmed(_bright[i]) : _bright[i];
            if (title != null) title.color = dim ? Dimmed(_bright[n]) : _bright[n];
        }

        static Color Dimmed(Color c) => new Color(c.r * StandbyDim, c.g * StandbyDim, c.b * StandbyDim, c.a);

        // An action row's line is its label alone: put "[DONE]" at the right edge, with leaders.
        void WriteDone(int slot, char[] buf)
        {
            var row = _model.Row(_menu.CurrentPage.Rows[slot]);
            int open = ScreenText.Width - Done.Length;
            for (int i = 0; i < Done.Length; i++) buf[open + i] = Done[i];
            int labelEnd = Math.Min(2 + row.Label.Length, open);
            if (open - labelEnd >= 3)
                for (int i = labelEnd + 1; i < open - 1; i++) buf[i] = '.';
        }
    }
}
