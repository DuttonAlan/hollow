using System.Net;
using Hollow.Server.Infrastructure.LinkPreviews;

namespace Hollow.Server.Tests;

public sealed class LinkPreviewRulesTests
{
    [Theory]
    [InlineData("See https://example.com/a.", new[] { "https://example.com/a" })]
    [InlineData("[text](https://example.com/a) and <https://example.com/b>", new[] { "https://example.com/a", "https://example.com/b" })]
    [InlineData("(https://en.wikipedia.org/wiki/Hollow_(album))", new[] { "https://en.wikipedia.org/wiki/Hollow_(album)" })]
    [InlineData("http://example.com/a http://example.com/a HTTPS://example.com/b", new[] { "http://example.com/a", "HTTPS://example.com/b" })]
    [InlineData("`https://example.com/code` and\n```\nhttps://example.com/block\n```\nhttps://example.com/text", new[] { "https://example.com/text" })]
    [InlineData("https://a.com https://b.com https://c.com https://d.com", new[] { "https://a.com", "https://b.com", "https://c.com" })]
    [InlineData("example.com ftp://example.com https:// mailto:a@example.com", new string[0])]
    public void Links_are_found_outside_code(string text, string[] expected) =>
        Assert.Equal(expected, MessageLinks.Find(text));

    [Theory]
    [InlineData("0.0.0.0")]
    [InlineData("10.1.2.3")]
    [InlineData("100.64.0.1")]
    [InlineData("127.0.0.1")]
    [InlineData("169.254.169.254")]
    [InlineData("172.16.0.1")]
    [InlineData("172.31.255.255")]
    [InlineData("192.168.1.1")]
    [InlineData("192.0.2.1")]
    [InlineData("198.18.0.1")]
    [InlineData("224.0.0.1")]
    [InlineData("255.255.255.255")]
    [InlineData("::")]
    [InlineData("::1")]
    [InlineData("::ffff:127.0.0.1")]
    [InlineData("::ffff:10.0.0.1")]
    [InlineData("64:ff9b::a00:1")]
    [InlineData("fc00::1")]
    [InlineData("fd12:3456::1")]
    [InlineData("fe80::1")]
    [InlineData("ff02::1")]
    [InlineData("2001:db8::1")]
    [InlineData("2002:a00:1::1")]
    [InlineData("2001:0:4136:e378::1")]
    public void Private_and_special_addresses_are_not_public(string address) =>
        Assert.False(PublicAddresses.IsPublic(IPAddress.Parse(address)));

    [Theory]
    [InlineData("1.1.1.1")]
    [InlineData("93.184.215.14")]
    [InlineData("172.32.0.1")]
    [InlineData("::ffff:8.8.8.8")]
    [InlineData("2606:4700:4700::1111")]
    [InlineData("2a00:1450:4001::1")]
    public void Internet_addresses_are_public(string address) =>
        Assert.True(PublicAddresses.IsPublic(IPAddress.Parse(address)));

    [Theory]
    [InlineData("http://127.0.0.1/")]
    [InlineData("http://localhost/")]
    [InlineData("http://[::1]/")]
    [InlineData("http://169.254.169.254/latest/meta-data/")]
    [InlineData("http://2130706433/")]
    public async Task The_server_does_not_connect_to_its_own_network(string url)
    {
        using var http = new HttpClient(LinkPreviewSetup.CreateHandler());

        var error = await Assert.ThrowsAsync<HttpRequestException>(() => http.GetAsync(new Uri(url)));

        Assert.Contains("not a public internet address", error.ToString(), StringComparison.Ordinal);
    }
}
