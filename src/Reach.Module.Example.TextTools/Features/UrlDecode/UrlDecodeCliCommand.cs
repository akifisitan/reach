using System.CommandLine;

namespace Reach.Module.Example.TextTools.Features.UrlDecode;

internal sealed class UrlDecodeCliCommand : IChildCliCommand
{
    public void AddTo(Command command, ICliCommandExecutor executor)
    {
        var subcommand = new Command("url-decode", "Decode percent-encoded URL text");
        var inputArgument = new Argument<string?>("input")
        {
            Description = "URL-encoded text to decode (reads stdin when omitted)",
            Arity = ArgumentArity.ZeroOrOne,
        };
        subcommand.Add(inputArgument);

        subcommand.SetPayloadAction(
            parseResult => new UrlDecodeCliCommandPayload(parseResult.GetValue(inputArgument)),
            executor
        );

        command.Subcommands.Add(subcommand);
    }
}
