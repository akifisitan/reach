namespace Reach.Module.Example.LogSearch.Features.LogSearchStatus;

internal static class LogSearchStatusFeatureRegistration
{
    public static ModuleBuilder AddLogSearchStatusFeature(this ModuleBuilder module)
    {
        module.AddFeature(feature =>
            feature
                .WithChildCliCommand<LogSearchStatusCliCommand>()
                .WithJson(LogSearchStatusJsonContext.Default)
                .WithCliCommandHandler<LogSearchStatusCliCommandHandler>()
                .WithCommandStatusHandler<LogSearchStatusHandler>("example.logSearch.status")
                .WithCommandStatusHandler<LogSearchResultsHandler>("example.logSearch.results")
        );

        return module;
    }
}
