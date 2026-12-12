namespace Hollow.Server.Infrastructure.Gifs;

public sealed class GifOptions
{
    public const string Section = "Gifs";

    /// <summary>
    /// Turns GIF search and sending GIFs off when false, even with a key.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// The app key from Klipy's partner panel. GIFs are off without one.
    /// </summary>
    public string KlipyApiKey { get; set; } = "";
}
