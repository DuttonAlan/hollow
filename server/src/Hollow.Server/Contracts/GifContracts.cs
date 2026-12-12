namespace Hollow.Server.Contracts;

/// <summary>
/// What the app needs to search Klipy for GIFs itself: the server's key and the user's <see cref="CustomerId"/>,
/// which Klipy asks for with every request.
/// </summary>
public sealed record GifSearchDto(string ApiKey, string CustomerId);
