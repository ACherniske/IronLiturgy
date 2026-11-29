using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The Blender-generated control-kit parts import into Unity 1:1, Y up, with no root rotation, each
    /// moving piece's pivot where the behaviour code expects it, and UV0 inside the part's tile of the
    /// shared wear-mask atlas KitMasks.png (plan 2026-11-29 control kit, Task 1; game-ready ruling).
    /// </summary>
    public class KitImportTests
    {
        const string Folder = "Assets/_Project/Models/ControlKit/";
        const float Tile = 1f / 8f;   // the atlas is 8 x 8 tiles; the toggle owns tile 0 (bottom-left)

        [Test]
        public void Toggle_ImportsAtScale_WithPivots()
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "KitToggle.fbx");
            Assert.IsNotNull(go, "KitToggle.fbx imported");
            Assert.AreEqual(Quaternion.identity, go.transform.localRotation);
            var bat = go.transform.Find("Bat");
            Assert.IsNotNull(bat, "a Bat child");
            Assert.That(Quaternion.Angle(Quaternion.identity, bat.localRotation), Is.LessThan(0.01f), "no stray rotation on the bat");
            Mesh mesh = bat.GetComponent<MeshFilter>().sharedMesh;
            Assert.That(mesh.bounds.size.y, Is.InRange(0.018f, 0.026f), "the bat stands 22 mm up its local Y");
            Assert.That(bat.localPosition.y, Is.InRange(0.004f, 0.012f), "pivot at the top of the bushing");
            foreach (Transform part in go.transform)
            {
                Mesh m = part.GetComponent<MeshFilter>().sharedMesh;
                Vector2[] uv = m.uv;
                Assert.That(uv.Length, Is.EqualTo(m.vertexCount), part.name + " has UV0");
                foreach (Vector2 p in uv)
                {
                    Assert.That(p.x, Is.InRange(-1e-4f, Tile + 1e-4f), part.name + " UV inside tile 0");
                    Assert.That(p.y, Is.InRange(-1e-4f, Tile + 1e-4f), part.name + " UV inside tile 0");
                }
            }
        }
    }
}
