using System.Globalization;
using System.Text;

namespace Engine.Runtime.Items;

/// <summary>
/// Makes text easy to find. The same Urdu word can be typed with Urdu or Arabic letters, and with or without vowel marks,
/// so both the saved name and the search are brought to one form.
/// </summary>
public static class SearchText
{
    /// <summary>Brings text to the form that is compared.</summary>
    /// <param name="text">What was typed.</param>
    /// <returns>Small letters without marks, with single spaces.</returns>
    public static string From(string text)
    {
        var result = new StringBuilder(text.Length);
        foreach (var letter in text.Normalize(NormalizationForm.FormKD))
        {
            if (char.IsWhiteSpace(letter))
            {
                if (result.Length > 0 && result[^1] != ' ') result.Append(' ');
            }
            else if (!IsInvisible(letter))
            {
                result.Append(ToCommonLetter(letter));
            }
        }

        return result.ToString().TrimEnd();
    }

    private static bool IsInvisible(char letter) =>
        letter == '\u0640' // The line that only stretches a word.
        || char.GetUnicodeCategory(letter) is UnicodeCategory.NonSpacingMark or UnicodeCategory.Format;

    private static char ToCommonLetter(char letter) => letter switch
    {
        '\u064A' or '\u0649' => '\u06CC', // Arabic yeh to Urdu yeh
        '\u0643' => '\u06A9', // Arabic kaf to Urdu kaf
        '\u0647' or '\u0629' or '\u06D5' or '\u06BE' => '\u06C1', // Every form of heh to Urdu heh
        >= '\u0660' and <= '\u0669' => (char)('0' + (letter - '\u0660')), // Arabic digits
        >= '\u06F0' and <= '\u06F9' => (char)('0' + (letter - '\u06F0')), // Urdu digits
        _ => char.ToLowerInvariant(letter),
    };
}
