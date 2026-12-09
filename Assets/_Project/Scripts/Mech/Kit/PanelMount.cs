using TMPro;
using UnityEngine;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// A kit part set into a framed panel (overhead panels plan, Task 2). The panel is the part's plate now, so the
    /// part's own <c>Base</c> is hidden (a gauge's <c>Bezel</c> is its face ring and stays), and the part's printed
    /// labels (<c>Label</c>, <c>Title</c>, <c>Pos0</c>..) go off because the panel prints them. Builders call
    /// <see cref="Mount"/> once; the change is saved with the scene.
    /// </summary>
    [DisallowMultipleComponent]
    public class PanelMount : MonoBehaviour
    {
        /// <summary>Hides the base plate (if asked) and the part's own labels.</summary>
        public void Mount(bool hideBase)
        {
            foreach (Transform t in GetComponentsInChildren<Transform>(true))
            {
                if (t == transform) continue;
                if (t.name == "Base")
                {
                    var r = t.GetComponent<Renderer>();
                    if (r != null) r.enabled = !hideBase;   // the renderer only: a collider on it still blocks hands
                }
                else if (t.parent == transform && IsLabel(t.name))
                {
                    t.gameObject.SetActive(false);
                }
            }
        }

        static bool IsLabel(string name)
        {
            if (name == "Label" || name == "Title") return true;
            if (!name.StartsWith("Pos") || name.Length == 3) return false;
            for (int i = 3; i < name.Length; i++)
                if (!char.IsDigit(name[i])) return false;
            return true;
        }

        /// <summary>The font size that prints <paramref name="font"/>'s capitals <see cref="Core.PanelPacker.LabelCap"/> tall.</summary>
        public static float LabelFontSize(TMP_FontAsset font)
        {
            var go = new GameObject("CapMeasure") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                var tmp = go.AddComponent<TextMeshPro>();
                tmp.font = font;
                tmp.fontSize = 1f;
                tmp.text = "H";
                tmp.ForceMeshUpdate();
                TMP_CharacterInfo h = tmp.textInfo.characterInfo[0];
                return Core.PanelPacker.LabelCap / (h.topLeft.y - h.baseLine);
            }
            finally
            {
                if (Application.isPlaying) Destroy(go);
                else DestroyImmediate(go);
            }
        }
    }
}
