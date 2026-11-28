using UnityEngine;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// The visible chain: up to six big rounds on a path from the box mouth (path start), along the
    /// cradle, into the feed slot (path end). Laid, it shows min(rounds, 6) rounds filled from the slot
    /// back toward the box, so the last rounds visibly leave the box and the tail runs up the cradle.
    /// Not laid, the chain's lead round follows the chain tab's pull out of the mouth. Each
    /// <see cref="Advance"/> slides the rounds one pitch toward the slot over <c>slideSeconds</c>.
    /// Each round's mesh lies along its local X (across the chain); its forward follows the path.
    /// No allocation after Init.
    /// </summary>
    public class ChainView : MonoBehaviour
    {
        [Tooltip("Path nodes from the box mouth to the feed slot (2 or more). Their up is the rounds' up.")]
        [SerializeField] Transform[] path = new Transform[0];
        [Tooltip("The six round meshes (lead first).")]
        [SerializeField] Transform[] rounds = new Transform[0];
        [SerializeField] float slideSeconds = 0.12f;

        float[] _lengths;
        float _total;
        float _pitch;
        int _count;
        bool _laid;
        float _pull;
        float _slideLeft;
        bool _ready;

        void Awake() => Init();

        public void Init()
        {
            if (_ready)
            {
                return;
            }

            _ready = true;
            int n = path != null ? path.Length : 0;
            _lengths = new float[Mathf.Max(0, n - 1)];
            _total = 0f;
            for (int i = 0; i + 1 < n; i++)
            {
                _lengths[i] = Vector3.Distance(path[i].localPosition, path[i + 1].localPosition);
                _total += _lengths[i];
            }

            int slots = rounds != null ? rounds.Length : 0;
            _pitch = slots > 1 ? _total / (slots - 1) : _total;
        }

        /// <summary>What to show: rounds left, the chain laid or not, and the chain tab's pull (0..1).</summary>
        public void Show(int roundsLeft, bool laid, float pull01)
        {
            Init();
            _count = Mathf.Max(0, roundsLeft);
            _laid = laid;
            _pull = Mathf.Clamp01(pull01);
        }

        /// <summary>One shot or the prime: every round slides one pitch toward the slot.</summary>
        public void Advance()
        {
            Init();
            _slideLeft = slideSeconds;
        }

        void LateUpdate()
        {
            if (_slideLeft > 0f)
            {
                _slideLeft = Mathf.Max(0f, _slideLeft - Time.deltaTime);
            }

            Layout();
        }

        void Layout()
        {
            if (rounds == null || rounds.Length == 0 || _lengths == null || _lengths.Length == 0)
            {
                return;
            }

            // Arc position of the lead round: the slot end when laid, the tab's pull otherwise;
            // during a slide everything sits up to one pitch back and moves forward.
            float lead = _laid ? _total : _pull * _total;
            float back = slideSeconds > 0f ? _pitch * (_slideLeft / slideSeconds) : 0f;
            for (int i = 0; i < rounds.Length; i++)
            {
                Transform round = rounds[i];
                if (round == null)
                {
                    continue;
                }

                float s = lead - i * _pitch - back;
                bool shown = i < _count && s >= -0.001f;
                if (round.gameObject.activeSelf != shown)
                {
                    round.gameObject.SetActive(shown);
                }

                if (shown)
                {
                    Place(round, Mathf.Max(0f, s));
                }
            }
        }

        // Puts a round at arc length s along the path.
        void Place(Transform round, float s)
        {
            int seg = 0;
            while (seg < _lengths.Length - 1 && s > _lengths[seg])
            {
                s -= _lengths[seg];
                seg++;
            }

            Transform a = path[seg], b = path[seg + 1];
            float t = _lengths[seg] > 0f ? Mathf.Clamp01(s / _lengths[seg]) : 0f;
            Vector3 dir = b.position - a.position;
            round.position = Vector3.Lerp(a.position, b.position, t);
            if (dir.sqrMagnitude > 1e-8f)
            {
                round.rotation = Quaternion.LookRotation(dir, a.up);
            }
        }
    }
}
