using UnityEditor;
using UnityEngine;

namespace TrainIdle.EditorTools
{
    /// <summary>
    /// Automatically configures brand-new textures dropped into Assets/_Project/Art/ with crisp
    /// pixel-art Sprite import settings (FilterMode.Point, no mipmaps, uncompressed RGBA32, Single Sprite).
    /// Only runs on first import (importSettingsMissing == true) so manual Inspector tweaks are preserved.
    /// </summary>
    public sealed class PixelArtSpritePostprocessor : AssetPostprocessor
    {
        private const string ArtFolderPrefix = "Assets/_Project/Art/";

        private void OnPreprocessTexture()
        {
            if (!assetPath.Replace('\\', '/').StartsWith(ArtFolderPrefix)) return;
            if (!assetImporter.importSettingsMissing) return;

            if (assetImporter is TextureImporter ti)
                ConfigureAsPixelArtSprite(ti);
        }

        public static void ConfigureAsPixelArtSprite(TextureImporter ti, Vector4? border9Slice = null, float ppu = 16f, bool forceSingleIfNoSprites = true)
        {
            if (ti == null) return;

            TextureImporterSettings settings = new TextureImporterSettings();
            ti.ReadTextureSettings(settings);
            settings.textureType = TextureImporterType.Sprite;
            if (forceSingleIfNoSprites || settings.spriteMode == (int)SpriteImportMode.None)
                settings.spriteMode = (int)SpriteImportMode.Single;
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spritePixelsPerUnit = ppu;
            settings.filterMode = FilterMode.Point;
            settings.mipmapEnabled = false;
            settings.npotScale = TextureImporterNPOTScale.None;
            settings.alphaIsTransparency = true;
            if (border9Slice.HasValue)
                settings.spriteBorder = border9Slice.Value;
            ti.SetTextureSettings(settings);

            ti.textureType = TextureImporterType.Sprite;
            if (forceSingleIfNoSprites || ti.spriteImportMode == SpriteImportMode.None)
                ti.spriteImportMode = SpriteImportMode.Single;
            ti.filterMode = FilterMode.Point;
            ti.mipmapEnabled = false;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.alphaIsTransparency = true;
            ti.spritePixelsPerUnit = ppu;

            if (border9Slice.HasValue)
                ti.spriteBorder = border9Slice.Value;
        }

        public static Sprite ImportAndLoadSprite(string assetPath, Vector4? border9Slice = null, float ppu = 16f)
        {
            Sprite existing = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
            TextureImporter ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (ti == null)
            {
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
                ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            }

            bool hasZeroSprites = existing == null;
            bool needsReimport = hasZeroSprites;
            if (ti != null)
            {
                if (ti.textureType != TextureImporterType.Sprite ||
                    ti.spriteImportMode == SpriteImportMode.None ||
                    ti.filterMode != FilterMode.Point ||
                    ti.mipmapEnabled ||
                    (border9Slice.HasValue && ti.spriteBorder != border9Slice.Value))
                {
                    needsReimport = true;
                }

                if (needsReimport)
                {
                    ConfigureAsPixelArtSprite(ti, border9Slice, ppu, forceSingleIfNoSprites: hasZeroSprites);
                    ti.SaveAndReimport();
                }
            }

            Sprite loaded = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
            if (loaded == null)
            {
                foreach (Object sub in AssetDatabase.LoadAllAssetsAtPath(assetPath))
                {
                    if (sub is Sprite sp) return sp;
                }
            }
            return loaded;
        }
    }
}
