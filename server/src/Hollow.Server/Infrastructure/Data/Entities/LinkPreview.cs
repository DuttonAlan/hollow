namespace Hollow.Server.Infrastructure.Data.Entities;

/// <summary>
/// What the server found on a page that a message links to: its title, description and a copy of its image.
/// Deleting the message, or editing its links, keeps the row with <see cref="MessageId"/> null until
/// <c>LinkPreviewService</c> has deleted the image file.
/// </summary>
public class LinkPreview
{
    public Guid Id { get; init; } = Ids.New();

    public Guid? MessageId { get; set; }
    public Message? Message { get; init; }

    /// <summary>
    /// Order of the links in the message, from 0.
    /// </summary>
    public int Position { get; init; }

    /// <summary>
    /// The link as the message has it.
    /// </summary>
    public required string Url { get; init; }

    /// <summary>
    /// The page's title. May be empty if it has a description.
    /// </summary>
    public required string Title { get; init; }

    /// <summary>
    /// May be empty.
    /// </summary>
    public required string Description { get; init; }

    /// <summary>
    /// The site's name as the page gives it, or else its host name.
    /// </summary>
    public required string SiteName { get; init; }

    /// <summary>
    /// The server's WebP copy of the page's image, or null if it has none or it couldn't be loaded.
    /// </summary>
    public string? ImageKey { get; init; }

    /// <summary>
    /// Dimensions of the image in pixels, so clients reserve its space before it loads. 0 without an image.
    /// </summary>
    public int ImageWidth { get; init; }

    /// <inheritdoc cref="ImageWidth"/>
    public int ImageHeight { get; init; }
}
