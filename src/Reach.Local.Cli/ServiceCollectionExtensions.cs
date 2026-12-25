using Reach.Hosting;
using Reach.Local.Contracts;
using Reach.Module;

namespace Reach.Local.Cli;

internal static class ServiceCollectionExtensions
{
    public static IServiceCollection AddApplication(
        this IServiceCollection services,
        IConfiguration configuration,
        ReachAppPaths paths,
        ReachAppPaths compositionPaths
    )
    {
        services.AddHosting(configuration, compositionPaths.AppDataBasePath, ModuleHost.LocalCli);

        services.AddReachLogging(configuration, paths);

        services.AddAppOptions(configuration);

        services.AddSingleton<IRpcClient, LocalPipeRpcClient>();
        services.AddSingleton<ILocalRpcEndpoint>(_ => new LocalRpcEndpoint(
            ReachAppPaths.SessionRoot
        ));

        return services;
    }

    private static IServiceCollection AddAppOptions(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        return services;
    }
}
