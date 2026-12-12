namespace Hollow.Server.Infrastructure.Data.Entities;

/// <summary>
/// A GIF from Klipy that a message shows instead of text. Only its address is kept: Klipy's terms don't allow storing
/// a copy, so clients load it from Klipy.
/// </summary>
public class Gif
{
    public Guid MessageId { get; init; }
    public Message Message { get; init; } = null!;

    /// <summary>
    /// Klipy's name for the GIF.
    /// </summary>
    public required string Slug { get; init; }

    /// <summary>
    /// Klipy's description, shown as its alternative text. May be empty.
    /// </summary>
    public required string Title { get; init; }

    /// <summary>
    /// The file on Klipy's servers, an MP4 video, WebP or GIF image, as Klipy gave it.
    /// </summary>
    public required string Url { get; init; }

    /// <summary>
    /// Dimensions in pixels, so clients reserve its space before it loads.
    /// </summary>
    public int Width { get; init; }

    /// <inheritdoc cref="Width"/>
    public int Height { get; init; }
}
