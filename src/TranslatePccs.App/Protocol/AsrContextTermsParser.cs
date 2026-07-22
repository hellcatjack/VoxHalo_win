using System.Text;
using System.Text.RegularExpressions;

namespace TranslatePccs.App.Protocol;

public static class AsrContextTermsParser
{
    public const int MaxTerms = 24;
    public const int MaxJoinedChars = 160;

    private static readonly char[] SentencePunctuation = ['。', '!', '！', '?', '？', ';', '；', ':', '：'];
    private static readonly Regex PeriodAtBoundary = new(
        "\\.[\"'”’\\)\\]）】》]*$",
        RegexOptions.CultureInvariant);
    private static readonly Regex DottedUppercaseInitialism = new(
        "^(?:[A-Z]\\.){2,}$",
        RegexOptions.CultureInvariant);

    public static IReadOnlyList<string> Parse(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return [];
        }

        var terms = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var term in SplitTerms(raw))
        {
            if (ContainsDisallowedSentencePunctuation(term))
            {
                throw new ArgumentException(
                    "Hotwords cannot contain sentence punctuation; enter individual terms.",
                    nameof(raw));
            }

            if (!seen.Add(term))
            {
                continue;
            }

            terms.Add(term);
            if (terms.Count > MaxTerms)
            {
                throw new ArgumentException($"Hotwords are limited to {MaxTerms} terms.", nameof(raw));
            }
        }

        if (CountJoinedCharacters(terms) > MaxJoinedChars)
        {
            throw new ArgumentException(
                $"Hotwords are limited to {MaxJoinedChars} joined characters.",
                nameof(raw));
        }

        return terms.ToArray();
    }

    public static int CountJoinedCharacters(IReadOnlyList<string> terms)
    {
        var count = Math.Max(0, terms.Count - 1);
        foreach (var term in terms)
        {
            count += term.EnumerateRunes().Count();
        }

        return count;
    }

    private static IEnumerable<string> SplitTerms(string raw)
    {
        var current = new StringBuilder();
        foreach (var character in raw)
        {
            if (char.IsWhiteSpace(character) || character is ',' or '，')
            {
                if (current.Length > 0)
                {
                    yield return current.ToString();
                    current.Clear();
                }

                continue;
            }

            current.Append(character);
        }

        if (current.Length > 0)
        {
            yield return current.ToString();
        }
    }

    private static bool ContainsDisallowedSentencePunctuation(string term)
    {
        if (term.IndexOfAny(SentencePunctuation) >= 0)
        {
            return true;
        }

        return PeriodAtBoundary.IsMatch(term) && !DottedUppercaseInitialism.IsMatch(term);
    }
}
