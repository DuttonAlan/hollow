using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Text;

namespace Hollow.Server.Tests;

/// <summary>
/// Stands in for the internet when the server fetches link previews: answers the addresses set here and 404 to
/// everything else.
/// </summary>
public sealed class FakeWeb : HttpMessageHandler
{
    private readonly ConcurrentDictionary<string, Func<CancellationToken, Task<HttpResponseMessage>>> _pages = new();

    public ConcurrentQueue<HttpRequestMessage> Requests { get; } = new();

    public void Serve(string url, Func<HttpResponseMessage> answer) => _pages[url] = _ => Task.FromResult(answer());

    /// <summary>
    /// Answers only after the delay, or not at all if the server gives up first.
    /// </summary>
    public void ServeSlowly(string url, TimeSpan delay, string html) => _pages[url] = async ct =>
    {
        await Task.Delay(delay, ct);
        return Content(Encoding.UTF8.GetBytes(html), "text/html");
    };

    public void ServeHtml(string url, string html, string contentType = "text/html; charset=utf-8") =>
        Serve(url, () => Content(Encoding.UTF8.GetBytes(html), contentType));

    public void ServeImage(string url, byte[] image, string contentType = "image/png") =>
        Serve(url, () => Content(image, contentType));

    public void Redirect(string url, string location, HttpStatusCode status = HttpStatusCode.Found) =>
        Serve(url, () => new HttpResponseMessage(status) { Headers = { Location = new Uri(location, UriKind.RelativeOrAbsolute) } });

    /// <summary>
    /// A page with Open Graph tags for a title, description, site name and, if given, image.
    /// </summary>
    public static string Page(string title, string description, string? image = null, string siteName = "Example") =>
        $"""
        <!DOCTYPE html>
        <html><head>
        <title>Not this</title>
        <meta property="og:title" content="{title}">
        <meta property="og:description" content="{description}">
        <meta property="og:site_name" content="{siteName}">
        {(image is null ? "" : $"""<meta property="og:image" content="{image}">""")}
        </head><body>Hello</body></html>
        """;

    public static HttpResponseMessage Content(byte[] body, string contentType)
    {
        var content = new ByteArrayContent(body);
        content.Headers.ContentType = MediaTypeHeaderValue.Parse(contentType);
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Enqueue(request);
        var response = _pages.TryGetValue(request.RequestUri!.AbsoluteUri, out var answer)
            ? await answer(cancellationToken)
            : new HttpResponseMessage(HttpStatusCode.NotFound);
        response.RequestMessage = request;
        return response;
    }
}
