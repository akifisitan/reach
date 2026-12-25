using System.CommandLine;

namespace Reach.Module.Example.RemoteClock.Features.Clock;

internal sealed class ClockCliCommand : IRootCliCommand
{
    public Command CreateCommand(ICliCommandExecutor executor)
    {
        var command = new Command("clock", "Sample the remote agent clock and estimate offset");

        var samplesOption = new Option<int>("--samples", "-s")
        {
            Description = "Number of sequential samples to collect (1 to 10)",
            DefaultValueFactory = static _ => 1,
        };

        samplesOption.Validators.Add(static x =>
        {
            var value = x.GetValueOrDefault<int>();
            if (value is < 1 or > 10)
            {
                x.AddError("Samples must be between 1 and 10.");
            }
        });

        var pollMsOption = new Option<int>("--poll-ms", "-ms")
        {
            Description = "Poll interval in milliseconds (10 to 5000)",
            DefaultValueFactory = static _ => 500,
        };

        pollMsOption.Validators.Add(static x =>
        {
            var value = x.GetValueOrDefault<int>();
            if (value is < 10 or > 5000)
            {
                x.AddError("Poll interval must be between 10 and 5000 milliseconds.");
            }
        });

        command.Add(samplesOption);
        command.Add(pollMsOption);

        command.SetPayloadAction(
            parseResult => new ClockCliCommandPayload(
                parseResult.GetRequiredValue(samplesOption),
                parseResult.GetRequiredValue(pollMsOption)
            ),
            executor
        );

        return command;
    }
}
