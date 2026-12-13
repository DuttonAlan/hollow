using System.Text.RegularExpressions;
using AngleSharp;
using AngleSharp.Dom;

namespace Hollow.Server.Infrastructure.LinkPreviews;

/// <summary>
/// The title, description, site name and image a page gives for previews: its Open Graph and Twitter card tags, or
/// else its title and description.
/// </summary>
public sealed partial record PageMetadata(string Title, string Description, string SiteName, Uri? Image)
{
    public const int MaxTitleLength = 300;
    public const int MaxDescriptionLength = 500;
    public const int MaxSiteNameLength = 100;

    /// <summary>
    /// Reads the HTML of the page at <paramref name="address"/>. <paramref name="contentType"/> is the header the page
    /// came with, for its character set. Nothing the page refers to is loaded. Returns null if the page has neither
    /// a title nor a description.
    /// </summary>
    public static async Task<PageMetadata?> ParseAsync(Stream html, string contentType, Uri address, CancellationToken ct)
    {
        using var context = BrowsingContext.New(Configuration.Default);
        using var document = await context.OpenAsync(
            response => response.Content(html).Address(address).Header("Content-Type", contentType), ct);

        var title = Clean(Meta(document, "og:title", "twitter:title") ?? document.Title, MaxTitleLength);
        var description = Clean(Meta(document, "og:description", "twitter:description", "description"), MaxDescriptionLength);
        if (title.Length == 0 && description.Length == 0)
        {
            return null;
        }

        var siteName = Clean(Meta(document, "og:site_name"), MaxSiteNameLength);
        if (siteName.Length == 0)
        {
            siteName = Clean(address.IdnHost.StartsWith("www.", StringComparison.Ordinal) ? address.IdnHost[4..] : address.IdnHost, MaxSiteNameLength);
        }

        var image = Meta(document, "og:image:secure_url", "og:image", "og:image:url", "twitter:image", "twitter:image:src");
        var imageUri = image is not null
            && Uri.TryCreate(new Uri(document.BaseUri), image.Trim(), out var resolved)
            && (resolved.Scheme == Uri.UriSchemeHttps || resolved.Scheme == Uri.UriSchemeHttp)
                ? resolved
                : null;
        return new PageMetadata(title, description, siteName, imageUri);
    }

    /// <summary>
    /// The content of the first <c>meta</c> tag that has one of the names, tried in order, as its <c>property</c> or
    /// <c>name</c>.
    /// </summary>
    private static string? Meta(IDocument document, params string[] names)
    {
        var tags = document.QuerySelectorAll("meta[content]");
        foreach (var name in names)
        {
            foreach (var tag in tags)
            {
                if ((string.Equals(tag.GetAttribute("property"), name, StringComparison.OrdinalIgnoreCase)
                        || string.Equals(tag.GetAttribute("name"), name, StringComparison.OrdinalIgnoreCase))
                    && tag.GetAttribute("content") is { } content
                    && !string.IsNullOrWhiteSpace(content))
                {
                    return content;
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Text on one line, cut off with an ellipsis where it is too long.
    /// </summary>
    private static string Clean(string? text, int maxLength)
    {
        var line = Whitespace().Replace(text ?? "", " ").Trim();
        if (line.Length <= maxLength)
        {
            return line;
        }

        // Without splitting a character that takes two UTF-16 units.
        var cut = char.IsHighSurrogate(line[maxLength - 2]) ? maxLength - 2 : maxLength - 1;
        return string.Concat(line.AsSpan(0, cut).TrimEnd(), "…");
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
