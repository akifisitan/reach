using System.CommandLine;
using Reach.Local.Cli;
using Reach.Local.Server;

var rootCommand = new RootCommand("Reach local command line interface");
var serveCommand = new Command("serve", "Start the server");
serveCommand.SetAction((_, cancellationToken) => LocalServerStartup.Start(cancellationToken));
rootCommand.Add(serveCommand);

var setupCommand = new Command("setup", "Configure Reach");
var setupRelayCommand = new Command("relay", "Configure the active relay interactively");
setupRelayCommand.SetAction(
    (_, cancellationToken) => LocalServerStartup.SetupRelay(cancellationToken)
);
setupCommand.Add(setupRelayCommand);
rootCommand.Add(setupCommand);

await using var serviceProvider = LocalCliStartup.AddCommands(rootCommand);
var result = rootCommand.Parse(args);
var invocation = new InvocationConfiguration();
if (result.CommandResult.Command == serveCommand)
{
    // Generic Host owns daemon signals and waits for graceful shutdown.
    invocation.ProcessTerminationTimeout = null;
}

return await result.InvokeAsync(invocation);
