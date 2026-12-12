namespace Hollow.Server.Infrastructure.LinkPreviews;

public static class LinkPreviewSetup
{
    public static IServiceCollection AddLinkPreviews(this IServiceCollection services, IConfiguration config)
    {
        services.AddOptions<LinkPreviewOptions>()
            .Bind(config.GetSection(LinkPreviewOptions.Section))
            .Validate(o => o.TimeoutSeconds > 0, "LinkPreviews:TimeoutSeconds must be positive.")
            .ValidateOnStart();

        services.AddHttpClient<LinkPreviewFetcher>(http => http.Timeout = Timeout.InfiniteTimeSpan)
            .ConfigurePrimaryHttpMessageHandler(CreateHandler);
        return services;
    }

    /// <summary>
    /// Connects only to public addresses, never through a proxy, and leaves redirects to
    /// <see cref="LinkPreviewFetcher"/>, which checks each.
    /// </summary>
    public static SocketsHttpHandler CreateHandler() => new()
    {
        ConnectCallback = PublicAddresses.ConnectAsync,
        ConnectTimeout = TimeSpan.FromSeconds(5),
        UseProxy = false,
        AllowAutoRedirect = false,
        UseCookies = false,
        AutomaticDecompression = System.Net.DecompressionMethods.All,
        PooledConnectionLifetime = TimeSpan.FromMinutes(1),
    };
}
