using System.CommandLine;

namespace Reach.Module.Example.SystemInfo.Features.SystemInfo;

internal sealed class SystemInfoCliCommand : IRootCliCommand
{
    public Command CreateCommand(ICliCommandExecutor executor)
    {
        var command = new Command("system-info", "Show local server system information");

        command.SetPayloadAction(static _ => new SystemInfoCliCommandPayload(), executor);

        return command;
    }
}
