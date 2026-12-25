namespace Reach.Module.Example.LogSearch.Features.LogSearchStatus;

internal static class LogSearchStatusFeatureRegistration
{
    public static IServiceCollection AddLogSearchStatusFeature(this IServiceCollection services)
    {
        services.AddFeature(feature =>
            feature
                .WithChildCliCommand<LogSearchStatusCliCommand>()
                .WithJson(LogSearchStatusJsonContext.Default)
                .WithCliCommandHandler<LogSearchStatusCliCommandHandler>()
                .WithCommandStatusHandler<LogSearchStatusHandler>("example.logSearch.status")
        );

        return services;
    }
}
