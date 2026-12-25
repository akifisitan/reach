using System.CommandLine;

namespace Reach.Module.Example.TextTools.Features.JsonFormat;

internal sealed class JsonFormatCliCommand : IChildCliCommand
{
    public void AddTo(Command command, ICliCommandExecutor executor)
    {
        var subcommand = new Command("json-format", "Pretty-print JSON input");
        var inputArgument = new Argument<string?>("input")
        {
            Description = "JSON string to format (reads stdin when omitted)",
            Arity = ArgumentArity.ZeroOrOne,
        };
        subcommand.Add(inputArgument);

        subcommand.SetPayloadAction(
            parseResult => new JsonFormatCliCommandPayload(parseResult.GetValue(inputArgument)),
            executor
        );

        command.Subcommands.Add(subcommand);
    }
}
