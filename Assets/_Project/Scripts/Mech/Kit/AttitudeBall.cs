using UnityEngine;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// The standby attitude ball (overhead panels plan, Task 6): a 40 mm ball, sky over ground, behind a
    /// fixed aircraft bar. <see cref="Set"/> turns it for the mech's pitch and roll: nose up tilts the sky
    /// toward the viewer (the horizon drops); a roll right turns the ball counterclockwise as seen, so the
    /// horizon stays level with the world. Pitch is clamped to +-60 (the ball's printed range), roll wraps
    /// to -180..180. Kit frame: +Y out of the face, sky up the face (-Z) at rest. An output: nothing to grab.
    /// </summary>
    public class AttitudeBall : MonoBehaviour
    {
        public const float PitchLimit = 60f;

        [Tooltip("Turns about its centre; at rest the sky is up the face.")]
        [SerializeField] Transform ball;
        [SerializeField, HideInInspector] Quaternion ballRest = Quaternion.identity;
        [SerializeField, HideInInspector] bool hasRest;

        bool _ready;

        /// <summary>The pitch shown, degrees, nose up +; -60..60.</summary>
        public float Pitch { get; private set; }

        /// <summary>The roll shown, degrees, right wing down +; -180..180.</summary>
        public float Roll { get; private set; }

        /// <summary>Sets the ball from code (builders and tests); it must be at its authored rest (level).</summary>
        public void Bind(Transform ballTransform)
        {
            if (!hasRest || ball != ballTransform) ballRest = ballTransform.localRotation;
            hasRest = true;
            ball = ballTransform;
            _ready = false;
            Init();
        }

        void Awake() => Init();

        void Init()
        {
            if (_ready) return;
            _ready = true;
            if (!hasRest && ball != null)
            {
                ballRest = ball.localRotation;
                hasRest = true;
            }

            Pose();
        }

        /// <summary>Shows a pitch (clamped to +-60) and a roll (wrapped), degrees.</summary>
        public void Set(float pitchDeg, float rollDeg)
        {
            Init();
            Pitch = Mathf.Clamp(pitchDeg, -PitchLimit, PitchLimit);
            float r = Mathf.Repeat(rollDeg + 180f, 360f) - 180f;
            Roll = r <= -180f ? 180f : r;
            Pose();
        }

        void Pose()
        {
            if (ball == null) return;
            // Pitch about the face's X (the sky pole, -Z, toward +Y), then the bank about the face's normal.
            ball.localRotation = Quaternion.AngleAxis(-Roll, Vector3.up) * Quaternion.AngleAxis(Pitch, Vector3.right) * ballRest;
        }
    }
}
