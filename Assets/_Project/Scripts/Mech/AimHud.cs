using IronLiturgy.Core;
using TMPro;
using UnityEngine;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// The aim HUD. In the world: the reticle where the guns converge, a dot where the pilot is
    /// looking, and four brackets around a locked target; each faces the eye and is scaled by its
    /// distance so it keeps the same apparent size; and a faint box round the stick's aim where the
    /// gaze takes over (nudge, lock). On the canopy glass: the range, arm and gear
    /// boxes and the ammo box (text set only when it changes; a dry trigger pull blinks the arm box
    /// when SAFE, the ammo box when empty), a pitch marker at true scale with a pip at the gun's
    /// pitch, and a twist bar (legs against torso) with a pip at the torso twist.
    /// Runs in LateUpdate, after <see cref="AimController"/>. No per-frame allocation.
    /// </summary>
    public class AimHud : MonoBehaviour
    {
        [SerializeField] AimController aim;
        [SerializeField] MechMover mover;
        [Tooltip("The pilot's design eye: the world marks face it and the glass marks are measured from it.")]
        [SerializeField] Transform eyePoint;
        [Tooltip("The Main Camera: the gaze dot follows its forward.")]
        [SerializeField] Transform head;
        [Tooltip("What the gaze dot lands on (Default | Target).")]
        [SerializeField] LayerMask gazeMask;
        [Tooltip("The cockpit's own colliders (MechParts). The gaze stops on them and the dot hides, so it is never drawn far away over a surface half a metre from the eye.")]
        [SerializeField] LayerMask cockpitMask;
        [SerializeField] float sightRange = 200f;

        [Header("World marks (unit-size, scaled per frame)")]
        [SerializeField] Transform reticle;
        [SerializeField] Transform gazeDot;
        [SerializeField] Transform brackets;
        [Tooltip("Outlines the box round the stick's aim where the gaze takes over: four thin bars (children: top, bottom, left, right), laid out from the aim's box size.")]
        [SerializeField] Transform gazeZone;
        [Tooltip("Line thickness of the take-over box, degrees.")]
        [SerializeField] float gazeZoneLineDegrees = 0.12f;
        [Tooltip("Apparent size of each mark, degrees across.")]
        [SerializeField] float reticleDegrees = 1.6f;
        [SerializeField] float gazeDotDegrees = 0.5f;
        [SerializeField] float bracketsDegrees = 4f;

        [Header("Canopy glass")]
        [SerializeField] TMP_Text rangeText;
        [Tooltip("Optional (windscreen HUD): the range as a number alone, and the AUTO tag that blinks under it in AUTO.")]
        [SerializeField] TMP_Text rangeNumberText;
        [SerializeField] GameObject rangeAutoBox;
        [SerializeField] TMP_Text armText;
        [SerializeField] TMP_Text gearText;
        [Tooltip("The glass plane: straight ahead of the eye point, facing it. The pip positions are local to this.")]
        [SerializeField] Transform glass;
        [Tooltip("Moves up and down the pitch scale.")]
        [SerializeField] Transform pitchPip;
        [Tooltip("Local x of the pitch scale on the glass (m).")]
        [SerializeField] float pitchScaleX = -0.27f;
        [Tooltip("The pitch tape's half-height on the glass (its box's): the pip travels PitchMin..PitchMax inside it. 0: the pitch at true scale.")]
        [SerializeField] float pitchTapeHalf;
        [Tooltip("Moves along the twist bar.")]
        [SerializeField] Transform twistPip;
        [Tooltip("Local x of the twist bar's centre on the glass (m), and its half length.")]
        [SerializeField] float twistBarX = -0.27f;
        [SerializeField] float twistBarHalf = 0.06f;

        [Tooltip("The arm box shows its state: SAFE in the box's own (amber) colour, ARMED in the armed colour.")]
        [SerializeField] GuardedToggle armSwitch;
        [SerializeField] Color armedColour = new Color(1f, 0.22f, 0.16f);

        [Header("Power")]
        [Tooltip("Main power: dead, every canopy mark and text is hidden; on power-on the HUD boots. Empty = always on.")]
        [SerializeField] MechPower power;
        [Tooltip("Shown only once the HUD is up: the aim marks, the glass marks, the panel and cockpit readout texts.")]
        [SerializeField] GameObject[] poweredParts = new GameObject[0];
        [Tooltip("The boot text on the canopy, shown while the HUD boots.")]
        [SerializeField] TMP_Text bootText;
        [SerializeField] float bootLineSeconds = 0.35f;
        [Tooltip("Seconds the full boot text stays before the HUD replaces it.")]
        [SerializeField] float bootHoldSeconds = 0.6f;

        [Tooltip("The arm cannon: the feed box shows the next reload step, or the rounds left when ready.")]
        [SerializeField] Cannon cannon;
        [SerializeField] TMP_Text ammoText;
        [Tooltip("Feed box colour for every step but ready (it also blinks at 2 Hz: word and colour, never colour alone).")]
        [SerializeField] Color feedStepColour = new Color(1f, 0.62f, 0.05f);

        /// <summary>The Master Arm state shown in the arm box.</summary>
        public bool Armed => armSwitch != null && armSwitch.IsOn;

        Color _safeColour;
        readonly HudFlash _armFlash = new HudFlash(0.5f, 0.1f);
        readonly HudFlash _ammoFlash = new HudFlash(0.5f, 0.1f);
        Renderer _armRenderer;
        Renderer _ammoRenderer;

        Vector2 _zoneLaidOut;
        float _glassDistance;
        float _pitchScaleYaw;
        readonly RangeLabels _rangeLabels = new RangeLabels();
        string _shownRangeLabel;
        string _shownRangeNumber;
        int _shownArmed = -1;
        int _shownGear = -1;
        int _shownClassic = -1;
        int _shownFeedStatus = -1;
        int _shownFeedRounds = -1;
        bool _feedReady = true;
        Color _readyColour;

        // The boot text, line by line: built once.
        static readonly string[] BootTexts =
        {
            "",
            "REACTOR ........ OK",
            "REACTOR ........ OK\nHYDRAULICS ..... OK",
            "REACTOR ........ OK\nHYDRAULICS ..... OK\nRANGEFINDER .... OK",
            "REACTOR ........ OK\nHYDRAULICS ..... OK\nRANGEFINDER .... OK\nFIRE CONTROL ... SAFE",
        };

        enum HudPower { Off, Booting, Holding, On }

        HudPower _state = HudPower.On;
        BootLines _boot;
        float _holdLeft;
        int _shownBootLines = -1;
        bool _started;
        AudioSource _bootSound;
        AudioClip _bootTick;

        /// <summary>The normal HUD is up (powered and booted).</summary>
        public bool HudUp => _state == HudPower.On;

        void OnEnable()
        {
            if (cannon != null) cannon.TriggerPulled += OnTriggerPulled;
            if (power != null)
            {
                power.PoweredOn += OnPoweredOn;
                power.PoweredOff += OnPoweredOff;
                // Switched back on (AVIONICS shows and hides the projection it sits on): catch up with a power-on or
                // -off it missed while off (owner, headset 2026-12-11: no reticles when AVIONICS went on after power).
                if (_started && power.Powered != (_state != HudPower.Off))
                {
                    if (power.Powered) OnPoweredOn();
                    else OnPoweredOff();
                }
            }
        }

        void OnDisable()
        {
            if (cannon != null) cannon.TriggerPulled -= OnTriggerPulled;
            if (power != null)
            {
                power.PoweredOn -= OnPoweredOn;
                power.PoweredOff -= OnPoweredOff;
            }
        }

        void OnPoweredOn()
        {
            if (_state == HudPower.On) return;
            _boot ??= new BootLines(BootTexts.Length - 1, bootLineSeconds);
            _boot.Start();
            _state = HudPower.Booting;
            ShowBoot();
        }

        void OnPoweredOff()
        {
            _state = HudPower.Off;
            _shownBootLines = -1;   // the next boot ticks its first line again
            ShowParts(false);
            if (bootText != null) bootText.gameObject.SetActive(false);
        }

        void ShowBoot()
        {
            if (bootText == null) return;
            if (!bootText.gameObject.activeSelf) bootText.gameObject.SetActive(true);
            int lines = _boot.Visible;
            if (lines == _shownBootLines) return;
            _shownBootLines = lines;
            bootText.text = BootTexts[lines];
            if (lines > 0)
            {
                BootTicks++;
                if (_bootSound != null) _bootSound.PlayOneShot(_bootTick, 0.35f);
            }
        }

        void ShowParts(bool show)
        {
            for (int i = 0; i < poweredParts.Length; i++)
            {
                if (poweredParts[i] != null && poweredParts[i].activeSelf != show) poweredParts[i].SetActive(show);
            }
        }

        /// <summary>Boot line ticks played so far (EditMode tests).</summary>
        public int BootTicks { get; private set; }

        /// <summary>
        /// One frame of the HUD's power states (LateUpdate calls it): dead, booting, holding or up.
        /// Returns true while the normal HUD is not up. Public for EditMode tests.
        /// </summary>
        public bool StepPower(float dt)
        {
            switch (_state)
            {
                case HudPower.Booting:
                    if (_boot.Tick(dt)) ShowBoot();
                    if (_boot.Done)
                    {
                        _state = HudPower.Holding;
                        _holdLeft = bootHoldSeconds;
                    }

                    return true;
                case HudPower.Holding:
                    _holdLeft -= dt;
                    if (_holdLeft > 0f) return true;
                    _state = HudPower.On;
                    if (bootText != null) bootText.gameObject.SetActive(false);
                    _shownBootLines = -1;
                    ShowParts(true);
                    return false;
                case HudPower.Off:
                    return true;
                default:
                    return false;
            }
        }

        void OnTriggerPulled(FireOutcome outcome)
        {
            if (outcome == FireOutcome.Safe) _armFlash.Trigger();
            else if (outcome == FireOutcome.Empty || outcome == FireOutcome.NoChain) _ammoFlash.Trigger();
        }

        void Start()
        {
            // The glass is measured from the eye point, so the pitch marker reads at true scale.
            _glassDistance = glass != null && eyePoint != null
                ? Vector3.Dot(glass.position - eyePoint.position, eyePoint.forward) / Mathf.Abs(glass.lossyScale.z)
                : 0.87f;   // in the glass's own units: a projected HUD is scaled about the eye (cockpit move plan Task 1b)
            _pitchScaleYaw = Mathf.Atan2(pitchScaleX, _glassDistance) * Mathf.Rad2Deg;
            _safeColour = armText != null ? armText.color : Color.white;
            _armRenderer = armText != null ? armText.GetComponent<Renderer>() : null;
            _ammoRenderer = ammoText != null ? ammoText.GetComponent<Renderer>() : null;
            _bootSound = gameObject.AddComponent<AudioSource>();
            _bootSound.playOnAwake = false;
            _bootSound.spatialBlend = 0f;
            _bootTick = MechSounds.RangeClick();
            // Dead at start: nothing on the canopy. With startPowered the HUD is up from frame 1 (no boot).
            bool powered = power == null || power.Powered;
            _state = powered ? HudPower.On : HudPower.Off;
            ShowParts(powered);
            if (bootText != null) bootText.gameObject.SetActive(false);
            _readyColour = ammoText != null ? ammoText.color : Color.white;
            _started = true;
        }

        void LateUpdate()
        {
            if (StepPower(Time.deltaTime) || aim == null || aim.Swing == null)
            {
                return;
            }

            Vector3 eye = eyePoint.position;

            // Reticle where the guns converge.
            Place(reticle, aim.AimPointWorld, eye, reticleDegrees);

            // Gaze dot on what the pilot looks at, else at the set range; hidden while the pilot
            // looks at the cockpit itself (review R5), and with stick-only aim, where the gaze does nothing.
            if (head != null && gazeDot != null)
            {
                float distance = aim.Range.Target;
                bool onCockpit = false;
                if (aim.Mode == AimMode.StickOnly)
                {
                    onCockpit = true;   // hidden, as on the cockpit
                }
                else if (Physics.Raycast(head.position, head.forward, out RaycastHit hit, sightRange, gazeMask | cockpitMask, QueryTriggerInteraction.Ignore))
                {
                    distance = hit.distance;
                    onCockpit = ((1 << hit.collider.gameObject.layer) & cockpitMask) != 0;
                }

                if (gazeDot.gameObject.activeSelf == onCockpit)
                {
                    gazeDot.gameObject.SetActive(!onCockpit);
                }

                if (!onCockpit)
                {
                    Place(gazeDot, head.position + head.forward * distance, eye, gazeDotDegrees);
                }
            }

            // Brackets around a locked target.
            Lockable target = aim.LockedTarget;
            bool locked = target != null;
            if (brackets != null)
            {
                if (brackets.gameObject.activeSelf != locked)
                {
                    brackets.gameObject.SetActive(locked);
                }

                if (locked)
                {
                    Place(brackets, target.AimPoint, eye, bracketsDegrees);
                }
            }

            PlaceGazeZone(eye);
            UpdateGlassMarks();
            UpdateText();
        }

        /// <summary>The pitch tape (owner ruling 2026-12-11): min..max squeezed into -half..+half on the glass, held there.</summary>
        public static float PitchOnTape(float pitch, float min, float max, float half)
        {
            if (max <= min) return 0f;
            return Mathf.Lerp(-half, half, Mathf.InverseLerp(min, max, pitch));
        }

        // The take-over box round the stick's aim, at the set range, a constant apparent size.
        void PlaceGazeZone(Vector3 eye)
        {
            if (gazeZone == null)
            {
                return;
            }

            GazeLock zone = aim.Lock;
            bool show = zone != null && zone.ZoneHalfYaw > 0f && zone.ZoneHalfPitch > 0f && aim.Mode != AimMode.StickOnly;
            if (gazeZone.gameObject.activeSelf != show)
            {
                gazeZone.gameObject.SetActive(show);
            }

            if (!show)
            {
                return;
            }

            var half = new Vector2(zone.ZoneHalfYaw, zone.ZoneHalfPitch);
            if (half != _zoneLaidOut)
            {
                LayOutZone(half);
                _zoneLaidOut = half;
            }

            Vector3 dir = aim.StickAimDirectionWorld;
            float distance = aim.Range.Target;
            gazeZone.SetPositionAndRotation(eye + dir * distance, Quaternion.LookRotation(dir, aim.TorsoUp));
            float unit = 2f * distance * Mathf.Tan(0.5f * Mathf.Deg2Rad);
            gazeZone.localScale = new Vector3(unit, unit, unit);
        }

        void LayOutZone(Vector2 halfDegrees)
        {
            if (gazeZone.childCount < 4)
            {
                return;
            }

            Vector2 e = HudBox.Edge(halfDegrees);
            float t = gazeZoneLineDegrees;
            Bar(gazeZone.GetChild(0), new Vector2(0f, e.y), new Vector2(2f * e.x + t, t));
            Bar(gazeZone.GetChild(1), new Vector2(0f, -e.y), new Vector2(2f * e.x + t, t));
            Bar(gazeZone.GetChild(2), new Vector2(-e.x, 0f), new Vector2(t, 2f * e.y + t));
            Bar(gazeZone.GetChild(3), new Vector2(e.x, 0f), new Vector2(t, 2f * e.y + t));
        }

        static void Bar(Transform bar, Vector2 at, Vector2 size)
        {
            bar.localPosition = new Vector3(at.x, at.y, 0f);
            bar.localRotation = Quaternion.identity;
            bar.localScale = new Vector3(size.x, size.y, 1f);
        }

        static void Place(Transform mark, Vector3 point, Vector3 eye, float degrees)
        {
            if (mark == null)
            {
                return;
            }

            Vector3 toMark = point - eye;
            float distance = toMark.magnitude;
            if (!(distance > 0.01f))
            {
                return;
            }

            // A quad's visible face looks down -Z, so +Z points away from the eye.
            mark.SetPositionAndRotation(point, Quaternion.LookRotation(toMark, Vector3.up));
            float size = 2f * distance * Mathf.Tan(0.5f * degrees * Mathf.Deg2Rad);
            mark.localScale = new Vector3(size, size, size);
        }

        void UpdateGlassMarks()
        {
            if (pitchPip != null)
            {
                float pitch = Mathf.Clamp(aim.ArmAim.y, aim.Swing.PitchMin, aim.Swing.PitchMax);
                float y = pitchTapeHalf > 0f
                    ? PitchOnTape(pitch, aim.Swing.PitchMin, aim.Swing.PitchMax, pitchTapeHalf)
                    : EnvelopeMap.ToGlass(new Vector2(_pitchScaleYaw, pitch), _glassDistance).y;
                pitchPip.localPosition = new Vector3(pitchScaleX, y, 0f);
            }

            if (twistPip != null)
            {
                float t = aim.Swing.TwistLimit > 0f ? Mathf.Clamp(aim.Swing.Twist / aim.Swing.TwistLimit, -1f, 1f) : 0f;
                Vector3 p = twistPip.localPosition;
                twistPip.localPosition = new Vector3(twistBarX + t * twistBarHalf, p.y, p.z);
            }
        }

        void UpdateText()
        {
            // Text is set only when what it shows changes. The range labels are built once (review R6),
            // so a moving range in AUTO costs no garbage.
            string rangeLabel = _rangeLabels.Get(aim.Range.Target, aim.Range.Mode, aim.Range.Lased);
            if (rangeText != null && !ReferenceEquals(rangeLabel, _shownRangeLabel))
            {
                _shownRangeLabel = rangeLabel;
                rangeText.text = rangeLabel;
            }

            if (rangeNumberText != null)
            {
                string number = HudText.RangeNumber(aim.Range.Target);
                if (!ReferenceEquals(number, _shownRangeNumber))
                {
                    _shownRangeNumber = number;
                    rangeNumberText.text = number;
                }
            }
            if (rangeAutoBox != null)
            {
                bool auto = HudFace.AutoBoxShown(aim.Range.Mode, Time.time);
                if (rangeAutoBox.activeSelf != auto) rangeAutoBox.SetActive(auto);
            }

            int armed = Armed ? 1 : 0;
            if (armText != null && armed != _shownArmed)
            {
                _shownArmed = armed;
                armText.text = HudText.Arm(Armed);
                armText.color = Armed ? armedColour : _safeColour;
            }

            int gear = mover != null ? (int)mover.Gear : 0;
            int classic = mover != null && mover.Scheme == DriveScheme.Classic ? 1 : 0;
            if (gearText != null && (gear != _shownGear || classic != _shownClassic))
            {
                _shownGear = gear;
                _shownClassic = classic;
                gearText.text = HudText.GearBox((ThrottleStep)gear, classic == 1);
            }

            ChainFeed chain = cannon != null ? cannon.Chain : null;
            if (ammoText != null && chain != null)
            {
                int status = (int)chain.Status;
                int rounds = chain.Rounds;
                if (status != _shownFeedStatus || rounds != _shownFeedRounds)
                {
                    _shownFeedStatus = status;
                    _shownFeedRounds = rounds;
                    _feedReady = chain.Status == FeedStatus.Ready;
                    ammoText.text = HudText.Feed(chain.Status, rounds);
                    ammoText.color = _feedReady ? _readyColour : feedStepColour;
                }
            }

            Blink(_armFlash, _armRenderer, true);
            // A reload step blinks at 2 Hz (on a quarter second, off a quarter second).
            Blink(_ammoFlash, _ammoRenderer, _feedReady || ((int)(Time.time * 4f) & 1) == 0);
        }

        static void Blink(HudFlash flash, Renderer box, bool lit)
        {
            flash.Tick(Time.deltaTime);
            bool visible = flash.Visible && lit;
            if (box != null && box.enabled != visible)
            {
                box.enabled = visible;
            }
        }
    }
}
