// ImportPresets: the import rules for map assets (design 4.5), applied as code so they are the same on every PC.
//
// Applied only on an asset's FIRST import (importSettingsMissing) and only under Assets/Maps/ and
// Assets/ThirdParty/, so hand changes made later in the inspector are kept. To re-apply: LB8P > Re-apply
// import presets (selected), or delete the asset's .meta and reimport.
//
//   Textures  max 1024 (2048 with the 'hero' label or a "_hero" name), mipmaps + streaming mipmaps, high-quality
//             block compression (BC7 / BC5 / BC6H by type); *_Normal / *_N -> normal map (BC5);
//             *_Mask / *_MaskMap / *_ORM -> linear; lightmaps and HDR skies stay BC6H.
//   Models    no cameras or lights, read/write off, generate lightmap UVs, normals imported,
//             blend shapes and animation off, materials not extracted (maps use their own HDRP/Lit materials).
//   Audio     Vorbis quality 50, load in background; force mono for 3D emitters (*_3d) and one-shots (sfx_*).
//             A map's own music (mus_*) at quality 35, its channels kept: a few minutes have to fit 6 MB (MapSound).
using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace LB8P
{
    public class ImportPresets : AssetPostprocessor
    {
        public const int TextureMax = 1024, HeroMax = 2048;

        static bool Mine(string path) =>
            path.StartsWith("Assets/Maps/", StringComparison.Ordinal) || path.StartsWith("Assets/ThirdParty/", StringComparison.Ordinal);

        bool Fresh => assetImporter.importSettingsMissing || forced;
        static bool forced;

        void OnPreprocessTexture()
        {
            if (!Mine(assetPath) || !Fresh) return;
            ApplyTexture((TextureImporter)assetImporter, assetPath);
        }

        public static void ApplyTexture(TextureImporter t, string path)
        {
            string n = System.IO.Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
            var main = AssetDatabase.LoadMainAssetAtPath(path);   // null on the first import
            bool hero = n.Contains("_hero") || (main != null && AssetDatabase.GetLabels(main).Contains("hero"));
            if (n.EndsWith("_normal") || n.EndsWith("_n") || n.EndsWith("_nrm")) t.textureType = TextureImporterType.NormalMap;
            if (n.EndsWith("_mask") || n.EndsWith("_maskmap") || n.EndsWith("_orm") || n.EndsWith("_rough") || n.EndsWith("_ao")) t.sRGBTexture = false;
            t.maxTextureSize = hero ? HeroMax : TextureMax;
            t.mipmapEnabled = true;
            t.streamingMipmaps = true;
            t.textureCompression = TextureImporterCompression.CompressedHQ;
            t.crunchedCompression = false;
            t.isReadable = false;
            var ps = t.GetDefaultPlatformTextureSettings();
            ps.maxTextureSize = t.maxTextureSize;
            ps.textureCompression = TextureImporterCompression.CompressedHQ;
            t.SetPlatformTextureSettings(ps);
        }

        void OnPreprocessModel()
        {
            if (!Mine(assetPath) || !Fresh) return;
            var m = (ModelImporter)assetImporter;
            m.importCameras = false;
            m.importLights = false;
            m.isReadable = false;
            m.generateSecondaryUV = true;
            m.importNormals = ModelImporterNormals.Import;
            m.importBlendShapes = false;
            m.importAnimation = false;
            m.animationType = ModelImporterAnimationType.None;
            m.materialImportMode = ModelImporterMaterialImportMode.None;
            m.meshCompression = ModelImporterMeshCompression.Low;
        }

        void OnPreprocessAudio()
        {
            if (!Mine(assetPath) || !Fresh) return;
            var a = (AudioImporter)assetImporter;
            string n = System.IO.Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();
            a.forceToMono = n.EndsWith("_3d") || n.StartsWith("sfx_");
            a.loadInBackground = true;
            var s = a.defaultSampleSettings;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = n.StartsWith("mus_") ? 0.35f : 0.5f;
            s.loadType = AudioClipLoadType.CompressedInMemory;
            a.defaultSampleSettings = s;
        }

        [MenuItem("LB8P/Re-apply import presets (selected)")]
        static void Reapply()
        {
            forced = true;
            try
            {
                foreach (var o in Selection.objects)
                {
                    string p = AssetDatabase.GetAssetPath(o);
                    if (Mine(p)) AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceUpdate);
                }
            }
            finally { forced = false; }
        }
    }
}
