using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Shared Sumi-e pixel art UI styling constants and 9-slice helper.
    /// Ensures 1 sprite pixel (PPU 16) = 4 Canvas pixels on a 1080x1920 Canvas (RefPPU 100).
    /// </summary>
    public static class SumiUiStyle
    {
        // (Canvas RefPPU 100 / Sprite PPU 16) * (1/4) = 1.5625 -> exact 4x pixel scale on 1080x1920.
        public const float SlicedPpuMultiplier = 1.5625f;

        public static readonly Color DeepInk = new Color(24f / 255f, 20f / 255f, 28f / 255f, 1f);         // #18141C
        public static readonly Color ParchmentLight = new Color(244f / 255f, 236f / 255f, 216f / 255f, 1f); // #F4ECD8

        public static void ApplySlicedFrame(Image image, Sprite frameSprite, Color? tint = null)
        {
            if (image == null || frameSprite == null)
            {
                return;
            }

            image.sprite = frameSprite;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = SlicedPpuMultiplier;
            image.color = tint ?? Color.white;
        }
    }
}
