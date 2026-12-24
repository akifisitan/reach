using Reach.Hosting;

namespace Reach.Local.Server;

public static class LocalServerStartup
{
    public static Task<int> Start(CancellationToken cancellationToken)
    {
        return ReachDaemonRunner.Run(
            ReachAppPaths.LocalServer(),
            "reach setup relay",
            (services, configuration, paths) => services.AddApplication(configuration, paths),
            cancellationToken
        );
    }

    public static Task<int> SetupRelay(CancellationToken cancellationToken)
    {
        return ReachRelaySetupRunner.Run(
            ReachAppPaths.LocalServer(),
            (services, configuration, paths) => services.AddApplication(configuration, paths),
            cancellationToken
        );
    }
}
