using System.Net;
using System.Net.Http.Json;
using System.Text;
using Hollow.Server.Contracts;
using Hollow.Server.Infrastructure.Gateway;
using Hollow.Server.Infrastructure.LinkPreviews;
using SkiaSharp;

namespace Hollow.Server.Tests;

public sealed class LinkPreviewTests(HollowFactory factory) : IClassFixture<HollowFactory>
{
    private FakeWeb Web => factory.Web;

    [Fact]
    public async Task A_link_gets_a_preview_with_a_copy_of_its_image()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        using var outsider = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        using var bobSocket = await factory.ConnectReadyAsync(bob);
        var site = Site();
        Web.ServeHtml($"{site}/article", FakeWeb.Page("A &amp; B", "  All about\n  it  ", "/images/cover.png", "Example News"));
        Web.ServeImage($"{site}/images/cover.png", TestImages.Encode(SKEncodedImageFormat.Png, 1200, 600));

        var message = await alice.SendAsync(conversation.Id, $"Look: {site}/article.");

        Assert.Empty(message.LinkPreviews);
        Assert.Equal(message.Id, (await bobSocket.ExpectAsync<MessageDto>(GatewayEvents.MessageCreated)).Id);
        var update = await bobSocket.ExpectAsync<LinkPreviewsData>(GatewayEvents.LinkPreviewsUpdated);
        Assert.Equal((conversation.Id, message.Id), (update.ConversationId, update.MessageId));
        var preview = Assert.Single(update.LinkPreviews);
        Assert.Equal(
            new LinkPreviewDto(preview.Id, $"{site}/article", "A & B", "All about it", "Example News", new LinkPreviewImageDto(1200, 600)),
            preview);
        Assert.Equal([preview], (await bob.PageAsync(conversation.Id)).Messages.Single().LinkPreviews);
        Assert.Equal([preview], (await bob.ListAsync()).Single().LastMessage!.LinkPreviews);

