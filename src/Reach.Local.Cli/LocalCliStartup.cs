using System.CommandLine;
using Microsoft.Extensions.Hosting;
using Reach.Hosting;
using Reach.Module;

namespace Reach.Local.Cli;

public static class LocalCliStartup
{
    public static ServiceProvider AddCommands(RootCommand rootCommand)
    {
        var services = new ServiceCollection();
        services.AddReachModules(ModuleHost.LocalCli);
        services.AddSingleton<ICliCommandExecutor, LocalCliExecutor>();
        var serviceProvider = services.BuildServiceProvider();
        var executor = serviceProvider.GetRequiredService<ICliCommandExecutor>();

        var healthCommand = new Command("health", "Check whether the local server is ready");
        healthCommand.SetAction((_, cancellationToken) => CheckHealth(cancellationToken));
        rootCommand.Add(healthCommand);

        foreach (var definition in serviceProvider.GetServices<IRootCliCommand>())
        {
            var command = definition.CreateCommand(executor);
            if (rootCommand.Subcommands.Any(x => x.Name == command.Name))
            {
                throw new InvalidOperationException($"Duplicate CLI command '{command.Name}'.");
            }

            rootCommand.Add(command);
        }

        return serviceProvider;
    }

    internal static IHost CreateHost()
    {
        var paths = ReachAppPaths.LocalCli();
        var compositionPaths = ReachAppPaths.LocalServer();
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.ConfigureReachConfiguration(compositionPaths.AppDataBasePath);
        builder.Services.AddApplication(builder.Configuration, paths, compositionPaths);
        var host = builder.Build();
        try
        {
            host.Services.ValidateMessageGraph();
            return host;
        }
        catch
        {
            host.Dispose();
            throw;
        }
    }

    private static async Task<int> CheckHealth(CancellationToken cancellationToken)
    {
        try
        {
            using var host = CreateHost();
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(5));
            var healthy = await host
                .Services.GetRequiredService<IRpcClient>()
                .CheckConnection(timeout.Token)
                .ConfigureAwait(false);
            Console.WriteLine(healthy ? "ready" : "unavailable");
            return healthy ? 0 : 1;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            Console.WriteLine("unavailable");
            return 1;
        }
    }
}
