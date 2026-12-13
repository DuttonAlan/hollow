using Hollow.Server.Infrastructure.Storage;
using Microsoft.Extensions.Options;

namespace Hollow.Server.Services.Background;

/// <summary>
/// Deletes files that no message uses, once an hour: uploads that were never sent, and the images of link previews
/// whose messages were deleted or edited, should deleting them right away have failed.
/// </summary>
public sealed partial class FileCleanupJob(
    IServiceScopeFactory scopes, IOptions<AttachmentOptions> options, ILogger<FileCleanupJob> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<AttachmentCleaner>()
                    .DeleteUnsentAsync(DateTimeOffset.UtcNow.AddHours(-options.Value.UnsentLifetimeHours), stoppingToken);
                await scope.ServiceProvider.GetRequiredService<LinkPreviewService>().DeleteOrphansAsync();
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // E.g. the database is down; the next run tries again.
                LogFailed(logger, ex);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not delete unused files")]
    private static partial void LogFailed(ILogger logger, Exception ex);
}
