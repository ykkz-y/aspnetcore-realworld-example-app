using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Conduit.Infrastructure;

// https://stackoverflow.com/questions/2920744/url-slugify-algorithm-in-c
public static partial class Slug
{
    private const int MaxLength = 45;

    // used when nothing usable is left, e.g. a title made of symbols only
    private const string Fallback = "article";

    public static string? GenerateSlug(this string? phrase)
    {
        if (phrase is null)
        {
            return null;
        }

        // keep letters and digits of any language, so non-ASCII titles don't become empty
        var str = string.Concat(
            phrase.ToLowerInvariant().EnumerateRunes().Where(IsSlugRune).Select(r => r.ToString())
        );
        // convert multiple spaces into one space
        str = MultipleSpacesRegex().Replace(str, " ").Trim();
        // cut and trim, without splitting a surrogate pair
        if (str.Length > MaxLength)
        {
            var length = char.IsHighSurrogate(str[MaxLength - 1]) ? MaxLength - 1 : MaxLength;
            str = str[..length].Trim();
        }

        return str.Length == 0 ? Fallback : str.Replace(' ', '-');
    }

    private static bool IsSlugRune(Rune rune) =>
        Rune.IsLetterOrDigit(rune)
        || Rune.IsWhiteSpace(rune)
        || rune.Value == '-'
        // combining marks belong to the preceding letter (e.g. decomposed dakuten)
        || Rune.GetUnicodeCategory(rune)
            is UnicodeCategory.NonSpacingMark
                or UnicodeCategory.SpacingCombiningMark;

    [GeneratedRegex("\\s+")]
    private static partial Regex MultipleSpacesRegex();
}
