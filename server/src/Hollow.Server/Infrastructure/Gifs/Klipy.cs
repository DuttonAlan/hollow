using System.Security.Cryptography;
using System.Text;
using Hollow.Server.Contracts;
using Microsoft.Extensions.Options;

namespace Hollow.Server.Infrastructure.Gifs;

/// <summary>
/// GIF search through Klipy. Klipy's terms require the app to call it directly and to load GIFs from its servers, so
/// the server only hands out the key and checks that sent GIFs come from Klipy.
/// </summary>
public sealed class Klipy(IOptions<GifOptions> options)
{
    public const int MaxSlugLength = 200;
    public const int MaxTitleLength = 300;
    public const int MaxUrlLength = 2048;

    private const string MediaDomain = "klipy.com";

    public bool IsEnabled => options.Value.Enabled && options.Value.KlipyApiKey.Length > 0;

    /// <summary>
    /// What the user's app needs to search Klipy, or null if GIFs are off. Klipy wants the same customer ID for a user
    /// every time; it is derived from the user's ID so Klipy can't link it to anything else.
    /// </summary>
    public GifSearchDto? SearchFor(Guid userId)
    {
        if (!IsEnabled)
        {
            return null;
        }

        var key = Encoding.UTF8.GetBytes(options.Value.KlipyApiKey);
        var hash = HMACSHA256.HashData(key, userId.ToByteArray(bigEndian: true));
        return new GifSearchDto(options.Value.KlipyApiKey, Convert.ToHexStringLower(hash.AsSpan(0, 16)));
    }

    /// <summary>
    /// Whether the address is an HTTPS file on Klipy's servers.
    /// </summary>
    public static bool IsMediaUrl(string url) =>
        url.Length <= MaxUrlLength
        && Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps
        && uri.IsDefaultPort
        && uri.UserInfo.Length == 0
        && (uri.Host == MediaDomain || uri.Host.EndsWith("." + MediaDomain, StringComparison.Ordinal));
}
