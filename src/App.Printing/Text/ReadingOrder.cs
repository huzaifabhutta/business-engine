using System.Globalization;
using System.Text;

namespace App.Printing.Text;

/// <summary>
/// Puts a line with Urdu, English and numbers into the order in which the eye sees it from left to right. It follows the
/// part of the Unicode rules (UAX 9) that text without hidden direction signs needs.
/// </summary>
internal static class ReadingOrder
{
    private enum Kind
    {
        Left,
        Right,
        Digit,

        /// <summary>Such as a full stop, which belongs to a number if it stands between two digits.</summary>
        Separator,

        /// <summary>Has no direction of its own, such as a space.</summary>
        Neutral,
    }

    /// <summary>Splits a line into runs.</summary>
    /// <param name="line">The line.</param>
    /// <param name="isRightToLeft">Whether the line as a whole is read from right to left.</param>
    /// <returns>The runs, the leftmost first.</returns>
    public static IReadOnlyList<TextRun> Arrange(string line, bool isRightToLeft)
    {
        var letters = Clean(line).ToArray();
        if (letters.Length == 0) return [];
        var levels = FindLevels(letters, isRightToLeft ? Kind.Right : Kind.Left);
        var runs = new List<(TextRun Run, int Level)>();
        for (int start = 0, i = 1; i <= letters.Length; i++)
        {
            if (i < letters.Length && levels[i] == levels[start] && IsUrdu(letters, i) == IsUrdu(letters, start)) continue;
            runs.Add((new TextRun(string.Concat(letters[start..i]), levels[start] % 2 == 1, IsUrdu(letters, start)), levels[start]));
            start = i;
        }

        // The innermost ones are turned around first.
        for (var level = 2; level >= 1; level--)
        {
            for (var i = 0; i < runs.Count; i++)
            {
                var end = i;
                while (end < runs.Count && runs[end].Level >= level) end++;
                if (end == i) continue;
                runs.Reverse(i, end - i);
                i = end;
            }
        }

        return [.. runs.Select(r => r.Run)];
    }

    /// <summary>A text is read in the direction of its first letter, whatever stands around it.</summary>
    /// <param name="text">The text.</param>
    /// <param name="otherwise">The answer for a text without letters.</param>
    /// <returns>Whether it is read from right to left.</returns>
    public static bool IsRightToLeft(string text, bool otherwise) =>
        text.EnumerateRunes().Select(KindOf).Where(k => k is Kind.Left or Kind.Right).Select(k => k == Kind.Right).DefaultIfEmpty(otherwise).First();

    /// <summary>Hidden signs would be drawn as boxes. Only the two that join and separate letters mean something in Urdu.</summary>
    private static IEnumerable<Rune> Clean(string line) => line.EnumerateRunes()
        .Where(r => IsJoiner(r) || Rune.GetUnicodeCategory(r) is not (UnicodeCategory.Format or UnicodeCategory.Control));

    private static bool IsJoiner(Rune letter) => letter.Value is 0x200C or 0x200D;

    private static int[] FindLevels(Rune[] letters, Kind whole)
    {
        var kinds = Array.ConvertAll(letters, KindOf);
        var strong = whole;
        for (var i = 0; i < kinds.Length; i++)
        {
            if (IsMark(letters[i]) && i > 0) kinds[i] = kinds[i - 1];
            if (kinds[i] == Kind.Separator)
            {
                var isInNumber = i > 0 && i + 1 < kinds.Length && kinds[i - 1] is Kind.Digit && kinds[i + 1] == Kind.Digit;
                kinds[i] = isInNumber ? Kind.Digit : Kind.Neutral;
            }
        }

        for (var i = 0; i < kinds.Length; i++)
        {
            if (kinds[i] == Kind.Neutral && letters[i].Value == '%' && i > 0 && kinds[i - 1] is Kind.Digit) kinds[i] = Kind.Digit;
        }

        // A number after an English word belongs to it.
        for (var i = 0; i < kinds.Length; i++)
        {
            if (kinds[i] is Kind.Left or Kind.Right) strong = kinds[i];
            else if (kinds[i] == Kind.Digit && strong == Kind.Left) kinds[i] = Kind.Left;
        }

        var levels = new int[kinds.Length];
        for (var i = 0; i < kinds.Length; i++)
        {
            if (kinds[i] == Kind.Neutral)
            {
                var end = i;
                while (end < kinds.Length && kinds[end] == Kind.Neutral) end++;
                var before = i == 0 ? whole : SideOf(kinds[i - 1]);
                var after = end == kinds.Length ? whole : SideOf(kinds[end]);
                Array.Fill(kinds, before == after ? before : whole, i, end - i);
            }

            levels[i] = kinds[i] switch
            {
                Kind.Right => 1,
                Kind.Left when whole == Kind.Left => 0,
                _ => 2,
            };
        }

        return levels;
    }

    /// <summary>A number that was not counted as English stands among Urdu words.</summary>
    private static Kind SideOf(Kind kind) => kind == Kind.Left ? Kind.Left : Kind.Right;

    private static Kind KindOf(Rune letter) => letter.Value switch
    {
        '.' or ',' or ':' or '/' or '-' or '+' or 0x060C => Kind.Separator,
        _ when Rune.IsDigit(letter) => Kind.Digit,
        _ when !Rune.IsLetter(letter) => Kind.Neutral,
        _ => IsArabicScript(letter) ? Kind.Right : Kind.Left,
    };

    private static bool IsMark(Rune letter) =>
        IsJoiner(letter) || Rune.GetUnicodeCategory(letter) is UnicodeCategory.NonSpacingMark or UnicodeCategory.EnclosingMark;

    private static bool IsUrdu(Rune[] letters, int i)
    {
        while (i > 0 && IsMark(letters[i])) i--;
        return IsArabicScript(letters[i]);
    }

    private static bool IsArabicScript(Rune letter) => letter.Value
        is (>= 0x0600 and <= 0x06FF) or (>= 0x0750 and <= 0x077F) or (>= 0x08A0 and <= 0x08FF) or (>= 0xFB50 and <= 0xFDFF) or (>= 0xFE70 and <= 0xFEFE);
}
