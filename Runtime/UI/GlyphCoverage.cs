using System;
using TMPro;

namespace AlmediaSDK.UI
{
    internal static class GlyphCoverage
    {
        /// <summary>
        /// Whether the label can draw every character of <paramref name="text"/> from its font, that font's
        /// fallbacks, or the fallback fonts and default font of the project's TMP Settings. True for a null
        /// label and for an empty text. A surrogate pair is one character. An unpaired surrogate is missing.
        /// </summary>
        internal static bool Covers(TMP_Text label, string text)
        {
            if (label == null || string.IsNullOrEmpty(text)) return true;
            try
            {
                var font = label.font;
                if (font == null) return true;

                for (int i = 0; i < text.Length; i++)
                {
                    uint character = text[i];
                    if (char.IsSurrogatePair(text, i)) character = (uint)char.ConvertToUtf32(text, i++);
                    if (!Holds(font, character)) return false;
                }
                return true;
            }
            catch (Exception e)
            {
                FailureReport.Bug("The glyph check failed", e);
                return true;
            }
        }

        private static bool Holds(TMP_FontAsset font, uint character)
        {
            const FontStyles style = FontStyles.Normal;
            const FontWeight weight = FontWeight.Regular;

            if (TMP_FontAssetUtilities.GetCharacterFromFontAsset(character, font, true, style, weight, out _) != null)
                return true;
            if (TMP_FontAssetUtilities.GetCharacterFromFontAssets(character, font, TMP_Settings.fallbackFontAssets, true, style, weight, out _) != null)
                return true;

            var defaultFont = TMP_Settings.defaultFontAsset;
            return defaultFont != null
                && TMP_FontAssetUtilities.GetCharacterFromFontAsset(character, defaultFont, true, style, weight, out _) != null;
        }
    }
}
