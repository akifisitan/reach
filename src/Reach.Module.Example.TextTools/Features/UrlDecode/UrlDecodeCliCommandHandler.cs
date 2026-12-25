namespace Reach.Module.Example.TextTools.Features.UrlDecode;

internal sealed class UrlDecodeCliCommandHandler
    : CliCommandHandler<UrlDecodeCliCommandPayload, UrlDecodeCliCommandResult>
{
    private readonly ITextCommandRunner _runner;
    private readonly ITextTransformer _transformer;

    public UrlDecodeCliCommandHandler(ITextCommandRunner runner, ITextTransformer transformer)
    {
        _runner = runner;
        _transformer = transformer;
    }

    protected override async Task<UrlDecodeCliCommandResult> Handle(
        UrlDecodeCliCommandPayload payload,
        CancellationToken cancellationToken
    )
    {
        var status = await _runner
            .Run(payload.Input, _transformer.UrlDecode, cancellationToken)
            .ConfigureAwait(false);
        return new(status);
    }
}
