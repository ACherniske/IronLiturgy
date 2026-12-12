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
        public static readonly string[] Slots = { "Paint", "Rubber", "Brass", "Steel", "Lens", "Red", "Marking", "Yellow", "Glass", "SteelWorn" };   // SteelWorn: the shutter's rails, rubbed bright (finish Task 6)

        // Bump to reimport every kit asset when these rules change.
        public override uint GetVersion() => 5;

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(ModelFolder)) return;
            var model = (ModelImporter)assetImporter;
            model.addCollider = false;
            model.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            model.materialLocation = ModelImporterMaterialLocation.InPrefab;
            // Only ever add: a remap already in the .meta resolves by GUID whatever the import order,
            // so on a fresh clone (the FBX importing before the .mat files) nothing is stripped
            // (Phase A review 2). A slot whose material doesn't exist yet gets it on the next import
            // (the material builders reimport the kit models).
            foreach (string slot in Slots)
            {
                var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "Kit_" + slot + ".mat");
                if (mat != null) model.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), slot), mat);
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
