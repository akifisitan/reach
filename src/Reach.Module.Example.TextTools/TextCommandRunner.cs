namespace Reach.Module.Example.TextTools;

internal interface ITextCommandRunner
{
    Task<int> Run(
        string? positionalInput,
        Func<string, string> transform,
        CancellationToken cancellationToken
    );
}

internal sealed class TextCommandRunner : ITextCommandRunner
{
    private readonly ITextIo _io;

    public TextCommandRunner(ITextIo io)
    {
        _io = io;
    }

    public async Task<int> Run(
        string? positionalInput,
        Func<string, string> transform,
        CancellationToken cancellationToken
    )
    {
        string input;
        if (positionalInput is not null)
        {
            input = positionalInput;
        }
        else if (_io.IsInputRedirected)
        {
            input = await _io.ReadInput(cancellationToken).ConfigureAwait(false);
        }
        else
        {
            _io.WriteError(
                "No input provided. Pass a positional argument or pipe input via stdin."
            );
            return 1;
        }

        try
        {
            var output = transform(input);
            _io.WriteOutput(output);
            return 0;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _io.WriteError(ex.Message);
            return 1;
        }
    }
}
