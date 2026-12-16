using System;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// Automatically configures every PNG imported under Assets/_Project/Art/
    /// for crisp 270x480 (PPU 16) pixel art rendering, and enforces Single-mode
    /// 9-slice spriteBorder (5, 5, 5, 5) for UI frames under Assets/_Project/Art/UI/Frames/.
    /// </summary>
    public sealed class PixelArtImportPostprocessor : AssetPostprocessor
    {
        private const string TargetRootFolder = "Assets/_Project/Art/";
        private const string UiFramesFolder = "Assets/_Project/Art/UI/Frames/";
        private static readonly Vector4 DefaultFrameBorder = new Vector4(5f, 5f, 5f, 5f);

        private void OnPreprocessTexture()
        {
            if (string.IsNullOrEmpty(assetPath) ||
                !assetPath.StartsWith(TargetRootFolder, StringComparison.OrdinalIgnoreCase) ||
                !assetPath.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            TextureImporter importer = assetImporter as TextureImporter;
            if (importer == null)
            {
                return;
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spritePixelsPerUnit = 16f;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;

            if (assetPath.StartsWith(UiFramesFolder, StringComparison.OrdinalIgnoreCase))
            {
                importer.spriteImportMode = SpriteImportMode.Single;
                TextureImporterSettings settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                if (settings.spriteBorder == Vector4.zero)
                {
                    settings.spriteBorder = DefaultFrameBorder;
                }

                importer.SetTextureSettings(settings);
                if (importer.spriteBorder == Vector4.zero)
                {
                    importer.spriteBorder = DefaultFrameBorder;
                }
            }
        }
    }
}
