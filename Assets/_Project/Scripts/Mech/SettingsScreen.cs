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
    /// something on it changed. With no <see cref="MechPower"/> it runs on the chair's power if it has one (the fitting's flip-down), else as powered (the showcase stand).
    /// A live tube (design 12.3, owner 2026-12-06): a block cursor blinks at 2 Hz over the picked row's
    /// '>' (on standby, after PULL TO OPEN): an amber quad one cell wide, moved and shown or hidden, never
    /// a text rewrite (the terminal face has no block glyph). A page types on, row after row, each in
    /// <see cref="RowTypeSeconds"/>, after a power-up, a swap between the menu and standby, or a page
    /// change: TMP's visible-character count, so the text itself is whole. A live key press finishes a
    /// type-on at once. The roll, grain and flicker run in the tube's shader on its own clock.
    /// </summary>
    public class SettingsScreen : MonoBehaviour
    {
        const float FlashSeconds = 0.3f;
        const float DoneSeconds = 1f;
        const string Done = "[DONE]";

        [SerializeField] SwingArm arm;
        [Tooltip("The mech's power; found up the hierarchy when empty. None at all (the showcase) = powered.")]
        [SerializeField] MechPower power;
        [Tooltip("With no mech power: the chair's (its battery, or AUX 2 for now; the fitting's flip-down, design 13.1).")]
        [SerializeField] ChairFold chairPower;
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
        [Tooltip("The block cursor: a quad one cell wide beside the lines, placed on Line0's first cell.")]
        [SerializeField] Renderer cursor;

        /// <summary>Each row's type-on time; the rows go one after another (owner, 2026-12-06).</summary>
        public const float RowTypeSeconds = 0.05f;

        /// <summary>A whole page's type-on: its five rows.</summary>
        public const float TypeOnSeconds = ScreenPage.MaxRows * RowTypeSeconds;

        /// <summary>The cursor's on and off times: 2 Hz.</summary>
        public const float BlinkSeconds = 0.25f;

        const int AllVisible = 99999;   // TMP's own default: no limit

        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int HazeId = Shader.PropertyToID("_Haze");
        static readonly int RollId = Shader.PropertyToID("_RollStrength");
        static readonly int GrainId = Shader.PropertyToID("_Grain");
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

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
        bool _typing;   // a page typing on
        float _typeT;   // seconds into it
        int _typeRun;   // counts type-on starts: a start inside Tick doesn't also advance that tick
        float _blink;   // seconds since the cursor last came on afresh
        int _cursorRow = -1, _cursorCol = -1;
        bool _cursorOn;
        Vector3 _cursorOffset;   // the quad's place from Line0, as the builder put it
        bool _cursorOffsetTaken;
        bool _cursorTinted;
        MaterialPropertyBlock _cursorBlock;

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
        /// <summary>A row that doesn't count now (LOCK CONE under STICK, design 13.2): its line at this share of the menu's brightness.</summary>
        public const float InactiveDim = 0.33f;

        /// <summary>Lit and showing the standby page (design 12.2): stowed or on its way home. As of the last
        /// <see cref="Tick"/> or bind.</summary>
        public bool Standby => _lit && _standby;

        /// <summary>Dull clicks played (an end of a list, a RESET with nothing to do). For tests.</summary>
        public int DullClicks { get; private set; }

        /// <summary>Text objects rewritten so far. For tests.</summary>
        public int Redraws { get; private set; }

        /// <summary>The mech's power if it has one, else the chair's battery, else (the showcase stand) powered.</summary>
        public bool IsPowered => power != null ? power.Powered : chairPower == null || chairPower.BatteryOn;

        bool Powered => IsPowered;

        /// <summary>The cursor's block is showing (lit, a cell to sit on, not typing, the on half of a blink).</summary>
        public bool CursorShown => _cursorOn;

        /// <summary>The cursor's row (0-4), or -1 with no cell (nothing picked, dark, typing).</summary>
        public int CursorRow => _cursorRow;

        /// <summary>The cursor's column, or -1.</summary>
        public int CursorCol => _cursorCol;

        /// <summary>A page is typing on.</summary>
        public bool TypingOn => _typing;

        /// <summary>Sets the cursor's quad from code (builders and tests); where it stands now, from Line0,
        /// is its place on a row's first cell.</summary>
        public void BindCursor(Renderer quad)
        {
            cursor = quad;
            _cursorOffsetTaken = false;
            _cursorTinted = false;
            TakeCursorOffset();
            if (_ready) Show(_lit, _standby, false);
        }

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
            _off.SetFloat(GrainId, 0f);   // a dead tube is still
            _cursorBlock = new MaterialPropertyBlock();
            if (!_cursorOffsetTaken) TakeCursorOffset();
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
            if (_typing) FinishTypeOn();   // no press is lost to the type-on (owner, 2026-12-06)
            var result = _menu.Press(key);
            switch (result)
            {
                case MenuResult.None:
                    return result;
                case MenuResult.Unavailable:   // a row that doesn't count now (design 13.2): the click alone
                    DullClick();
                    break;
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
            if (result == MenuResult.Paged) StartTypeOn();
            return result;
        }

        /// <summary>Follows the power, and runs the flash and the DONE timer.</summary>
        public void Tick(float dt)
        {
            Init();
            // The blink's clock first: a cursor that comes on afresh this tick (a finished type-on, a new
            // cell) starts at 0 and shows, whatever this tick's length.
            if (dt > 0f) _blink = Mathf.Repeat(_blink + dt, 2f * BlinkSeconds);
            bool lit = Powered;
            bool standby = lit && Stowed;
            int run = _typeRun;
            if (lit != _lit || standby != _standby || _dirty) Show(lit, standby, false);
            if (_typing && run == _typeRun && dt > 0f)
            {
                _typeT += dt;
                TypeOn();
            }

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

            PlaceCursor();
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
            if (standby != _standby || retint || !_cursorTinted) TintCursor(standby);
            if (standby && !_standby) _flashSlot = _doneSlot = -1;   // a flash or DONE ends with the menu
            bool typeOn = lit && (lit != _lit || standby != _standby);   // a power-up, or menu and standby swap
            _lit = lit;
            _standby = standby;
            _dirty = false;
            for (int i = 0; i < ScreenPage.MaxRows; i++) DrawLine(i);
            DrawTitle();
            if (typeOn) StartTypeOn();
            else if (!lit && _typing) FinishTypeOn();
            PlaceCursor();
        }

        // A page types on from nothing; the title bar shows at once.
        void StartTypeOn()
        {
            _typing = true;
            _typeT = 0f;
            _typeRun++;
            if (title != null) title.maxVisibleCharacters = AllVisible;
            TypeOn();
            PlaceCursor();
        }

        // Each row shows its share: none before its turn, a character at a time through it, all after.
        void TypeOn()
        {
            if (_typeT >= TypeOnSeconds)
            {
                FinishTypeOn();
                return;
            }
            for (int k = 0; lines != null && k < lines.Length; k++)
            {
                if (lines[k] == null) continue;
                float into = _typeT - k * RowTypeSeconds;
                int v = into <= 0f ? 0 : into >= RowTypeSeconds ? AllVisible : (int)(into / RowTypeSeconds * ScreenText.Width);
                if (lines[k].maxVisibleCharacters != v) lines[k].maxVisibleCharacters = v;
            }
        }

        void FinishTypeOn()
        {
            _typing = false;
            for (int k = 0; lines != null && k < lines.Length; k++)
                if (lines[k] != null && lines[k].maxVisibleCharacters != AllVisible) lines[k].maxVisibleCharacters = AllVisible;
            PlaceCursor();
        }

        void TakeCursorOffset()
        {
            if (cursor == null || lines == null || lines.Length == 0 || lines[0] == null) return;
            _cursorOffset = cursor.transform.localPosition - lines[0].transform.localPosition;
            _cursorOffsetTaken = true;
        }

        // The cursor's cell (none while dark or typing); a new cell starts it on; shown on the blink's first half.
        void PlaceCursor()
        {
            int row = -1, col = -1;
            bool has = _lit && !_typing && ScreenText.CursorCell(_menu, _standby, out row, out col);
            if (!has) row = col = -1;
            if (row != _cursorRow || col != _cursorCol)
            {
                _cursorRow = row;
                _cursorCol = col;
                _blink = 0f;
                if (has && cursor != null && _cursorOffsetTaken && lines != null && row < lines.Length && lines[row] != null)
                {
                    Transform q = cursor.transform;
                    q.localPosition = lines[row].transform.localPosition + _cursorOffset + new Vector3(col * q.localScale.x, 0f, 0f);
                }
            }
            _cursorOn = has && _blink < BlinkSeconds;
            if (cursor != null && cursor.enabled != _cursorOn) cursor.enabled = _cursorOn;
        }

        // The cursor in the lines' own colour, dimmed with the standby page. Only on a change: SetPropertyBlock allocates.
        void TintCursor(bool dim)
        {
            if (cursor == null || _cursorBlock == null || _bright == null || _bright.Length == 0) return;
            _cursorBlock.SetColor(BaseColorId, dim ? Dimmed(_bright[0]) : _bright[0]);
            cursor.SetPropertyBlock(_cursorBlock);
            _cursorTinted = true;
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

            // A row that doesn't count now is drawn dim (design 13.2); only on a change: TMP rebuilds its colours.
            if (_bright != null && slot < _bright.Length - 1)
            {
                Color want = _menu.Model.IsActive(_menu.CurrentPage.Rows[slot]) ? _bright[slot] : Inactive(_bright[slot]);
                if (text.color != want) text.color = want;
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
        static Color Inactive(Color c) => new Color(c.r * InactiveDim, c.g * InactiveDim, c.b * InactiveDim, c.a);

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
