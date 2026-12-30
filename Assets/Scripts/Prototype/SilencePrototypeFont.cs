using System;
using UnityEngine;

/// <summary>
/// Supplies one explicitly bundled font to every runtime-created UI text element.
/// The font is downloaded by the pinned build step and included through Resources.
/// </summary>
public static class SilencePrototypeFont
{
    private const string ResourcePath = "Silence/Fonts/NanumGothic";
    private const string RequiredCharacters = "한글감지기탈출SILENCE";
    private static Font cachedFont;

    public static Font Load()
    {
        if (cachedFont != null)
            return cachedFont;

        Font font = Resources.Load<Font>(ResourcePath);
        if (font == null)
            throw new InvalidOperationException(
                "SILENCE UI font is missing from Resources: " + ResourcePath);

        font.RequestCharactersInTexture(RequiredCharacters, 32, FontStyle.Normal);
        foreach (char character in RequiredCharacters)
        {
            if (!font.HasCharacter(character))
                throw new InvalidOperationException(
                    "SILENCE UI font does not contain required glyph U+" +
                    ((int)character).ToString("X4") + ".");
        }

        // Fail with a useful managed diagnostic if the dynamic font's own
        // material shader was not retained in the player build.
        Material fontMaterial = font.material;
        if (fontMaterial == null || fontMaterial.shader == null)
            throw new InvalidOperationException(
                "SILENCE UI font material or its shader is unavailable at runtime.");
        Debug.Log("[SILENCE FONT MATERIAL] Runtime font shader: " +
            fontMaterial.shader.name + " (supported=" + fontMaterial.shader.isSupported + ").");

        cachedFont = font;
        return cachedFont;
    }
}
