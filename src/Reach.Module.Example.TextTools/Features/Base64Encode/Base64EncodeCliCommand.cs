using System.CommandLine;

namespace Reach.Module.Example.TextTools.Features.Base64Encode;

internal sealed class Base64EncodeCliCommand : IChildCliCommand
{
    public void AddTo(Command command, ICliCommandExecutor executor)
    {
        var subcommand = new Command("base64-encode", "Encode UTF-8 text to Base64");
        var inputArgument = new Argument<string?>("input")
        {
            Description = "Text to encode (reads stdin when omitted)",
            Arity = ArgumentArity.ZeroOrOne,
        };
        subcommand.Add(inputArgument);

        subcommand.SetPayloadAction(
            parseResult => new Base64EncodeCliCommandPayload(parseResult.GetValue(inputArgument)),
            executor
        );

        command.Subcommands.Add(subcommand);
    }
}
