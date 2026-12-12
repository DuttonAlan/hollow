namespace Hollow.Server.Infrastructure.Storage;

/// <summary>
/// A container that webviews record voice messages in: WebM from Chromium (WebView2) or MP4 from WebKit.
/// </summary>
public sealed record VoiceFormat(string ContentType, string Extension)
{
    public static readonly VoiceFormat WebM = new("audio/webm", ".webm");
    public static readonly VoiceFormat Mp4 = new("audio/mp4", ".m4a");
}

public static class VoiceRecording
{
    /// <summary>
    /// The container by the file's first bytes, or null if it is neither WebM nor MP4. Leaves the stream at its start.
    /// </summary>
    public static VoiceFormat? Detect(Stream input)
    {
        Span<byte> start = stackalloc byte[8];
        var read = input.ReadAtLeast(start, start.Length, throwOnEndOfStream: false);
        input.Position = 0;
        start = start[..read];

        // The EBML header that every Matroska and WebM file starts with.
        if (start.StartsWith((ReadOnlySpan<byte>)[0x1A, 0x45, 0xDF, 0xA3]))
        {
            return VoiceFormat.WebM;
        }

        // An MP4 starts with the size of its first box, which is "ftyp".
        return read == 8 && start[4..].SequenceEqual("ftyp"u8) ? VoiceFormat.Mp4 : null;
    }
}
