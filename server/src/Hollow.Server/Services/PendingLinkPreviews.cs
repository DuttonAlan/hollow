using System.Threading.Channels;
using Hollow.Server.Infrastructure.LinkPreviews;
using Microsoft.Extensions.Options;

namespace Hollow.Server.Services;

/// <summary>
/// Messages whose link previews need fetching, for <see cref="Background.LinkPreviewWorker"/>. Sending doesn't wait
/// for the pages. Takes nothing while link previews are off.
/// </summary>
public sealed partial class PendingLinkPreviews(IOptions<LinkPreviewOptions> options, ILogger<PendingLinkPreviews> logger)
{
    /// <summary>
    /// More waiting messages than this are left without previews, so a flood of links can't pile up.
    /// </summary>
    public const int Capacity = 1000;

    private readonly Channel<Guid> _messages = Channel.CreateBounded<Guid>(Capacity);

    public ChannelReader<Guid> Reader => _messages.Reader;

    public void Add(Guid messageId)
    {
        if (options.Value.Enabled && !_messages.Writer.TryWrite(messageId))
        {
            LogFull(logger, messageId);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Too many link previews waiting, skipped message {MessageId}")]
    private static partial void LogFull(ILogger logger, Guid messageId);
}