        var image = await bob.Client.GetAsync(new Uri($"/link-previews/{preview.Id}/image", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, image.StatusCode);
        Assert.Equal("image/webp", image.Content.Headers.ContentType!.MediaType);
        using var decoded = SKBitmap.Decode(await image.Content.ReadAsByteArrayAsync());
        Assert.Equal((800, 400), (decoded.Width, decoded.Height));
        var other = await outsider.Client.GetAsync(new Uri($"/link-previews/{preview.Id}/image", UriKind.Relative));
        Assert.Equal(HttpStatusCode.NotFound, other.StatusCode);

        var request = Web.Requests.First(r => r.RequestUri!.AbsoluteUri == $"{site}/article");
        Assert.Contains("Hollow", request.Headers.UserAgent.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Pages_without_Open_Graph_tags_give_their_title_and_description()
    {
        var site = Site();
        Web.ServeHtml($"{site}/plain", """
            <html><head><title> Plain page </title><meta name="description" content="Just text"></head></html>
            """);

        var preview = Assert.Single(await PreviewsOfAsync($"{site}/plain"));

        Assert.Equal(("Plain page", "Just text", new Uri(site).Host, null), (preview.Title, preview.Description, preview.SiteName, preview.Image));
    }

    [Theory]
    [InlineData("text/html; charset=iso-8859-1", false)]
    [InlineData("text/html; charset=windows-1252", false)]
    [InlineData("text/html", true)]
    public async Task Pages_in_older_character_sets_are_read_in_theirs(string contentType, bool metaCharset)
    {
        var site = Site();
        var head = metaCharset ? "<meta charset=\"windows-1252\">" : "";
        Web.Serve($"{site}/latin", () => FakeWeb.Content(
            Encoding.Latin1.GetBytes($"<html><head>{head}<title>Caf\u00e9 cr\u00e8me</title></head></html>"), contentType));

        var preview = Assert.Single(await PreviewsOfAsync($"{site}/latin"));

        Assert.Equal("Caf\u00e9 cr\u00e8me", preview.Title);
    }

    [Fact]
    public async Task Redirects_are_followed_and_the_image_is_found_from_the_last_page()
    {
        var site = Site();
        Web.Redirect($"{site}/short", $"{site}/long/");
        Web.Redirect($"{site}/long/", "page", HttpStatusCode.MovedPermanently);
        Web.ServeHtml($"{site}/long/page", FakeWeb.Page("Moved", "Here now", "cover.png"));
        Web.ServeImage($"{site}/long/cover.png", TestImages.Encode(SKEncodedImageFormat.Png, 40, 20));

        var preview = Assert.Single(await PreviewsOfAsync($"{site}/short"));

        Assert.Equal(($"{site}/short", "Moved", new LinkPreviewImageDto(40, 20)), (preview.Url, preview.Title, preview.Image));
    }

    [Fact]
    public async Task Pages_that_are_not_allowed_or_fail_get_no_preview()
    {
        var site = Site();
        var good = FakeWeb.Page("Good", "Fine");
        Web.ServeHtml($"{site}/good", good);
        Web.Serve($"{site}/json", () => FakeWeb.Content("{}"u8.ToArray(), "application/json"));
        Web.Redirect($"{site}/to-port", "http://example.com:8080/good");
        Web.Redirect($"{site}/to-ftp", "ftp://example.com/good");
        Web.Redirect($"{site}/to-user", "https://user:secret@example.com/good");
        Web.Redirect($"{site}/loop", $"{site}/loop");
        Web.ServeSlowly($"{site}/slow", TimeSpan.FromSeconds(HollowFactory.LinkPreviewTimeoutSeconds + 5), good);
        Web.ServeHtml($"{site}/huge", new string(' ', LinkPreviewFetcher.MaxPageBytes) + good);
        Web.ServeHtml($"{site}/empty", "<html><head></head><body>Nothing</body></html>");

        foreach (var path in new[] { "missing", "json", "to-port", "to-ftp", "to-user", "loop", "slow", "huge", "empty" })
        {
            // The first link that gets a preview is the second one, so the first got none.
            var preview = Assert.Single(await PreviewsOfAsync($"{site}/{path}", $"{site}/good"));
            Assert.Equal($"{site}/good", preview.Url);
        }

        Assert.Equal(LinkPreviewFetcher.MaxRedirects + 1, Web.Requests.Count(r => r.RequestUri!.AbsoluteUri == $"{site}/loop"));
    }

    [Fact]
    public async Task A_page_keeps_its_preview_without_an_image_that_is_too_large_or_not_an_image()
    {
        var site = Site();
        Web.ServeHtml($"{site}/big", FakeWeb.Page("Big", "Image", "/big.png"));
        Web.Serve($"{site}/big.png", () => FakeWeb.Content(new byte[LinkPreviewFetcher.MaxImageBytes + 1], "image/png"));
        Web.ServeHtml($"{site}/broken", FakeWeb.Page("Broken", "Image", "/broken.png"));
        Web.Serve($"{site}/broken.png", () => FakeWeb.Content(Encoding.UTF8.GetBytes("<svg/>"), "image/png"));

        var previews = await PreviewsOfAsync($"{site}/big", $"{site}/broken");

        Assert.Equal([("Big", null), ("Broken", null)], previews.Select(p => (p.Title, (LinkPreviewImageDto?)p.Image)));
    }

    [Fact]
    public async Task Editing_the_links_replaces_the_previews_and_deleting_the_message_their_images()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        using var bobSocket = await factory.ConnectReadyAsync(bob);
        var site = Site();
        Web.ServeHtml($"{site}/one", FakeWeb.Page("One", "First", "/one.png"));
        Web.ServeImage($"{site}/one.png", TestImages.Encode(SKEncodedImageFormat.Png, 10, 10));
        Web.ServeHtml($"{site}/two", FakeWeb.Page("Two", "Second", "/two.png"));
        Web.ServeImage($"{site}/two.png", TestImages.Encode(SKEncodedImageFormat.Png, 20, 10));
        var message = await alice.SendAsync(conversation.Id, $"{site}/one");
        await bobSocket.ExpectAsync(GatewayEvents.MessageCreated);
        var first = Assert.Single((await bobSocket.ExpectAsync<LinkPreviewsData>(GatewayEvents.LinkPreviewsUpdated)).LinkPreviews);
        var images = PreviewImages();

        // The same links again: nothing is fetched.
        (await alice.EditAsync(message.Id, $"Still {site}/one")).EnsureSuccessStatusCode();
        await bobSocket.ExpectAsync(GatewayEvents.MessageUpdated);
        (await alice.EditAsync(message.Id, $"Now {site}/two")).EnsureSuccessStatusCode();
        await bobSocket.ExpectAsync(GatewayEvents.MessageUpdated);
        var second = Assert.Single((await bobSocket.ExpectAsync<LinkPreviewsData>(GatewayEvents.LinkPreviewsUpdated)).LinkPreviews);

        Assert.Equal("Two", second.Title);
        Assert.NotEqual(first.Id, second.Id);
        Assert.Equal(1, Web.Requests.Count(r => r.RequestUri!.AbsoluteUri == $"{site}/one"));
        Assert.Single(PreviewImages().Except(images));
        Assert.Equal(images.Length, PreviewImages().Length);

        (await alice.EditAsync(message.Id, "No links")).EnsureSuccessStatusCode();
        await bobSocket.ExpectAsync(GatewayEvents.MessageUpdated);
        Assert.Empty((await bobSocket.ExpectAsync<LinkPreviewsData>(GatewayEvents.LinkPreviewsUpdated)).LinkPreviews);
        Assert.Equal(images.Length - 1, PreviewImages().Length);

        var kept = await alice.SendAsync(conversation.Id, $"{site}/two");
        await bobSocket.ExpectAsync(GatewayEvents.MessageCreated);
        await bobSocket.ExpectAsync(GatewayEvents.LinkPreviewsUpdated);
        (await alice.DeleteAsync(kept.Id)).EnsureSuccessStatusCode();
        Assert.Equal(images.Length - 1, PreviewImages().Length);
        Assert.Equal(0, await factory.WithDbAsync(db => Task.FromResult(db.LinkPreviews.Count(p => p.MessageId == null))));
    }

    [Fact]
    public async Task Polls_get_no_preview()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        using var bobSocket = await factory.ConnectReadyAsync(bob);
        var site = Site();
        Web.ServeHtml($"{site}/poll", FakeWeb.Page("Poll", "Page"));

        await alice.SendPollAsync(conversation.Id, $"Is {site}/poll good?", "Yes", "No");
        await bobSocket.ExpectAsync(GatewayEvents.MessageCreated);
        await alice.SendAsync(conversation.Id, "Plain");
        await bobSocket.ExpectAsync(GatewayEvents.MessageCreated);
        await bobSocket.ExpectNothingAsync();

        Assert.DoesNotContain(Web.Requests, r => r.RequestUri!.AbsoluteUri == $"{site}/poll");
    }

    /// <summary>
    /// Sends the links in a message and waits for their previews.
    /// </summary>
    private async Task<IReadOnlyList<LinkPreviewDto>> PreviewsOfAsync(params string[] links)
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        using var bobSocket = await factory.ConnectReadyAsync(bob);
        await alice.SendAsync(conversation.Id, string.Join(" and ", links));
        await bobSocket.ExpectAsync(GatewayEvents.MessageCreated);
        return (await bobSocket.ExpectAsync<LinkPreviewsData>(GatewayEvents.LinkPreviewsUpdated)).LinkPreviews;
    }

    /// <summary>
    /// A site of its own for each test, so their pages don't mix.
    /// </summary>
    private static string Site() => $"https://{Guid.NewGuid():N}.example.com";

    private string[] PreviewImages() =>
        [.. factory.StoredFiles().Where(f => f.Contains("link-previews", StringComparison.Ordinal))];
}
