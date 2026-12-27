using UnityEditor;
using UnityEngine;

namespace AsfaltSehir.EditorTools
{
    /// <summary>Resources/Pbr ve PbrYedek dokularının ayarı: _c renk sRGB (BC7), _n normal haritası (BC5), _m pürüz/AO/yükseklik/metallik doğrusal veri (BC7). Bir dizide bütün katmanlar aynı boy ve biçimde olmalı.</summary>
    class PbrImport : AssetPostprocessor
    {
        public override uint GetVersion() => 1;
        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/Resources/Pbr/") && !assetPath.StartsWith("Assets/PbrYedek/")) return;
            var t = (TextureImporter)assetImporter; string n = System.IO.Path.GetFileNameWithoutExtension(assetPath); bool nrm = n.EndsWith("_n");
            t.textureType = nrm ? TextureImporterType.NormalMap : TextureImporterType.Default; t.sRGBTexture = n.EndsWith("_c"); t.convertToNormalmap = false;
            t.alphaSource = n.EndsWith("_m") ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None; t.alphaIsTransparency = false;
            t.mipmapEnabled = true; t.mipmapFilter = TextureImporterMipFilter.KaiserFilter; t.isReadable = false; t.npotScale = TextureImporterNPOTScale.None;
            t.wrapMode = TextureWrapMode.Repeat; t.filterMode = FilterMode.Trilinear; t.anisoLevel = 8; t.maxTextureSize = 1024;
            t.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Standalone", overridden = true, maxTextureSize = 1024, format = nrm ? TextureImporterFormat.BC5 : TextureImporterFormat.BC7, textureCompression = TextureImporterCompression.Compressed });
        }
    }
}
