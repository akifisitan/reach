using System.CommandLine;

namespace Reach.Module.Example.TextTools.Features.Base64Decode;

internal sealed class Base64DecodeCliCommand : IChildCliCommand
{
    public void AddTo(Command command, ICliCommandExecutor executor)
    {
        var subcommand = new Command("base64-decode", "Decode Base64 to UTF-8 text");
        var inputArgument = new Argument<string?>("input")
        {
            Description = "Base64 text to decode (reads stdin when omitted)",
            Arity = ArgumentArity.ZeroOrOne,
        };
        subcommand.Add(inputArgument);

        subcommand.SetPayloadAction(
            parseResult => new Base64DecodeCliCommandPayload(parseResult.GetValue(inputArgument)),
            executor
        );

        command.Subcommands.Add(subcommand);
    }
}
