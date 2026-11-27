using IronLiturgy.Core;
using UnityEngine;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// A stand-in for Plan 4's trial manager: pops the range targets one at a time in turn, one
    /// every <c>interval</c> seconds (<see cref="LoopSequence"/>), skipping none (a target still up
    /// when its turn comes stays up). Every scored hit ticks the right hand and, in the Editor and
    /// development builds, logs the hit.
    /// </summary>
    public class RangeTestLoop : MonoBehaviour
    {
        [Tooltip("Popped in this order, round and round.")]
        [SerializeField] RangeTarget[] targets;
        [SerializeField] float interval = 3f;
        [SerializeField] MechHaptics haptics;

        LoopSequence _sequence;

        void Awake()
        {
            _sequence = new LoopSequence(targets != null ? targets.Length : 0, interval);
        }

        void OnEnable()
        {
            if (targets == null) return;
            foreach (var t in targets) if (t != null) t.HitScored += OnHit;
        }

        void OnDisable()
        {
            if (targets == null) return;
            foreach (var t in targets) if (t != null) t.HitScored -= OnHit;
        }

        void Update()
        {
            int next = _sequence.Tick(Time.deltaTime);
            if (next >= 0 && targets[next] != null)
            {
                targets[next].PopUp();
            }
        }

        void OnHit(RangeTarget target, TargetHit hit)
        {
            if (haptics != null)
            {
                haptics.Pulse(Hand.Right, 0.2f, 0.05f);
            }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Debug.Log($"[Range] {target.name}: lane {target.Range:0} m, {hit.OffsetFromCentre:0.00} m from centre, {hit.SecondsUp:0.0} s after it rose");
#endif
        }
    }
}
