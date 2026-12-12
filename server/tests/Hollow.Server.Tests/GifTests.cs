using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Hollow.Server.Contracts;
using Hollow.Server.Infrastructure.Gateway;
using Microsoft.AspNetCore.Hosting;

namespace Hollow.Server.Tests;

public sealed class GifTests(HollowFactory factory) : IClassFixture<HollowFactory>
{
    private static readonly SendGifRequest Dancing = new(
        "dancing-cat-1", "Dancing cat", "https://static.klipy.com/ii/abc/dancing-cat.mp4", 320, 240);

    [Fact]
    public async Task Ready_gives_the_key_and_a_customer_ID_that_stays_the_same()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();

        using var first = await factory.ConnectAsync(alice);
        await first.ExpectAsync(GatewayEvents.Hello);
        var gifs = (await first.ExpectAsync<ReadyData>(GatewayEvents.Ready)).Gifs!;
        using var second = await factory.ConnectAsync(alice);
        await second.ExpectAsync(GatewayEvents.Hello);
        using var bobSocket = await factory.ConnectAsync(bob);
        await bobSocket.ExpectAsync(GatewayEvents.Hello);

        Assert.Equal(HollowFactory.KlipyApiKey, gifs.ApiKey);
        Assert.Equal(gifs, (await second.ExpectAsync<ReadyData>(GatewayEvents.Ready)).Gifs);
        Assert.NotEqual(gifs.CustomerId, (await bobSocket.ExpectAsync<ReadyData>(GatewayEvents.Ready)).Gifs!.CustomerId);
        Assert.DoesNotContain(alice.Id.ToString("N"), gifs.CustomerId, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_GIF_is_a_message_without_text()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        using var bobSocket = await factory.ConnectReadyAsync(bob);

        var message = await alice.SendGifAsync(conversation.Id, Dancing with { Slug = " dancing-cat-1 " });

        var expected = new GifDto("dancing-cat-1", "Dancing cat", Dancing.Url!, 320, 240);
        Assert.Equal("", message.Content);
        Assert.Equal(expected, message.Gif);
        Assert.Equal(expected, (await bobSocket.ExpectAsync<MessageDto>(GatewayEvents.MessageCreated)).Gif);
        Assert.Equal(expected, (await bob.ListAsync()).Single().LastMessage!.Gif);
        Assert.Equal(expected, (await bob.PageAsync(conversation.Id)).Messages.Single().Gif);
        Assert.True((await bob.ReplyAsync(conversation.Id, message.Id, "Ha")).ReplyTo!.IsGif);

        var edit = await alice.Client.PatchAsJsonAsync($"/messages/{message.Id}", new EditMessageRequest("Text"));
        Assert.Equal(HttpStatusCode.BadRequest, edit.StatusCode);
    }

    [Theory]
    [InlineData("http://static.klipy.com/a.mp4")]
    [InlineData("https://static.klipy.com.example.com/a.mp4")]
    [InlineData("https://example.com/klipy.com/a.mp4")]
    [InlineData("https://user@static.klipy.com/a.mp4")]
    [InlineData("https://static.klipy.com:8443/a.mp4")]
    [InlineData("not a url")]
    public async Task Only_GIFs_from_Klipy_can_be_sent(string url)
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);

        var response = await alice.TrySendGifAsync(conversation.Id, Dancing with { Url = url });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_GIF_needs_its_size_and_comes_without_text()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);

        Assert.Equal(HttpStatusCode.BadRequest, (await alice.TrySendGifAsync(conversation.Id, Dancing with { Width = null })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await alice.TrySendGifAsync(conversation.Id, Dancing with { Slug = "" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await alice.TrySendGifAsync(conversation.Id, Dancing, "Look")).StatusCode);
    }

    [Fact]
    public async Task The_admin_can_turn_GIFs_off()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        await using var off = factory.WithWebHostBuilder(b => b.UseSetting("Gifs:Enabled", "false"));
        using var client = off.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", alice.Auth.AccessToken);
        var offAlice = alice with { Client = client };

        var response = await offAlice.TrySendGifAsync(conversation.Id, Dancing);
        using var socket = await off.Server.CreateWebSocketClient().ConnectAsync(
            new Uri($"ws://localhost/ws?access_token={alice.Auth.AccessToken}"), CancellationToken.None);
        await socket.ExpectAsync(GatewayEvents.Hello);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Null((await socket.ExpectAsync<ReadyData>(GatewayEvents.Ready)).Gifs);
    }
}
