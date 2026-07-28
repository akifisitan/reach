namespace Reach.Module;

public static class Extensions
{
    public static IServiceCollection AddMessageHandling(this IServiceCollection services)
    {
        services.AddSingleton(typeof(IHandlerDispatcher<,>), typeof(HandlerDispatcher<,>));

        return services;
    }

    /// <summary>
    /// Registers a single feature (CLI command, JSON metadata, handlers) via
    /// <see cref="FeatureBuilder" />.
    /// </summary>
    public static IServiceCollection AddFeature(
        this IServiceCollection services,
        Action<FeatureBuilder> configure
    )
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        configure(new FeatureBuilder(services));

        return services;
    }
}
