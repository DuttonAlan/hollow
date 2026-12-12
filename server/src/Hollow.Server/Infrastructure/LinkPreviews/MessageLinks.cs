using System.Text.RegularExpressions;

namespace Hollow.Server.Infrastructure.LinkPreviews;

/// <summary>
/// The http:// and https:// links in a message's text that get a preview. Links in code are left out.
/// </summary>
public static partial class MessageLinks
{
    public const int MaxLinks = 3;
    public const int MaxUrlLength = 2048;

    /// <summary>
    /// The first <see cref="MaxLinks"/> different links, in the order they appear.
    /// </summary>
    public static IReadOnlyList<string> Find(string text)
    {
        var withoutCode = InlineCode().Replace(CodeBlock().Replace(text, " "), " ");
        var links = new List<string>();
        foreach (Match match in Link().Matches(withoutCode))
        {
            var link = Trim(match.Value);
            if (link.Length <= MaxUrlLength
                && Uri.TryCreate(link, UriKind.Absolute, out var uri)
                && uri.Host.Length > 0
                && !links.Contains(link))
            {
                links.Add(link);
                if (links.Count == MaxLinks)
                {
                    break;
                }
            }
        }

        return links;
    }

    /// <summary>
    /// Leaves out punctuation that ends the sentence, and closing brackets that the link doesn't open, as in
    /// <c>[text](https://example.com)</c> or <c>(see https://example.com)</c>.
    /// </summary>
    private static string Trim(string link)
    {
        while (link.Length > 0)
        {
            var last = link[^1];
            if (".,;:!?*_~'\"".Contains(last, StringComparison.Ordinal)
                || (last == ')' && link.Count(c => c == '(') < link.Count(c => c == ')'))
                || (last == ']' && link.Count(c => c == '[') < link.Count(c => c == ']')))
            {
                link = link[..^1];
            }
            else
            {
                break;
            }
        }

        return link;
    }

    [GeneratedRegex(@"https?://[^\s<>""`]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Link();

    [GeneratedRegex(@"^(```|~~~).*?(^\1|\z)", RegexOptions.Multiline | RegexOptions.Singleline)]
    private static partial Regex CodeBlock();

    [GeneratedRegex("(`+).+?\\1", RegexOptions.Singleline)]
    private static partial Regex InlineCode();
}
