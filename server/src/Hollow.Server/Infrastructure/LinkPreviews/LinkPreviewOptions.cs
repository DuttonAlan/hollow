namespace Hollow.Server.Infrastructure.LinkPreviews;

public sealed class LinkPreviewOptions
{
    public const string Section = "LinkPreviews";

    /// <summary>
    /// Turns fetching previews of links in new and edited messages off when false. Previews fetched before stay.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// How long one link may take, the page and its image together.
    /// </summary>
    public int TimeoutSeconds { get; set; } = 10;
}
