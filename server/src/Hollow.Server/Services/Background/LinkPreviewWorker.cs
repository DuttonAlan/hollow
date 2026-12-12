namespace Hollow.Server.Services.Background;

/// <summary>
/// Fetches the link previews of the messages in <see cref="PendingLinkPreviews"/>, a few messages at a time.
/// </summary>
public sealed partial class LinkPreviewWorker(
    PendingLinkPreviews queue, IServiceScopeFactory scopes, ILogger<LinkPreviewWorker> logger) : BackgroundService
{
    public const int MaxParallelMessages = 4;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var parallel = new ParallelOptions { MaxDegreeOfParallelism = MaxParallelMessages, CancellationToken = stoppingToken };
        await Parallel.ForEachAsync(queue.Reader.ReadAllAsync(stoppingToken), parallel, async (messageId, ct) =>
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<LinkPreviewService>().UpdateAsync(messageId, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogFailed(logger, ex, messageId);
            }
        });
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not fetch the link previews of message {MessageId}")]
    private static partial void LogFailed(ILogger logger, Exception ex, Guid messageId);
}
