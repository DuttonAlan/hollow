using System.Net;
using System.Net.Http.Headers;
using Hollow.Server.Infrastructure.Storage;
using Microsoft.Extensions.Options;

namespace Hollow.Server.Infrastructure.LinkPreviews;

/// <summary>
/// A page's preview: what <see cref="PageMetadata"/> found and a WebP copy of its image, if it has one that could
/// be loaded.
/// </summary>
public sealed record FetchedPreview(PageMetadata Page, Thumbnail? Image);

/// <summary>
/// Loads pages and their images for previews. Its <see cref="HttpClient"/> connects only to public addresses
/// (<see cref="PublicAddresses"/>, see <see cref="LinkPreviewSetup"/>); here every address, also of a redirect,
/// must be http or https on the default port, and pages and images are limited in size and time.
/// </summary>
public sealed partial class LinkPreviewFetcher(
    HttpClient http, IOptions<LinkPreviewOptions> options, ILogger<LinkPreviewFetcher> logger)
{
    /// <summary>
    /// Only the start of a page is read, which is where its head with the tags is.
    /// </summary>
    public const int MaxPageBytes = 1024 * 1024;

    public const int MaxImageBytes = 5 * 1024 * 1024;

    public const int MaxRedirects = 5;

    /// <summary>
    /// Some sites give their tags only to clients that say they are a preview.
    /// </summary>
    private const string UserAgent = "Mozilla/5.0 (compatible; Hollow link preview)";

    /// <summary>
    /// The preview of the page, or null if it can't be loaded, isn't HTML or has neither a title nor a description.
    /// </summary>
    public async Task<FetchedPreview?> FetchAsync(string url, CancellationToken ct)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return null;
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(options.Value.TimeoutSeconds));
        try
        {
            var (response, address) = await GetAsync(uri, "text/html, application/xhtml+xml", timeout.Token);
            using var _ = response;
            var contentType = response?.Content.Headers.ContentType;
            if (response is null || contentType?.MediaType is not ("text/html" or "application/xhtml+xml"))
            {
                return null;
            }

            await using var html = await ReadAsync(response, MaxPageBytes, cutOff: true, timeout.Token);
            var page = await PageMetadata.ParseAsync(html!, contentType.ToString(), address, timeout.Token);
            if (page is null)
            {
                return null;
            }

            var image = page.Image is { } imageUri ? await FetchImageAsync(imageUri, timeout.Token) : null;
            return new FetchedPreview(page, image);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            // Whatever a page or its image does wrong, it costs only its own preview.
            LogFailed(logger, uri.IdnHost, ex.Message);
            return null;
        }
    }

    private async Task<Thumbnail?> FetchImageAsync(Uri uri, CancellationToken ct)
    {
        try
        {
            var (response, _) = await GetAsync(uri, "image/*", ct);
            using var __ = response;
            if (response?.Content.Headers.ContentType?.MediaType?.StartsWith("image/", StringComparison.Ordinal) != true)
            {
                return null;
            }

            await using var image = await ReadAsync(response, MaxImageBytes, cutOff: false, ct);
            return image is null ? null : Thumbnail.Create(image);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            // The preview is still shown, without its image.
            LogFailed(logger, uri.IdnHost, ex.Message);
            return null;
        }
    }

    /// <summary>
    /// The successful response at the address, following redirects, and the address it came from. The response is
    /// null if the address or a redirect isn't allowed or the answer isn't a success.
    /// </summary>
    private async Task<(HttpResponseMessage? Response, Uri Address)> GetAsync(Uri uri, string accept, CancellationToken ct)
    {
        for (var redirects = 0; IsAllowed(uri); redirects++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            request.Headers.UserAgent.ParseAdd(UserAgent);
            request.Headers.Accept.ParseAdd(accept);
            var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            if (response.IsSuccessStatusCode)
            {
                return (response, uri);
            }

            var (status, location) = (response.StatusCode, response.Headers.Location);
            response.Dispose();
            if (redirects == MaxRedirects
                || status is not (HttpStatusCode.MovedPermanently or HttpStatusCode.Found
                    or HttpStatusCode.SeeOther or HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect)
                || location is null)
            {
                return (null, uri);
            }

            uri = new Uri(uri, location);
        }

        return (null, uri);
    }

    /// <summary>
    /// http or https on its default port, without a user name or password.
    /// </summary>
    private static bool IsAllowed(Uri uri) =>
        uri.IsAbsoluteUri
        && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
        && uri.IsDefaultPort
        && uri.UserInfo.Length == 0
        && uri.IdnHost.Length > 0;

    /// <summary>
    /// The body, at most <paramref name="maxBytes"/> of it. Longer bodies are cut off, or with
    /// <paramref name="cutOff"/> false, give null. Decompressed bodies count by their decompressed size.
    /// </summary>
    private static async Task<MemoryStream?> ReadAsync(
        HttpResponseMessage response, int maxBytes, bool cutOff, CancellationToken ct)
    {
        if (!cutOff && response.Content.Headers.ContentLength > maxBytes)
        {
            return null;
        }

        await using var body = await response.Content.ReadAsStreamAsync(ct);
        var buffer = new byte[maxBytes + 1];
        var length = 0;
        int read;
        while (length < buffer.Length && (read = await body.ReadAsync(buffer.AsMemory(length), ct)) > 0)
        {
            length += read;
        }

        if (length > maxBytes && !cutOff)
        {
            return null;
        }

        return new MemoryStream(buffer, 0, Math.Min(length, maxBytes), writable: false);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "No link preview from {Host}: {Reason}")]
    private static partial void LogFailed(ILogger logger, string host, string reason);
}
