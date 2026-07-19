using Microsoft.Extensions.DependencyInjection;
using Reach.Plugin.Abstractions;
using Reach.Plugin.LogSearch.LogSearchStart;
using Reach.Plugin.LogSearch.LogSearchStatus;
using Reach.Relay.Abstractions;

namespace Reach.Plugin.LogSearch;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddLogSearchPlugin(this IServiceCollection services)
    {
        services.AddSingleton<FileSearcher>();
        services.AddSingleton<SearchResultStore>();

        services.AddSingleton<ICliCommand, SearchCliCommand>();

        // LogSearchStart
        services.AddPluginFeature(feature =>
            feature
                .WithCliCommand<SearchStartCliCommand>()
                .WithJson<LogSearchStartJsonRegistration>()
                .WithHandler<SearchStartCliCommandHandler, CliCommandPayload, CliCommandResult>()
                .WithHandler<LogSearchStartHandler, RpcPayload, RpcResult>()
                .WithHandler<SearchFileCommandHandler, RelayCommand, RelayCommandResult>()
                .WithHandler<SearchFileCommandResultHandler, RelayCommandResult, Unit>()
        );

        // LogSearchStatus
        services.AddPluginFeature(feature =>
            feature
                .WithCliCommand<SearchStatusCliCommand>()
                .WithJson<LogSearchStatusJsonRegistration>()
                .WithHandler<SearchStatusCliCommandHandler, CliCommandPayload, CliCommandResult>()
                .WithHandler<LogSearchStatusHandler, RpcPayload, RpcResult>()
        );

        return services;
    }
}
