namespace Reach.Module.Example.LogSearch.Features.LogSearchStart;

internal static class LogSearchStartFeatureRegistration
{
    public static IServiceCollection AddLogSearchStartFeature(this IServiceCollection services)
    {
        services.AddFeature(feature =>
            feature
                .WithChildCliCommand<LogSearchStartCliCommand>()
                .WithJson(LogSearchStartJsonContext.Default)
                .WithCliCommandHandler<LogSearchStartCliCommandHandler>()
                .WithRemoteCommandRpcHandler<LogSearchStartHandler>("example.logSearch.start")
                .WithRelayCommandHandler<SearchFileCommandHandler>()
                .WithRelayCommandResultHandler<SearchFileCommandResultHandler>()
        );

        return services;
    }
}
