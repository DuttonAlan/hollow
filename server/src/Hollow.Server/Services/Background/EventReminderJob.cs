namespace Hollow.Server.Services.Background;

/// <summary>
/// Sends the reminders of events that are due, every 30 seconds.
/// </summary>
public sealed partial class EventReminderJob(IServiceScopeFactory scopes, ILogger<EventReminderJob> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(30));
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<EventService>().SendDueRemindersAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // E.g. the database is down; the next run tries again.
                LogFailed(logger, ex);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not send event reminders")]
    private static partial void LogFailed(ILogger logger, Exception ex);
}
