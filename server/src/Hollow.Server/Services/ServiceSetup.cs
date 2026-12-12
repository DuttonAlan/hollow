using Hollow.Server.Services.Background;

namespace Hollow.Server.Services;

public static class ServiceSetup
{
    public static IServiceCollection AddHollowServices(this IServiceCollection services)
    {
        services.AddScoped<AuthService>();
        services.AddScoped<TokenService>();
        services.AddScoped<InviteService>();
        services.AddScoped<UserService>();
        services.AddScoped<AvatarService>();
        services.AddScoped<ConversationService>();
        services.AddScoped<GroupService>();
        services.AddScoped<MessageService>();
        services.AddScoped<ReactionService>();
        services.AddScoped<GalleryService>();
        services.AddScoped<PinService>();
        services.AddScoped<SearchService>();
        services.AddScoped<AttachmentService>();
        services.AddScoped<AttachmentCleaner>();
        services.AddScoped<CallService>();
        services.AddScoped<CustomEmojiService>();
        services.AddScoped<SoundService>();
        services.AddScoped<PollService>();
        services.AddScoped<EventService>();
        services.AddScoped<LinkPreviewService>();
        services.AddSingleton<PendingLinkPreviews>();

        services.AddHostedService<BootstrapInvite>();
        services.AddHostedService<FileCleanupJob>();
        services.AddHostedService<CallSyncJob>();
        services.AddHostedService<StatusExpiryJob>();
        services.AddHostedService<EventReminderJob>();
        services.AddHostedService<LinkPreviewWorker>();
        return services;
    }
}
