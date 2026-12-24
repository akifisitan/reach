using System.CommandLine;
using Reach.Hosting;
using Reach.Remote.Agent;

var rootCommand = new RootCommand("Reach remote command line interface");
var serveCommand = new Command("serve", "Start the server");
serveCommand.SetAction(
    (_, cancellationToken) =>
        ReachDaemonRunner.Run(
            ReachAppPaths.RemoteAgent(),
            "reachrd setup relay",
            (services, configuration, paths) => services.AddApplication(configuration, paths),
            cancellationToken
        )
);
rootCommand.Add(serveCommand);

var setupCommand = new Command("setup", "Configure Reach");
var setupRelayCommand = new Command("relay", "Configure the active relay interactively");
setupRelayCommand.SetAction(
    (_, cancellationToken) =>
        ReachRelaySetupRunner.Run(
            ReachAppPaths.RemoteAgent(),
            (services, configuration, paths) => services.AddApplication(configuration, paths),
            cancellationToken
        )
);
setupCommand.Add(setupRelayCommand);
rootCommand.Add(setupCommand);

var result = rootCommand.Parse(args);
var invocation = new InvocationConfiguration();
if (result.CommandResult.Command == serveCommand)
{
    // Generic Host owns daemon signals and waits for graceful shutdown.
    invocation.ProcessTerminationTimeout = null;
}

return await result.InvokeAsync(invocation);
