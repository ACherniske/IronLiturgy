using UnityEngine;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// One control-kit part. Gives its renderers a wear seed (the shader user value that
    /// <c>IronLiturgy/KitWorn</c> reads) so two copies of a part chip and dirty differently. The seed
    /// comes from where the part sits in its rig (the root it belongs to, e.g. the mech), to the
    /// millimetre, so it doesn't change as the mech walks; a non-zero <see cref="seed"/> overrides it.
    /// Builders write <see cref="seed"/> (from <see cref="SeedFor(string)"/> of the part's path) so the
    /// pattern never shifts between sessions: the placement fallback can flip on a half-millimetre
    /// boundary or under a twisted torso (Phase A review 6). Set once when enabled: the user value
    /// isn't saved with the scene.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public class KitPart : MonoBehaviour
    {
        [Tooltip("0 = from the part's place in its rig. Anything else fixes this part's wear pattern.")]
        [SerializeField] uint seed;

        void OnEnable() => Apply();

        /// <summary>Seeds every renderer of the part.</summary>
        public void Apply()
        {
            Transform root = transform.root;
            Vector3 place = root == transform ? transform.position : root.InverseTransformPoint(transform.position);
            uint s = seed != 0 ? seed : SeedFor(place);
            foreach (MeshRenderer r in GetComponentsInChildren<MeshRenderer>(true))
            {
                r.SetShaderUserValue(s);
            }
        }

        /// <summary>A non-zero 30-bit seed from a name or path (builders: the part's hierarchy path).</summary>
        public static uint SeedFor(string path)
        {
            unchecked
            {
                uint h = 2166136261u;
                foreach (char c in path) h = (h ^ c) * 16777619u;
                return Mix(h);
            }
        }

        /// <summary>A non-zero 30-bit seed from a position, to the millimetre (the shader uses 3 x 10 bits).</summary>
        public static uint SeedFor(Vector3 p)
        {
            unchecked
            {
                uint h = 2166136261u;
                h = (h ^ (uint)Mathf.RoundToInt(p.x * 1000f)) * 16777619u;
                h = (h ^ (uint)Mathf.RoundToInt(p.y * 1000f)) * 16777619u;
                h = (h ^ (uint)Mathf.RoundToInt(p.z * 1000f)) * 16777619u;
                return Mix(h);
            }
        }

        static uint Mix(uint h)
        {
            unchecked
            {
                h ^= h >> 15;
                h *= 2246822519u;
                h ^= h >> 13;
                h &= 0x3FFFFFFFu;
                return h == 0u ? 1u : h;
            }
        }
    }
}
