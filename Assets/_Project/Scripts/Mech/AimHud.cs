using IronLiturgy.Core;
using TMPro;
using UnityEngine;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// The aim HUD. In the world: the reticle where the guns converge, a dot where the pilot is
    /// looking, and four brackets around a locked target; each faces the eye and is scaled by its
    /// distance so it keeps the same apparent size. On the canopy glass: the range, arm and gear
    /// boxes (text set only when it changes), a pitch marker at true scale with a pip at the gun's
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
        [Tooltip("Apparent size of each mark, degrees across.")]
        [SerializeField] float reticleDegrees = 1.6f;
        [SerializeField] float gazeDotDegrees = 0.5f;
        [SerializeField] float bracketsDegrees = 4f;

        [Header("Canopy glass")]
        [SerializeField] TMP_Text rangeText;
        [SerializeField] TMP_Text armText;
        [SerializeField] TMP_Text gearText;
        [Tooltip("The glass plane: straight ahead of the eye point, facing it. The pip positions are local to this.")]
        [SerializeField] Transform glass;
        [Tooltip("Moves up and down the pitch scale.")]
        [SerializeField] Transform pitchPip;
        [Tooltip("Local x of the pitch scale on the glass (m).")]
        [SerializeField] float pitchScaleX = -0.27f;
        [Tooltip("Moves along the twist bar.")]
        [SerializeField] Transform twistPip;
        [Tooltip("Local x of the twist bar's centre on the glass (m), and its half length.")]
        [SerializeField] float twistBarX = -0.27f;
        [SerializeField] float twistBarHalf = 0.06f;

        /// <summary>The Master Arm state shown in the arm box (set by fire control from Task 10).</summary>
        public bool Armed { get; set; }

        float _glassDistance;
        float _pitchScaleYaw;
        int _shownRange = -1;
        RangeMode _shownMode;
        bool _shownLased;
        int _shownArmed = -1;
        int _shownGear = -1;
        int _shownClassic = -1;

        void Start()
        {
            // The glass is measured from the eye point, so the pitch marker reads at true scale.
            _glassDistance = glass != null && eyePoint != null
                ? Vector3.Dot(glass.position - eyePoint.position, eyePoint.forward)
                : 0.87f;
            _pitchScaleYaw = Mathf.Atan2(pitchScaleX, _glassDistance) * Mathf.Rad2Deg;
        }

        void LateUpdate()
        {
            if (aim == null || aim.Swing == null)
            {
                return;
            }

            Vector3 eye = eyePoint.position;

            // Reticle where the guns converge.
            Place(reticle, aim.AimPointWorld, eye, reticleDegrees);

            // Gaze dot on what the pilot looks at, else at the set range; hidden while the pilot
            // looks at the cockpit itself (review R5).
            if (head != null && gazeDot != null)
            {
                float distance = aim.Range.Target;
                bool onCockpit = false;
                if (Physics.Raycast(head.position, head.forward, out RaycastHit hit, sightRange, gazeMask | cockpitMask, QueryTriggerInteraction.Ignore))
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

            UpdateGlassMarks();
            UpdateText();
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
                Vector2 onGlass = EnvelopeMap.ToGlass(new Vector2(_pitchScaleYaw, pitch), _glassDistance);
                pitchPip.localPosition = new Vector3(pitchScaleX, onGlass.y, 0f);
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
            // Text is rebuilt only when what it shows changes.
            int range = Mathf.RoundToInt(aim.Range.Target);
            if (rangeText != null && (range != _shownRange || aim.Range.Mode != _shownMode || aim.Range.Lased != _shownLased))
            {
                _shownRange = range;
                _shownMode = aim.Range.Mode;
                _shownLased = aim.Range.Lased;
                rangeText.text = HudText.Range(aim.Range.Target, aim.Range.Mode, aim.Range.Lased);
            }

            int armed = Armed ? 1 : 0;
            if (armText != null && armed != _shownArmed)
            {
                _shownArmed = armed;
                armText.text = HudText.Arm(Armed);
            }

            int gear = mover != null ? (int)mover.Gear : 0;
            int classic = mover != null && mover.Scheme == DriveScheme.Classic ? 1 : 0;
            if (gearText != null && (gear != _shownGear || classic != _shownClassic))
            {
                _shownGear = gear;
                _shownClassic = classic;
                string g = HudText.Gear((ThrottleStep)gear);
                gearText.text = classic == 1 ? g + "  CLASSIC" : g;
            }
        }
    }
}
