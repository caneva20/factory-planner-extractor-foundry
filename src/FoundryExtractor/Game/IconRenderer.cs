using System;
using UnityEngine;

namespace FactoryPlannerExtractor.Game;

/// <summary>Renders a game icon to a PNG that fits the definition's 64 KiB icon limit.</summary>
internal static class IconRenderer {
    private const int MaxBytes = 64 * 1024;
    private static readonly int[] Sizes = { 256, 128, 64 };

    /// <summary>Returns null for an identifier the game has no icon for, because the game would substitute a placeholder.</summary>
    public static byte[]? Render(string iconIdentifier) {
        if (!ResourceDB.validateIconIdentifier(iconIdentifier)) {
            return null;
        }

        var sprite = ResourceDB.getIcon(iconIdentifier);

        foreach (var size in Sizes) {
            var png = Encode(sprite, size);

            if (png.Length <= MaxBytes) {
                return png;
            }
        }

        return null;
    }

    private static byte[] Encode(Sprite sprite, int size) {
        var texture = sprite.texture;
        var rect = sprite.textureRect;
        var scale = size / Math.Max(rect.width, rect.height);
        var width = Math.Max(1, Mathf.RoundToInt(rect.width * scale));
        var height = Math.Max(1, Mathf.RoundToInt(rect.height * scale));
        var target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var previous = RenderTexture.active;
        var readable = new Texture2D(width, height, TextureFormat.RGBA32, false);

        try {
            Graphics.Blit(
                texture,
                target,
                new Vector2(rect.width / texture.width, rect.height / texture.height),
                new Vector2(rect.x / texture.width, rect.y / texture.height)
            );
            RenderTexture.active = target;
            readable.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            readable.Apply();

            return readable.EncodeToPNG();
        }
        finally {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            UnityEngine.Object.Destroy(readable);
        }
    }
}
