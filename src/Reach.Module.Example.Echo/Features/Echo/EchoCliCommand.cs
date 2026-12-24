using System.CommandLine;

namespace Reach.Module.Example.Echo.Features.Echo;

internal sealed class EchoCliCommand : IRootCliCommand
{
    public Command CreateCommand(ICliCommandExecutor executor)
    {
        var command = new Command("echo", "Echo a message");

        var messageOption = new Option<string>("--message", "-m")
        {
            Description = "Message to send",
            Required = true,
        };

        var pollMsOption = new Option<int>("--poll-ms", "-ms")
        {
            Description = "Poll interval in milliseconds",
            DefaultValueFactory = static _ => 5000,
        };

        pollMsOption.Validators.Add(static x =>
        {
            var value = x.GetValueOrDefault<int>();

            if (value is < 10 or > 5000)
            {
                x.AddError("Poll interval must be between 10 and 5000 milliseconds.");
            }
        });

        command.Add(messageOption);
        command.Add(pollMsOption);

        command.SetPayloadAction(
            parseResult => new EchoCliCommandPayload(
                parseResult.GetRequiredValue(messageOption),
                parseResult.GetRequiredValue(pollMsOption)
            ),
            executor
        );
        return command;
    }
}
