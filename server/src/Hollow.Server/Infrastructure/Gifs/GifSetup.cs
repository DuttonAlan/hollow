namespace Hollow.Server.Infrastructure.Gifs;

public static class GifSetup
{
    public static IServiceCollection AddGifs(this IServiceCollection services, IConfiguration config)
    {
        services.AddOptions<GifOptions>().Bind(config.GetSection(GifOptions.Section));
        services.AddSingleton<Klipy>();
        return services;
    }
}
