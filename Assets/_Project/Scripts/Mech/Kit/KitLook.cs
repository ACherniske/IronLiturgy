using UnityEngine;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// The control kit's two global look sliders (design 6.2): how worn the kit is (paint chipped
    /// through at the edges) and how grimy (dirt in the cavities). They set the shader globals
    /// <c>_KitWear</c> and <c>_KitGrime</c> that every <c>IronLiturgy/KitWorn</c> material reads, once
    /// when enabled or edited. The look is static: nothing here runs per frame.
    /// </summary>
    [ExecuteAlways]
    public class KitLook : MonoBehaviour
    {
        static readonly int WearId = Shader.PropertyToID("_KitWear");
        static readonly int GrimeId = Shader.PropertyToID("_KitGrime");

        [Tooltip("0 = factory fresh, 1 = paint worn through on every edge.")]
        [Range(0f, 1f)] [SerializeField] float wear = 0.5f;
        [Tooltip("0 = clean, 1 = dirt packed into every cavity.")]
        [Range(0f, 1f)] [SerializeField] float grime = 0.4f;

        public float Wear => wear;
        public float Grime => grime;

        /// <summary>Sets both sliders (clamped to 0..1) and applies them.</summary>
        public void Set(float wear, float grime)
        {
            this.wear = Mathf.Clamp01(wear);
            this.grime = Mathf.Clamp01(grime);
            Apply();
        }

        /// <summary>Writes the sliders to the shader globals.</summary>
        public void Apply()
        {
            Shader.SetGlobalFloat(WearId, wear);
            Shader.SetGlobalFloat(GrimeId, grime);
        }

        void OnEnable() => Apply();

        void OnValidate()
        {
            wear = Mathf.Clamp01(wear);
            grime = Mathf.Clamp01(grime);
            Apply();
        }
    }
}
