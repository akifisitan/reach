using System.CommandLine;

namespace Reach.Module.Example.TextTools.Features.UrlEncode;

internal sealed class UrlEncodeCliCommand : IChildCliCommand
{
    public void AddTo(Command command, ICliCommandExecutor executor)
    {
        var subcommand = new Command("url-encode", "Percent-encode text for URLs");
        var inputArgument = new Argument<string?>("input")
        {
            Description = "Text to URL-encode (reads stdin when omitted)",
            Arity = ArgumentArity.ZeroOrOne,
        };
        subcommand.Add(inputArgument);

        subcommand.SetPayloadAction(
            parseResult => new UrlEncodeCliCommandPayload(parseResult.GetValue(inputArgument)),
            executor
        );

        command.Subcommands.Add(subcommand);
    }
}
