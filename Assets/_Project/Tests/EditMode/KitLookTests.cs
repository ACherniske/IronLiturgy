using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The control kit's look: the hand-written worn gunmetal shader compiles, the toggle's material
    /// slots land on the five shared kit materials (each reading the mask atlas), the atlas imports as
    /// linear data with mip maps, and KitLook drives the global Wear and Grime sliders
    /// (plan 2026-11-29 control kit, Task 2).
    /// </summary>
    public class KitLookTests
    {
        const string Toggle = "Assets/_Project/Models/ControlKit/KitToggle.fbx";
        const string Atlas = "Assets/_Project/Textures/ControlKit/KitMasks.png";
        float _wear, _grime;

        // Shader globals outlive a test: put back what the editor had.
        [SetUp]
        public void SaveGlobals()
        {
            _wear = Shader.GetGlobalFloat("_KitWear");
            _grime = Shader.GetGlobalFloat("_KitGrime");
        }

        [TearDown]
        public void RestoreGlobals()
        {
            Shader.SetGlobalFloat("_KitWear", _wear);
            Shader.SetGlobalFloat("_KitGrime", _grime);
        }

        [Test]
        public void KitWorn_Compiles()
        {
            Shader shader = Shader.Find("IronLiturgy/KitWorn");
            Assert.IsNotNull(shader, "shader IronLiturgy/KitWorn");
            Assert.IsFalse(ShaderUtil.ShaderHasError(shader), "KitWorn has no compile errors");
            Assert.IsTrue(shader.isSupported, "KitWorn runs on this pipeline");
        }

        [Test]
        public void KitLabel_Compiles()
        {
            // Design 13.2 (owner, 2026-12-08): the chipped hazard label's paint.
            var shader = Shader.Find("IronLiturgy/KitLabel");
            Assert.IsNotNull(shader, "KitLabel shader found");
            Assert.IsFalse(ShaderUtil.ShaderHasError(shader), "KitLabel has no compile errors");
            Assert.IsTrue(shader.isSupported, "KitLabel runs on this pipeline");
        }

        [Test]
        public void Toggle_SlotsMapToKitMaterials()
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(Toggle);
            Assert.IsNotNull(go, "KitToggle.fbx imported");
            var atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(Atlas);
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
            {
                foreach (Material m in r.sharedMaterials)
                {
                    Assert.IsNotNull(m, r.name + " has no empty slot");
                    Assert.That(m.name, Does.StartWith("Kit_"), r.name + " uses a kit material");
                    Assert.AreEqual("IronLiturgy/KitWorn", m.shader.name, m.name + " uses KitWorn");
                    Assert.AreSame(atlas, m.GetTexture("_KitMasks"), m.name + " reads the mask atlas");
                }
            }
            Renderer bat = go.transform.Find("Bat").GetComponent<Renderer>();
            Assert.AreEqual("Kit_Steel", bat.sharedMaterial.name, "the bat is bare steel");
            Assert.IsNull(go.GetComponentInChildren<Collider>(), "no imported colliders");
        }

        [Test]
        public void KitMasks_ImportsLinearWithMips()
        {
            var imp = (TextureImporter)AssetImporter.GetAtPath(Atlas);
            Assert.IsNotNull(imp, "KitMasks.png has a texture importer");
            Assert.IsFalse(imp.sRGBTexture, "masks are data: linear, not sRGB");
            Assert.IsTrue(imp.mipmapEnabled, "mip maps on");
            Assert.AreEqual(2048, imp.maxTextureSize, "full 2048 atlas");
        }

        [Test]
        public void KitLook_Apply_SetsGlobals()
        {
            var go = new GameObject("KitLook");
            try
            {
                var look = go.AddComponent<KitLook>();
                // Globals outlive a test: start from a marker so a stale value can't pass.
                Shader.SetGlobalFloat("_KitWear", -1f);
                Shader.SetGlobalFloat("_KitGrime", -1f);
                look.Set(0.6f, 0.15f);
                Assert.AreEqual(0.6f, Shader.GetGlobalFloat("_KitWear"), 1e-6f);
                Assert.AreEqual(0.15f, Shader.GetGlobalFloat("_KitGrime"), 1e-6f);
                look.Set(2f, -1f);
                Assert.AreEqual(1f, Shader.GetGlobalFloat("_KitWear"), 1e-6f, "wear clamped to 1");
                Assert.AreEqual(0f, Shader.GetGlobalFloat("_KitGrime"), 1e-6f, "grime clamped to 0");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
