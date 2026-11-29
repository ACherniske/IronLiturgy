using UnityEditor;
using UnityEngine;

namespace IronLiturgy.Editor
{
    /// <summary>
    /// Import rules for the Blender-made control kit (plan 2026-11-29 control kit, Task 2).
    /// Models under <see cref="ModelFolder"/>: no colliders, and every named material slot (Paint,
    /// Rubber, Brass, Steel, Lens) remapped to the shared <c>Kit_&lt;slot&gt;.mat</c>, so no part gets a
    /// material of its own. The mask atlas <see cref="AtlasPath"/>: masks are data, so linear (not
    /// sRGB), high-quality compression (BC7 on PC), mip maps, full 2048.
    /// </summary>
    public class ControlKitImporter : AssetPostprocessor
    {
        public const string ModelFolder = "Assets/_Project/Models/ControlKit/";
        public const string MaterialFolder = "Assets/_Project/Materials/ControlKit/";
        public const string AtlasPath = "Assets/_Project/Textures/ControlKit/KitMasks.png";
        public static readonly string[] Slots = { "Paint", "Rubber", "Brass", "Steel", "Lens" };

        // Bump to reimport every kit asset when these rules change.
        public override uint GetVersion() => 1;

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(ModelFolder)) return;
            var model = (ModelImporter)assetImporter;
            model.addCollider = false;
            model.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            model.materialLocation = ModelImporterMaterialLocation.InPrefab;
            foreach (string slot in Slots)
            {
                string path = MaterialFolder + "Kit_" + slot + ".mat";
                // Reimport the part when a kit material appears or changes.
                context.DependsOnSourceAsset(path);
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), slot);
                if (mat != null) model.AddRemap(id, mat);
                else model.RemoveRemap(id);
            }
        }

        void OnPreprocessTexture()
        {
            if (assetPath != AtlasPath) return;
            var tex = (TextureImporter)assetImporter;
            tex.textureType = TextureImporterType.Default;
            tex.sRGBTexture = false;
            tex.alphaSource = TextureImporterAlphaSource.None;
            tex.mipmapEnabled = true;
            tex.maxTextureSize = 2048;
            tex.textureCompression = TextureImporterCompression.CompressedHQ;
            tex.filterMode = FilterMode.Trilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.isReadable = false;
        }
    }
}
