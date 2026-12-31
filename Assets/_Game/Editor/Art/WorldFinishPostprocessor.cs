using UnityEditor;
using UnityEngine;

namespace CriticalMass.Editor.Art
{
    /// <summary>
    /// World finish (demo/world-look): import rules of the paint tiles in Resources/World/Finish, enforced on every import. They hold
    /// amounts, not colours (0.5 = unchanged), so none is sRGB; they repeat; they keep mipmaps, which fade the paint to "unchanged"
    /// with distance; BC7. The stone numbers are read exactly: one byte, point sampled, no mipmaps, never compressed.
    /// </summary>
    public sealed class WorldFinishPostprocessor : AssetPostprocessor
    {
        public const string Dir = "Assets/_Game/Resources/World/Finish/";

        public override uint GetVersion() => 1;

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Dir, System.StringComparison.Ordinal)) return;
            Apply((TextureImporter)assetImporter, assetPath.EndsWith("_id.png", System.StringComparison.Ordinal));
        }

        static void Apply(TextureImporter ti, bool numbers)
        {
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = false;
            ti.alphaIsTransparency = false;
            ti.isReadable = false;
            ti.wrapMode = TextureWrapMode.Repeat;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.maxTextureSize = 1024;
            ti.mipmapEnabled = !numbers;
            ti.filterMode = numbers ? FilterMode.Point : FilterMode.Bilinear;
            ti.anisoLevel = numbers ? 0 : 2;
            ti.textureCompression = numbers ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;
            TextureImporterPlatformSettings ps = ti.GetPlatformTextureSettings("Standalone");
            ps.overridden = true;
            ps.maxTextureSize = 1024;
            ps.format = numbers ? TextureImporterFormat.R8 : TextureImporterFormat.BC7;
            ti.SetPlatformTextureSettings(ps);
        }
    }
}
