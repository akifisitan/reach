namespace Reach.Module.Example.TextTools.Features.UrlEncode;

internal sealed class UrlEncodeCliCommandHandler
    : CliCommandHandler<UrlEncodeCliCommandPayload, UrlEncodeCliCommandResult>
{
    private readonly ITextCommandRunner _runner;
    private readonly ITextTransformer _transformer;

    public UrlEncodeCliCommandHandler(ITextCommandRunner runner, ITextTransformer transformer)
    {
        _runner = runner;
        _transformer = transformer;
    }

    protected override async Task<UrlEncodeCliCommandResult> Handle(
        UrlEncodeCliCommandPayload payload,
        CancellationToken cancellationToken
    )
    {
        var status = await _runner
            .Run(payload.Input, _transformer.UrlEncode, cancellationToken)
            .ConfigureAwait(false);
        return new(status);
    }
}
